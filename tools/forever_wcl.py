"""Download public 99+ Mage kills into a Solo DPS cast-analysis JSON collection."""
import argparse
import json
import re
import sys
from statistics import median
from export_wcl_casts import client, casts

SPECS = ("Arcane", "Fire", "Frost")


def match(report, candidate, encounter, spec, minimum_rank=99, class_name="Mage"):
    """A character ID is not a report actor ID. Require an unambiguous match."""
    fight = candidate["report"]["fightID"]
    rows = [r for r in report["rankings"]["data"] if r["fightID"] == fight
            and r["encounter"]["id"] == encounter and r["kill"]]
    if len(rows) != 1:
        return None
    row = rows[0]
    players = [p for p in row["roles"]["dps"]["characters"]
               if p["name"] == candidate["name"] and p["class"] == class_name and p["spec"] == spec
               and p["server"]["id"] == candidate["server"]["id"]]
    actors = [a["id"] for a in report["masterData"]["actors"]
              if a["name"] == candidate["name"] and a["subType"] == class_name]
    if len(players) != 1 or len(actors) != 1:
        return None
    rank = players[0].get("rankPercent")
    if not isinstance(rank, (int, float)) or not minimum_rank <= rank <= 100:
        return None
    return actors[0], rank, players[0]["amount"], row


def collect(query, encounter, spec, limit):
    result = query(f'worldData{{encounter(id:{encounter}){{name zone{{id}}'
                   f'characterRankings(className:"Mage",specName:"{spec}",metric:dps)}}}}')["worldData"]["encounter"]
    if not result or result["zone"]["id"] not in range(3001, 3007):
        raise ValueError("Expected a Forever raid encounter ID.")
    for candidate in result["characterRankings"]["rankings"][:limit]:
        if candidate["class"] != "Mage" or candidate["spec"] != spec:
            continue
        code, fight = (candidate["report"][k] for k in ("code", "fightID"))
        if not re.fullmatch("[a-zA-Z0-9]{16}", code) or not isinstance(fight, int) or fight < 1:
            continue

        def report(fields):
            return query("reportData{" + fields + "}")["reportData"]["report"]

        data = report(f'report(code:"{code}"){{rankings(fightIDs:[{fight}],playerMetric:dps) fights(fightIDs:[{fight}])'
                      '{id startTime endTime encounterID kill} masterData{actors(type:"Player"){id name subType} '
                      'abilities{gameID name}}}')
        if not data or not data.get("rankings"):
            continue
        matched = match(data, candidate, encounter, spec)
        kills = [r for r in data["fights"] if r["id"] == fight and r["kill"] and r["encounterID"] == encounter]
        if not matched or len(kills) != 1:
            continue
        source, rank, dps, row = matched
        parse = casts(report, code, kills[0], source)
        names = {a["gameID"]: a["name"] for a in data["masterData"]["abilities"]}
        for event in parse["events"]:
            event["abilityName"] = names.get(event["abilityGameID"])
        parse.update(label=f'{result["name"]} · {spec} · {code}', encounterID=encounter, spec=spec,
                     rankPercent=rank, dps=dps, size=row["size"], difficulty=row["difficulty"],
                     partition=row["partition"], reportCode=code, fightID=fight)
        yield parse


def durations(query):
    for zone in (3001, 3002, 3003):
        bosses = query(f"worldData{{zone(id:{zone}){{encounters{{id name}}}}}}")["worldData"]["zone"]["encounters"]
        for boss in bosses:
            result = query('worldData{encounter(id:%d){characterRankings(className:"Mage",metric:dps)}}' % boss["id"])
            rows = result["worldData"]["encounter"]["characterRankings"]["rankings"]
            times = {(r["report"]["code"], r["report"]["fightID"]): r["duration"]/1000 for r in rows}
            yield dict(boss, zone=zone, kills=len(times), sizes=sorted({r["size"] for r in rows}),
                       medianSeconds=round(median(times.values()), 1) if times else None)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("encounters", type=int, nargs="*")
    parser.add_argument("--durations", action="store_true", help="Summarize first-page Mage kills in zones 3001–3003")
    parser.add_argument("--spec", choices=SPECS)
    parser.add_argument("--limit", type=int, choices=range(1, 11), default=3,
                        help="Leaderboard candidates checked per spec and encounter")
    args = parser.parse_args()
    if args.durations:
        if args.encounters or args.spec:
            parser.error("Use --durations alone.")
        print(json.dumps(list(durations(client(root=True))), indent=2))
        return
    if not args.encounters:
        parser.error("Supply Forever encounter IDs or --durations.")
    query = client(root=True)
    parses = []
    for encounter in dict.fromkeys(args.encounters):
        for spec in ([args.spec] if args.spec else SPECS):
            batch = list(collect(query, encounter, spec, args.limit))
            print(encounter, spec, len(batch), "matched", file=sys.stderr)
            parses.extend(batch)
    if not parses:
        sys.exit("No qualifying Mage kills found.")
    print(json.dumps({"parses": parses}))


if __name__ == "__main__":
    try:
        main()
    except (OSError, KeyError, TypeError, ValueError) as exc:
        sys.exit(f"Import failed ({type(exc).__name__}). Check encounter IDs, report access and API limits.")
