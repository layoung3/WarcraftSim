"""Offline WCL reference against the local Elemental API. No WCL credentials needed."""
import json
import statistics
import sys
from urllib.request import Request, urlopen

# Dc3WbwNZ2L4mCpQ9 fight 21, actor 4, rankPercent 99. See Forever-Shaman-tuning.md.
DPS = 753.724318
SECONDS = 169.964
SP = (721 * 49 + 768 * 30) / 79


def run(base, mp5, seed):
    # Historical route converts Intellect to mana and includes 2/5 Ancestral Knowledge.
    stats = {"intellect": (20 + (5995 - 1376) / 15) / 1.04, "spell-power": SP, "mp5": mp5}
    request = dict(seed=seed, durationSeconds=SECONDS, captureTimeline=True,
                   targetMaximumHealth=1000000, baseSpellHitPercent=94, spellCritPercent=15,
                   useLavaBurst=False, useManaSpringTotem=False, majorManaPotionCharges=0,
                   flameShockPolicy="always", character=dict(classKey="shaman", specializationKey="elemental",
                   level=60, rulesetKey="wow-forever", baseStats=dict(values=stats)),
                   tuning=dict(flameShockDirectDamage=253.5, flameShockTickDamage=64, flameShockMana=345,
                               manaRegenPerSecond=0))
    url = base.rstrip("/") + "/api/sim/elemental-shaman/run"
    with urlopen(Request(url, json.dumps(request).encode(), {"Content-Type": "application/json"})) as response:
        sim = json.load(response)
    events = sim["run"]["timeline"]
    result = {"dps": sim["dps"], "gapPercent": 100 * (sim["dps"] / DPS - 1)}
    for key in ("lightning-bolt", "chain-lightning", "flame-shock", "elemental-mastery"):
        result[key] = sum(e["type"] == 4 and e["abilityKey"] == key for e in events)
    return result


if __name__ == "__main__":
    # Visible raid returns and separately a sensitivity bound from nominal logged costs.
    for mp5 in (5 * (1166 + 734 + 1947) / SECONDS, 5 * (18546 - 450 - (5995 - 4960)) / 167.103):
        results = [run(sys.argv[1], mp5, seed) for seed in range(1, 51)]
        print(round(mp5, 2), {k: round(statistics.mean(r[k] for r in results), 2) for k in results[0]})
