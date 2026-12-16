"""Compare C# tuning defaults with generated Forever spell rows. Read-only, Python 3.10+."""
import argparse
import re
import subprocess
from pathlib import Path
from struct import pack, unpack

BEFORE = "5524c17639e36b3cdac50a7b4f358200a421831f"
CURRENT = "30719d894e2140f8041bc0dbc976c8dfafbecade"
SPELLS = "sim/core/spelldata/spells_auto_gen.go"
ROOT = Path(__file__).resolve().parents[1]
LOCAL = ROOT / "WarcraftSim.Data/Forever"
snapshot = None
CLASSES = "Druid Hunter Mage Paladin Priest Rogue Shaman Warlock Warrior".split()


def read(repo, revision, path):
    return subprocess.check_output(["git", "-C", repo, "show", f"{revision}:{path}"], text=True)


def local_source(path):
    if snapshot is None:
        return path.read_text()
    return read(ROOT, snapshot, path.relative_to(ROOT).as_posix())


def fields(line):
    return dict(re.findall(r'(\w+): ("[^"]*"|[\w.\-]+)', line))


def rows(repo, revision):
    spells = {}
    for line in read(repo, revision, SPELLS).splitlines():
        if line.startswith("\t{ID: "):
            spell = {"base": fields(line)}
            spells[spell["base"]["ID"]] = spell
        elif line.startswith("\t\t\t{ID: ") and "SpellID:" in line:
            effect = fields(line)
            assert effect["SpellID"] in spells
            spell[effect.get("Index", "0")] = effect
        elif line.startswith("\t\tPowers:"):
            spell["power"] = fields(line.split("}}")[0])
    return spells


def f32(x):
    return unpack("f", pack("f", float(x)))[0]


def amount(effect):
    # spelldata/effect.go MeanAt, for damage and healing only
    cap = int(effect.get("MaxLevel", 0)) or 60
    levels = max(0, min(cap, 60) - int(effect.get("BaseLevel", 0)))
    return f32(f32(effect.get("BasePoints", 0)) + f32(levels * f32(effect.get("PPL", 0))))


def tuning(cls):
    values = {}
    folder = LOCAL / cls
    if snapshot is None:
        paths = sorted(folder.glob("*.cs"))
    else:
        paths = [ROOT/name for name in subprocess.check_output(
            ["git", "-C", ROOT, "ls-tree", "--name-only", snapshot, "--", folder.relative_to(ROOT).as_posix() + "/"],
            text=True).splitlines() if name.endswith(".cs")]
    for path in paths:
        for key, value in re.findall(r'public decimal (\w+)\s*\{\s*get;\s*set;\s*\}\s*=\s*([\d.]+)m;', local_source(path)):
            values.setdefault(key, set()).add(float(value))
    return {key: next(iter(v)) for key, v in values.items() if len(v) == 1}


def diff(old, new):
    print("## Changes in existing spell rows\n")
    print("| Spell | ID | Component | Field | Before | After |")
    print("|---|---:|---|---|---:|---:|")
    for key in sorted(old.keys() & new.keys(), key=int):
        for slot in sorted(old[key].keys() | new[key].keys()):
            left = old[key].get(slot, {})
            right = new[key].get(slot, {})
            for field in sorted(left.keys() | right.keys()):
                if field not in {"BasePoints","PPL","SPCoef","PeriodMs","Cost","CostPct","CastTimeMs",
                                 "CooldownMs","CategoryCooldownMs","DurationMs","ProcChance","APCoef","Variance"}:
                    continue
                a, b = float(left.get(field, 0)), float(right.get(field, 0))
                if a != b:
                    name = new[key]["base"]["Name"].strip('"')
                    print(f"| {name} | {key} | {slot} | {field} | {a:.7g} | {b:.7g} |")


def curves(repo, revision):
    data = read(repo, revision, SPELLS).split("var generatedCurves = ",1)[1].split("\n}",1)[0]
    return dict(re.findall(r'^\s*(\d+):\s*(\{.*\}),', data, re.M))


def curve_changes(repo, revision, new):
    a, b = curves(repo, BEFORE), curves(repo, revision)
    print("\n## Changed talent curves\n")
    print("| Talent | ID | Before | After |")
    print("|---|---:|---|---|")
    for key in sorted(a.keys() & b.keys(), key=int):
        if a[key] != b[key]:
            name = new[key]["base"]["Name"].strip('"')
            print(f"| {name} | {key} | {a[key]} | {b[key]} |")


def targeted(new):
    api = LOCAL.parents[1]/"WarcraftSim.Api/Simulation"
    warrior = LOCAL/"Abilities/Warrior/ForeverSpearingStrikeFactory.cs"
    paladin = api/"PaladinSpellbook.cs"
    extra = [
        ("Warrior", "Spearing Strike cost (rage)", "1310222", warrior, 'ResourceKey = "rage", Amount = (\\d+)m', float(new["1310222"]["power"].get("Cost",0))/10),
        ("Warrior", "Spearing Strike cooldown (s)", "1310222", warrior, 'CooldownSeconds = (\\d+)m', float(new["1310222"]["base"]["CooldownMs"])/1000),
        ("Paladin", "Light's Vigil mana", "1311595", paladin, 'action\\("lights-vigil",(\\d+)m', float(new["1311595"]["power"]["Cost"])),
        ("Paladin", "Oath of Light duration (s)", "1328548", paladin, 'AuraEffect\\("paladin-oath-of-light",(\\d+)m', float(new["1328548"]["base"]["DurationMs"])/1000),
        ("Priest", "Penance heal per bolt", "1316991", LOCAL/"Priest/ForeverPriestHealingSpellbook.cs", r'public decimal PenanceTickAmount .*?= (\d+)m', amount(new["1316991"]["0"])),
        ("Shaman", "Mana Tide per pulse", "1325257", LOCAL/"Shaman/ForeverRestorationShaman.cs", r'ManaTideManaPerTick .*?= (\d+)m', float(new["1325257"]["0"]["BasePoints"])),
    ]
    print("\n## Selected runtime constants\n")
    print("| Class | Field | Spell ID | Local | Reference |")
    print("|---|---|---:|---:|---:|")
    for cls, label, spell, path, pattern, reference in extra:
        source = local_source(path)
        match = re.search(pattern, source)
        if not match and cls == "Paladin":
            key = "LightsVigilManaCost" if spell == "1311595" else "OathDurationSeconds"
            if "ForeverPaladinSourceData." + key in source:
                match = re.search(key + r' = (\d+)m', local_source(LOCAL/"Paladin/ForeverPaladinSourceData.cs"))
        local = match.group(1) if match else "unresolved"
        if label == "Spearing Strike cost (rage)" and "ResourceCosts = []" in source:
            local = "0"
        print(f"| {cls} | {label} | {spell} | {local} | {reference:g} |")
    print("\n## Mage direct damage coefficients\n")
    print("| Ability | Spell ID | Local | Reference |")
    print("|---|---:|---:|---:|")
    source = local_source(LOCAL/"Mage/ForeverMageDpsSpellbook.cs")
    for name, key in [("ArcaneBlast","1239700"),("ArcaneWrath","1326082"),("Fireball","25306"),
                      ("Frostbolt","25304"),("FrostfireBolt","1237313"),("Pyroblast","18809"),
                      ("Scorch","10207"),("FireBlast","10199"),("IceLance","1240047")]:
        local = re.search(r'tuning\.'+name+r'Damage[^\n]*\* ([.\d]+)m,', source).group(1)
        effect, = (e for e in new[key].values() if e.get("Type") == "dbcenums.E_SCHOOL_DAMAGE")
        reference = float(effect["SPCoef"])
        print(f"| {name} | {key} | {float(local):g} | {reference:g} |")


def compare(repo, revision, new):
    books = set(re.findall(r'^\s*(\d+): true', read(repo, revision, "sim/core/spelldata/book_ranks.go"), re.M))
    print("\n## Matched tuning defaults at level 60\n")
    print("| Class | Default | Local | Trained ID | Trained | Book ID | Book |")
    print("|---|---|---:|---:|---:|---:|---:|")
    for cls in CLASSES:
        source = read(repo, revision, f"sim/{cls.lower()}/spell_data_auto_gen.go")
        defaults = tuning(cls)
        for key, ids in re.findall(r'(\w+):\s+spelldata.Ranked\(([\d, ]+)\)', source):
            ranks = [i for i in ids.split(", ") if i in new and int(new[i]["base"].get("SpellLevel", 0)) <= 60]
            trained = [i for i in ranks if i not in books]
            if not trained:
                continue
            book = next((i for i in ranks if i in books), "")
            for suffix in ["Mana","Cost","Damage","DirectDamage","TickDamage","BonusDamage"]:
                prop = key + suffix
                if prop not in defaults:
                    continue

                def get(spell):
                    if suffix in ("Mana", "Cost"):
                        power = spell.get("power", {})
                        if "Cost" in power and not power.get("Type") and "CostPct" not in power:
                            return float(power["Cost"])
                        return None
                    effects = [e for slot, e in spell.items() if slot.isdigit()]
                    if suffix == "TickDamage":
                        selected = [e for e in effects if e.get("Aura") == "dbcenums.A_PERIODIC_DAMAGE"]
                    elif suffix == "BonusDamage":
                        selected = [e for e in effects if e.get("Type") in
                                    {"dbcenums.E_NORMALIZED_WEAPON_DMG","dbcenums.E_WEAPON_DAMAGE"}]
                    else:
                        selected = [e for e in effects if e.get("Type") == "dbcenums.E_SCHOOL_DAMAGE"]
                    return amount(selected[0]) if len(selected)==1 else None

                normal = get(new[trained[-1]])
                extra = get(new[book]) if book else None
                if normal is None:
                    continue
                label = f"{extra:.5f}".rstrip('0').rstrip('.') if extra is not None else ""
                print(f"| {cls} | {prop} | {defaults[prop]:g} | {trained[-1]} | {normal:.7g} | {book} | {label} |")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("repo", help="local WoWSims Forever git checkout with both commits")
    parser.add_argument("--revision", default=CURRENT)
    parser.add_argument("--local-revision", help="compare a WarcraftSim commit instead of the working tree")
    args = parser.parse_args()
    if args.local_revision:
        snapshot = subprocess.check_output(
            ["git", "-C", ROOT, "rev-parse", "--verify", "--end-of-options", args.local_revision + "^{commit}"],
            text=True).strip()
    previous, current = rows(args.repo, BEFORE), rows(args.repo, args.revision)
    print("# Generated Forever class comparison\n")
    print(f"From `{BEFORE}` to `{args.revision}`. See [method and interpretation](Forever-all-class-abilities.md).\n")
    diff(previous, current)
    curve_changes(args.repo, args.revision, current)
    targeted(current)
    compare(args.repo, args.revision, current)
