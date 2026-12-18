"""Offline pre-hotfix Chillhowl audit. See docs/audits/Forever-Logs-Hunter.md."""
import argparse
import json
import math
import re
import statistics
import sys
from collections import Counter
from datetime import datetime, timezone
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'patchwerk'))
from hunter_raid import ACTIONS, AUTOS, SEED, SPECS, api

CUTOFF = datetime(2026, 12, 15, tzinfo=timezone.utc).timestamp() * 1000
SHOTS = {**ACTIONS, 75: 'auto-shot', 13555: 'serpent-sting', 14266: 'raptor-strike',
         1310536: 'lacerating-strikes', 17407: 'wound', 27655: 'flame-lash', 1: 'melee-auto',
         14271: 'mongoose-bite', 14305: 'immolation-trap', 14301: 'immolation-trap'}


def read(path):
    return json.loads(path.read_text())


def profile(options, spec, log):
    info, fight, owner = log['info'], log['fight'], log['sourceID']
    if (log['reportStart'] + fight['endTime'] >= CUTOFF or fight['name'] != 'Chillhowl'
            or log['player']['rankPercent'] < 95):
        raise ValueError('Requires a pre-hotfix 95+ Chillhowl kill')
    duration = (fight['endTime'] - fight['startTime']) / 1000
    trees = read(options.wow / 'ui/sim/talents/trees/hunter.json')
    # Inferred WCL node offsets for these two generations of Forever definitions.
    names = {t['definitionId'] - (4801 if t['definitionId'] < 140000 else 4754):
             re.sub('([A-Z])', r'-\1', t['fieldName']).lower()
             for tree in trees for t in tree['talents']}
    ranks = {names[t['id']]: t['rank'] for t in info['talentTree']}
    if sum(ranks.values()) != 51:
        raise ValueError('Incomplete talent mapping')
    db = read(options.wow / 'assets/database/db.json')
    items = {i['id']: i for i in db['items']}
    gear = info['gear']
    stats = Counter()
    for slot, item in enumerate(gear):
        if slot in (3, 18) or not item['id']:
            continue
        variant, = (v for v in items[item['id']]['scalingOptions'].values()
                    if v['ilvl'] == item['itemLevel'] or (item['id'], item['itemLevel'], v['ilvl']) == (278259, 65, 68))
        stats.update(variant.get('stats', {}))
    events = [e for e in log['events'] if e.get('sourceID') == owner]
    casts = [e for e in events if e['type'] == 'cast']
    mana = casts[0]['classResources'][0]['max']
    recovery = sum(e['resourceChange'] - e.get('waste', 0) for e in events
                   if e['type'] == 'resourcechange' and e['abilityGameID'] in (20353, 16666))
    armor = statistics.median(e['armor'] for e in events if e['type'] == 'damage'
                              and e['abilityGameID'] == 75 and 'armor' in e)
    path = f'/api/sim/{SPECS[spec]}-hunter/'
    body = api(options.api, path + 'defaults?raid=true')
    body['talents']['ranks'] = ranks
    body.update(durationSeconds=duration, captureTimeline=True, additionalTargets=0,
                targetIsTracked=True, useArcaneShot=True, useSerpentSting=True,
                useMultiShot=False, ammunitionItemId=18042, quiverItemId=18714)
    tuning = body['tuning']
    # Primary stats already include buffs. Undo the sim's own Lightning Reflexes.
    agility = round(info['agility'] / (1 + .03 * ranks.get('lightning-reflexes', 0)))
    auras = {a['ability'] for a in info['auras']}
    attack = (40 if 16329 in auras else 0) + (10 if gear[6].get('permanentEnchant') == 8491 else 0)
    crit = agility * .0189 + stats['18'] / 14 - 4.8 + (2 if 17538 in auras else 0)
    if gear[17].get('permanentEnchant') == 8720:
        crit += 2
    hit = min(100, 91 + stats['17'] / 10 + 2)  # Devilsaur pair
    mp5 = 36 + recovery * 5 / duration
    tuning.update(targetArmor=armor, agility=agility, intellect=info['intellect'],
                  rangedAttackPower=110 + 2 * agility + stats['15'] + attack,
                  serpentStingTickDamage=100, serpentStingMana=230)

    def weapon(slot):
        item = items[gear[slot]['id']]
        roll = item['scalingOptions']['0']
        return roll['weaponDamageMin'], roll['weaponDamageMax'], item['weaponSpeed']

    low, high, speed = weapon(17)
    if spec == 'bm':
        body.update(useMendPet=False, useSummonHawk=True, useBestialWrath=True)
        tuning.update(hunterMana=mana, hunterMp5=mp5, hunterWeaponMin=low, hunterWeaponMax=high,
                      hunterWeaponSpeed=speed, hunterHitPercent=hit, hunterCriticalPercent=crit)
    else:
        tuning.update(maximumMana=mana, manaPerFiveSeconds=mp5, hitChancePercent=hit,
                      criticalChancePercent=crit)
    if spec == 'mm':
        tuning.update(weaponMinDamage=low, weaponMaxDamage=high, weaponSpeedSeconds=speed)
    if spec == 'sv':
        mlow, mhigh, mspeed = weapon(15)
        body.update(useFireTraps=True, fireTrapKind='immolation', triggerRangedTraps=True)
        tuning.update(rangedWeaponMinDamage=low, rangedWeaponMaxDamage=high,
                      rangedWeaponSpeedSeconds=speed, meleeWeaponMinDamage=mlow,
                      meleeWeaponMaxDamage=mhigh, meleeWeaponSpeedSeconds=mspeed,
                      meleeAttackPower=100 + agility + info['strength'] + stats['14'] + attack,
                      targetParryPercent=0)
    else:
        pet = tuning if spec == 'bm' else body['petTuning']
        body.update(petFamily='cat', usePetSpecial=False)  # 1.0 s swings plus Claw
        pet.update(petSwingSeconds=1, targetArmor=armor, petHitPercent=hit, petCriticalBonusPercent=0,
                   hunterMeleeCriticalPercent=crit - 2)
    return path + 'run', body


def survival_windows(events, start, duration, travel):
    """Bracket each visit using attack timestamps, never damage or proc rolls."""
    windows = []
    inside = None
    for e in events:
        t = (e['timestamp'] - start) / 1000
        spell = e.get('abilityGameID')
        if inside is None and e['type'] == 'cast' and spell in (1, 14266, 14271):
            # One input step before the recorded swing.
            inside = round(t - .1, 3)
        if (inside is not None and e['type'] in ('cast', 'begincast')
                and spell in (75, 20904, 2643, 14287, 13555)):
            windows.append(dict(startSeconds=inside, endSeconds=round(t - travel, 3)))
            inside = None
    if inside is not None:
        windows.append(dict(startSeconds=inside, endSeconds=duration))
    # The trap stays at the placement coordinates. Sample the boss near
    # the first proximity check. Do not inspect the actual trap outcome.
    boss = next(e['targetID'] for e in events if e['type'] == 'cast' and e.get('abilityGameID') == 75)
    positions = [e for e in events if e['type'] == 'damage' and e['targetID'] == boss
                 and e.get('resourceActor') == 2 and e.get('abilityGameID') != 14301 and 'x' in e]
    for cast in events:
        if cast['type'] != 'cast' or cast.get('abilityGameID') != 14305 or 'x' not in cast or not positions:
            continue
        t = (cast['timestamp'] - start) / 1000
        check = cast['timestamp'] + 1100
        nearest = min(positions, key=lambda event: abs(event['timestamp'] - check))
        if abs(nearest['timestamp'] - check) > 1500:
            continue
        for window in windows:
            if window['startSeconds'] <= t <= window['endSeconds']:
                window['trapTargetDistanceYards'] = round(math.dist(
                    (cast['x'], cast['y']), (nearest['x'], nearest['y'])) / 100, 2)
    return windows


def survival_passive_mp5(log, spirit_rate):
    """Infer non-Spirit regen during Resourcefulness from pre-cost mana readings."""
    last, active, gains, rates = None, False, 0, []
    for e in log['events']:
        spell = e.get('abilityGameID')
        if e.get('targetID') == log['sourceID']:
            if e['type'] == 'resourcechange' and e.get('resourceChangeType') == 0:
                gains += e['resourceChange'] - e.get('waste', 0)
            if spell == 1242688 and e['type'] in ('applybuff', 'removebuff'):
                active = e['type'] == 'applybuff'
                last = None
        if e.get('sourceID') != log['sourceID'] or e['type'] != 'cast' or not active:
            continue
        pool = e['classResources'][0]
        cost = pool.get('cost', 0)
        if not cost:
            continue
        if last:
            seconds = (e['timestamp'] - last[0]) / 1000
            if 2 <= seconds <= 5 and pool['amount'] < pool['max']:
                rates.append((pool['amount'] - last[1] - gains) / seconds)
        # Two Resourcefulness ranks reduce actual trap and melee spending by 60%.
        last = e['timestamp'], pool['amount'] - cost * (.4 if spell in (14266, 14271, 14305) else 1)
        gains = 0
    return max(0, round(5 * (statistics.median(rates) - spirit_rate / 2)))


def survival_weave(log, body, use_windows=False):
    # Precast Hawk VI. The two raid buffs are a sensitivity scenario, not
    # confirmed by the sparse combatant aura list. 25782 / 20906.
    info, start = log['info'], log['fight']['startTime']
    events = [e for e in log['events'] if e.get('sourceID') == log['sourceID']]
    def time_of(spell, kind):
        event = next((e for e in events if e.get('abilityGameID') == spell and e['type'] == kind), None)
        return (event['timestamp'] - start) / 1000 if event else None
    flights, shots = [], {}
    for e in events:
        spell = e.get('abilityGameID')
        if spell in (75, 20904):
            if e['type'] == 'cast':
                shots[spell] = e['timestamp']
            elif e['type'] == 'damage' and spell in shots:
                flights.append((e['timestamp'] - shots.pop(spell)) / 1000)
    yards = round(statistics.median(flights) * 40, 2)
    spirit = info['spirit']
    tuning = dict(body['tuning'])
    tuning['spiritRegenPerSecond'] = min(spirit, 50) / 4 + max(0, spirit - 50) / 8
    # Same-fight Feral build has Leader of the Pack (24932, 45 yards).
    tuning['criticalChancePercent'] += 3
    tuning['meleeAttackPower'] += 112
    tuning['rangedAttackPower'] += 110 + 112 + 90
    gear = {item['id'] for item in info['gear']}
    if info['gear'][15].get('temporaryEnchant') == 1643:
        tuning['meleeWeaponMinDamage'] += 8
        tuning['meleeWeaponMaxDamage'] += 8
    wisdom = [dict(atSeconds=(e['timestamp'] - start) / 1000, amount=e['resourceChange'],
                   blessing=e['abilityGameID'] == 25894)
              for e in log['events'] if e['type'] == 'resourcechange'
              and e.get('targetID') == log['sourceID'] and e.get('abilityGameID') in (20353, 25894)]
    tuning['manaPerFiveSeconds'] = survival_passive_mp5(log, tuning['spiritRegenPerSecond'])
    windows = survival_windows(events, start, body['durationSeconds'], .5) if use_windows else []
    raid = dict(useMeasuredTrapTiming=True, wisdomReturns=wisdom, blackrockSlicer=13285 in gear,
                heartOfWyrmthalak=22321 in gear, meleeWindows=windows)
    return dict(body, raidEvents=raid, tuning=tuning, combatMode='weave', useLacerate=False, weaveStartRanged=True,
                projectileDistanceYards=yards, externalModifiers=dict(targetDebuffs=['curse-of-elements']),
                weaveRangedSeconds=7, weaveMinimumMeleeSeconds=1, weaveTravelSeconds=.5,
                useAspectOfTheHawk=False, triggerRangedTraps=False, twoHandedMeleeWeapon=True,
                blackhandsBreadthAtSeconds=time_of(1318944, 'cast'),
                majorFrenzyRemainingSeconds=time_of(1251940, 'removebuff') or 0,
                useMultiShot=True,
                customPriority=['raptor-strike', 'mongoose-bite', 'immolation-trap', 'rapid-fire',
                                'multi-shot', 'arcane-shot', 'aimed-shot', 'serpent-sting'],
                priorityConditions=[
                    dict(abilityKey='arcane-shot', conditions=[
                        dict(conditionType='current-time-seconds', value=1),
                        dict(conditionType='encounter-time-remaining-seconds', value=4)]),
                    dict(abilityKey='immolation-trap', conditions=[
                        dict(conditionType='current-time-seconds', value=24)]),
                    dict(abilityKey='rapid-fire', conditions=[dict(conditionType='current-time-seconds', value=2)]),
                    dict(abilityKey='multi-shot', anyConditionGroups=[
                        [dict(conditionType='current-time-seconds', value=13),
                         dict(conditionType='current-time-seconds', comparisonOperator='less-than', value=18)],
                        [dict(conditionType='encounter-time-remaining-seconds', comparisonOperator='less-than', value=4)]]),
                    dict(abilityKey='serpent-sting', conditions=[
                        dict(conditionType='encounter-time-remaining-seconds', value=9),
                        dict(conditionType='target-aura-remaining-seconds', key='serpent-sting',
                             comparisonOperator='less-than-or-equal', value=2)])])


def observed(log, duration):
    owner = log['sourceID']
    pets = {a['id']: a['name'] for a in log['actors'] if a['petOwner'] == owner}
    damage, casts, base = Counter(), Counter(), Counter()
    normals, hits = Counter(), Counter()
    for e in log['events']:
        source = e.get('sourceID')
        spell = e.get('abilityGameID')
        if e['type'] == 'cast' and source == owner:
            key = SHOTS.get(spell, str(spell))
            casts[key] += 1
            for r in e.get('classResources', []):
                if r['type'] == 0:
                    base[key] += r.get('cost', 0)
        if e['type'] != 'damage' or e.get('targetID') == owner:
            continue
        if source == owner:
            key = SHOTS.get(spell, str(spell))
        elif source in pets:
            key = 'hawk-auto' if pets[source] == 'Hawk' else 'pet'
        else:
            continue
        damage[key] += e.get('amount', 0)
        if e.get('hitType') == 1 and e.get('amount', 0) > 0:
            normals[key] += e['amount']
            hits[key] += 1
    return dict(dps=log['player']['amount'], casts=casts, baseMana=sum(base.values()),
                normalHit={k: round(v / hits[k], 2) for k, v in normals.items()},
                spellDps={k: round(v / duration, 2) for k, v in damage.items()})


def simulate(options, path, body, reference):
    damage, casts, mana = Counter(), Counter(), Counter()
    dps, ending = [], []
    normals, hits = Counter(), Counter()
    for i in range(options.iterations):
        result = api(options.api, path, dict(body, seed=SEED + i))
        dps.append(result['dps'])
        if 'endingMana' in result:
            ending.append(result['endingMana'])
        for e in result['run']['timeline']:
            key = e['abilityKey']
            if e['type'] == 4 or e['type'] == 6 and key in AUTOS:
                casts[key] += 1
            if e['type'] == 6:
                damage['pet' if key.startswith('pet-') else key] += e['amount']
                if not e['isCritical'] and e['amount'] > 0:
                    normals[key] += e['amount']
                    hits[key] += 1
            if e['type'] == 8 and e['resourceKey'] == 'mana' and e['amount'] < 0:
                mana[key] -= e['amount']
    return dict(dps=round(statistics.mean(dps), 2), sd=round(statistics.pstdev(dps), 2),
                p95=sorted(dps)[(95*len(dps)+99)//100-1],
                runsAtOrAboveLog=sum(value>=reference for value in dps),
                spent=round(sum(mana.values()) / len(dps)),
                endingMana=round(statistics.mean(ending)) if ending else None,
                normalHit={k: round(v / hits[k], 2) for k, v in normals.items()},
                manaBySpell={k: round(v / len(dps), 2) for k, v in mana.items()},
                casts={k: round(v / len(dps), 2) for k, v in casts.items()},
                spellDps={k: round(v / len(dps) / body['durationSeconds'], 2) for k, v in damage.items()})


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('api')
    parser.add_argument('wow', type=Path)
    parser.add_argument('snapshots', type=Path)
    parser.add_argument('--iterations', type=int, default=200)
    parser.add_argument('--survival-only', action='store_true')
    args = parser.parse_args()
    if args.iterations < 1:
        parser.error("At least one iteration required")
    for spec, name in zip(SPECS, ['BeastMastery', 'Marksmanship', 'Survival']):
        if args.survival_only and spec != 'sv':
            continue
        log = read(args.snapshots / (name + '.json'))
        path, body = profile(args, spec, log)
        report = dict(spec=name, duration=body['durationSeconds'], iterations=args.iterations,
                      log=observed(log, body['durationSeconds']), simulation=simulate(args, path, body, log['player']['amount']))
        if spec == 'sv':
            report['weave'] = simulate(args, path, survival_weave(log, body), log['player']['amount'])
            constrained = survival_weave(log, body, use_windows=True)
            report['meleeWindows'] = simulate(args, path, constrained, log['player']['amount'])
            report['inferredMP5'] = constrained['tuning']['manaPerFiveSeconds']
            report['visits'] = constrained['raidEvents']['meleeWindows']
            # Rank VI Battle Shout (11551) appears in report metadata only.
            constrained['tuning']['meleeAttackPower'] += 116
            report['partySensitivity'] = simulate(args, path, constrained, log['player']['amount'])
            # Separate diagnostic, never used by the baseline random proc model.
            constrained['raidEvents']['observedExposePreySeconds'] = [
                (e['timestamp'] - log['fight']['startTime']) / 1000 for e in log['events']
                if e.get('abilityGameID') == 1310726 and e.get('targetID') == log['sourceID']
                and e['type'] in ('applybuff', 'refreshbuff')]
            report['observedExposePrey'] = simulate(args, path, constrained, log['player']['amount'])
        print(json.dumps(report), flush=True)
