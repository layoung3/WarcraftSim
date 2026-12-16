"""Compare 95+ Shadow snapshots with single-target runs of the same duration."""
import argparse
from collections import Counter
from dataclasses import dataclass
import json
from statistics import mean, stdev
from urllib.request import Request, urlopen

SPELLS = ("shadow-word-pain", "devouring-plague", "mind-blast", "mind-flay",
          "shadow-word-death", "vampiric-embrace")


@dataclass(frozen=True)
class Kill:
    name: str
    report: str
    fight: int
    source: int
    rank: float
    seconds: float
    dps: float
    mana: int
    health: int
    intellect: int
    spirit: int
    crit_rating: int
    power: int
    potion_seconds: float
    mana_returns: int
    inner_focus: bool
    casts: tuple
    damage: tuple
    other_damage: int = 0


# Positive resource changes received by the priest. Keep the individual
# contributions visible so a new snapshot need not estimate support from DPS.
KILLS = (
    Kill("Ancient of Decay", "C9avxGN8DpLcRtTk", 6, 21, 99, 179.318, 802.334400339,
         6301, 5027, 347, 224, 28, 730, 60.009,
         89*10 + 46*59 + 35*36, False,
         (7, 7, 21, 36, 9, 1), (28796, 17099, 27109, 59687, 9976, 0), 1206),
    Kill("Old Gloomlurker", "QFZDK1VAGzWCBxgr", 6, 42, 99, 139.201, 872.817005625,
         6136, 5327, 336, 240, 28, 746, 30.0,
         31*13 + 28*12 + 27*36 + 22*59 + 4*290, True,
         (14, 6, 16, 19, 7, 4), (41037, 13883, 21352, 34129, 10882, 0), 214),
    Kill("Gharalis the Abyssal", "4Pj2XmwBGhfH1Wc6", 35, 14, 99, 221.017, 792.196980323,
         6421, 5777, 355, 278, 14, 738, 0,
         91*10 + 44*36 + 34*59 + 7*200 + 6*290 + 176 + 200, False,
         (9, 8, 19, 39, 11, 6), (31787, 19083, 30575, 74932, 18712, 0)),
    Kill("Amethrax", "xkHtX2Pq16VY8Lcw", 3, 5, 99, 175.396, 807.390134325,
         4966, 4957, 258, 240, 21, 733, 60.02,
         35*36 + 27*59, True,
         (7, 7, 19, 32, 9, 1), (27097, 16384, 24716, 60646, 11183, 0), 1587),
)


def measure(url, row, seeds, embrace, meditation=True):
    if not 95 <= row.rank <= 100 or abs(row.dps*row.seconds - sum(row.damage) - row.other_damage) > 0.5:
        raise ValueError(f"Unverified rank or inconsistent damage for {row.name}")
    with urlopen(url + "/defaults", timeout=15) as response:
        setup = json.load(response)
    if "useShadowWordDeathOnCooldown" not in setup:
        raise RuntimeError("Rebuild the API with Shadow application support.")
    setup.update(durationSeconds=row.seconds, targetMaximumHealth=2_000_000,
                 priestMaximumHealth=row.health, maintainCurseOfElements=True,
                 manaRegenerationWhileCastingFraction=0 if meditation else 0.15, useVampiricEmbrace=embrace,
                 useInnerFocus=row.inner_focus, useShadowWordDeathOnCooldown=True)
    setup["talents"].update(disciplinePointsSpent=15, shadowPointsSpent=36)
    if meditation:
        setup["talents"]["ranks"]["meditation"] = 3
    else:
        setup["statAssumptions"]["spiritManaRegenerationPerSecondPerPoint"] = .075
    if row.inner_focus:
        setup["talents"]["ranks"]["inner-focus"] = 1
    setup["character"]["baseStats"]["values"] = {
        "intellect": row.intellect, "spirit": row.spirit,
        "spell-power": row.power + 47 * row.potion_seconds / row.seconds,
        "critical-strike-rating": row.crit_rating, "spell-hit-percent": 11,
        "mp5": 5 * row.mana_returns / row.seconds}
    dps, mana, casts, damage = [], [], Counter(), Counter()
    for seed in range(1, seeds + 1):
        setup["seed"] = seed
        request = Request(url + "/run", json.dumps(setup).encode(), {"Content-Type": "application/json"})
        with urlopen(request, timeout=20) as response:
            result = json.load(response)
        if result["maximumMana"] != row.mana or result["priestDied"] or result["bossEndingHealthPercent"] <= 0:
            raise RuntimeError(f"Invalid resource or survival assumptions for {row.name}, seed {seed}")
        if meditation and result["run"]["customMetrics"]["priest-casting-regen-fraction"] != .5:
            raise RuntimeError("Expected rank three Meditation.")
        dps.append(result["dps"])
        mana.append(result["endingMana"])
        casts.update(e["abilityKey"] for e in result["run"]["timeline"] if e["type"] == 3)
        damage.update(result["damageByAbility"])
    print(f"{row.name} {row.report}/{row.fight}/{row.source} P{row.rank} {row.dps:.2f} DPS, "
          f"Meditation {meditation}, Embrace {embrace}, mean {mean(dps):.2f} ({(mean(dps)/row.dps-1)*100:+.2f}%), "
          f"SD {stdev(dps):.2f}, ending mana {mean(mana):.0f}")
    for spell, count, total in zip(SPELLS, row.casts, row.damage, strict=True):
        print(f"  {spell}: log {count} casts / {total} damage, "
              f"sim {casts[spell]/seeds:.2f} starts / {damage[spell]/seeds:.0f} damage")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("base", help="Local API URL")
    parser.add_argument("--seeds", type=int, default=100)
    args = parser.parse_args()
    if args.seeds < 2:
        parser.error("At least two seeds required.")
    for kill in KILLS:
        measure(args.base.rstrip("/") + "/api/sim/shadow-priest", kill, args.seeds, True, False)
        for maintain in (True, False):
            measure(args.base.rstrip("/") + "/api/sim/shadow-priest", kill, args.seeds, maintain)
