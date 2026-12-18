"""Discover additional report references uniformly across the DPS specializations."""
import argparse
from collections import Counter
import json
from pathlib import Path
import time

from collect import PRE_START, PRE_END, POST_START, ROOT, REPORT, TAG, BOSSES, resilient, save, valid
from wcl import client


def scan(cache, end, query):
    directory = cache / 'spec-boards' / str(end)
    directory.mkdir(mode=0o700, parents=True, exist_ok=True)
    rows = json.loads(REPORT.read_text().split(TAG)[1].split('</script>')[0])
    specs = sorted({(r[2], r[1]) for r in rows})
    assert len(specs) == 20
    counts = Counter()
    for boss in sorted(BOSSES):
        for cls, spec in specs:
            path = directory / f'{boss}-{cls}-{spec}.json'
            if not path.exists():
                field = f'characterRankings(className:"{cls}",specName:"{spec}",metric:dps,page:1)'
                board = query(f'worldData{{encounter(id:{boss}){{{field}}}}}')['worldData']['encounter']['characterRankings']
                if 'rankings' not in board:
                    raise ValueError(f'No leaderboard for {boss} {cls} {spec}')
                leads = set()
                for row in board['rankings']:
                    if row['class'] != cls or row['spec'].replace(' ', '') != spec:
                        raise ValueError(f'Unexpected specialization for {boss} {cls} {spec}')
                    start = row['startTime']
                    stop = start + row['duration']
                    code = row['report']['code']
                    if valid(code) and (PRE_START <= start < stop < PRE_END or POST_START <= start < stop < end):
                        leads.add((code, row['report']['fightID']))
                save(path, sorted(leads))
            counts.update({pair[0] for pair in json.loads(path.read_text())})
        print(boss, len(counts), 'cumulative distinct reports', flush=True)
    save(directory / 'reports.json', [code for code, _ in counts.most_common()])


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('cache', type=Path)
    parser.add_argument('--end', type=int, required=True)
    args = parser.parse_args()
    if args.cache.resolve().is_relative_to(ROOT) or not POST_START < args.end <= time.time()*1000:
        parser.error('Use a private cache outside the checkout and a valid snapshot end')
    scan(args.cache, args.end, resilient(client(), True))
