"""Run a resumable all-boss refresh, invoking the local publisher at quota boundaries."""
import argparse
import fcntl
import json
import os
from pathlib import Path
import subprocess
import time
from urllib.error import URLError

import collect
from spec_leads import scan
from wcl import client


def newest(cache):
    return max((p.stat().st_mtime_ns for d in ('full', 'partial')
                for p in (cache / d).glob('*.json')), default=0)


def run(cache, end, publisher):
    state = cache / f'progress-{end}.json'
    previous = json.loads(state.read_text()) if state.exists() else {}
    published = previous.get('published', 0)
    attempts = previous.get('retries', 0)
    while True:
        delay = 0
        finished = False
        depth = min(20, previous.get("depth", 0) + 1)
        priority = previous.get("early_passes", 0) > 0
        try:
            query = collect.resilient(client(), False)
            if priority:
                from early import discover_dates
                # Give the discovery budget to date listings for this pass.
                depth = max(1, previous.get("depth", 0))
                discover_dates(query, cache)
                boards_done = False
            else:
                # Finish the fixed guild list in small batches alongside normal discovery.
                if (cache / 'early-guilds.json').exists() and not previous.get('guilds_done'):
                    from early import discover_dates
                    previous['guilds_done'] = discover_dates(query, cache, budget=8)
                boards_done = scan(cache, end, query, 20, budget=32)
                if previous.get('guilds_done') is False:
                    boards_done = False
            failures = collect.download(query, cache, end, False, pages=depth,
                                        spec_boards=True, early_priority=priority)
            previous['depth'] = depth
            if boards_done and depth == 20:
                collect.save(cache / 'unavailable.json', failures)
                if failures and attempts < 2:
                    attempts += 1
                    delay = 3600
                else:
                    print(len(failures), 'reports unavailable after retries', flush=True)
                    finished = True
        except collect.Quota as error:
            delay = max(60, int(error.args[0]))
            # Advance fight discovery only after reaching the report queue.
            if (cache / 'leaderboards' / f'{end}-3337-{depth}.json').exists():
                previous['depth'] = depth
        except (TimeoutError, URLError, ConnectionError) as error:
            print('Network error', type(error).__name__, flush=True)
            delay = 300
        resume = time.time() + delay
        stamp = newest(cache)
        if stamp > published:
            subprocess.run([str(publisher), str(end)], check=True)
            published = stamp
            if priority:
                previous["early_passes"] -= 1
        previous.update(published=published, retries=attempts, finished=finished, resume=resume)
        collect.save(state, previous)
        if finished:
            return
        print('Resume in', delay, 'seconds', flush=True)
        time.sleep(max(0, resume-time.time()))


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('cache', type=Path)
    parser.add_argument('--end', type=int, required=True)
    parser.add_argument('--early-passes', type=int, help='prioritize Dec 10–15 for this many changed passes')
    parser.add_argument('--publisher', type=Path, required=True)
    args = parser.parse_args()
    cache = args.cache.resolve()
    if cache.is_relative_to(collect.ROOT) or not collect.POST_START < args.end <= time.time()*1000:
        parser.error('Use a private cache outside the checkout and a valid cutoff')
    os.umask(0o077)
    for d in ('full', 'partial'):
        (cache / d).mkdir(parents=True, exist_ok=True)
    with (cache / 'refresh.lock').open('w') as lock:
        fcntl.flock(lock, fcntl.LOCK_EX | fcntl.LOCK_NB)
        if args.early_passes is not None:
            state = cache / f'progress-{args.end}.json'
            previous = json.loads(state.read_text()) if state.exists() else {}
            previous['early_passes'] = max(0, args.early_passes)
            collect.save(state, previous)
        run(cache, args.end, args.publisher.resolve())
