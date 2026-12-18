"""Compare verified pre-EV-0304 Chillhowl snapshots with the local Mage API."""
import argparse
from collections import Counter
from datetime import datetime, timezone
import json
from statistics import mean, median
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


def request(base, d, replay_wisdom=False):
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
                               rulesetKey="wow-forever",race="high-order-skyborne" if 1259705 in ids else "troll" if 20554 in ids else "human",
                               equipment=equipment(info["gear"])),
                talents=dict(**points,ranks={k:v for k,v in ranks.items() if k not in UTILITY}),
                durationSeconds=(stop-start)/1000, targetMaximumHealth=10000000,
                useProvisionalLevel60Baseline=True, spellCritPercent=.2, captureTimeline=True,
                useRacialActive=20554 in ids,inputLatencyMs=80,procReactionMilliseconds=150,
                useColdSnap=12472 in ids,useArcanePower=12042 in ids,usePresenceOfMind=12043 in ids,
                useCombustion=11129 in ids,useScorch=10207 in ids,useScorchFiller=10207 in ids,
                useRankOneFireball=133 in ids, favorArcaneBlast=spec=="arcane",favorWintersChill=spec=="frost",
                useMageArmor=True,useIceBarrier=13033 in ids,useConeOfCold=10161 in ids,
                useEvocation=12051 in ids,arcaneMissilesRank=7 if 10274 in ids else 8,
                frostboltRank=10 if 10181 in ids else 11,
                prePullActions=[dict(spell="mage-armor",timeSeconds=-45)])
    if spec in ("arcane","frost"):
        # Effective gap between a completed hardcast and the next queued input.
        # Exclude movement stalls. This is not network round-trip latency.
        gaps = []
        last = None
        for e in events:
            if e["sourceID"] != d["sourceID"]:
                continue
            ability = SPELLS.get(e.get("abilityGameID"))
            if e["type"]=="cast" and (ability in ("arcane-blast","arcane-wrath","pyroblast","frostbolt")
                                       or e["abilityGameID"]==10181):
                last = e["timestamp"]
            elif last is not None and (e["type"]=="begincast" or
                     e["type"]=="cast" and ability in ("fire-blast","cone-of-cold","ice-lance")):
                gap = e["timestamp"]-last
                if 0 <= gap < 400:
                    gaps.append(gap)
                last = None
        if len(gaps)>=10:
            body["inputLatencyMs"] = median(gaps)
        for item in body["character"]["equipment"]["items"]:
            ability = {13968:1287840,272438:1291101}.get(item["itemId"])
            if ability in ids:
                body[item["slotKey"]+"EarliestSeconds"] = next(t/1000 for t,k in casts if k==ability)
        body["berserkingAtSeconds"] = next((t/1000 for t,k in casts if k==20554),0)
        body["arcanePowerEarliestSeconds"] = next((t/1000 for t,k in casts if k==12042),0)
        if 1259705 in ids:
            body["readLeylineAtSeconds"] = next(t/1000-.5 for t,k in casts if k==1259705)
        body["blinkAtSeconds"] = [t/1000 for t,k in casts if k==1953]
        body["useArchmageRobe"] = 18385 in ids
        body["archmageRobeEarliestSeconds"] = next((t/1000 for t,k in casts if k==18385),0)
    if 10161 in ids:
        body.update(projectileMode="distance",projectileDistanceYards=10)
    if 13033 in ids:
        # Frigid Power survives shield damage for its full 60 seconds.
        first = next((e for e in events if e.get("targetID")==d["sourceID"]
                      and e.get("abilityGameID")==1326891
                      and e["type"] in ("applybuff","refreshbuff","removebuff")), None)
        prep = -16
        if first and first["type"]=="removebuff":
            expiry = (first["timestamp"]-fight["startTime"])/1000
            if 0 < expiry < 58.5:
                prep = round(expiry-60, 3)
        body["prePullActions"].append(dict(spell="ice-barrier",timeSeconds=prep))
    if casts[0][1]==18809 and casts[0][0]<500:
        body.update(prePullSpell="pyroblast")
    if 12051 in ids:
        body["evocationAtSeconds"] = next(t/1000 for t,k in casts if k==12051)
        if spec=="frost":
            end = next(e["timestamp"] for e in events if e["type"]=="removebuff"
                       and e["abilityGameID"]==12051 and e["targetID"]==d["sourceID"])
            channel = (end-fight["startTime"])/1000 - body["evocationAtSeconds"]
            body["evocationTicks"] = min(4,max(1,int(channel/2)))
            body["evocationTailSeconds"] = round(max(0,min(8,channel)-2*body["evocationTicks"]),3)
    # Match observed primary stats by subtracting the gear and aura contributions.
    # No DPS, damage, crit rate or spell power goes into this subtraction.
    body["useProvisionalLevel60Baseline"] = False
    stats = {"intellect":100, "spirit":100}
    body["character"]["baseStats"] = dict(values=stats)
    if spec in ("arcane","frost"):
        sources = {25894:"blessing-of-wisdom",19854:"blessing-of-wisdom",10494:"mana-spring"}
        mods = body["externalModifiers"]
        mods["buffs"] = [b for b in mods["buffs"] if not b.endswith("blessing-of-wisdom")]
        if replay_wisdom:
            sources[20353] = "judgement-of-wisdom"
            mods["targetDebuffs"] = [b for b in mods["targetDebuffs"] if b!="judgement-of-wisdom"]
        body["raidManaReturns"] = [
            dict(atSeconds=(e["timestamp"]-fight["startTime"])/1000,
                 source=sources[e["abilityGameID"]],amount=e["resourceChange"])
            for e in events if e["type"]=="resourcechange" and e["targetID"]==d["sourceID"]
            and e["abilityGameID"] in sources and e["resourceChange"]>0
            and fight["startTime"]<=e["timestamp"]<fight["endTime"]]
    elif 10494 in resources:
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


def estimate_mana(events, spells, ranks):
    """ClassResources.cost is nominal. Reconstruct cast modifiers separately.

    These snapshots omit the cost on free casts. Fixed charge duration means
    the removal event, not a refresh, ends a Blast cycle. Never feed estimates
    back into the simulation.
    """
    charges = 0
    power = False
    totals = Counter()
    for e in events:
        spell = spells.get(e.get("abilityGameID"))
        if e.get("abilityGameID") == 12042 and e["type"] in ("applybuff", "removebuff"):
            power = e["type"] == "applybuff"
        if e.get("abilityGameID") == 400573 and e["type"] == "removedebuff":
            charges = 0
        if e["type"] != "cast":
            continue
        cost = sum(r.get("cost", 0) for r in e.get("classResources", []) if r["type"] == 0)
        if spell == "arcane-blast":
            cost *= 1 + charges
            charges = min(4, charges+1)
        if spell in ("ice-barrier", "ice-lance", "cone-of-cold", "frostbolt", "frostfire-bolt"):
            cost *= 1 - .05 * ranks.get("frost-channeling", 0)
        if power and spell not in ("blink", "ice-barrier"):
            cost *= 1.3
        if cost:
            totals[spell or str(e["abilityGameID"])] += cost
    return totals


def passive_regen(snapshot):
    """Sample free-cast intervals during the five-second rule, excluding timed boosts."""
    rates, active = [], set()
    previous = paid = None
    gain = 0
    for e in snapshot["events"]:
        if e.get("targetID")==snapshot["sourceID"]:
            if e.get("abilityGameID") in (1270842, 29166, 12051) and e["type"] in ("applybuff", "removebuff"):
                previous = None
                if e["type"]=="applybuff":
                    active.add(e["abilityGameID"])
                else:
                    active.discard(e["abilityGameID"])
            if e["type"]=="resourcechange":
                gain += e["resourceChange"]
        if e["type"]!="cast" or e["sourceID"]!=snapshot["sourceID"] or active:
            continue
        r = next((r for r in e.get("classResources", []) if r["type"]==0), None)
        if not r:
            previous = None
            continue
        t = e["timestamp"]/1000
        if previous and paid and .4<t-previous[0]<3.6 and t-paid<5 and r["amount"]<r["max"]:
            rates.append((r["amount"]-previous[1]-gain)/(t-previous[0]))
        if r.get("cost"):
            paid, previous = t, None
        else:
            previous = (t, r["amount"])
        gain = 0
    return {"intervals":len(rates), "medianPerSecond":median(rates) if rates else None}


def compare(base, d, count, match_passive=False, replay_wisdom=False, early_barrage=False):
    if count < 1:
        raise ValueError("iterations must be positive")
    body = request(base, d, replay_wisdom)
    if early_barrage and body["specialization"]=="frost":
        body["useEarlyFrostBarrage"] = True
    passive = passive_regen(d)
    # Discrete Wisdom and Spring ticks are excluded from both passive rates.
    if match_passive and (passive["intervals"]<10 or body["specialization"] not in ("arcane", "frost")):
        raise ValueError("Passive recovery check requires Arcane or Frost and ten clean intervals")
    if body["specialization"] in ("arcane", "frost") and passive["intervals"] >= 10:
        probe = paired.api(base,"api/sim/mage/run",body)["run"]["customMetrics"]
        stats = body["character"]["baseStats"]["values"]
        share = .5 + [0, .17, .33, .5][body["talents"]["ranks"]["arcane-meditation"]]
        expected = probe["mage-initial-mp5"]/5 + probe["mage-spirit-regen-per-second"]*share
        extra = (passive["medianPerSecond"]-expected)*5
        passive.update(predictedPerSecond=expected, sensitivityMp5=extra)
        passive["matched"] = match_passive
        if match_passive:
            stats["mp5"] = stats.get("mp5",0) + extra
    spells = {**SPELLS, 10181:"frostbolt",13033:"ice-barrier",1953:"blink",133:"fireball",
              412545:"mage-ignite",10058:"mana-ruby",17530:"superior-mana-potion",
              17531:"major-mana-potion"}
    events = [e for e in d["events"] if e.get("sourceID")==d["sourceID"]]
    log_casts, log_hits, log_damage = Counter(), Counter(), Counter()
    mana = next(r["max"] for e in events if e["type"]=="cast"
                for r in e.get("classResources",[]) if r["type"]==0)
    spend = estimate_mana(events, spells, body["talents"]["ranks"])
    last_mana = next(r["amount"] for e in reversed(events) if e["type"] == "cast"
                     for r in e.get("classResources", []) if r["type"] == 0)
    log_crits, sim_crits, sim_costs = Counter(), Counter(), Counter()
    log_direct, sim_crit_damage = Counter(), Counter()
    # Compare like-for-like landed direct hits, independently from sim DPS.
    # Reweight only after the run. Never set crit or proc chances from the log.
    procs = Counter()
    logged, simulated = Counter(), Counter()
    for e in events:
        key = spells.get(e.get("abilityGameID"))
        if e["type"]=="damage":
            logged[spells[e["abilityGameID"]]]+=e["amount"]
            if key and e.get("hitType")==2 and not e.get("tick"):
                log_crits[key]+=1
                log_direct[key]+=e["amount"]
        # Arcane Missiles emits a cast per projectile. Compare impact events on both sides.
        if key and e["type"]==("damage" if key=="arcane-missiles" else "cast"):
            log_casts[key]+=1
        if key and e["type"]=="damage" and e.get("hitType")==1 and e.get("amount",0) and not e.get("tick"):
            log_damage[key]+=e["amount"]
            log_direct[key]+=e["amount"]
            log_hits[key]+=1
    casts, hits, damage, items = Counter(), Counter(), Counter(), Counter()
    values = []
    samples = []
    trigger, field = ((400670,"fingersOfFrostProcs") if body["specialization"]=="frost"
                      else (400589,"missileBarrageProcs"))
    # A refreshed Fingers stack can also be a charge spend. Count fresh gains
    # only as a conservative lower bound. Barrage emits a distinct cast on refresh.
    threshold = sum(e.get("abilityGameID")==trigger and
                    e["type"]==("applybuff" if trigger==400670 else "cast") for e in events)
    ending = 0
    gross = 0
    returns = Counter()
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
        ending += result["endingMana"]
        for proc in ("missileBarrageProcs","clearcastingProcs","fingersOfFrostProcs"):
            procs[proc]+=result[proc]
        items.update(result["combatItemUses"])
        simulated.update(result["damageByAbility"])
        samples.append((result["dps"],result["endingMana"],result[field]))
        for e in result["run"]["timeline"]:
            key = e["abilityKey"]
            if e["type"]==4 and key!="arcane-missiles" and e["timeSeconds"]>=0:
                casts[key]+=1
            if e["resourceKey"]=="mana" and e["amount"]>0 and e["timeSeconds"]>=0:
                returns[key]+=e["amount"]
            if e["resourceKey"]=="mana" and e["amount"]<0 and e["timeSeconds"]>=0:
                gross-=e["amount"]
                sim_costs[key]-=e["amount"]
            if e["type"]==6:
                if e["resultKey"]=="critical" and not e["isPeriodic"]:
                    sim_crits[key]+=1
                    sim_crit_damage[key]+=e["amount"]
                if key=="arcane-missiles":
                    casts[key]+=1
                if e["resultKey"]=="hit" and e["amount"] and not e["isPeriodic"]:
                    hits[key]+=1
                    damage[key]+=e["amount"]
    comparable = {
        key for key in log_direct
        if (not log_crits[key] or sim_crits[key]) and (not log_hits[key] or hits[key])
        and key != "mage-ignite"
    }
    weighted = sum(log_hits[k]*damage[k]/max(hits[k],1)
                   + log_crits[k]*sim_crit_damage[k]/max(sim_crits[k],1)
                   for k in sorted(comparable))
    direct_total = sum(log_direct[k] for k in comparable)
    mean_dps = mean(values)
    log = d["player"]["amount"]
    if abs(sum(logged.values())/body["durationSeconds"]-log)>.01:
        raise ValueError("Snapshot is incomplete or contains damage excluded by the ranking")
    # Conditional summaries are descriptive only. Keep every seed in the primary mean.
    def summarize(group):
        return {"runs":len(group), "meanDps":mean(x[0] for x in group) if group else None,
                "meanEndingMana":mean(x[1] for x in group) if group else None}
    high_procs = [x for x in samples if x[2]>=threshold]
    fight = d["fight"]
    # WCL resource receipts use the recipient, including external casters.
    # Evocation and passive Spirit are absent from the resourcechange stream.
    source_names = {20353:"judgement-of-wisdom", 25894:"blessing-of-wisdom",
                    19854:"blessing-of-wisdom", 10494:"mana-spring", 450554:"mage-set-energize",
                    18385:"equipment-robe-of-archmage-mana@chest", 10058:"mana-ruby",
                    17530:"superior-mana-potion", 17531:"major-mana-potion"}
    receipts = Counter()
    for event in d["events"]:
        if (event["type"]=="resourcechange" and event.get("targetID")==d["sourceID"]
                and event.get("abilityGameID") in source_names
                and fight["startTime"] <= event["timestamp"] < fight["endTime"]):
            receipts[source_names[event["abilityGameID"]]] += event["resourceChange"]
    return dict(spec=body["specialization"],code=d["code"],fight=fight["id"],source=d["sourceID"],
                date=datetime.fromtimestamp((d["reportStart"]+fight["startTime"])/1000,timezone.utc).isoformat(),
                seconds=body["durationSeconds"],rank=d["player"]["rankPercent"],log=log,
                mean=mean_dps,deltaPct=100*(mean_dps/log-1),iterations=count,
                p95=sorted(values)[(95*count+99)//100-1],maximumMana=mana,simManaSpent=gross/count,simEndingMana=ending/count,
                logPassive=passive,logManaReceipts=dict(receipts),simManaGains={k:v/count for k,v in returns.items()},
                inputGapMs=body["inputLatencyMs"],logEstimatedSpend=sum(spend.values()),logLastCastMana=last_mana,
                matchedHitMix=dict(logDamage=direct_total,simDamage=weighted,spells=sorted(comparable)),
                procSubset=dict(trigger=field,minimum=threshold,**summarize(high_procs)),
                topFivePercent=summarize(sorted(samples,reverse=True)[:(count+19)//20]),
                runsAtOrAboveLog=sum(dps>=log for dps in values),
                procs={k:v/count for k,v in procs.items()},
                simItems={k:v/count for k,v in items.items()},modifiers=body["externalModifiers"],
                spells={k:dict(log=log_casts[k],sim=casts[k]/count,normalN=log_hits[k],
                               logCrits=log_crits[k],simCrits=sim_crits[k]/count,
                               logEstimatedCost=spend[k],simCost=sim_costs[k]/count,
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
    parser.add_argument("--spec", action="append", choices=("Arcane","Fire","Frost"))
    parser.add_argument("--match-passive",action="store_true",
                        help="Sensitivity only. Match observed passive recovery independently of damage.")
    parser.add_argument("--replay-wisdom",action="store_true",
                        help="Diagnostic only. Replace randomized Mage Judgement returns with the logged receipts.")
    parser.add_argument("--early-barrage",action="store_true",
                        help="Use free Frost Missiles early below four Winter's Chill stacks.")
    args = parser.parse_args()
    default = ("Arcane","Frost") if args.match_passive or args.replay_wisdom else ("Arcane","Fire","Frost")
    for spec in args.spec or default:
        data = json.loads((args.snapshots/(spec+".json")).read_text())
        if data["player"]["spec"] != spec:
            raise ValueError(f"Expected a {spec} Mage")
        print(json.dumps(compare(args.api,data,args.iterations,args.match_passive,args.replay_wisdom,args.early_barrage)),flush=True)
