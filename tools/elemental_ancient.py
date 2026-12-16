"""Offline 99th-percentile Elemental checks against a local API. No WCL calls."""
import argparse
from dataclasses import dataclass
import json
import statistics
from urllib.request import Request, urlopen


@dataclass(frozen=True)
class Fight:
    name: str
    dps: float
    seconds: float
    mana: int
    spirit: int
    spell_power: float
    visible_mana: int
    convection: int
    strikes: int
    shock_focus: bool = False
    targets: int = 1


# Cast-weighted SP and observed mana gains. See docs/audits/Forever-Shaman-tuning.md.
FIGHTS = (
    Fight("Ancient", 753.724318, 169.964, 5995, 227,
          (721*49 + 768*30)/79 + 105*169.27/169.964, 3847, 5, 5, True),
    Fight("Gharalis", 748.076584, 192.626, 6445, 202,
          (691*70 + 738*14 + 756*12)/96, 4313, 3, 5),
    Fight("Amethrax", 753.417917, 209.338, 5620, 186,
          (660*69 + 707*32 + 772*9 + 725*5)/115, 6558, 3, 4),
    # Static target-count bounds for a fight with variable cleave.
    Fight("Gloomlurker", 959.33509, 169.286, 4585, 225, 632, 6553, 4, 4),
    Fight("Gloomlurker", 959.33509, 169.286, 4585, 225, 632, 6553, 4, 4, targets=3),
)


# Intervals >= 1.5 s from completion (or the end of an instant's GCD)
# to the next offensive start. They include utility, movement and idle time.
# These block new rotation actions, never damage events or ongoing hardcasts.
PAUSES = {
    "Ancient": [(12.124, 18.605), (20.573, 22.118), (31.450, 39.028), (52.8, 56.82),
                (86.739, 90.05), (117.661, 119.518), (141.923, 147.971)],
    "Gharalis": [(0, 1.618), (17.655, 21.387), (72.017, 81.456), (108, 113.56),
                 (116.061, 119.012), (154.061, 156.351), (164.398, 171.029)],
    "Amethrax": [(0, 2.448), (41.73, 43.907), (190.79, 192.409)],
    "Gloomlurker": [(0, 6.525), (34.158, 36.15), (49.572, 52.419), (57.375, 60.67),
                    (76.896, 79.55), (89.082, 91.993), (93.493, 97.241), (103.217, 105.873),
                    (123.232, 124.805), (142.333, 146.596), (154.019, 156.656)],
}


# Median net regen/s from 1.85–2.10 s R10 Bolt intervals after adding back
# discounted costs and removing discrete returns, less 3/3 Mindfulness.
# Optional sensitivity only. The source of this residual is unconfirmed.
RESIDUAL_MP5 = {"Ancient": 24.9, "Gharalis": 9.3, "Amethrax": 24.3, "Gloomlurker": 35.6}


def run(base, fight, seed, pauses=False, bolt_filler=False, observed_regen=False):
    stats = {"intellect": 20 + (fight.mana - 1376)/15, "spell-power": fight.spell_power,
             "spirit": fight.spirit, "mp5": fight.visible_mana * 5 / fight.seconds}
    if observed_regen:
        stats["mp5"] += RESIDUAL_MP5[fight.name]
    ranks = {"convection": fight.convection, "concussion": 5, "elemental-alacrity": 3,
             "call-of-flame": 3, "elemental-focus": 1, "lightning-overload": 3,
             "elemental-fury": 5, "call-of-thunder": 1, "elemental-mastery": 1,
             "thundering-strikes": fight.strikes, "shamanistic-focus": int(fight.shock_focus),
             "mindfulness": 3, "tidal-focus": 5}
    equipment = {"items": []}
    if fight.name != "Gloomlurker":
        equipment["items"].append(dict(slotKey="relic", itemKey="23199", name="Totem of the Storm"))
    request = dict(seed=seed, durationSeconds=fight.seconds, captureTimeline=True,
                   talents=dict(elementalPointsSpent=37 if fight.shock_focus else 31,
                                enhancementPointsSpent=6 if fight.shock_focus else fight.strikes,
                                restorationPointsSpent=8, ranks=ranks),
                   targetMaximumHealth=1000000, baseSpellHitPercent=94, spellCritPercent=10,
                   useLavaBurst=False, useManaSpringTotem=False, majorManaPotionCharges=0,
                   targetCount=fight.targets, useFireNova=fight.name == "Gloomlurker",
                   useSpiritManaRegen=True, maintainCurseOfElements=True, flameShockPolicy="always",
                   character=dict(classKey="shaman", specializationKey="elemental",
                                  level=60, equipment=equipment, rulesetKey="wow-forever", baseStats=dict(values=stats)),
                   tuning=dict(flameShockDirectDamage=253.5, flameShockTickDamage=64, flameShockMana=345))
    if pauses:
        request["rotationPauses"] = [dict(start=a, end=b) for a, b in PAUSES[fight.name]]
    if bolt_filler and fight.name in ("Gharalis", "Amethrax"):
        request["useChainLightning"] = False
    url = base.rstrip("/") + "/api/sim/elemental-shaman/run"
    with urlopen(Request(url, json.dumps(request).encode(), {"Content-Type": "application/json"})) as response:
        sim = json.load(response)
    events = sim["run"]["timeline"]
    result = {"dps": sim["dps"], "mana": sim["endingMana"], "gapPercent": 100 * (sim["dps"] / fight.dps - 1)}
    for key in ("lightning-bolt", "chain-lightning", "flame-shock", "elemental-mastery", "fire-nova"):
        result[key] = sum(e["type"] == 4 and e["abilityKey"] == key for e in events)
    return result


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("base")
    parser.add_argument("--pauses", action="store_true", help="Apply observed pauses of at least 1.5 seconds")
    parser.add_argument("--bolt-filler", action="store_true", help="Skip Chain on Bolt-heavy Gharalis and Amethrax")
    parser.add_argument("--observed-regen", action="store_true", help="Include inferred passive MP5")
    args = parser.parse_args()
    for fight in FIGHTS:
        results = [run(args.base, fight, seed, args.pauses, args.bolt_filler, args.observed_regen) for seed in range(1, 51)]
        print(fight.name, fight.targets, {k: round(statistics.mean(r[k] for r in results), 2)
                                         for k in results[0]})
