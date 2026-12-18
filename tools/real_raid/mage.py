"""Compare verified pre-EV-0304 Chillhowl snapshots with the local Mage API."""
import argparse
from collections import Counter
from datetime import datetime, timezone
import json
from pathlib import Path
import subprocess
import sys

TOOLS = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(TOOLS))
from patchwerk import paired
sys.path.insert(0, str(TOOLS / "patchwerk"))
from patchwerk.mage import TREES, UTILITY, SPELLS

# CombatantInfo talent IDs in the same positional order as the Forever Mage trees.
IDS = [
    [130544,130542,130531,130541,130540,130539,130538,130537,130536,130535,130534,130533,130532,141289,130530,130529,130528,130527],
    [130525,130524,130523,130522,130521,130518,130520,130519,130526,130517,130516,130515,130514,130513,130512,130511,130510],
    [130509,130508,130507,130506,130503,130504,130505,130501,130500,130496,130499,130498,130497,130494,130495,130493,130492,130491],
]
SLOTS = ("head neck shoulder shirt chest waist legs feet wrist hands finger1 finger2 "
         "trinket1 trinket2 back main-hand off-hand ranged tabard").split()
# Enchant effect IDs in WCL vs the spell IDs used by Solo DPS.
ENCHANTS = {2544:22844,8218:1249057,7665:1220624,8492:1254770,7662:1219580,
            1888:20014,7661:1219579,8217:1248805,1893:20028,
            7647:1213626,8489:1254767,884:13746,2627:25121}


def equipment(gear):
    items = []
    for slot, item in zip(SLOTS, gear, strict=True):
        if not item["id"] or slot in ("shirt", "tabard"):
            continue
        piece = dict(slotKey=slot, itemId=item["id"])
        for key, field in [("permanentEnchant", "enchantSpellId"),
                           ("temporaryEnchant", "temporaryEnchantSpellId")]:
            # Speed on boots has no modeled effect on a stationary target.
            if item.get(key) and item[key] != 8737:
                piece[field] = ENCHANTS[item[key]]
        items.append(piece)
    return {"items":items}


def request(base, d):
    fight = d["fight"]
    start = d["reportStart"] + fight["startTime"]
    stop = d["reportStart"] + fight["endTime"]
    if not (1796083200000 <= start < stop < 1797292800000 and fight["kill"]
            and fight["name"] == "Chillhowl" and d["player"]["class"] == "Mage"
            and 95 <= d["player"]["rankPercent"] <= 100):
        raise ValueError("Expected a 95+ Mage kill in the Dec 1–14 UTC window")
    spec = d["player"]["spec"].lower()
    info = d["info"]
    if info["sourceID"] != d["sourceID"]:
        raise ValueError("Mismatched combatant snapshot")
    talent = {a["id"]:a["rank"] for a in info["talentTree"]}
    if len(talent) != len(info["talentTree"]) or set(talent).difference(*IDS):
        raise ValueError("Duplicate or unknown Mage talent ID")
    code = "-".join("".join(str(talent.get(k,0)) for k in tree) for tree in IDS)
    ranks = paired.validate_raid_talents(base, "mage", spec, TREES, code)
    points = {key+"PointsSpent":sum(map(int,digits)) for key,digits in
              zip(("arcane","fire","frost"),code.split("-"))}
    events = d["events"]
    casts = [(e["timestamp"]-fight["startTime"],e["abilityGameID"]) for e in events
             if e["type"]=="cast" and e["sourceID"]==d["sourceID"]]
    ids = {spell for _,spell in casts}
    resources = {e["abilityGameID"] for e in events
                 if e["type"]=="resourcechange" and e["targetID"]==d["sourceID"]}
    buffs = ["arcane-intellect","mark-of-the-wild","power-word-fortitude"]
    if resources.intersection({19854,25894}):
        buffs.append("greater-blessing-of-wisdom" if 25894 in resources else "blessing-of-wisdom")
    debuffs = ["curse-of-elements"]
    if 20353 in resources:
        debuffs.append("judgement-of-wisdom")
    kill = dict(pullAuras=[a["ability"] for a in info["auras"]], casts=casts,
                mods=dict(buffs=buffs,targetDebuffs=debuffs,targetDebuffMode="maintained"))
    match = """const k=JSON.parse(require('fs').readFileSync(0,'utf8'));
    console.log(JSON.stringify(require('./mage_benchmark_consumes.cjs')
       .matchConsumes(k,{externalModifiers:k.mods},true)))"""
    support = json.loads(subprocess.check_output(["node","-e",match],cwd=TOOLS,
                                                text=True,input=json.dumps(kill)))
    body = paired.api(base, "api/sim/mage/defaults?spec="+spec)
    body.update(support)
    body.update(character=dict(name="Mage",classKey="mage",specializationKey=spec,level=60,
                               rulesetKey="wow-forever",race="troll" if 20554 in ids else "human",
                               equipment=equipment(info["gear"])),
                talents=dict(**points,ranks={k:v for k,v in ranks.items() if k not in UTILITY}),
                durationSeconds=(stop-start)/1000, targetMaximumHealth=10000000,
                useProvisionalLevel60Baseline=True, spellCritPercent=.2, captureTimeline=True,
                useRacialActive=20554 in ids,inputLatencyMs=80,procReactionMilliseconds=150,
                useColdSnap=12472 in ids,useArcanePower=12042 in ids,usePresenceOfMind=12043 in ids,
                useCombustion=11129 in ids,useScorch=10207 in ids,useScorchFiller=10207 in ids,
                useMageArmor=True,useIceBarrier=13033 in ids,useConeOfCold=10161 in ids,
                useEvocation=12051 in ids,arcaneMissilesRank=7 if 10274 in ids else 8,
                frostboltRank=10 if 10181 in ids else 11,
                prePullActions=[dict(spell="mage-armor",timeSeconds=-45)])
    if 10161 in ids:
        body.update(projectileMode="distance",projectileDistanceYards=10)
    if 13033 in ids:
        body["prePullActions"].append(dict(spell="ice-barrier",timeSeconds=-16))
    if casts[0][1]==18809 and casts[0][0]<500:
        body.update(prePullSpell="pyroblast")
    if 12051 in ids:
        body["evocationAtSeconds"] = next(t/1000 for t,k in casts if k==12051)
    # Match observed primary stats by subtracting the gear and aura contributions.
    # No DPS, damage, crit rate or spell power goes into this subtraction.
    body["useProvisionalLevel60Baseline"] = False
    stats = {"intellect":100, "spirit":100}
    body["character"]["baseStats"] = dict(values=stats)
    if 10494 in resources:
        spring = sum(e["resourceChange"] for e in events if e["type"]=="resourcechange"
                     and e["targetID"]==d["sourceID"] and e["abilityGameID"]==10494)
        stats["mp5"] = spring*5/body["durationSeconds"]
    probe = paired.api(base,"api/sim/mage/run",body)["run"]["customMetrics"]
    for key in ("intellect","spirit"):
        delta = info[key] - probe["mage-initial-"+key]
        multiplier = 1 + ranks.get("arcane-mind",0)*.02 if key=="intellect" else 1
        if key=="spirit" and body["character"]["race"]=="human":
            multiplier = 1.05
        stats[key] += round(delta/multiplier,6)
    return body


def compare(base, d, count):
    if count < 1:
        raise ValueError("iterations must be positive")
    body = request(base, d)
    spells = {**SPELLS, 10181:"frostbolt",13033:"ice-barrier",1953:"blink",133:"fireball",
              412545:"mage-ignite",10058:"mana-ruby",17530:"superior-mana-potion",
              17531:"major-mana-potion"}
    events = [e for e in d["events"] if e.get("sourceID")==d["sourceID"]]
    log_casts, log_hits, log_damage = Counter(), Counter(), Counter()
    mana = next(r["max"] for e in events if e["type"]=="cast"
                for r in e.get("classResources",[]) if r["type"]==0)
    logged, simulated = Counter(), Counter()
    for e in events:
        key = spells.get(e.get("abilityGameID"))
        if e["type"]=="damage":
            logged[spells[e["abilityGameID"]]]+=e["amount"]
        # Arcane Missiles emits a cast per projectile. Compare impact events on both sides.
        if key and e["type"]==("damage" if key=="arcane-missiles" else "cast"):
            log_casts[key]+=1
        if key and e["type"]=="damage" and e.get("hitType")==1 and e.get("amount",0) and not e.get("tick"):
            log_damage[key]+=e["amount"]
            log_hits[key]+=1
    casts, hits, damage, items = Counter(), Counter(), Counter(), Counter()
    values = []
    gross = 0
    for i in range(count):
        body["seed"] = paired.SEED + i
        result = paired.api(base, "api/sim/mage/run", body)
        metrics = result["run"]["customMetrics"]
        for key in ("intellect","spirit"):
            if abs(metrics["mage-initial-"+key]-d["info"][key])>.01:
                raise ValueError((key,metrics["mage-initial-"+key],d["info"][key]))
        if abs(result["maximumMana"]-mana)>.01:
            raise ValueError(("Mana",result["maximumMana"],mana))
        values.append(result["dps"])
        items.update(result["combatItemUses"])
        simulated.update(result["damageByAbility"])
        for e in result["run"]["timeline"]:
            key = e["abilityKey"]
            if e["type"]==4 and key!="arcane-missiles" and e["timeSeconds"]>=0:
                casts[key]+=1
            if e["resourceKey"]=="mana" and e["amount"]<0 and e["timeSeconds"]>=0:
                gross-=e["amount"]
            if e["type"]==6:
                if key=="arcane-missiles":
                    casts[key]+=1
                if e["resultKey"]=="hit" and e["amount"] and not e["isPeriodic"]:
                    hits[key]+=1
                    damage[key]+=e["amount"]
    mean = sum(values)/count
    log = d["player"]["amount"]
    if abs(sum(logged.values())/body["durationSeconds"]-log)>.01:
        raise ValueError("Snapshot is incomplete or contains damage excluded by the ranking")
    fight = d["fight"]
    return dict(spec=body["specialization"],code=d["code"],fight=fight["id"],source=d["sourceID"],
                date=datetime.fromtimestamp((d["reportStart"]+fight["startTime"])/1000,timezone.utc).isoformat(),
                seconds=body["durationSeconds"],rank=d["player"]["rankPercent"],log=log,
                mean=mean,deltaPct=100*(mean/log-1),iterations=count,
                p95=sorted(values)[(95*count+99)//100-1],maximumMana=mana,simManaSpent=gross/count,
                simItems={k:v/count for k,v in items.items()},modifiers=body["externalModifiers"],
                spells={k:dict(log=log_casts[k],sim=casts[k]/count,normalN=log_hits[k],
                               logDps=logged[k]/body["durationSeconds"],
                               simDps=simulated[k]/body["durationSeconds"]/count,
                               logNormal=log_damage[k]/log_hits[k] if log_hits[k] else None,
                               simNormal=damage[k]/hits[k] if hits[k] else None)
                        for k in sorted(log_casts.keys()|casts.keys()|logged.keys()|simulated.keys())})


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("snapshots",type=Path)
    parser.add_argument("--api",default="http://127.0.0.1:5539")
    parser.add_argument("--iterations",type=int,default=100)
    args = parser.parse_args()
    for spec in ("Arcane","Fire","Frost"):
        data = json.loads((args.snapshots/(spec+".json")).read_text())
        if data["player"]["spec"] != spec:
            raise ValueError(f"Expected a {spec} Mage")
        print(json.dumps(compare(args.api,data,args.iterations)),flush=True)
