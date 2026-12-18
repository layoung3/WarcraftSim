"""Compare three 51-point Mage builds from the Forever v1.0.80 presets."""
from collections import Counter
import json
from math import isclose

import paired

# Positional talent codes in proto/mage.proto. Keep utility ranks for itemized validation.
TREES = [
    "wand-specialization improved-channeling arcane-resilience arcane-subtlety magic-absorption arcane-concentration missile-barrage arcane-geometry arcane-impact arcane-blast arcane-shielding improved-counterspell arcane-meditation arcane-wrath presence-of-mind arcane-mind arcane-instability arcane-power",
    "incineration accelerant ignite flame-throwing impact burning-soul improved-flamestrike pyroblast improved-fire-blast improved-scorch improved-fire-ward heating-up master-of-elements critical-mass blast-wave fire-power combustion",
    "frost-warding improved-frostbolt precision ice-shards frostbite improved-frost-nova permafrost frost-channeling improved-blizzard ice-lance arctic-reach ice-block shatter improved-cone-of-cold cold-snap fingers-of-frost winters-chill ice-barrier",
]
UTILITY = {"wand-specialization", "arcane-geometry", "improved-counterspell", "flame-throwing",
           "improved-fire-ward", "arctic-reach"}
SPELLS = {12051:"evocation", 12042:"arcane-power", 12043:"presence-of-mind", 12472:"cold-snap", 11129:"combustion",
          1326082:"arcane-wrath", 1239700:"arcane-blast", 10199:"fire-blast", 18809:"pyroblast",
          10207:"scorch", 10212:"arcane-missiles", 10274:"arcane-missiles", 412538:"ignite",
          10161:"cone-of-cold", 1240047:"ice-lance", 25304:"frostbolt"}


def profile(spec, code, mp5, filler):
    talents = {"ranks": {}}
    for name, tree, digits in zip(("arcane", "fire", "frost"), TREES, code.split("-")):
        talents[name + "PointsSpent"] = sum(map(int, digits))
        talents["ranks"].update({key:int(n) for key,n in zip(tree.split(), digits)
                                 if key not in UTILITY and n != "0"})
    stats = dict(intellect=300 if spec == "arcane" else 330, spirit=200, mana=143, mp5=mp5)
    stats.update({"spell-power":700, "hit-rating":100, "critical-strike-rating":42})
    character = dict(level=60, race="troll", classKey="mage", specializationKey=spec,
                     rulesetKey="wow-forever", baseStats=dict(values=stats))
    priority = ["arcane-wrath", "fire-blast", "arcane-blast"] if spec == "arcane" else []
    if filler:
        priority = [dict(arcane="arcane-blast", fire="scorch", frost="frostbolt")[spec]]
    return dict(character=character, talents=talents, specialization=spec, inputLatencyMs=0,
                durationSeconds=180, targetMaximumHealth=10000000, captureTimeline=True,
                projectileMode="distance", projectileDistanceYards=0, spellCritPercent=.2,
                baseSpellHitPercent=83, useColdSnap=False, useCombustion=False,
                useEvocation=False, useConeOfCold=spec == "frost", useScorch=spec == "fire",
                useScorchFiller=spec == "fire", arcaneMissilesRank=7, customPriority=priority,
                externalModifiers=dict(targetDebuffs=["curse-of-elements"], targetDebuffMode="maintained"))


def run(options, spec, mp5, filler, raid=False):
    prefix = "mage-raid" if raid else "mage"
    data = paired.parse(options.cli, paired.ROOT / f"{prefix}-{spec}.siml")
    player = data["player"]
    # StatMP5 in Forever proto/common.proto
    player["bonusStats"]["stats"][31] = mp5
    if filler:
        player["rotation"]["priorityList"] = player["rotation"]["priorityList"][-1:]
    count = options.iterations
    body = profile(spec, player["talentsString"], mp5, filler)
    if raid:
        ranks = paired.validate_raid_talents(options.api, "mage", spec, TREES, player["talentsString"])
        if {k: v for k, v in ranks.items() if k not in UTILITY} != body["talents"]["ranks"]:
            raise ValueError("Mage combat talents differ from the validated allocation")
        body.update(useEvocation=True, evocationBelowManaPercent=30,
                    useCombustion=spec == "fire", useColdSnap=spec == "frost")
        if spec == "arcane":
            body.update(useArcanePower=True, usePresenceOfMind=True)
            body["customPriority"][:0] = ["arcane-power", "presence-of-mind"]
    reference = paired.reference(options.cli, data, count)
    actor = reference["raidMetrics"]["parties"][0]["players"][0]
    ref_casts, ref_damage, ref_mana = Counter(), Counter(), Counter()
    if "of 6026 total" not in reference["logs"]:
        raise ValueError("Reference did not start with 6026 mana")
    ref_normal, normal_damage, normal_hits = {}, Counter(), Counter()
    for action in actor["actions"]:
        target = action["targets"][0]
        spell = action["id"].get("spellId")
        if spell not in SPELLS and not target["damage"]:
            continue
        key = SPELLS[spell]
        ref_damage[key] += target["damage"] / 180
        # WarcraftSim records pierced and resisted non-crits as hits. WoWSims
        # splits them into distinct HitKind ranges, so weight by observation count.
        for periodic, categories in [(False, ("0", "1", "17")), (True, ("4", "5", "19"))]:
            ranges = [v for k, v in target["ranges"].items() if k in categories]
            hits = sum(v["aggregatorData"]["n"] for v in ranges)
            if hits:
                label = key + ("-tick" if periodic or spell == 10274 else "")
                ref_normal[label] = sum(v["avg"] * v["aggregatorData"]["n"] for v in ranges) / hits
        # Missile impacts are separate actions from the initiating channel.
        if spell != 10274:
            ref_casts[key] += target["casts"]
    for resource in actor["resources"]:
        if resource["type"] == "ResourceTypeMana" and resource["gain"] < 0:
            ref_mana[SPELLS[resource["id"]["spellId"]]] -= resource["gain"]
    casts, damage, mana = Counter(), Counter(), Counter()
    reported_dps = 0
    for i in range(count):
        body["seed"] = paired.SEED + i
        local = paired.api(options.api, "/api/sim/mage/run", body)
        if local["maximumMana"] != 6026 or local["spellPower"] != 700:
            raise ValueError((local["maximumMana"], local["spellPower"]))
        reported_dps += local["dps"]
        for e in local["run"]["timeline"]:
            key = e["abilityKey"]
            if key == "mage-ignite":
                key = "ignite"
            if e["type"] == 4:
                casts[key] += 1
            if e["type"] == 6:
                damage[key] += e["amount"] / 180
                if e["resultKey"] == "hit" and e["amount"]:
                    label = key + ("-tick" if e["isPeriodic"] or e["isChannelTick"] else "")
                    normal_damage[label] += e["amount"]
                    normal_hits[label] += 1
            if e["resourceKey"] == "mana" and e["amount"] < 0:
                mana[key] -= e["amount"]
    def summary(c, d, m):
        return dict(dps=sum(d.values()) / count, casts={k:v/count for k,v in c.items() if v},
                    spellDps={k:v/count for k,v in d.items() if v}, manaSpent={k:v/count for k,v in m.items()})
    ref, sim = summary(ref_casts, ref_damage, ref_mana), summary(casts, damage, mana)
    ref["normal"] = ref_normal
    sim["normal"] = {key: total / normal_hits[key] for key, total in normal_damage.items()}
    if not isclose(ref["dps"], actor["dps"]["avg"]) or not isclose(sim["dps"], reported_dps / count):
        raise ValueError("Per-spell totals disagree with reported DPS")
    return dict(spec=spec, mp5=mp5, filler=filler, iterations=count, reference=ref, warcraftSim=sim,
                gap=100*(sim["dps"]/ref["dps"]-1))


if __name__ == "__main__":
    options = paired.args()
    for mp5, filler in [(100,False), (600,False), (600,True)]:
        for spec in ("arcane","fire","frost"):
            print(json.dumps(run(options, spec, mp5, filler)), flush=True)
