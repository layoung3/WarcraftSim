"""Replay an aggregate 99th-percentile Shadow comparison without Warcraft Logs access."""
import argparse
from collections import Counter
import json
from statistics import mean, stdev
from urllib.request import Request, urlopen

# Ancient of Decay, C9avxGN8DpLcRtTk fight 6 source 21, partition 1, 20-player.
DURATION = 179.318
LOG_DPS = 802.33440033906
CASTS = {"shadow-word-pain": 7, "devouring-plague": 7, "mind-blast": 21,
         "mind-flay": 36, "shadow-word-death": 9, "vampiric-embrace": 1}
DAMAGE = {"shadow-word-pain": 28796, "devouring-plague": 17099, "mind-blast": 27109,
          "mind-flay": 59687, "shadow-word-death": 9976, "touch-of-the-grave": 1206}


def benchmark(base, count):
    url = base.rstrip("/") + "/api/sim/shadow-priest"
    with urlopen(url + "/defaults", timeout=15) as response:
        setup = json.load(response)
    if "useShadowWordDeathOnCooldown" not in setup:
        raise RuntimeError("Rebuild the API with Shadow application support.")
    # Pull stats plus a time-weighted Spellblasting Potion contribution.
    setup["statAssumptions"]["spiritManaRegenerationPerSecondPerPoint"] = .075  # Original baseline
    setup.update(durationSeconds=DURATION, priestMaximumHealth=5027, maintainCurseOfElements=True,
                 manaRegenerationWhileCastingFraction=0.15)
    setup["character"]["baseStats"]["values"] = {
        "intellect": 347, "spirit": 224, "spell-power": 730 + 47 * (30.011 + 29.998) / DURATION,
        "critical-strike-rating": 28, "spell-hit-percent": 11,
        "mp5": 5 * (89 * 10 + 46 * 59 + 35 * 36) / DURATION}
    print(f"99th percentile {LOG_DPS:.2f} DPS, casts {CASTS}, damage {DAMAGE}")
    for name, death, embrace in [("Execute only", False, True), ("On cooldown", True, False)]:
        dps, casts, damage = [], Counter(), Counter()
        for seed in range(1, count + 1):
            setup.update(seed=seed, useShadowWordDeathOnCooldown=death, useVampiricEmbrace=embrace)
            request = Request(url + "/run", json.dumps(setup).encode(), {"Content-Type": "application/json"})
            with urlopen(request, timeout=20) as response:
                result = json.load(response)
            assert result["maximumMana"] == 6301 and not result["priestDied"] and result["bossEndingHealthPercent"] > 0
            dps.append(result["dps"])
            casts.update(e["abilityKey"] for e in result["run"]["timeline"] if e["type"] == 3)
            damage.update(result["damageByAbility"])
        print(f"{name}: {mean(dps):.2f} DPS ({(mean(dps)/LOG_DPS-1)*100:+.2f}%), SD {stdev(dps):.2f}")
        for key in CASTS:
            print(f"  {key}: {casts[key]/count:.2f} starts, {damage[key]/count:.0f} damage")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("base", help="Local API URL")
    parser.add_argument("--count", type=int, default=100)
    args = parser.parse_args()
    if args.count < 2:
        parser.error("--count must be at least 2")
    benchmark(args.base, args.count)
