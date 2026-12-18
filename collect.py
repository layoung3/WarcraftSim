"""Collect public report rankings into a private, resumable cache."""
import argparse
from collections import defaultdict
import json
from pathlib import Path
import re
import time
from urllib.error import HTTPError

import periods
from periods import BOSSES, PRE_START, PRE_END, POST_START, ROOT, REPORT, TAG
from wcl import client

DAY = 86400000
EXCLUDED = {"Vx4PXprktN3AnQ2w"}  # second upload of the same kills


def save(path, value):
    tmp = path.with_suffix(".tmp")
    tmp.write_text(json.dumps(value, separators=(",", ":")))
    tmp.replace(path)


def rows(code, report, characters, archive, cutoff):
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
        if not (PRE_START <= start < end < PRE_END or POST_START <= start < end < cutoff):
            continue
        for player in ranking["roles"]["dps"]["characters"]:
            rank = player.get("rankPercent") or 0
            if not player.get("id") or not 95 <= rank <= 100 or not (player.get("amount") or 0) > 0:
                continue
            identity = characters.setdefault(player["id"], len(characters) + 1)
            yield [boss, player["spec"].replace(" ", ""), player["class"], round(player["amount"], 2),
                   rank, identity, (end - start) / 1000, code, fight["id"], player.get("bracketData"),
                   start, ranking["deaths"], player["server"]["region"], int(archive)]


def valid(code):
    return re.fullmatch(r"[A-Za-z0-9]{16}", code) and code not in EXCLUDED


def fetch(query, code, ids):
    assert valid(code)
    choice = "fightIDs:" + json.dumps(sorted(ids)) if ids else "killType:Kills"
    filter_ids = "," + choice if ids else ""
    return query(f'''reportData {{ report(code:"{code}") {{
        startTime rankings(playerMetric:dps{filter_ids})
        fights({choice}) {{ id encounterID startTime endTime kill }}
    }} }}''')["reportData"]["report"]


def discover(query, cache, end):
    """List zones in UTC day slices. A previous day catches overnight raids."""
    for start in range(PRE_START - DAY, end, DAY):
        for zone in (3002, 3003):
            stop = min(end, start + DAY)
            path = cache / f"zone-{zone}-{start}.json"
            old = json.loads(path.read_text()) if path.exists() else {}
            if old.get("end") == stop and old.get("complete") and stop < end - DAY:
                continue
            codes = set(old.get("codes", []))
            page = 1 if old.get("end") != stop or old.get("complete") else old["next"]
            while True:
                listing = query(f'''reportData {{ reports(zoneID:{zone}, startTime:{start},
                    endTime:{stop}, page:{page}, limit:100) {{
                    data {{ code }} has_more_pages }} }}''')["reportData"]["reports"]
                codes.update(r["code"] for r in listing["data"] if valid(r["code"]))
                more = listing["has_more_pages"]
                page += 1
                save(path, dict(end=stop, complete=not more, next=page, codes=sorted(codes)))
                if not more:
                    break
            print(zone, start, len(codes), "reports", flush=True)


def download(query, cache, end, audit):
    wanted = defaultdict(set)
    archives, latest = set(), set()
    if audit:
        for code, fight in json.loads((ROOT / "bandalar.json").read_text()):
            wanted[code].add(fight)
            archives.add(code)
    else:
        discover(query, cache, end)
        for path in sorted(cache.glob("zone-*.json")):
            for code in json.loads(path.read_text())["codes"]:
                wanted[code] = set()
                if int(path.stem.split("-")[-1]) >= end - DAY:
                    latest.add(code)
        # Restore additional qualifying fights from the previous public release.
        snapshot = json.loads(REPORT.read_text().split(TAG)[1].split("</script>")[0])
        for r in snapshot:
            if r[13]:
                archives.add(r[7])
            if r[7] not in wanted or wanted[r[7]]:
                wanted[r[7]].add(r[8])
    done = 0
    for code, ids in wanted.items():
        if not valid(code):
            continue
        full = cache / "full" / (code + ".json")
        partial = cache / "partial" / (code + ".json")
        if full.exists() and (ids or full.stat().st_mtime * 1000 > end - 3600000 or code not in latest):
            continue
        if partial.exists() and ids:
            old = json.loads(partial.read_text())
            known = {f["id"] for f in old["fights"]}
            if ids <= known:
                continue
            ids = ids | known
        if done % 8 == 0:
            rate = query("rateLimitData{pointsSpentThisHour limitPerHour pointsResetIn}")["rateLimitData"]
            remaining = rate["limitPerHour"] - rate["pointsSpentThisHour"]
            print(done, "fetched,", remaining, "points left", flush=True)
            if remaining < 35:
                print("Resume after", rate["pointsResetIn"], "seconds")
                return
        try:
            report = fetch(query, code, ids)
        except ValueError as error:
            print(code, error)
            continue
        if report and report.get("rankings"):
            report["archive"] = bool(ids and code in archives)
            save(partial if ids else full, report)
        else:
            print(code, "no rankings")
        done += 1


def build(cache, end):
    people, results, checked = {}, [], set()
    paths = {p.stem:p for d in ("partial", "full") for p in sorted((cache / d).glob("*.json"))}
    seen = defaultdict(list)
    for code, path in sorted(paths.items(), key=lambda item: (item[1].parent.name, item[0])):
        if not valid(code):
            continue
        report = json.loads(path.read_text())
        checked.update((code, r["fightID"]) for r in report["rankings"]["data"])
        for row in rows(code, report, people, report.get("archive", False), end):
            times = seen[row[0], row[5]]
            if any(abs(row[10]-t) < 120000 for t in times):
                continue
            times.append(row[10])
            results.append(row)
    periods.POST_END = end
    periods.validate(results)
    old = json.loads(REPORT.read_text().split(TAG)[1].split("</script>")[0])
    missing = {(r[7],r[8]) for r in old if r[10]>=PRE_START} - checked
    if missing:
        raise ValueError(f"Still missing {len(missing)} previously published fights. Resume collection.")
    save(cache / "combined.json", dict(end=end, rows=results))
    audit = {tuple(pair) for pair in json.loads((ROOT / "bandalar.json").read_text())}
    print(len(checked & audit), "of", len(audit), "Bandalar audit fights checked")
    for after in (False, True):
        group = [r for r in results if (r[10] >= POST_START)==after]
        arc = [r for r in group if r[0]==3337 and r[1]=="Arcane"]
        print("After" if after else "Before", len(group), "parses. Bandalar Arcane",
              len(arc), "parses,", len({r[5] for r in arc}), "characters")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("cache", type=Path)
    parser.add_argument("--fetch", action="store_true")
    parser.add_argument("--audit", action="store_true", help="verify the original Arcane Bandalar leads")
    args = parser.parse_args()
    cache = args.cache.resolve()
    if cache.is_relative_to(ROOT):
        parser.error("Choose a private cache outside the repository")
    cache.mkdir(mode=0o700, parents=True, exist_ok=True)
    for folder in ("partial", "full"):
        (cache / folder).mkdir(exist_ok=True)
    end = int(time.time()*1000)
    if args.fetch or args.audit:
        try:
            download(client(), cache, end, args.audit)
        except HTTPError as error:
            if error.code != 429:
                raise
            print("Warcraft Logs quota exhausted. Resume later with the same cache.")
    build(cache, end)
