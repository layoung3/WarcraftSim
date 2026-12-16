"""Compare landed Mage impacts by spell, critical result and active cooldowns.

Takes an offline snapshot and its source-event cache plus paired simulation
files from mage_benchmark.cjs. Only the local simulator is called.
"""
import argparse
from collections import defaultdict
import json
from pathlib import Path
from statistics import median
from urllib.request import Request, urlopen

SPELLS = {10199: "fire-blast", 1239700: "arcane-blast", 1326082: "arcane-wrath",
          10274: "arcane-missiles", 18809: "pyroblast", 10202: "arcane-explosion",
          10207: "scorch", 10181: "frostbolt", 10161: "cone-of-cold", 1240047: "ice-lance",
          10151: "fireball", 10216: "flamestrike", 1279949: "blizzard"}
COOLDOWNS = {12042: "arcane-power", 20572: "cp173-orc-blood-fury"}


def hits(events, player=None):
    """Track actual buff transitions. Keep channel pulses and exclude DoTs."""
    active = set()
    for event in events:
        if player:
            if event.get("sourceID") != player["source"] or event.get("fight") != player["fight"]:
                continue
            kind, spell = event["type"], event.get("abilityGameID")
            if spell in COOLDOWNS and event.get("targetID") == player["source"]:
                if kind == "applybuff":
                    active.add(COOLDOWNS[spell])
                elif kind == "removebuff":
                    active.discard(COOLDOWNS[spell])
            if kind != "damage" or spell not in SPELLS or event.get("tick") or event.get("hitType") not in (1, 2):
                continue
            key, crit = SPELLS[spell], event["hitType"] == 2
        else:
            if event.get("sourceActorKey") != "mage":
                continue
            kind, key = event["type"], event["abilityKey"]
            if key in COOLDOWNS.values():
                if kind == 9:
                    active.add(key)
                elif kind == 10:
                    active.discard(key)
            if kind != 6 or event.get("isPeriodic") or key not in SPELLS.values():
                continue
            crit = event["isCritical"]
        if event.get("amount", 0) > 0:
            yield (key, "+".join(sorted(active)) or "off", "crit" if crit else "hit"), event["amount"]


def cached_hits(cache, player, name):
    events = json.loads((cache / f"actions-{name}.json").read_text())
    result = defaultdict(list)
    for key, amount in hits(events, player):
        result[key].append(amount)
    return [[*key, values] for key, values in sorted(result.items())]


def compare(args):
    groups = defaultdict(lambda: [[], []])
    compact = json.loads(args.cache.read_text()) if args.cache.is_file() else None
    for player in json.loads(args.snapshot.read_text()):
        if args.spec and player["spec"] != args.spec:
            continue
        name = "{report}-{fight}-{source}".format(**player)
        log = compact[name] if compact is not None else cached_hits(args.cache, player, name)
        run = json.loads((args.runs / f"{name}.json").read_text())
        config = run["configuration"]
        assert config["mage"]["durationSeconds"] == player["seconds"]
        assert config["mage"]["soloEncounter"]["profile"] == player["profile"]
        for spell, window, outcome, amounts in log:
            groups[spell, window, outcome][0].extend(amounts)
        for sample in run["samples"][:args.seeds]:
            config["mage"].update(seed=sample["seed"], captureTimeline=True)
            request = Request(args.host.rstrip("/") + "/api/forever/character/simulate-level60",
                              json.dumps(config).encode(), {"Content-Type": "application/json"})
            with urlopen(request, timeout=60) as response:
                sim = json.load(response)["sim"]
            if abs(sim["dps"] - sample["dps"]) > 1e-6:
                raise ValueError(f"{name} seed {sample['seed']} no longer reproduces the saved run")
            for key, value in hits(sim["run"]["timeline"]):
                groups[key][1].append(value)
    for key, (observed, simulated) in sorted(groups.items()):
        actual = median(observed) if observed else None
        model = median(simulated) if simulated else None
        yield dict(spell=key[0], cooldowns=key[1], outcome=key[2], loggedCount=len(observed),
                   simulatedCount=len(simulated), loggedMedian=actual, simulatedMedian=model,
                   gap=100*(model/actual-1) if actual and model else None)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("host")
    for field in ("snapshot", "cache", "runs"):
        parser.add_argument(field, type=Path)
    parser.add_argument("--spec", choices=("arcane", "fire", "frost"))
    parser.add_argument("--seeds", type=int, default=10)
    args = parser.parse_args()
    if not 1 <= args.seeds <= 100:
        parser.error("Use 1 through 100 seeds")
    print(json.dumps(list(compare(args)), indent=2))
