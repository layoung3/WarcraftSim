"""Compare the direct Balance build against four cached 99th percentile kills."""
import argparse
import json
import statistics
from collections import Counter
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
    Snapshot("Old Gloomlurker", "gcZ41CFmfQBz96kY", 21, 24, 870.8011, 169.359, 6634, 6, 234, 734, 0, 30.01, 2865, None),
    Snapshot("Gharalis the Abyssal", "9CXdhgPHz3JKAFaw", 19, 39, 775.6578, 161.588, 6994, 8, 254, 754, 0, 30.01, 2922, 138.96),
    Snapshot("Amethrax", "nYRJNFKTVLW7jgMc", 31, 4, 793.6782, 180.456, 5374, 8, 216, 745, 0, 60.01, 5068, 93.93),
]


def measure(base_url, seeds=40, kill=KILLS[0], curse=True):
    endpoint = base_url.rstrip("/") + "/api/sim/balance-druid/"
    with urlopen(endpoint + "defaults?build71427=true", timeout=30) as response:
        request = json.load(response)
    seconds = kill.seconds
    request.update(durationSeconds=seconds, targetMaximumHealth=2000000, baseSpellHitPercent=92,
                   spellCritPercent=15, majorManaPotionCharges=0, captureTimeline=True,
                   useSpiritBasedManaRegen=True, maintainCurseOfElements=curse, useInnervate=kill.innervate_at is not None,
                   innervateAtSeconds=kill.innervate_at)
    # Average Spellblasting uptime and spread observed resourcechange events
    # over the fight. These are approximations, not an event replay.
    character = request["character"]
    character["baseStats"]["values"].update({
        "spell-penetration": kill.piercing,
        "spirit": kill.spirit,
        # Assume WCL reports the strongest school. Ancient wears +20 Arcane gloves.
        "arcane-power": kill.arcane_bonus,
        "spell-power": kill.spell_power - kill.arcane_bonus + 47 * kill.spellblasting_seconds / seconds,
        "intellect": 20 + (kill.mana - 1376) / 15,
        "mp5": 20 + kill.support_mana * 5 / seconds,
    })
    request["tuning"].update(starfireDamage=477.4, starfireMana=315)
    character["equipment"]["items"] = [
        dict(slotKey="ranged", itemId=272430, itemKey="swarming-idol", name="Swarming Idol")
    ]
    dps, procs, casts, ending_mana = [], [], Counter(), []
    for seed in range(134001, 134001 + seeds):
        request["seed"] = seed
        query = Request(endpoint + "run", json.dumps(request).encode(), {"Content-Type": "application/json"})
        with urlopen(query, timeout=30) as response:
            result = json.load(response)
        dps.append(result["dps"])
        ending_mana.append(result["endingMana"])
        procs.append(result["omenProcs"])
        casts.update(e["abilityKey"] for e in result["run"]["timeline"] if e["type"] == 4)
    mean = statistics.mean(dps)
    return dict(encounter=kill.encounter, report=kill.report, fight=kill.fight, source=kill.source,
                rankPercent=99, seeds=seeds, curse=curse, logDps=kill.dps, meanDps=mean,
                deltaPercent=100 * (mean / kill.dps - 1), meanEndingMana=statistics.mean(ending_mana),
                meanOmen=statistics.mean(procs), meanCasts={k: v / seeds for k, v in casts.items()})


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("base_url")
    parser.add_argument("--no-curse", action="store_true")
    args = parser.parse_args()
    print(json.dumps([measure(args.base_url, kill=k, curse=not args.no_curse) for k in KILLS], indent=2))
