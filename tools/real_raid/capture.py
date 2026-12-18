"""Download the public Chillhowl pilot once or validate a local cache offline."""
import argparse
import json
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[2]
CUTOFF = 1797292800000  # Dec 15, before class changes as well as raid nerfs.
# Spec, report, fight, actor and class pinned at capture. No character names.
SOURCES = {
    "Affliction": ("Zrvh7Qyj9XtFDAJV", 7, 2, "Warlock"),
    "Arcane": ("BCWNQJt8pdrMm1nw", 4, 2, "Mage"),
    "Arms": ("C2bKRnZkQDAFMY9W", 6, 7, "Warrior"),
    "Assassination": ("j13MJQGB8aFzxyZ2", 52, 10, "Rogue"),
    "Balance": ("vN49Bg1Yxm3MhDHP", 26, 3383, "Druid"),
    "BeastMastery": ("8dbLJNRBcv7mCTDt", 44, 20, "Hunter"),
    "Combat": ("jbhZTa743An2MDvK", 5, 11, "Rogue"),
    "Demonology": ("Qkx8RjWX6GhYJbnH", 9, 3, "Warlock"),
    "Destruction": ("NBhVgFXcd24Pqja1", 7, 1, "Warlock"),
    "Elemental": ("r7ad2vPQpJ69yGtL", 7, 11, "Shaman"),
    "Enhancement": ("9KtPcfVrmTdRjnZA", 48, 5, "Shaman"),
    "Feral": ("jqdDQXcRxK2FNPWY", 12, 2, "Druid"),
    "Fire": ("tnMgmrDzpPVh62A9", 53, 2, "Mage"),
    "Frost": ("gZyDB9cYTa3Gtbd1", 10, 6, "Mage"),
    "Fury": ("f8RC3FjJtHVBcwLA", 13, 8, "Warrior"),
    "Marksmanship": ("J3tQVghTqvmjpZ9c", 7, 8, "Hunter"),
    "Retribution": ("vxAF21PDykcnNL8Z", 10, 16, "Paladin"),
    "Shadow": ("qPftTHjGY4v7kgFr", 10, 4, "Priest"),
    "Subtlety": ("LwDdbjHzvmKfQ4n8", 13, 17, "Rogue"),
    "Survival": ("jqdDQXcRxK2FNPWY", 12, 25, "Hunter"),
}


def validate(spec, data):
    code, fight, actor, cls = SOURCES[spec]
    f, p, info = data["fight"], data["player"], data["info"]
    if not (data["code"] == code and f["id"] == fight and f["kill"]
            and f["encounterID"] == 3491 and f["startTime"] < f["endTime"]
            and data["reportStart"] + f["endTime"] < CUTOFF
            and data["sourceID"] == actor == info["sourceID"] and info["fight"] == fight
            and p["class"] == cls and p["spec"].replace(" ", "") == spec
            and 95 <= (p.get("rankPercent") or 0) <= 100 and p["amount"] > 0
            and any(a["id"] == actor and a["name"] == p["name"] and a["subType"] == cls
                    for a in data["actors"])
            and info["gear"] and info["talentTree"] and data["events"]):
        raise ValueError(f"{spec} no longer matches the qualifying kill")


def fetch(query, spec):
    code, fight, actor, cls = SOURCES[spec]
    report = query(f'''report(code:"{code}") {{
        startTime rankings(playerMetric:dps)
        fights(killType:Kills) {{ id encounterID name startTime endTime kill }}
        masterData {{ actors {{ id name subType type petOwner }} abilities {{ gameID name }} }}
        info:events(fightIDs:[{fight}],dataType:CombatantInfo,limit:100) {{ data }}
        events(fightIDs:[{fight}],sourceID:{actor},includeResources:true,limit:10000)
            {{ data nextPageTimestamp }}
    }}''')
    if report["events"]["nextPageTimestamp"]:
        raise ValueError(f"Incomplete event stream for {spec}")
    f, = (x for x in report["fights"] if x["id"] == fight)
    name, = (x["name"] for x in report["masterData"]["actors"] if x["id"] == actor)
    rank, = (x for x in report["rankings"]["data"] if x["fightID"] == fight and x["kill"]
             and x["encounter"]["id"] == 3491)
    player, = (x for x in rank["roles"]["dps"]["characters"]
               if x["name"] == name and x["class"] == cls and x["spec"].replace(" ", "") == spec)
    info, = (x for x in report["info"]["data"] if x["sourceID"] == actor and x["fight"] == fight)
    return dict(code=code, fight=f, sourceID=actor, player=player, info=info,
                events=report["events"]["data"], reportStart=report["startTime"], **report["masterData"])


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("cache", type=Path)
    parser.add_argument("--verify", action="store_true", help="only check cached files")
    parser.add_argument("--spec", choices=sorted(SOURCES))
    args = parser.parse_args()
    if args.cache.resolve().is_relative_to(ROOT):
        parser.error("Keep private snapshots outside the repository")
    query = None
    for spec in [args.spec] if args.spec else SOURCES:
        path = args.cache / (spec + ".json")
        if args.verify or path.exists():
            data = json.loads(path.read_text())
            validate(spec, data)
        else:
            if query is None:
                sys.path.insert(0, str(ROOT / "tools"))
                from export_wcl_casts import client
                query = client()
            data = fetch(query, spec)
            validate(spec, data)
            args.cache.mkdir(exist_ok=True, parents=True, mode=0o700)
            with path.open("x") as out:
                json.dump(data, out)
        print(spec, data["player"]["rankPercent"], data["player"]["amount"])
