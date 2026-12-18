"""Compare rotation variants on the same Chillhowl inputs and paired seeds."""
import argparse
import json
from pathlib import Path
from statistics import mean, stdev

from mage import paired, request


def variants(spec):
    if spec == "Arcane":
        for focus in (False, True):
            for rank_one in (False, True):
                yield ("blast" if focus else "wrath") + ("-rank1" if rank_one else "-scorch"), dict(
                    favorArcaneBlast=focus, useRankOneFireball=rank_one)
    else:
        for chill in (False, True):
            for missiles in (True, False):
                yield ("chill" if chill else "standard") + ("-barrage" if missiles else "-bolt"), dict(
                    favorWintersChill=chill, useMissileBarrage=missiles)
        yield "chill-early", dict(favorWintersChill=True, useEarlyFrostBarrage=True)


def stationary(body, duration, distance):
    # Retain the character and prepared inventory, remove encounter-specific
    # movement, return timestamps and cooldown plans. Both specs get Wisdom.
    body = dict(body, durationSeconds=duration, projectileMode="distance",
                projectileDistanceYards=distance, blinkAtSeconds=[], raidManaReturns=[],
                evocationAtSeconds=None, evocationTicks=4, evocationTailSeconds=0,
                useEvocation=True, useArchmageRobe=True, archmageRobeEarliestSeconds=0,
                trinket1EarliestSeconds=0, trinket2EarliestSeconds=0,
                arcanePowerEarliestSeconds=0, berserkingAtSeconds=0,
                readLeylineAtSeconds=10 if body["character"]["race"]=="high-order-skyborne" else None)
    body["combatItems"] = dict(body["combatItems"], manaItemTimings=[])
    mods = body["externalModifiers"]
    debuffs = sorted(set(mods["targetDebuffs"]) | {"judgement-of-wisdom"})
    body["externalModifiers"] = dict(mods, buffs=mods["buffs"]+["greater-blessing-of-wisdom"],
                                     targetDebuffs=debuffs)
    return body


def runs(api, body, count, seed):
    for i in range(count):
        result = paired.api(api, "api/sim/mage/run", dict(body, seed=seed+i, captureTimeline=False))
        yield result["dps"], result["endingMana"]


def compare(api, snapshot, count, seed, scenario):
    spec = snapshot["player"]["spec"]
    base = request(api, snapshot)
    if scenario != "replay":
        duration, distance = map(int, scenario.split("s-"))
        base = stationary(base, duration, distance)
    reference = list(runs(api, base, count, seed))
    for name, changes in variants(spec):
        body = dict(base, **changes)
        samples = reference if body == base else list(runs(api, body, count, seed))
        delta = [a[0]-b[0] for a,b in zip(samples, reference)]
        print(json.dumps(dict(spec=spec, scenario=scenario, variant=name, baseline=body == base,
                              seeds=count, firstSeed=seed, dps=mean(x[0] for x in samples),
                              endingMana=mean(x[1] for x in samples), delta=mean(delta),
                              pairedSE=stdev(delta)/count**.5)), flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("snapshots", type=Path)
    parser.add_argument("--api", default="http://127.0.0.1:5539")
    parser.add_argument("--iterations", type=int, default=100)
    parser.add_argument("--seed", type=int, default=paired.SEED)
    parser.add_argument("--scenario", action="append",
                        choices=["replay","60s-10","180s-10","180s-30"])
    parser.add_argument("--spec", action="append", choices=["Arcane","Frost"])
    args = parser.parse_args()
    if args.iterations < 2:
        parser.error("at least two seeds are needed")
    for spec in args.spec or ("Arcane", "Frost"):
        for scenario in args.scenario or ["replay"]:
            compare(args.api, json.loads((args.snapshots/(spec+".json")).read_text()),
                    args.iterations, args.seed, scenario)
