"""Compare the direct Balance build against four cached 99th percentile kills."""
import argparse
import json
import statistics
from collections import Counter
from gloom_windows import apply_windows
from typing import NamedTuple
from urllib.request import Request, urlopen


class Snapshot(NamedTuple):
    encounter: str
    report: str
    fight: int
    source: int
    dps: float
    seconds: float
    mana: int
    piercing: int
    spirit: int
    spell_power: int
    arcane_bonus: int
    spellblasting_seconds: float
    support_mana: int
    innervate_at: float | None


KILLS = [
    Snapshot("Ancient of Decay", "vQ26kbGZcRVp7jNK", 7, 20, 816.7573, 202.622, 6154, 14, 228, 727, 20, 59.74, 5491, 64.21),
    Snapshot("Old Gloomlurker", "CAYcprNaLqjT3MRy", 6, 22, 898.837155, 107.925, 5284, 2, 234, 720, 0, 0, 2915, None),
    Snapshot("Gharalis the Abyssal", "9CXdhgPHz3JKAFaw", 19, 39, 775.6578, 161.588, 6994, 8, 254, 754, 20, 30.01, 2922, 138.96),
    Snapshot("Amethrax", "nYRJNFKTVLW7jgMc", 31, 4, 793.6782, 180.456, 5374, 8, 216, 745, 0, 60.01, 5068, 93.93),
]


PAUSES = {
    "Ancient of Decay": [(26.603, 28.675), (52.075, 53.893), (113.321, 115.097),
                         (133.121, 137.917), (184.017, 186.089)],
    "Old Gloomlurker": [(0, 2.112)],
    "Gharalis the Abyssal": [(56.117, 60.941), (89.96, 92.709), (140.457, 145.075),
                               (149.581, 161.588)],
    "Amethrax": [],
}


def measure(base_url, seeds=40, kill=KILLS[0], curse=True, dynamic=True, pauses=False):
    endpoint = base_url.rstrip("/") + "/api/sim/balance-druid/"
    with urlopen(endpoint + "defaults?build71427=true", timeout=30) as response:
        request = json.load(response)
    seconds = kill.seconds
    if pauses:
        request["rotationPauses"] = [dict(start=a, end=b) for a, b in PAUSES[kill.encounter]]
    if kill.encounter.startswith("Gharalis"):
        request["damageWindows"] = [dict(spellId=1287664, start=90.81, end=143.175)]
    if dynamic and kill.encounter == "Old Gloomlurker":
        apply_windows(request, "balance")
    # Nodes 104922 and 104920 are Naturalist and Reflection. Heart of the
    # Wild is already included in the logged mana cap, so undo it once.
    dream, focus, heart, subtlety, starfire = {
        "Ancient of Decay": (5, 5, 0, 2, 0),
        "Old Gloomlurker": (3, 5, 0, 2, 0),
        "Gharalis the Abyssal": (5, 0, 5, 0, 2),
        "Amethrax": (5, 5, 2, 0, 0),
    }[kill.encounter]
    restoration = {"natures-focus": focus, "heart-of-the-wild": heart, "subtlety": subtlety,
                   "naturalist": 5, "reflection": 3}
    talents = request["talents"]
    talents["ranks"].update(restoration, dreamstate=dream, **{"improved-starfire": starfire})
    talents["restorationPointsSpent"] = sum(restoration.values())
    talents["balancePointsSpent"] = 31 + dream + starfire
    request.update(durationSeconds=seconds, targetMaximumHealth=2000000, baseSpellHitPercent=83,
                   spellCritPercent=1.8, majorManaPotionCharges=0, captureTimeline=True,
                   useSpiritBasedManaRegen=True, maintainCurseOfElements=curse, useInnervate=kill.innervate_at is not None,
                   innervateAtSeconds=kill.innervate_at)
    # Eye of the Beast (1287840) grants 7% hit during the logged uptime.
    request["baseSpellHitPercent"] += 7 * {"Ancient of Decay": 18, "Amethrax": 19.99}.get(kill.encounter, 0) / seconds
    # Average Spellblasting uptime and spread observed resourcechange events
    # over the fight. These are approximations, not an event replay.
    character = request["character"]
    character["baseStats"]["values"].update({
        "hit-rating": {"Ancient of Decay": 40, "Old Gloomlurker": 78,
                       "Gharalis the Abyssal": 30, "Amethrax": 50}[kill.encounter],
        "critical-strike-rating": {"Ancient of Decay": 49, "Old Gloomlurker": 21,
                                   "Gharalis the Abyssal": 63, "Amethrax": 28}[kill.encounter],
        "spell-penetration": kill.piercing,
        "spirit": kill.spirit,
        # Assume WCL reports the strongest school. Ancient and Gharalis wear +20 Arcane gloves.
        "arcane-power": kill.arcane_bonus,
        "spell-power": kill.spell_power - kill.arcane_bonus + (46 if kill.encounter.startswith("Gharalis") else 0) + 47 * kill.spellblasting_seconds / seconds,
        "intellect": (20 + (kill.mana - 1376) / 15) / (1 + .02 * heart),
        "mp5": 20 + kill.support_mana * 5 / seconds,
    })
    request["tuning"].update(starfireDamage=477.4, starfireMana=315)
    character["equipment"]["items"] = [
        dict(slotKey="ranged", itemId=272430, itemKey="swarming-idol", name="Swarming Idol")
    ]
    if kill.encounter == "Old Gloomlurker":
        # Purging (1252558) removed with the other buffs 168.72s after pull.
        # Assume pre-pull use. The equipped Analyzer's crit bonus lasted 4.965s.
        character["baseStats"]["values"]["spell-power"] += 105
        request["spellCritPercent"] += 5 * 4.965 / seconds
        character["equipment"]["items"].append(dict(slotKey="main-hand", itemId=2243,
                                                      itemKey="2243", enchantSpellId=1248805))
    revelation = []
    dps, procs, casts, ending_mana = [], [], Counter(), []
    damage = Counter()
    hits = Counter()
    counts = Counter()
    for seed in range(134001, 134001 + seeds):
        request["seed"] = seed
        query = Request(endpoint + "run", json.dumps(request).encode(), {"Content-Type": "application/json"})
        with urlopen(query, timeout=30) as response:
            result = json.load(response)
        if abs(result["maximumMana"] - kill.mana) > 1:
            raise ValueError("Mana cap mismatch")
        for e in result["run"]["timeline"]:
            if e["type"] != 6:
                continue
            if kill.encounter == "Old Gloomlurker" and e["targetActorKey"] != "target":
                raise ValueError("Unexpected Gloomlurker cleave damage")
            damage[e["abilityKey"]] += e["amount"]
            if e["resultKey"] == "hit":
                key = e["abilityKey"] + ("-tick" if e["isPeriodic"] else "")
                hits[key] += e["amount"]
                counts[key] += 1
        revelation.append(result["run"]["customMetrics"]["revelation-spent"])
        dps.append(result["dps"])
        ending_mana.append(result["endingMana"])
        procs.append(result["omenProcs"])
        casts.update(e["abilityKey"] for e in result["run"]["timeline"] if e["type"] == 4)
    mean = statistics.mean(dps)
    deciles = statistics.quantiles(dps, n=10, method="inclusive") if seeds > 1 else dps
    return dict(encounter=kill.encounter, report=kill.report, fight=kill.fight, source=kill.source,
                rankPercent=99, seeds=seeds, curse=curse, logDps=kill.dps, meanDps=mean,
                p10Dps=deciles[0], p90Dps=deciles[-1], seedsAtOrAboveLog=sum(d >= kill.dps for d in dps),
                deltaPercent=100 * (mean / kill.dps - 1), meanEndingMana=statistics.mean(ending_mana),
                spellDps={k: v / seeds / seconds for k, v in damage.items()},
                meanRevelationSpent=statistics.mean(revelation),
                meanOmen=statistics.mean(procs), meanNormalHit={k: hits[k]/v for k,v in counts.items()}, meanCasts={k: v / seeds for k, v in casts.items()})


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("base_url")
    parser.add_argument("--no-curse", action="store_true")
    parser.add_argument("--static", action="store_true", help="Disable timed Gloomlurker adds for a boss-only control")
    parser.add_argument("--pauses", action="store_true", help="Apply observed pauses of at least 1.5 seconds")
    args = parser.parse_args()
    print(json.dumps([measure(args.base_url, kill=k, curse=not args.no_curse, dynamic=not args.static, pauses=args.pauses) for k in KILLS], indent=2))
