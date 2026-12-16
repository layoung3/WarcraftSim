"""Run the three verified Ancient of Decay snapshots against the local API."""
import argparse
from collections import Counter
import json
from pathlib import Path
from statistics import mean, stdev
from urllib.request import Request, urlopen
from urllib.error import HTTPError


def setup(base, row):
    spec = row["spec"]
    if not 95 <= row["rank"] <= 100:
        raise ValueError("Requires a verified 95+ kill")
    with urlopen(base + "/defaults?spec=" + spec) as response:
        r = json.load(response)
    aff, demo = spec == "affliction", spec == "demonology"
    r.update(talents=row["talents"], durationSeconds=row["seconds"], targetMaximumHealth=2000000,
             useProvisionalLevel60Baseline=False, spellCritPercent=5, useCurseOfTheElements=True,
             useBaneOfDoom=not aff, useBaneOfAgony=True, useAmplifyCurse=aff, useCorruption=aff or demo,
             useSearingPain=demo, enablePet=demo, petType="imp", startingSoulShards=20,
             prePullSacrificedDemon="imp" if aff else "succubus", lifeTapBelowManaPercent=12,
             soloEncounter=dict(enabled=True, bossHealthMilestones=[dict(timeSeconds=153.228 if demo else row["seconds"]*.65, healthPercent=34.99)]))
    r["character"].update(race="undead" if spec == "destruction" else "human", equipment=row["gear"])
    r["character"]["equipment"]["biome"] = "forest"
    # Residual primary stats after equipped gear, racial and support bonuses.
    # Match pull mana caps and Spirit from the logs, without adjusting damage.
    intellect, spirit = {"affliction": (139, 184), "destruction": (137, 179), "demonology": (166, 164)}[spec]
    r["character"]["baseStats"]["values"] = dict(intellect=intellect, spirit=spirit,
                                                  mp5=170*5/row["seconds"] if aff else 0)
    support = r["externalModifiers"]
    support.update(buffs=["arcane-intellect", "mark-of-the-wild",
                          "blessing-of-wisdom" if demo else "greater-blessing-of-wisdom"] + (["headmasters-charge"] if aff else []),
                   consumables=["flask-of-supreme-power", "greater-arcane-elixir", "elixir-of-shadow-power",
                                "baked-salmon"] + (["elixir-of-the-mongoose"] if aff or demo else []),
                   targetDebuffs=["judgement-of-wisdom"] if aff or demo else [], targetDebuffMode="maintained")
    if not demo:
        potion = "major-spellblasting-potion"
        schedule = [(potion, 14.5), ("dark-rune", 56.81), (potion, 156.69)] if aff else [
            (potion, 195.6), ("demonic-rune", 198.72)]
        r["combatItems"].update(darkRuneCharges=int(aff), demonicRuneCharges=int(not aff),
                                majorSpellblastingPotionCharges=2 if aff else 1,
                                manaItemTimings=[dict(itemKey=k, timeSeconds=t) for k,t in schedule])
    return r


def run(base, row, seeds):
    r = setup(base, row)
    results, counts = [], Counter()
    for seed in range(1, seeds + 1):
        r.update(seed=seed, captureTimeline=True)
        req = Request(base + "/run", json.dumps(r).encode(), {"Content-Type": "application/json"})
        try:
            with urlopen(req) as response:
                data = json.load(response)
        except HTTPError as e:
            raise RuntimeError(e.read()[:500]) from e
        results.append(data["dps"])
        counts.update(e["abilityKey"] for e in data["run"]["timeline"] if e["sourceActorKey"] == "warlock" and e["type"] == 3)
    print(row["spec"], row["rank"], "log", round(row["dps"], 2), "mean", round(mean(results), 2),
          "sd", round(stdev(results), 2) if seeds > 1 else None, "delta %", round(100*(mean(results)/row["dps"]-1), 2),
          "mana", data["maximumMana"], "power", data["spellPower"], "casts", {k: round(v/seeds, 2) for k,v in counts.items()}, flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("host")
    parser.add_argument("--seeds", type=int, default=50)
    args = parser.parse_args()
    for kill in json.loads(Path(__file__).with_suffix(".json").read_text()):
        run(args.host.rstrip("/") + "/api/sim/warlock", kill, args.seeds)
