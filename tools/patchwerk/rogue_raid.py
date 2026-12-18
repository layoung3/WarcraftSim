"""Full single-target Rogue builds against WoWSims Forever, with and without support."""
import json
from collections import Counter
from concurrent.futures import ProcessPoolExecutor

from paired import DURATION, ROOT, SEED, api, args, parse, reference
from rogue import setup

SPECS = ("assassination", "combat", "subtlety")
ACTIONS = {
    6774: "slice-and-dice", 11300: "eviscerate", 1241584: "mutilate",
    11294: "sinister-strike", 16511: "hemorrhage", 1329549: "shank",
    11337: "instant-poison", 11275: "rupture", 14177: "cold-blood",
    13877: "blade-flurry", 13750: "adrenaline-rush", 11290: "garrote",
    14185: "preparation", 14183: "premeditation", 14278: "ghostly-strike",
    1325758: "death-mark", 14179: "relentless-strikes",
}
SWINGS = {14: "rogue-main-hand", 15: "rogue-off-hand", 13960: "hack-and-slash-extra"}


def profile(base, spec, config, supported, swords):
    body = setup(base, spec, config)
    preset = api(base, f"api/sim/rogue/defaults?spec={spec}&raid=true")
    if (not preset["useRaidRotation"] or not preset["useClassWideTalents"]
            or preset["talents"]["ranks"] != body["talents"]["ranks"]):
        raise ValueError("Raid talents differ from the SIML talent allocation")
    body.update(useRaidRotation=True, customPriority=None, useInstantPoison=True,
                mainHandPoison="instant", offHandPoison="instant", poisonChargesPerWeapon=1000)
    stats = body["character"]["baseStats"]["values"]
    stats.update({"spell-hit-chance-percent": 30, "spell-critical-chance-percent": 10})
    player = config["player"]
    target = config["encounter"]["targets"][0]
    weapons = player["equipment"]["items"][14:16]
    if [w["id"] for w in weapons] != [2494, 2494] or target["stats"][27] != 3500:
        raise ValueError("Unexpected weapon or armor budget")
    if player["consumables"] != {"mhImbueId": 8928, "ohImbueId": 8928}:
        raise ValueError("Expected Instant Poison VI on both hands")
    if swords:
        # Dwarf Captain's Sword, 46–87 at 2.5, stamina only.
        for hand in weapons:
            hand["id"] = 4987
        body.update(mainHandWeaponType="sword", offHandWeaponType="sword", bothWeaponsDaggers=False)
        body["tuning"].update(mainHandSpeedSeconds=2.5, offHandSpeedSeconds=2.5,
                              mainHandWeaponDamage=66.5, offHandWeaponDamage=66.5)
    if supported:
        # Permanent Shout/Might/Giants, Mongoose, Leader of the Pack.
        # Agility grants 1 AP and 0.0345% physical crit. Rating also affects poisons.
        bonus = player["bonusStats"]["stats"]
        bonus[14] += 139 + 133 + 25
        bonus[1] += 25
        bonus[18] += (3 + 2) * 14
        stats["attack-power"] += 139 + 133 + 25 + 25
        stats["spell-critical-chance-percent"] += 3 + 2
        body["tuning"]["physicalCritPercent"] += 3 + 2 + 25 * .0345
        # Five Sunder stacks, Faerie Fire and Curse of Recklessness from the pull.
        target["stats"][27] -= 5 * 450 + 505 + 505
    body["targetArmor"] = target["stats"][27]
    return body


def mean(totals, n):
    return {k: v / n for k, v in totals.items()}


def summarize(n, dps, damage, casts, normal, hits, paid, gains, points, ending):
    if abs(sum(damage.values()) / DURATION / n - dps) > .01:
        raise ValueError("Ability totals do not account for overall DPS")
    return dict(dps=dps, casts=mean(casts, n), spellDps=mean(damage, DURATION * n),
                normal={k: v / hits[k] for k, v in normal.items()},
                spent=sum(paid.values()) / n, spending=mean(paid, n),
                energyGains=mean(gains, n), comboPointsSpent=points / n, endingPoints=ending / n)


def wow(result, n, body):
    ap = body["character"]["baseStats"]["values"]["attack-power"]
    cap = 100 + 5 * body["talents"]["ranks"].get("vigor", 0)
    if f"MAP: {ap}.0," not in result["logs"] or f"of {cap} total" not in result["logs"]:
        raise ValueError("Unexpected reference attack power or energy cap")
    player = result["raidMetrics"]["parties"][0]["players"][0]
    damage, casts, normal, hits, paid, gains = (Counter() for _ in range(6))
    for a in player["actions"]:
        t, key = a["targets"][0], a["id"]
        if not t["damage"] and not t["casts"]:
            continue
        name = SWINGS[key["tag"]] if "otherId" in key else ACTIONS[key["spellId"]]
        casts[name] += t["casts"]
        if not t["damage"]:
            continue
        damage[name] += t["damage"]
        # Combine combo-point splits by sample count, keep Mutilate hands separate.
        if name == "mutilate":
            name += "-off" if key["tag"] == 15 else "-main"
        for category in ("0", "4"):
            if category in t["ranges"]:
                r = t["ranges"][category]
                count = r["aggregatorData"]["n"]
                normal[name] += r["avg"] * count
                hits[name] += count
    points = ending = 0
    for r in player["resources"]:
        amount = r["actualGain"]
        if r["type"] == "ResourceTypeComboPoints":
            points += max(0, -amount)
            ending += amount
        elif r["type"] == "ResourceTypeEnergy" and amount:
            key = r["id"]
            if key.get("otherId") == "OtherActionEnergyRegen":
                continue
            name = "refund" if key.get("otherId") == "OtherActionRefund" else ACTIONS[key["spellId"]]
            if amount < 0:
                paid[name] -= amount
            else:
                gains[name] += amount
    # WoWSims nets Shank's 5-energy payment and 25/40-energy return into
    # one resource entry. Its paid cost is constant in these three rotations
    # (Poised is always spent on the opener). Verify that before splitting it.
    if "Spent 5.000 energy from {SpellID: 1329549}" not in result["logs"]:
        raise ValueError("Unexpected Shank payment")
    paid["shank"] = 5 * casts["shank"]
    gains["shank"] += paid["shank"]
    return summarize(n, player["dps"]["avg"], damage, casts, normal, hits, paid, gains, points, ending)


def local(base, body, n):
    damage, casts, normal, hits, paid, gains = (Counter() for _ in range(6))
    points = ending = dps = 0
    for seed in range(SEED, SEED + n):
        body["seed"] = seed
        r = api(base, "api/sim/rogue/run", body)
        dps += r["dps"]
        points += r["run"]["customMetrics"]["rogue-combo-points-spent"]
        ending += r["endingComboPoints"]
        for e in r["run"]["timeline"]:
            key = e["abilityKey"]
            if e["type"] == 4:
                casts[key] += 1
            if e["type"] == 6:
                if key in SWINGS.values() or key == "instant-poison":
                    casts[key] += 1
                if key == "death-mark-damage":
                    key = "death-mark"
                if e["amount"] > 0:
                    damage[key] += e["amount"]
                    if key == "mutilate":
                        key += "-off" if e["weaponHandKey"] == "off-hand" else "-main"
                    if e["resultKey"] == "hit":
                        normal[key] += e["amount"]
                        hits[key] += 1
            if e["resourceKey"] == "energy":
                if e["amount"] < 0:
                    paid[key] -= e["amount"]
                elif e["amount"] > 0:
                    gains["refund" if key and key.endswith("-refund") else key] += e["amount"]
    return summarize(n, dps / n, damage, casts, normal, hits, paid, gains, points, ending)


def compare(options, spec, supported, swords=False):
    config = parse(options.cli, ROOT / f"rogue-raid-{spec}.siml")
    body = profile(options.api, spec, config, supported, swords)
    n = options.iterations
    ref = wow(reference(options.cli, config, n), n, body)
    sim = local(options.api, body, n)
    if n >= 100 and any(ref[k].keys() != sim[k].keys() for k in ("casts", "spellDps", "spending")):
        raise ValueError(("Different abilities executed", ref, sim))
    return dict(spec=spec, supported=supported, swords=swords, iterations=n, reference=ref,
                warcraftSim=sim, gap=100 * (sim["dps"] / ref["dps"] - 1))


if __name__ == "__main__":
    options = args()
    with ProcessPoolExecutor(max_workers=3) as pool:
        cases = [pool.submit(compare, options, spec, supported) for supported in (False, True) for spec in SPECS]
        cases.append(pool.submit(compare, options, "combat", True, True))
        for case in cases:
            print(json.dumps(case.result()), flush=True)
