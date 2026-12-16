"""Compare local talent catalogs with a checked-out WoWSims Forever revision."""
import argparse
import csv
import json
from pathlib import Path
import re
import sys
from urllib.request import urlopen

# The shared class-build API includes old nonexecuting reference trees for
# other classes. Use it only for classes with their own allocation schemas.
SOURCES = {
    "druid": ["balance", "feral"],
    "hunter": ["beast-mastery", "marksmanship", "survival"],
    "mage": ["arcane", "fire", "frost"],
    "paladin": ["class"],
    "priest": ["shadow"],
    "rogue": ["class", "assassination", "combat"],
    "shaman": ["class", "elemental", "enhancement"],
    "warlock": ["affliction", "demonology", "destruction"],
    "warrior": ["warrior"],
}


def normalize(name):
    return re.sub("[^a-z0-9]", "", name.lower())


def identity(tree, name):
    tree = normalize(tree)
    return ("feral" if tree == "feralcombat" else tree, normalize(name))


REPO = Path(__file__).resolve().parents[1]


def local_catalog(origin, cls, specs):
    nodes = {}
    for spec in specs:
        if spec == "class":
            path = f"shared/class-builds/{cls}/catalog"
        elif spec == "warrior":
            path = "shared/warrior/talents"
        else:
            path = f"talents/{cls}/{spec}"
        with urlopen(f"{origin}/api/forever/{path}", timeout=30) as response:
            rows = json.load(response)["talents"]
        if not rows:
            raise ValueError(f"Empty catalog for {path}")
        for row in rows:
            name = row["key"]
            if cls == "shaman" and name == "nature-swiftness":
                name = "Nature's Swiftness"
            key = identity(row["tree"], name)
            ranks = nodes.setdefault(key, {})
            if spec in ranks and ranks[spec] != row["maxRank"]:
                raise ValueError(f"Conflicting local caps for {key}/{spec}")
            ranks[spec] = row["maxRank"]
    if cls == "priest":
        # The healing catalog is private and has no HTTP endpoint.
        data = (REPO / "WarcraftSim.Data/Forever/Priest/ForeverPriestHealingTalentBuild.cs").read_text()
        catalog = data.split(" Catalog = new(", 1)[1].split("};", 1)[0]
        entries = re.findall(r'\["([a-z-]+)"\]\s*=\s*\("([a-z-]+)",\s*(\d+),', catalog)
        if not entries or len(entries) != catalog.count('["'):
            raise ValueError("Priest healing talent schema changed")
        for key, tree, cap in entries:
            nodes.setdefault(identity(tree, key), {})["healing"] = int(cap)
    return nodes


def tooltip_values(spell, cap):
    # x contains rank-specific descriptions. The default d can represent
    # any rank. Omit unresolved formulas and missing ranks instead of guessing.
    ranks = spell.get("x") or ([spell.get("d")] if cap == 1 else [])
    if len(ranks) != cap:
        return ""
    fields = []
    for rank in ranks:
        if not rank or not all(isinstance(token, str) for token in rank):
            fields.append("?")
        else:
            values = re.findall(r"-?\d+(?:\.\d+)?%?", "".join(rank))
            fields.append(" ".join(values) or "-")
    return " | ".join(fields)


def compare(root, origin):
    historical = {}
    visual = REPO / "WarcraftSim.Api/Catalog/forever-talent-visual-reference-v1.json"
    for entry in json.loads(visual.read_text())["records"]:
        key = identity(entry["tree"], entry["key"])
        ranks = [[entry["descriptionTemplate"].format(*values)] for values in entry["rankValues"]]
        historical[entry["classKey"], key] = tooltip_values({"x": ranks}, entry["maxRank"])
    spells = json.loads((root / "assets/database/tooltips.json").read_text())["spells"]
    for cls, specs in SOURCES.items():
        nodes = local_catalog(origin, cls, specs)
        trees = json.loads((root / f"ui/sim/talents/trees/{cls}.json").read_text())
        seen = set()
        for tree in trees:
            for talent in tree["talents"]:
                name = talent["fancyName"]
                key = identity(tree["name"], name)
                if key in seen:
                    raise ValueError(f"Ambiguous reference talent {cls}/{key}")
                seen.add(key)
                cap = talent["maxPoints"]
                local = nodes.pop(key, {})
                status = "absent" if not local else "same" if set(local.values()) == {cap} else "different"
                spell = spells.get(str(talent["spellId"]), {})
                reference = tooltip_values(spell, cap)
                old = historical.get((cls, key), "")
                flag = ""
                if old and reference and "?" not in reference and re.search(r"\d", old + reference):
                    flag = "same" if old == reference else "review"
                yield (cls, tree["name"], name, status, format_caps(local), cap,
                       talent["spellId"], reference, old, flag)
        for (tree, key), local in sorted(nodes.items()):
            yield (cls, tree, key, "local-only", format_caps(local), "", "", "", "", "")


def format_caps(caps):
    return " ".join(f"{spec}={rank}" for spec, rank in caps.items())


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("wowsims", type=Path)
    parser.add_argument("--origin", default="http://localhost:5080")
    args = parser.parse_args()
    rows = list(compare(args.wowsims, args.origin.rstrip("/")))
    writer = csv.writer(sys.stdout, lineterminator="\n")
    writer.writerow(["class", "tree", "talent", "cap_status", "local_caps", "reference_cap",
                     "reference_spell_id", "reference_tooltip_numbers_by_rank",
                     "historical_visual_numbers_by_rank", "visual_numbers_status"])
    writer.writerows(rows)
