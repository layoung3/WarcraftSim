"""Offline 99th-percentile Elemental checks against a local API. No WCL calls."""
from dataclasses import dataclass
import json
import statistics
import sys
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


def run(base, fight, seed):
    stats = {"intellect": 20 + (fight.mana - 1376)/15, "spell-power": fight.spell_power,
             "spirit": fight.spirit, "mp5": fight.visible_mana * 5 / fight.seconds}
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
    url = base.rstrip("/") + "/api/sim/elemental-shaman/run"
    with urlopen(Request(url, json.dumps(request).encode(), {"Content-Type": "application/json"})) as response:
        sim = json.load(response)
    events = sim["run"]["timeline"]
    result = {"dps": sim["dps"], "mana": sim["endingMana"], "gapPercent": 100 * (sim["dps"] / fight.dps - 1)}
    for key in ("lightning-bolt", "chain-lightning", "flame-shock", "elemental-mastery", "fire-nova"):
        result[key] = sum(e["type"] == 4 and e["abilityKey"] == key for e in events)
    return result


if __name__ == "__main__":
    for fight in FIGHTS:
        results = [run(sys.argv[1], fight, seed) for seed in range(1, 51)]
        print(fight.name, fight.targets, {k: round(statistics.mean(r[k] for r in results), 2)
                                         for k in results[0]})
