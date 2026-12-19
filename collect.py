"""Collect public report rankings into a private, resumable cache."""
import argparse
from collections import Counter, defaultdict
import json
from pathlib import Path
import re
import time
from urllib.error import HTTPError, URLError

import periods
from periods import BOSSES, PRE_START, PRE_END, POST_START, ROOT, REPORT, TAG
from wcl import client, DatabaseLimit

DAY = 86400000
EXCLUDED = {"Vx4PXprktN3AnQ2w"}  # second upload of the same kills


def save(path, value):
    tmp = path.with_suffix(".tmp")
    tmp.write_text(json.dumps(value, separators=(",", ":")))
    tmp.replace(path)


def percentile(player):
    # WCL also returns "-" for unranked players.
    try:
        rank = player.get("rankPercent")
        return float(rank) if isinstance(rank, str) else rank
    except (TypeError, ValueError):
        return None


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
            rank = percentile(player) or 0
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
            if old.get("end") == stop and old.get("complete") and (stop < end - DAY or stop == end):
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


class Quota(Exception):
    pass


def resilient(query, wait):
    def run(fields):
        nonlocal query
        retries = 0
        db_delay = 60
        while True:
            try:
                return query(fields)
            except DatabaseLimit:
                if not wait:
                    try:
                        rate = query("rateLimitData{pointsResetIn}")["rateLimitData"]
                        db_delay = max(db_delay, int(rate["pointsResetIn"]) + 3)
                    except (DatabaseLimit, ValueError, HTTPError):
                        pass
                    raise Quota(db_delay) from None
                delay = db_delay
                if db_delay >= 480:
                    rate = query("rateLimitData{pointsResetIn}")["rateLimitData"]
                    delay = max(60, int(rate["pointsResetIn"]) + 3)
                print("Database quota exhausted. Waiting", delay, "seconds", flush=True)
                time.sleep(delay)
                db_delay = min(480, db_delay*2)
            except HTTPError as error:
                if error.code == 401 and retries == 0:
                    query = client()
                    retries += 1
                    continue
                if error.code == 429:
                    delay = int(error.headers.get("Retry-After") or 3600) + 2
                    if not wait:
                        raise Quota(delay) from None
                    print("Rate limited. Waiting", delay, "seconds", flush=True)
                    time.sleep(delay)
                    continue
                if error.code < 500 or retries >= 4:
                    raise
            except (TimeoutError, URLError):
                if retries >= 4:
                    raise
            retries += 1
            time.sleep(2**retries)
    return run


def audit_summary(cache):
    leads = json.loads((ROOT / "bandalar.json").read_text())
    ranks, checked, qualifying = Counter(), set(), set()
    for code, fight in leads:
        for folder in ("full", "partial"):
            path = cache / folder / (code + ".json")
            if not path.exists():
                continue
            report = json.loads(path.read_text())
            match = next((r for r in report["rankings"]["data"]
                          if r["fightID"] == fight and r["kill"] and r["encounter"]["id"] == 3337), None)
            if match is None:
                continue
            checked.add((code, fight))
            for player in match["roles"]["dps"]["characters"]:
                if player["spec"] == "Arcane" and player["class"] == "Mage":
                    rank = percentile(player)
                    ranks[str(rank)] += 1
                    if rank is not None and 95 <= rank <= 100:
                        qualifying.add((code, fight))
            break
    print(len(checked), "of", len(leads), "ranked fights checked,", len(qualifying),
          "with 95+ Arcane. All Arcane DPS percentiles in those fights:", dict(sorted(ranks.items())))
    return len(checked) == len(leads)


def board_reports(query, cache, end, pages):
    """Scan the same depth for each boss, then share reports across bosses."""
    directory = cache / "leaderboards"
    directory.mkdir(exist_ok=True)
    codes = {}
    finished = set()
    for page in range(1, pages + 1):
        for boss in sorted(BOSSES - finished):
            path = directory / f"{end}-{boss}-{page}.json"
            if not path.exists():
                result = query(f"worldData{{encounter(id:{boss}){{fightRankings(page:{page})}}}}")
                listing = result["worldData"]["encounter"]["fightRankings"]
                if "rankings" not in listing:
                    raise ValueError(f"Unexpected leaderboard response for {boss} page {page}")
                save(path, listing)
            listing = json.loads(path.read_text())
            for entry in listing["rankings"]:
                code = entry["report"]["code"]
                if valid(code) and PRE_START <= entry["startTime"] < end:
                    codes.setdefault(code, (page, len(codes)))
            if not listing["hasMorePages"]:
                finished.add(boss)
        print("Leaderboard depth", page, len(codes), "reports,", len(finished), "bosses exhausted", flush=True)
        if len(finished) == len(BOSSES):
            break
    # Distribute across encounters without depending on the order of the bosses.
    import random
    ordered = sorted(codes)
    random.Random(end).shuffle(ordered)
    return ordered


def download(query, cache, end, audit, wait=False, pages=0, spec_boards=False, early_priority=False):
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
        # Request all fights once per report. Apply spec, time and rank filters offline.
        snapshot = json.loads(REPORT.read_text().split(TAG)[1].split("</script>")[0])
        for r in snapshot + periods.baseline():
            if r[7] not in wanted and r[13]:
                archives.add(r[7])
            wanted[r[7]] = set()
        # Only restore the original fights for class-selected archives.
        # Reports discovered independently always get a full download.
        for r in snapshot + periods.baseline():
            if r[7] in archives:
                wanted[r[7]].add(r[8])
        for code, fight in json.loads((ROOT / "bandalar.json").read_text()):
            if code not in wanted or code in archives:
                archives.add(code)
                wanted[code].add(fight)
        if pages:
            general = board_reports(query, cache, end, pages)
            for code in general:
                archives.discard(code)
                wanted[code] = set()
                path = cache / "full" / (code + ".json")
                if path.exists():
                    report = json.loads(path.read_text())
                    if report.get("archive"):
                        report["archive"] = False
                        save(path, report)
            # Interleave recovery of prior references with new class-neutral reports.
            recovery = sorted(archives)
            order = [c for c in wanted if c not in archives and c not in general]
            for i in range(max(len(general), len(recovery))):
                order.extend(general[i*3:i*3+3])
                order.extend(recovery[i:i+1])
            wanted = {c:wanted[c] for c in order}
        if spec_boards:
            directory = cache / "spec-boards"
            leads = directory / str(end) / "reports.json"
            if not leads.exists():
                from spec_leads import scan
                scan(cache, end, query, max(1, pages))
            for source in sorted(directory.glob("*/reports.json"), reverse=True):
                if int(source.parent.name) <= end:
                    for code in json.loads(source.read_text()):
                        if valid(code):
                            wanted[code] = set()
            # Include partial clears even if they were previously found only by a class query.
            for code in wanted:
                wanted[code] = set()
        if early_priority or (cache / 'early-listings').exists():
            from early import dates, prioritize
            direct = dates(cache)
            for code in direct:
                if valid(code):
                    archives.discard(code)
                    wanted[code] = set()
            if early_priority:
                print(len(direct), "date-listed reports,", sum(not (cache / "full" / (c+".json")).exists()
                      for c in direct), "pending full checks", flush=True)
                wanted = prioritize(cache, end, wanted, direct)
        print(len(wanted), "distinct reports requested", flush=True)
    failures = []
    done = 0
    for code, ids in wanted.items():
        if not valid(code):
            continue
        full = cache / "full" / (code + ".json")
        partial = cache / "partial" / (code + ".json")
        if full.exists():
            if ids:
                known = {r["fightID"] for r in json.loads(full.read_text())["rankings"]["data"]}
                ids = ids - known
                if not ids:
                    continue
            elif full.stat().st_mtime * 1000 > end - 3600000 or code not in latest:
                continue
        if partial.exists() and ids:
            old = json.loads(partial.read_text())
            known = {r["fightID"] for r in old["rankings"]["data"]}
            if ids <= known:
                continue
            ids = ids | known
        if done % 8 == 0:
            rate = query("rateLimitData{pointsSpentThisHour limitPerHour pointsResetIn}")["rateLimitData"]
            remaining = rate["limitPerHour"] - rate["pointsSpentThisHour"]
            print(done, "fetched,", remaining, "points left", flush=True)
            if remaining < 35:
                delay = int(rate["pointsResetIn"]) + 2
                if not wait:
                    raise Quota(delay)
                print("Waiting", delay, "seconds for quota", flush=True)
                time.sleep(delay)
        try:
            report = fetch(query, code, ids)
        except ValueError as error:
            failures.append(code)
            print(code, error)
            continue
        if report and report.get("rankings"):
            report["archive"] = code in archives
            save(partial if ids else full, report)
        else:
            failures.append(code)
            print(code, "no rankings")
        done += 1
    return failures


def build(cache, end, interim=False):
    people, results, checked = {}, [], set()
    seen = set()
    # Prefer full downloads and retain any additional fights fetched individually.
    for path in [p for d in ("full", "partial") for p in sorted((cache / d).glob("*.json"))]:
        code = path.stem
        if not valid(code):
            continue
        report = json.loads(path.read_text())
        rankings = report["rankings"]
        rankings["data"] = [r for r in rankings["data"] if (code, r["fightID"]) not in checked]
        checked.update((code, r["fightID"]) for r in report["rankings"]["data"])
        for row in rows(code, report, people, report.get("archive", False), end):
            key = code, row[8], row[5]
            if key in seen:
                continue
            seen.add(key)
            results.append(row)
    periods.POST_END = end
    old = json.loads(REPORT.read_text().split(TAG)[1].split("</script>")[0])
    missing = {(r[7],r[8]) for r in old if r[10]>=PRE_START} - checked
    previous = periods.baseline()
    missing |= {(r[7], r[8]) for r in previous} - checked
    if missing and not interim:
        raise ValueError(f"Still missing {len(missing)} previously published fights. Resume collection.")
    periods.validate(results)
    if missing:
        print(len(missing), "previous fights pending")
    save(cache / "combined.json", dict(end=end, rows=results, pending=len(missing),
                                     full=len(list((cache / "full").glob("*.json")))))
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
    parser.add_argument("--wait", action="store_true", help="resume automatically after quota resets")
    parser.add_argument("--end", type=int, help="fixed exclusive UTC snapshot end in epoch milliseconds")
    parser.add_argument("--pages", type=int, choices=range(21), default=0,
                        help="additional fight leaderboard pages per boss, up to the API cap of 20")
    parser.add_argument("--interim", action="store_true", help="retain prior snapshot while publishing progress")
    parser.add_argument("--spec-boards", action="store_true",
                        help="include first-page reports for every boss and DPS specialization")
    args = parser.parse_args()
    cache = args.cache.resolve()
    if cache.is_relative_to(ROOT):
        parser.error("Choose a private cache outside the repository")
    cache.mkdir(mode=0o700, parents=True, exist_ok=True)
    for folder in ("partial", "full"):
        (cache / folder).mkdir(exist_ok=True)
    now = int(time.time()*1000)
    end = args.end or now
    if not POST_START < end <= now:
        parser.error("Snapshot must end after the transition and no later than now")
    if args.fetch or args.audit:
        try:
            query = resilient(client(), args.wait)
            if args.audit:
                download(query, cache, end, True, args.wait)
                complete = audit_summary(cache)
                if not args.fetch:
                    raise SystemExit(0 if complete else 1)
            download(query, cache, end, False, args.wait, args.pages, args.spec_boards)
        except Quota as error:
            print("Resume in", error.args[0], "seconds with the same cache.")
            raise SystemExit(2)
    build(cache, end, args.interim)
