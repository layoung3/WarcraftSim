"""Measure cast completion to direct hit delays for ranked Forever Mage kills."""
import argparse
import json
import re
from collections import Counter, defaultdict
from statistics import median
from pathlib import Path

from export_wcl_casts import client

# Keep rank IDs separate during matching. Include instant impact controls.
SPELLS = {
    10199: "fire-blast", 10207: "scorch", 1239700: "arcane-blast",
    1326082: "arcane-wrath", 18809: "pyroblast", 1240047: "ice-lance",
    10181: "frostbolt", 25304: "frostbolt", 1237313: "frostfire-bolt",
    10151: "fireball", 25306: "fireball",
}


def damage(query, parse):
    code = parse["reportCode"]
    fight, actor = parse["fightID"], parse["sourceID"]
    cursor, end = parse["startTime"], parse["endTime"]
    if not re.fullmatch("[a-zA-Z0-9]{16}", code) or not all(
            type(v) is int and v > 0 for v in (fight, actor)) or not (
            type(cursor) is int and type(end) is int and 0 <= cursor < end):
        raise ValueError("Invalid report coordinates")
    while cursor <= end:
        page = query(f'report(code:"{code}")' + '{events(dataType:DamageDone,'
                     f'fightIDs:[{fight}],sourceID:{actor},startTime:{cursor},endTime:{end},'
                     'limit:10000){data nextPageTimestamp}}')["events"]
        yield from page["data"]
        following = page["nextPageTimestamp"]
        if following is None:
            break
        if type(following) is not int or following <= cursor:
            raise ValueError("Pagination stalled")
        cursor = following


def match(parse, hits, window):
    def events(rows, kind):
        groups = defaultdict(list)
        for e in rows:
            spell = e.get("abilityGameID")
            if (e["type"] != kind or spell not in SPELLS or e.get("sourceID") != parse["sourceID"]
                    or e.get("fight", parse["fightID"]) != parse["fightID"]
                    or not parse["startTime"] <= e["timestamp"] <= parse["endTime"]
                    or (e.get("targetID") or 0) < 1 or e.get("tick")):
                continue
            groups[spell, e["targetID"], e.get("targetInstance")].append(e)
        return groups

    impacts = events(hits, "damage")
    for key, casts in events(parse["events"], "cast").items():
        # Reject ambiguous pairs in either direction, including overlapping
        # casts where only one of two missiles dealt damage.
        for cast in casts:
            t = cast["timestamp"]
            options = [h for h in impacts[key] if 0 <= h["timestamp"] - t <= window]
            delay = None
            if len(options) == 1 and options[0].get("amount", 0) > 0:
                at = options[0]["timestamp"]
                if sum(0 <= at - c["timestamp"] <= window for c in casts) == 1:
                    delay = at - t
            yield key[0], delay


def simulated(report):
    """The simulator has execution IDs, so a time-window heuristic is unnecessary."""
    response = report.get("rawServerResponse", report)
    timeline = response.get("sim", response)["run"]["timeline"]
    if not timeline:
        raise ValueError("Capture a Mage timeline first")
    casts = {}
    delays = defaultdict(list)
    for e in timeline:
        if e.get("sourceActorKey") != "mage" or not e.get("abilityExecutionId"):
            continue
        spell = e.get("abilityKey")
        key = e["abilityExecutionId"], spell, e.get("targetActorKey")
        if e["type"] == 4:
            casts[key] = e["timeSeconds"]
        if (e["type"] == 6 and not e.get("isPeriodic") and not e.get("isChannelTick")
                and e.get("amount", 0) > 0 and key in casts):
            delays[spell].append(round(1000 * (e["timeSeconds"] - casts[key]), 3))
    if not delays:
        raise ValueError("No Mage direct impacts matched")
    return delays


def summarize(parses, fetch, window=2000, sim=None):
    seen = set()
    attempts = Counter()
    samples = defaultdict(list)
    contributors = Counter()
    for p in parses:
        identity = p["reportCode"], p["fightID"], p["sourceID"]
        if identity in seen or not 99 <= p["rankPercent"] <= 100:
            continue
        seen.add(identity)
        matched = set()
        for spell, delay in match(p, fetch(p), window):
            attempts[spell] += 1
            if delay is not None:
                samples[spell].append(delay)
                matched.add(spell)
        contributors.update(matched)
    if not attempts:
        raise ValueError("No eligible casts")
    rows = []
    for spell in sorted(attempts):
        values = sorted(samples[spell])
        row = dict(spell=SPELLS[spell], spellID=spell, casts=attempts[spell],
                   matched=len(values), playerFights=contributors[spell])
        if values:
            row.update(medianMs=median(values), p90Ms=values[(9 * len(values) - 1) // 10])
        if sim and sim.get(SPELLS[spell]):
            times = sim[SPELLS[spell]]
            row.update(simHits=len(times), simMedianMs=median(times))
            if values:
                row["simMinusLogMs"] = median(times) - median(values)
        rows.append(row)
    return dict(windowMs=window, playerFights=len(seen), spells=rows)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("casts", type=Path, help="JSON exported by forever_wcl.py")
    parser.add_argument("--sim", type=Path, help="Optional Solo DPS result export with timeline")
    parser.add_argument("--encounter", type=int, help="Only examine this encounter ID")
    parser.add_argument("--window-ms", type=int, default=2000)
    args = parser.parse_args()
    if not 1 <= args.window_ms <= 10000:
        parser.error("Window must be 1 through 10000 milliseconds")
    parses = json.loads(args.casts.read_text(encoding="utf8"))["parses"]
    if args.encounter is not None:
        parses = [p for p in parses if p["encounterID"] == args.encounter]
    if not parses:
        parser.error("No matching parses in the selected export")
    sim = simulated(json.loads(args.sim.read_text(encoding="utf8"))) if args.sim else None
    query = client()
    print(json.dumps(summarize(parses, lambda p: damage(query, p), args.window_ms, sim), indent=2))


if __name__ == "__main__":
    try:
        main()
    except (ValueError, KeyError, TypeError, OSError) as exc:
        raise SystemExit(f"Impact comparison failed ({type(exc).__name__}). Check files, report access and API limits.")
