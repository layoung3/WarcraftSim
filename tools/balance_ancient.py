"""Compare the direct Balance build with Ancient of Decay vQ26kbGZcRVp7jNK/7/20."""
import argparse
import json
import statistics
from collections import Counter
from urllib.request import Request, urlopen


def measure(base_url, seeds=40):
    endpoint = base_url.rstrip("/") + "/api/sim/balance-druid/"
    with urlopen(endpoint + "defaults?build71427=true", timeout=30) as response:
        request = json.load(response)
    seconds = 202.622
    request.update(durationSeconds=seconds, targetMaximumHealth=2000000, baseSpellHitPercent=92,
                   spellCritPercent=15, majorManaPotionCharges=0, captureTimeline=True)
    # Approximate time-weighted spell power, 6,154 mana, flat support from
    # Judgement of Wisdom and Nature's Bounty. See the audit for assumptions.
    character = request["character"]
    character["baseStats"]["values"].update({
        "spell-power": 727 + 47 * (29.732 + 30.008) / seconds,
        "intellect": 20 + (6154 - 1376) / 15,
        "mp5": 20 + (45 * 59 + 7 * 200) * 5 / seconds,
    })
    request["tuning"].update(starfireDamage=477.4, manaRegenPerSecond=30, starfireMana=315)
    character["equipment"]["items"] = [
        dict(slotKey="ranged", itemId=272430, itemKey="swarming-idol", name="Swarming Idol")
    ]
    dps, procs, casts = [], [], Counter()
    for seed in range(134001, 134001 + seeds):
        request["seed"] = seed
        query = Request(endpoint + "run", json.dumps(request).encode(), {"Content-Type": "application/json"})
        with urlopen(query, timeout=30) as response:
            result = json.load(response)
        dps.append(result["dps"])
        procs.append(result["omenProcs"])
        casts.update(e["abilityKey"] for e in result["run"]["timeline"] if e["type"] == 4)
    mean = statistics.mean(dps)
    return dict(report="vQ26kbGZcRVp7jNK", fight=7, source=20, rankPercent=99, seeds=seeds,
                logDps=816.75731164434, meanDps=mean, deltaPercent=100 * (mean / 816.75731164434 - 1),
                meanOmen=statistics.mean(procs), meanCasts={k: v / seeds for k, v in casts.items()})


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("base_url")
    print(json.dumps(measure(parser.parse_args().base_url), indent=2))
