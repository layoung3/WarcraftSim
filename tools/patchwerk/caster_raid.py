"""Paired 51-point caster checks with offensive cooldowns and resource recovery."""
import json
from concurrent.futures import ProcessPoolExecutor

import mage
import paired
import warlock


def compare(opts, spec, mp5):
    if spec in ("arcane", "fire", "frost"):
        return mage.run(opts, spec, mp5, False, raid=True)
    return warlock.measure(opts, spec, mp5, raid=True)


if __name__ == "__main__":
    opts = paired.args()
    specs = ("arcane", "fire", "frost", "affliction", "demonology", "destruction")
    with ProcessPoolExecutor(max_workers=2) as pool:
        jobs = [pool.submit(compare, opts, spec, mp5) for mp5 in (100, 600) for spec in specs]
        for job in jobs:
            print(json.dumps(job.result()), flush=True)
