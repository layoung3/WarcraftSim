"""Recheck the two-period study using the public reports in its snapshot.

python3 tools/real_raid/sample.py ../private-raid-cache --fetch
python3 tools/real_raid/sample.py ../private-raid-cache

Only --fetch uses WCL credentials. Each pass reuses existing files and
stops near the hourly limit. Raw rankings contain player names, so keep
this cache private. The output combined.json can be used by periods.py.
Live rankings may change and some reports may cease to be public.
"""
import argparse
import json
from pathlib import Path
import re
import sys

from periods import BOSSES, POST_END, POST_START, PRE_END, PRE_START, REPORT, ROOT, TAG, validate



def rows(code, report, characters, archive=False):
    """Yield anonymous DPS observations with a common character key across windows."""
    kills = {f["id"]: f for f in report["fights"] if f["kill"] and f["encounterID"] in BOSSES}
    for ranking in (report.get("rankings") or {}).get("data", []):
        fight = kills.get(ranking["fightID"])
        if not fight or not ranking["kill"] or ranking["encounter"]["id"] != fight["encounterID"]:
            continue
        boss = fight["encounterID"]
        if (ranking["zone"], ranking["size"]) != ((3002, 20) if boss < 3400 else (3003, 10)):
            continue
        start = report["startTime"] + fight["startTime"]
        end = report["startTime"] + fight["endTime"]
        if not (PRE_START <= start < end < PRE_END or POST_START <= start < end < POST_END):
            continue
        for player in ranking["roles"]["dps"]["characters"]:
            rank = player.get("rankPercent") or 0
            if not player.get("id") or not 95 <= rank <= 100 or not (player.get("amount") or 0) > 0:
                continue
            identity = characters.setdefault(player["id"], len(characters) + 1)
            yield [boss, player["spec"].replace(" ", ""), player["class"], round(player["amount"], 2),
                   rank, identity, (end - start) / 1000, code, fight["id"], player.get("bracketData"),
                   start, ranking["deaths"], player["server"]["region"], int(archive)]


def fetch(query, code):
    if not re.fullmatch(r"[A-Za-z0-9]{16}", code):
        raise ValueError("Invalid report code")
    report = query(f'''reportData {{ report(code:"{code}") {{
        startTime rankings(playerMetric:dps)
        fights(killType:Kills) {{ id encounterID startTime endTime kill }}
    }} }}''')["reportData"]["report"]
    if not report or not report.get("rankings"):
        raise ValueError(f"Cannot verify rankings for {code}")
    return report


def quota(query):
    data = query("rateLimitData { pointsSpentThisHour limitPerHour pointsResetIn }")["rateLimitData"]
    return data["limitPerHour"] - data["pointsSpentThisHour"], data["pointsResetIn"]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("cache", type=Path)
    parser.add_argument("--fetch", action="store_true", help="download missing reports from Warcraft Logs")
    args = parser.parse_args()
    cache = args.cache.resolve()
    if cache.is_relative_to(ROOT):
        parser.error("Keep raw Warcraft Logs rankings outside the repository")
    snapshot = json.loads(REPORT.read_text().split(TAG, 1)[1].split("</script>", 1)[0])
    validate(snapshot)
    cache.mkdir(exist_ok=True, parents=True, mode=0o700)
    sources = {r[7]: r[13] for r in snapshot}
    selected = {(r[7], r[8]) for r in snapshot}
    query = None
    characters, output = {}, []
    for code, archive in sorted(sources.items()):
        path = cache / f"{code}.json"
        if path.exists():
            report = json.loads(path.read_text())
        else:
            if not args.fetch:
                parser.error(f"Missing {code}. Use --fetch to populate the cache.")
            if query is None:
                sys.path.insert(0, str(ROOT / "tools"))
                from export_wcl_casts import client
                query = client(root=True)
            remaining, seconds = quota(query)
            if remaining < 30:
                sys.exit(f"Quota low. Resume in {seconds + 10} seconds. Existing downloads are cached.")
            report = fetch(query, code)
            with path.open("x") as dest:
                json.dump(report, dest)
        output.extend(r for r in rows(code, report, characters, archive) if (code, r[8]) in selected)
    validate(output)
    (cache / "combined.json").write_text(json.dumps(output, separators=(",", ":")))
    print(len(output), "qualifying performances from", len(sources), "reports")


if __name__ == "__main__":
    main()
