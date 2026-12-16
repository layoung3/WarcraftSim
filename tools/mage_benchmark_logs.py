"""Refresh a ranked pre-raid comparison cell using public Warcraft Logs reports."""
import argparse
import json
import re
from pathlib import Path
from statistics import mean
from export_wcl_casts import client
from forever_wcl import SPECS, match

BOSSES = {3344: "Ancient of Decay", 3345: "Gharalis the Abyssal", 3337: "Bandalar",
          3346: "Kathris the Haunted", 3338: "Old Gloomlurker", 3341: "Anara Chillwind", 3342: "Elder Minderel",
          3483: "Well of Sorrow", 3484: "Amethrax"}
# Item levels from scalingOptions[0] for occupied pre-raid slots, WoWSims 7f10bcf.
LEVEL = {"arcane": 1058/17, "fire": 1000/16, "frost": 1001/16}


def qualify(data, candidate, encounter, spec, reference):
    if not data or not data.get("rankings"):
        return
    result = match(data, candidate, encounter, spec, minimum_rank=95)
    if not result:
        return
    actor, rank, dps, row = result
    code, fight = (candidate["report"][k] for k in ("code", "fightID"))
    kills = [f for f in data["fights"] if f["id"] == fight and f["kill"] and f["encounterID"] == encounter]
    snapshots = [s for s in data["events"]["data"] if s["sourceID"] == actor and s["fight"] == fight]
    if len(kills) != 1 or len(snapshots) != 1 or row["size"] != (20 if encounter < 3400 else 10):
        return
    if row["partition"] != 1 or row["difficulty"] != 3 or dps <= 0:
        return
    gear = [i for j, i in enumerate(snapshots[0]["gear"]) if j not in (3, 18) and i["id"]]
    ids = {i["id"] for i in gear}
    if len(gear) not in (16, 17) or len(ids & set(range(226929, 226937))) < 6:
        return
    level = mean(i["itemLevel"] for i in gear)
    if abs(level - LEVEL[spec.lower()]) > 1.5 or len(reference & ids) < 10:
        return
    duration = kills[0]["endTime"] - kills[0]["startTime"]
    if not 0 < duration <= 1200000 or duration != row["duration"]:
        return
    return dict(encounter=encounter, profile=BOSSES[encounter], spec=spec.lower(), report=code,
                fight=fight, source=actor, startMs=kills[0]["startTime"], rank=rank, dps=round(dps, 3), seconds=duration/1000,
                itemLevel=round(level, 2), shared=len(reference & ids), items=sorted(ids),
                **({"temporaryEnchantSpellId": 25121} if snapshots[0]["gear"][15].get("temporaryEnchant") == 2627 else {}),
                pullAuras=sorted({a["ability"] for a in snapshots[0].get("auras", [])}))


def innervate_times(row, events):
    """Incoming applications only. Different druids can overlap on the same mage."""
    return sorted((e["timestamp"] - row["startMs"]) / 1000 for e in events
                  if e.get("fight") == row["fight"] and e.get("targetID") == row["source"]
                  and e.get("abilityGameID") == 29166 and e["type"] == "applybuff"
                  and 0 <= e["timestamp"] - row["startMs"] < round(row["seconds"] * 1000))


def refresh_innervates(rows, directory):
    """Merge cached support events without overwriting reviewed gear and aura annotations."""
    for row in rows:
        path = directory / f"actions-{row['report']}-{row['fight']}-{row['source']}.json"
        times = innervate_times(row, json.loads(path.read_text()))
        if times:
            row["innervateAtSeconds"] = times
        else:
            row.pop("innervateAtSeconds", None)


def summarize_events(row, events):
    """Keep relative cast timings, mana and damage totals, omitting raw character data."""
    from collections import Counter
    targets = Counter()
    damage = Counter()
    casts = []
    for e in events:
        if e.get("sourceID") != row["source"] or e.get("fight") != row["fight"]:
            continue
        if e["type"] == "damage" and e.get("amount", 0) > 0:
            targets[e["targetID"], e.get("targetInstance", 1)] += e["amount"]
            damage[e["abilityGameID"]] += e["amount"]
        if e["type"] != "cast":
            continue
        mana = next((r for r in e.get("classResources", []) if r["type"] == 0), {})
        casts.append([e["timestamp"] - row["startMs"], e["abilityGameID"],
                      mana.get("amount"), mana.get("max"), e.get("spellPower")])
    if not casts or not damage:
        raise ValueError("Missing player events")
    times = innervate_times(row, events)
    return dict(casts=casts, damage=dict(damage), targets=len(targets),
                **({"innervateAtSeconds": times} if times else {}),
                secondaryShare=round(100*(1-max(targets.values())/sum(targets.values())), 2))


def snapshot(query, row):
    selection = ('reportData{report(code:"%s"){events(fightIDs:[%d],sourceID:%d,limit:10000,'
                 'includeResources:true,filterExpression:"type = \'cast\' OR type = \'damage\' OR type = \'applybuff\'"){data nextPageTimestamp}}}'
                 % (row["report"], row["fight"], row["source"]))
    events = query(selection)["reportData"]["report"]["events"]
    if events.get("nextPageTimestamp") is not None:
        raise ValueError("Snapshot needs another page")
    return summarize_events(row, events["data"])


def collect(query, encounter, spec, reference, indices):
    board = query(f'worldData{{encounter(id:{encounter}){{name characterRankings(className:"Mage",specName:"{spec}",metric:dps)}}}}')
    candidates = board["worldData"]["encounter"]["characterRankings"]["rankings"]
    selected = [candidates[i] for i in indices if i < len(candidates)]
    fields = []
    for i, candidate in enumerate(selected):
        code, fight = (candidate["report"][k] for k in ("code", "fightID"))
        if not re.fullmatch("[a-zA-Z0-9]{16}", code) or not isinstance(fight, int) or fight < 1:
            raise ValueError("Invalid report reference")
        fields.append(f'r{i}:report(code:"{code}"){{rankings(fightIDs:[{fight}],playerMetric:dps) '
                      f'fights(fightIDs:[{fight}]){{id startTime endTime encounterID kill}} '
                      'masterData{actors(type:"Player"){id name subType}} '
                      f'events(fightIDs:[{fight}],dataType:CombatantInfo,limit:100){{data}}}}')
    if not fields:
        return
    reports = query("reportData{" + " ".join(fields) + "}")["reportData"]
    for i, candidate in enumerate(selected):
        row = qualify(reports[f"r{i}"], candidate, encounter, spec, reference)
        if row:
            yield row


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("encounter", nargs="?", type=int, choices=BOSSES)
    parser.add_argument("spec", nargs="?", choices=SPECS)
    parser.add_argument("--cached-innervates", type=Path, metavar="DIRECTORY",
                        help="Print the full snapshot with Innervate timings from cached actions files")
    parser.add_argument("--positions", choices=["spread", "even", "odd"], default="spread")
    parser.add_argument("--events", action="store_true", help="Include compact cast and damage snapshots")
    args = parser.parse_args()
    if args.cached_innervates:
        rows = json.loads(Path(__file__).with_name("mage_benchmark_kills.json").read_text())
        refresh_innervates(rows, args.cached_innervates)
        print("[")
        print(",\n".join("  " + json.dumps(row, separators=(",", ":")) for row in rows))
        print("]")
        raise SystemExit
    if args.encounter is None or args.spec is None:
        parser.error("encounter and spec are required for live queries")
    gear = json.loads(Path(__file__).with_name("mage_benchmark_gear.json").read_text())
    ids = {item["itemId"] for item in gear[args.spec.lower()]["items"]}
    indices = {"spread": [37*i % 100 for i in range(10)], "even": [1, 3, 5, 7], "odd": [2, 4, 6, 8]}
    query = client(root=True)
    rows = list(collect(query, args.encounter, args.spec, ids, indices[args.positions]))
    if args.events:
        for row in rows:
            row.update(snapshot(query, row))
    print(json.dumps(rows, indent=2))
