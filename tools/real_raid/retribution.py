"""Chillhowl-specific Retribution weapon reconstruction and independent holdout checks."""
from math import floor


def weapon_range(d, db, budget):
    # WoWSims tools/database/dbc/item_damage.go assigns the same table to
    # non-caster 2H weapons of a given quality and level. Forest Defender's
    # Axe provides its epic level 65 cell. Keep the hammer's own speed.
    hammer = d["info"]["gear"][15]
    equipped = {g["id"] for g in d["info"]["gear"]}
    budget["gearMp5"] = sum(item["scalingOptions"]["0"].get("stats", {}).get("31", 0)
                            for item in db["items"] if item["id"] in equipped)
    if (hammer["id"], hammer["itemLevel"], hammer["quality"]) != (280206, 65, 4):
        raise ValueError("Expected the pinned level 65 Abysswalker Greathammer")
    axe = next(item for item in db["items"] if item["id"] == 279260)
    cell = axe["scalingOptions"]["0"]
    if (axe["handType"], axe["quality"], cell["ilvl"]) != (4, 4, 65):
        raise ValueError("Missing epic two-hand level 65 damage table")

    def bounds(dps):
        avg = dps * budget["speed"]
        return floor(avg * .8), floor(avg * 1.2 + .5)

    original = next(item for item in db["items"] if item["id"] == hammer["id"])["scalingOptions"]["0"]
    if bounds(original["unroundedDps"]) != (budget["low"], budget["high"]):
        raise ValueError("Hammer's damage spread has changed")
    budget["low"], budget["high"] = bounds(cell["unroundedDps"])
    budget["weaponTableLevel"] = cell["ilvl"]


def check_weapon_rolls(own, elapsed, budget, windows):
    """Invert each white/Windfury hit for diagnosis only. Never fit the simulation input."""
    stacks = 0
    rolls = []
    for e in own:
        spell = e.get("abilityGameID")
        if spell == 20050:
            stacks = 0 if e["type"] == "removebuff" else e.get("stack", 1)
        if e["type"] != "damage" or spell not in (1, 10610) or not e.get("unmitigatedAmount"):
            continue
        ap = budget["attackPower"] + sum(w["attackPower"] for w in windows
                                         if w["start"] <= elapsed(e) < w["end"])
        if spell == 10610:
            ap += 246
        base = e["unmitigatedAmount"] / (1.06 * (1 + .03*stacks))
        rolls.append(base - budget["speed"] * ap / 14)
    budget["weaponCheck"] = dict(hits=len(rolls), low=round(min(rolls), 2), high=round(max(rolls), 2),
                                 inRange=sum(budget["low"] <= x <= budget["high"] for x in rolls))
