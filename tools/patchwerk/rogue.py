"""Rogue builder/finisher and dual-wield comparisons, WoWSims Forever v1.0.80."""
import json
from collections import Counter

from paired import ROOT, SEED, DURATION, api, args, parse, reference


def setup(base, spec, config):
    # The client and class-wide catalog use the same talent row order.
    catalog = api(base, 'api/forever/shared/class-builds/rogue/catalog')
    nodes = sorted(catalog['talents'], key=lambda t: (t['row'], t['column']))
    talents = dict(ranks={})
    for tree, digits in zip(('assassination', 'combat', 'subtlety'), config['player']['talentsString'].split('-')):
        keys = [node['key'] for node in nodes if node['tree'] == tree]
        if len(digits) > len(keys):
            raise ValueError('Unexpected talent catalog')
        talents['ranks'].update({key: int(rank) for key, rank in zip(keys, digits) if int(rank)})
        talents[tree + 'PointsSpent'] = sum(map(int, digits))
    assert sum(talents['ranks'].values()) == 51
    generator = dict(assassination='mutilate', combat='sinister-strike', subtlety='hemorrhage')[spec]
    character = dict(level=60, race='night-elf', classKey='rogue', specializationKey=spec,
                     rulesetKey='wow-forever', baseStats=dict(values={'attack-power': 812}))
    # 135 agility, 140 crit rating and level-63 crit suppression before Malice.
    tuning = dict(mainHandSpeedSeconds=1.5, offHandSpeedSeconds=1.5, mainHandWeaponDamage=5,
                  offHandWeaponDamage=5, mainHandHitPercent=100, offHandHitPercent=100,
                  physicalCritPercent=135 * .0345 + 140 / 14 - 4.8)
    return dict(character=character, specialization=spec, talents=talents, useClassWideTalents=True,
                customPriority=['eviscerate', generator], startInStealth=False, useInstantPoison=False,
                targetMaximumHealth=10000000, durationSeconds=DURATION, inputLatencyMs=0,
                tuning=tuning, captureTimeline=True)


def compare(options, spec, slice_and_dice):
    config = parse(options.cli, ROOT / f'rogue-{spec}.siml')
    body = setup(options.api, spec, config)
    if slice_and_dice:
        body['customPriority'].insert(0, 'slice-and-dice')
    else:
        first = config['player']['rotation']['priorityList'].pop(0)
        assert first['action']['castSpell']['spellId']['spellId'] == 6774
    n = options.iterations
    result = reference(options.cli, config, n)
    if 'MAP: 812.0,' not in result['logs']:
        raise ValueError('Check reference attack power')
    actor = result['raidMetrics']['parties'][0]['players'][0]
    ref_damage, ref_casts, ref_energy = Counter(), Counter(), Counter()
    names = {6774: 'slice-and-dice', 11300: 'eviscerate', 1241584: 'mutilate',
             11294: 'sinister-strike', 16511: 'hemorrhage'}
    for action in actor['actions']:
        t = action['targets'][0]
        if not t['casts'] and not t['damage']:
            continue
        key = action['id']
        name = ('rogue-main-hand' if key['tag'] == 14 else 'rogue-off-hand') if 'otherId' in key else names[key['spellId']]
        if t['damage']:
            ref_damage[name] += t['damage'] / DURATION / n
        ref_casts[name] += t['casts'] / n
    for resource in actor['resources']:
        if resource['type'] == 'ResourceTypeEnergy' and resource['gain'] < 0:
            name = names[resource['id']['spellId']]
            ref_energy[name] -= resource['gain'] / n
    damage, casts, energy = Counter(), Counter(), Counter()
    for seed in range(SEED, SEED + n):
        body['seed'] = seed
        r = api(options.api, 'api/sim/rogue/run', body)
        for name, total in r['damageByAbility'].items():
            damage[name] += total / DURATION / n
        for e in r['run']['timeline']:
            key = e['abilityKey']
            if e['type'] == 4 or e['type'] == 6 and key in ('rogue-main-hand', 'rogue-off-hand'):
                casts[key] += 1 / n
            if e.get('resourceKey') == 'energy' and e['amount'] < 0:
                energy[key] -= e['amount'] / n
    if ref_casts.keys() != casts.keys() or energy.keys() != ref_energy.keys():
        raise ValueError('The rotations cast or paid for different abilities')
    if abs(sum(ref_damage.values()) - actor['dps']['avg']) > .01 or damage.keys() != ref_damage.keys():
        raise ValueError((damage, ref_damage))
    return dict(spec=spec, sliceAndDice=slice_and_dice, iterations=n, reference=dict(dps=sum(ref_damage.values()), casts=ref_casts,
                spellDps=ref_damage, spent=ref_energy), warcraftSim=dict(dps=sum(damage.values()),
                casts=casts, spellDps=damage, spent=energy), gap=100*(sum(damage.values())/sum(ref_damage.values())-1))


if __name__ == '__main__':
    options = args()
    for spec in ('assassination', 'combat', 'subtlety'):
        for maintain in (False, True):
            print(json.dumps(compare(options, spec, maintain)), flush=True)
