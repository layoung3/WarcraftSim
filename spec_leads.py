"""Discover additional report references uniformly across the DPS specializations."""
import argparse
from collections import Counter
import json
from pathlib import Path
import time

from collect import PRE_START, PRE_END, POST_START, ROOT, REPORT, TAG, BOSSES, resilient, save, valid
from wcl import client


def scan(cache, end, query, depth=1, budget=None):
    """Checkpoint each page. Use a bounded share of a pass for discovery."""
    directory = cache / 'spec-boards' / str(end)
    directory.mkdir(mode=0o700, parents=True, exist_ok=True)
    rows = json.loads(REPORT.read_text().split(TAG)[1].split('</script>')[0])
    specs = sorted({(r[2], r[1]) for r in rows})
    assert len(specs) == 20
    counts = Counter()
    finished = set()
    total = len(BOSSES) * len(specs)
    for page in range(1, depth + 1):
        for boss in sorted(BOSSES):
            for cls, spec in specs:
                key = f'{boss}-{cls}-{spec}'
                if key in finished:
                    continue
                path = directory / f'{key}-{page}.json'
                if not path.exists():
                    if budget == 0:
                        save(directory / 'reports.json', list(dict(counts.most_common())))
                        return False
                    field = f'characterRankings(className:"{cls}",specName:"{spec}",metric:dps,page:{page})'
                    board = query(f'worldData{{encounter(id:{boss}){{{field}}}}}')['worldData']['encounter']['characterRankings']
                    if 'rankings' not in board:
                        raise ValueError(f'No leaderboard for {key} page {page}')
                    leads = set()
                    for row in board['rankings']:
                        if row['class'] != cls or row['spec'].replace(' ', '') != spec:
                            raise ValueError(f'Unexpected specialization for {key}')
                        start = row['startTime']
                        stop = start + row['duration']
                        code = row['report']['code']
                        if valid(code) and (PRE_START <= start < stop < PRE_END or POST_START <= start < stop < end):
                            leads.add(code)
                    save(path, dict(codes=sorted(leads), more=board['hasMorePages']))
                    if budget is not None:
                        budget -= 1
                item = json.loads(path.read_text())
                counts.update(item['codes'])
                if not item['more']:
                    finished.add(key)
        save(directory / 'reports.json', list(dict(counts.most_common())))
        print('Spec depth', page, len(counts), 'reports,', total-len(finished), 'lists with more pages', flush=True)
        if len(finished) == total:
            break
    return True


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('cache', type=Path)
    parser.add_argument('--end', type=int, required=True)
    args = parser.parse_args()
    if args.cache.resolve().is_relative_to(ROOT) or not POST_START < args.end <= time.time()*1000:
        parser.error('Use a private cache outside the checkout and a valid snapshot end')
    scan(args.cache, args.end, resilient(client(), True))
