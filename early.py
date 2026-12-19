"""Supplement the sparse December 10–15 UTC sample without filtering on DPS."""
from collections import defaultdict
from itertools import zip_longest
import json
import random

from collect import DAY, PRE_START, BOSSES, save, valid

STOP = PRE_START + 6 * DAY


def guilds(cache):
    """Use guilds from actual report rankings, including partial raids."""
    path = cache / 'early-guilds.json'
    if not path.exists():
        groups = set()
        for source in (cache / 'full').glob('*.json'):
            for row in json.loads(source.read_text())['rankings']['data']:
                guild = (row.get('guild') or {}).get('id')
                if row['kill'] and row['encounter']['id'] in BOSSES and isinstance(guild, int) and guild > 0:
                    groups.add(guild)
        ordered = sorted(groups)
        random.Random(PRE_START).shuffle(ordered)
        save(path, ordered)
    return json.loads(path.read_text())


def discover_dates(query, cache, budget=32):
    """Page public reports by guild and zone. Overlap UTC boundaries on both sides."""
    directory = cache / 'early-listings'
    directory.mkdir(exist_ok=True)
    sources = [('zoneID', 3002), ('zoneID', 3003)] + [('guildID', g) for g in guilds(cache)]
    for kind, key in sources:
        path = directory / f'{kind}-{key}.json'
        state = json.loads(path.read_text()) if path.exists() else dict(page=1, codes={})
        while state['page']:
            if budget <= 0:
                return False
            budget -= 1
            fields = f"""reportData {{ reports({kind}:{key},startTime:{PRE_START-DAY},
                endTime:{STOP+DAY},limit:100,page:{state['page']}) {{
                data {{ code startTime endTime zone {{ id }} }} has_more_pages }} }}"""
            try:
                listing = query(fields)['reportData']['reports']
            except ValueError:
                print('Listing unavailable for', kind, flush=True)
                save(path, dict(state, page=0, unavailable=True))
                break
            if not listing:
                save(path, dict(state, page=0, unavailable=True))
                break
            for r in listing['data']:
                zone = (r.get('zone') or {}).get('id')
                if kind == 'guildID' and zone not in (3002, 3003, None):
                    continue
                if valid(r['code']) and r['startTime'] < STOP and r['endTime'] > PRE_START:
                    state['codes'][r['code']] = max(PRE_START, r['startTime'])
            state['page'] = state['page']+1 if listing['has_more_pages'] else 0
            save(path, state)
    return True


def dates(cache):
    leads = {}
    for path in sorted((cache / 'early-listings').glob('*.json')):
        leads.update(json.loads(path.read_text())['codes'])
    return leads


def prioritize(cache, end, wanted, direct):
    """Alternate dates. Prefer independent leads within each date, retaining the rest."""
    leads = {}
    for path in sorted((cache / 'leaderboards').glob(f'{end}-*.json')):
        for row in json.loads(path.read_text())['rankings']:
            code = row['report']['code']
            if code in wanted and PRE_START <= row['startTime'] < STOP:
                leads[code] = row['startTime']
    for path in (cache / 'partial').glob('*.json'):
        if path.stem in wanted:
            report = json.loads(path.read_text())
            for f in report['fights']:
                start = report['startTime'] + f['startTime']
                if f['kill'] and f['encounterID'] in BOSSES and PRE_START <= start < STOP:
                    leads[path.stem] = start
    leads.update(direct)
    days = defaultdict(list)
    for code, t in leads.items():
        if code in wanted and not (cache / 'full' / (code + '.json')).exists():
            days[(t-PRE_START)//DAY].append(code)
    for codes in days.values():
        codes.sort(key=lambda code: (code not in direct, code))
    print('Dec 10-15 pending by day:', [len(days[i]) for i in range(6)], flush=True)
    priority = {code: wanted[code] for group in zip_longest(*(days[i] for i in range(6)))
                for code in group if code}
    return priority | wanted
