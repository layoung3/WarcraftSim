"""Replay pre-Dec 15 Chillhowl melee snapshots with the local WarcraftSim API.

Input directory holds <Spec>.json with reportStart (epoch ms), fight, player,
sourceID, info (combatantinfo), abilities (masterData) and events (resources).
No network lookups other than the specified simulation API.
"""
import argparse
from collections import Counter, defaultdict
from datetime import datetime, timezone
import json
from pathlib import Path
import re
from statistics import mean, pstdev
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'patchwerk'))
from paired import api
from warrior import profile

CLASSES = {'Arms': 'warrior', 'Fury': 'warrior', 'Combat': 'rogue',
           'Assassination': 'rogue', 'Subtlety': 'rogue'}
WEAPONS = {1: 'axe', 2: 'dagger', 3: 'fist', 4: 'mace', 6: 'polearm', 8: 'staff', 9: 'sword'}
CUTOFF = datetime(2026, 12, 15, tzinfo=timezone.utc).timestamp() * 1000
# Provisional WCL talent entry -> WoWSims definition crosswalk. Original
# entries are contiguous. Later additions are mapped individually.
NEW_ENTRIES = {137214: 141974, 137850: 142604, 141298: 145966, 137864: 142618,
               133482: 138268, 140697: 145370, 141295: 145964, 141297: 145965}
ALIASES = {'deep-wound': 'deep-wounds', 'deadly-poison-iv': 'deadly-poison',
           'instant-poison-vi': 'instant-poison', 'windfury-totem-extra': 'windfury-totem',
           'death-mark-damage': 'death-mark', 'rogue-main-hand': 'melee',
           'rogue-off-hand': 'melee', 'main-hand-auto': 'melee', 'off-hand-auto': 'melee'}


def load(path):
    return json.loads(path.read_text())


def talents(root, cls, info):
    trees = load(root / 'ui/sim/talents/trees' / (cls + '.json'))
    nodes = {t['definitionId']: (t, tree['name'].lower()) for tree in trees for t in tree['talents']}
    ranks, points = {}, Counter()
    for entry in info['talentTree']:
        idx = entry['id']
        definition = idx + 4801 if idx // 1000 == 130 else NEW_ENTRIES[idx]
        node, tree = nodes[definition]
        key = re.sub('([A-Z])', r'-\1', node['fieldName']).lower().replace('twohanded', 'two-handed')
        if not 1 <= entry['rank'] <= node['maxPoints'] or key in ranks:
            raise ValueError(entry)
        ranks[key] = entry['rank']
        points[tree + 'PointsSpent'] += entry['rank']
    if sum(ranks.values()) != 51:
        raise ValueError('Incomplete talent tree')
    return ranks, points


def key(name):
    name = name.lower().replace(' ', '-')
    return ALIASES.get(name, name)


def create(args, spec, snap, items, enchants):
    cls, f, p, info = CLASSES[spec], snap['fight'], snap['player'], snap['info']
    if (not f['kill'] or f['name'] != 'Chillhowl' or p['spec'] != spec or p['rankPercent'] < 95
            or snap['reportStart'] + f['endTime'] >= CUTOFF):
        raise ValueError('Expected a pre-cutoff P95+ Chillhowl kill')
    seconds = (f['endTime'] - f['startTime']) / 1000
    ranks, points = talents(args.wow, cls, info)
    gear = info['gear']
    hit = 0
    hands = []
    for slot, equipped in enumerate(gear):
        if not equipped['id'] or slot in (3, 18):
            continue
        item = items[equipped['id']]
        data = next(v for v in item['scalingOptions'].values() if v['ilvl'] == equipped['itemLevel'])
        hit += data.get('stats', {}).get('17', 0)
        if equipped.get('permanentEnchant'):
            stats = enchants[equipped['permanentEnchant']].get('stats', [])
            if len(stats) > 17:
                hit += stats[17]
        if slot in (15, 16):
            hands.append((WEAPONS[item['weaponType']], item['weaponSpeed'],
                          data['weaponDamageMin'], data['weaponDamageMax']))
    names = {a['gameID']: key(a['name']) for a in snap['abilities']}
    events = [e for e in snap['events'] if e.get('sourceID') == snap['sourceID']]
    casts = [e for e in events if e['type'] == 'cast']
    damage = [e for e in events if e['type'] == 'damage']
    ap = mean(e['attackPower'] for e in casts if e.get('resourceActor') == 1 and 'attackPower' in e)
    armor = mean(e['armor'] for e in damage if e.get('resourceActor') == 2 and 'armor' in e)
    logged = Counter(names[e['abilityGameID']] for e in casts)
    windfury = any(names[e['abilityGameID']] == 'windfury-totem' for e in damage)
    crit = info['critMelee'] / 14 + info['agility'] * (.05 if cls == 'warrior' else .0345)
    if cls == 'warrior':
        dual = len(hands) == 2
        body = profile('dual' if dual else spec.lower(), 1)
        execute = next(e for e in damage if e.get('maxHitPoints') and e['hitPoints'] <= .2 * e['maxHitPoints'])
        rage = next(r['amount'] for e in casts for r in e.get('classResources', []) if r['type'] == 1)
        cooldowns = [dict(abilityKey=names[e['abilityGameID']], mode='at-times',
                          plannedUseSeconds=[(e['timestamp'] - f['startTime']) / 1000])
                     for e in casts if names[e['abilityGameID']] in ('berserking', 'death-wish', 'recklessness')]
        body.update(useRaidRotation=True, race='troll' if logged['berserking'] else 'undead',
                    majorCooldowns=cooldowns, talentMode='tree', talentRanks=ranks,
                    maximumHealth=10000, enableStanceDancing=True, maximumRageForOverpowerDance=25,
                    stanceSwitchGlobalCooldownSeconds=1, rotationMode='automatic', customRotation=[],
                    useSlam=bool(logged['slam']), useRend=bool(logged['rend']), useBloodrage=True,
                    useHeroicStrike=bool(logged['heroic-strike']), heroicStrikeMinimumRage=50,
                    startingStance='battle' if spec == 'Arms' else 'berserker', startingRage=rage / 10,
                    useExecute=True, executePhaseDurationSeconds=(f['endTime'] - execute['timestamp']) / 1000,
                    attackPower=ap, meleeHitPercent=hit / 10, meleeCritPercent=crit - 4.5,
                    meleeHastePercent=info['hasteMelee'] / 10, targetDodgePercent=5.9,
                    windfuryTotemInternalCooldownSeconds=.1)
    else:
        body = api(args.base, f'/api/sim/rogue/defaults?spec={spec.lower()}&raid=true')
        body.update(useProvisionalLevel60Baseline=False, captureTimeline=True,
                    talents=dict(points, ranks=ranks), targetDodgePercent=6.5,
                    useDualWieldAttackTable=True, mainHandPoison='instant', offHandPoison='deadly',
                    poisonChargesPerWeapon=1000, bothWeaponsDaggers=all(w[0] == 'dagger' for w in hands))
        # Match the observed finisher mix. These are inferred priorities, not
        # replayed actions. The engine still enforces resource and timing gates.
        if spec == 'Subtlety':
            body.update(startInStealth=True, customPriority=[
                'garrote', 'shank', 'premeditation', 'death-mark', 'rupture',
                'eviscerate', 'ghostly-strike', 'vanish', 'preparation', 'hemorrhage'])
        elif spec == 'Combat':
            body.update(eviscerateMinimumComboPoints=5, customPriority=[
                'blade-flurry', 'shank', 'slice-and-dice', 'cold-blood', 'eviscerate', 'sinister-strike'])
        else:
            body.update(eviscerateMinimumComboPoints=3)
        body['character']['baseStats']['values'] = {
            'attack-power': ap, 'hit-chance-percent': hit / 10, 'haste-percent': info['hasteMelee'] / 10,
            'spell-hit-chance-percent': hit / 10, 'spell-critical-chance-percent': info['critSpell'] / 14}
        body['tuning'].update(physicalCritPercent=crit - 4.8, mainHandHitPercent=92, offHandHitPercent=92)
    body.update(targetArmor=armor, durationSeconds=seconds, enableWindfuryTotem=windfury)
    for hand, (kind, speed, low, high) in zip(('mainHand', 'offHand'), hands):
        body[hand + 'WeaponType'] = kind
        if cls == 'warrior':
            body[hand + 'SpeedSeconds'] = speed
            body[hand + 'MinimumDamage'] = low
            body[hand + 'MaximumDamage'] = high
        else:
            body['tuning'][hand + 'SpeedSeconds'] = speed
            body['tuning'][hand + 'WeaponDamage'] = (low + high) / 2
    costs, hits, totals = defaultdict(list), defaultdict(list), Counter()
    for e in casts:
        for r in e.get('classResources', []):
            if r.get('cost') and r['type'] == (1 if cls == 'warrior' else 3):
                costs[names[e['abilityGameID']]].append(r['cost'] / (10 if cls == 'warrior' else 1))
    for e in damage:
        k = names[e['abilityGameID']]
        totals[k] += e['amount']
        if e.get('hitType') == 1 and e['amount']:
            hits[k].append(e['amount'])
    return body, logged, hits, costs, totals, (ap, armor, hit, hands)


def compare(args, spec, items, enchants):
    snap = load(args.logs / (spec + '.json'))
    body, logged, hits, costs, totals, matched = create(args, spec, snap, items, enchants)
    n, cls = args.runs, CLASSES[spec]
    dps, sim, normals, paid, damage = [], Counter(), defaultdict(list), defaultdict(list), Counter()
    for seed in range(41001, 41001 + n):
        r = api(args.base, f'/api/sim/{cls}/run', dict(body, seed=seed))
        dps.append(r['meanDps' if cls == 'warrior' else 'dps'])
        run = r['batch']['representativeRun'] if cls == 'warrior' else r['run']
        for e in run['timeline']:
            k = key(e['abilityKey'] or '')
            if e['type'] == 4 and k not in ('heroic-strike', 'melee'):
                sim[k] += 1
            if e['type'] == 6:
                if k in ('heroic-strike', 'melee'):
                    sim[k] += 1
                damage[k] += e['amount']
                if e['resultKey'] == 'hit' and e['amount'] > 0:
                    normals[k].append(e['amount'])
            if e['resourceKey'] in ('energy', 'rage') and e['amount'] < 0:
                paid[k].append(-e['amount'])
    duration = body['durationSeconds']
    print(spec, duration, 'WCL', snap['player']['amount'], 'sim', round(mean(dps), 2), "SD", round(pstdev(dps), 2), "inputs", matched)
    print("Logged nominal cost", sum(map(sum, costs.values())), "sim debits", round(sum(map(sum, paid.values())) / n, 1))
    print('action | casts WCL/sim | normal WCL/sim | cost WCL/sim | DPS WCL/sim')
    for k in sorted(set(logged) | set(totals) | set(sim) | set(damage) | set(paid)):
        print(k, logged[k], round(sim[k] / n, 1),
              *(round(mean(v[k]), 1) if v[k] else '-' for v in (hits, normals, costs, paid)),
              round(totals[k] / duration, 1), round(damage[k] / duration / n, 1))


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('logs', type=Path)
    parser.add_argument('wow', type=Path)
    parser.add_argument('--base', default='http://127.0.0.1:5539')
    parser.add_argument('--runs', type=int, default=32)
    parser.add_argument('--spec', choices=CLASSES)
    options = parser.parse_args()
    db = load(options.wow / 'assets/database/db.json')
    for name in [options.spec] if options.spec else CLASSES:
        compare(options, name, {v['id']: v for v in db['items']}, {v['effectId']: v for v in db['enchants']})
