"""Compare level 60 Warlock trainer ranks on a single raid target."""
import json
from collections import Counter
from paired import validate_raid_talents, args, api, parse, reference, ROOT, SEED, DURATION

TREES = [
    "improved-life-tap suppression improved-corruption grim-reach soul-harvest improved-drains improved-bane-of-agony fel-concentration amplify-curse pandemic malevolence nightfall curse-of-exhaustion siphon-life soul-siphon shadow-mastery wrack",
    "improved-health-funnel improved-imp demonic-embrace unholy-power demonic-aegis improved-voidwalker fel-vitality demonic-energies improved-sayaad demonic-sacrifice master-summoner decimation fel-domination demonic-brand improved-felhunter soul-link demonic-knowledge master-demonologist demonic-pact",
    "destructive-reach improved-shadow-bolt bane molten-skin cataclysm aftermath ruin shadowburn intensity agonizing-flames conflagrate pyroclasm bane-of-havoc fire-and-brimstone shadow-and-flame incinerate"
]
SPELLS = {17924:'soul-fire',18871:'shadowburn',11689:'life-tap',11672:'corruption',11713:'bane-of-agony',18881:'siphon-life',1316697:'wrack',11668:'immolate',
          17923:'searing-pain',18932:'conflagrate',1293813:'incinerate',11763:'demon-firebolt',1293698:'demonic-brand-fire'}


def setup(opts, spec, raid=False):
    prefix = 'warlock-raid' if raid else 'warlock'
    cfg = parse(opts.cli, ROOT / f'{prefix}-{spec}.siml')
    player = cfg['player']
    imp = spec == 'demonology'
    player['warlock']['options']['classOptions'] = dict(curseOptions='NoCurse', summon='Imp' if imp else 'NoSummon')
    talents = dict(ranks={})
    for name, tree, ranks in zip(('affliction','demonology','destruction'), TREES, player['talentsString'].split('-'), strict=True):
        talents[name + 'PointsSpent'] = sum(map(int, ranks))
        talents['ranks'].update({key:int(rank) for key, rank in zip(tree.split(), ranks) if rank != '0'})
    if sum(talents["ranks"].values()) != 51:
        raise ValueError("Expected 51 mapped Warlock talent points")
    stats = {'intellect':330,'spirit':200,'spell-power':700,'mp5':100,'hit-rating':100,'critical-strike-rating':42,
             'mana':-903.9 if talents['ranks'].get('fel-vitality') else 0}
    priorities = [SPELLS[x['action']['castSpell']['spellId']['spellId']] for x in player['rotation']['priorityList']]
    # /api/sim middleware defaults to 80 ms even for classes without a
    # latency property on the request DTO. Explicit zero matches the CLI.
    req = dict(specialization=spec, durationSeconds=DURATION, inputLatencyMs=0, targetMaximumHealth=10000000,
               warlockMaximumHealth=42000, spellCritPercent=1.7, talents=talents, customPriority=priorities[1:],
               character=dict(classKey='warlock', specializationKey=spec, level=60, race='orc', rulesetKey='wow-forever', baseStats=dict(values=stats)),
               tuning=dict(corruptionTick=57,corruptionMana=290,immolateDirect=146,immolateTick=52,immolateMana=370),
               externalModifiers=dict(targetDebuffs=['curse-of-elements'],targetDebuffMode='maintained'),
               demonTuning=dict(baseMana=1896/1.3, manaRegenPerSecond=19.8, demonEngagementDelaySeconds=0),
               assumeExternalHealingForLifeTap=False,enablePet=imp,petType='imp')
    if raid:
        ranks = validate_raid_talents(opts.api, "warlock", spec, TREES, player["talentsString"])
        if ranks != talents["ranks"]:
            raise ValueError("Warlock combat talents differ from the validated allocation")
        options = player['warlock']['options']['classOptions']
        options['soulShards'] = req['startingSoulShards'] = 20
        req['spellQueueWindowMs'] = 400
        if spec in ('affliction', 'demonology'):
            sacrifice = 'Imp' if spec == 'affliction' else 'Succubus'
            options['sacrificedDemon'] = sacrifice
            req['prePullSacrificedDemon'] = sacrifice.lower()
    return cfg, req


def measure(opts, spec, mp5, raid=False):
    cfg, req = setup(opts, spec, raid)
    req['character']['baseStats']['values']['mp5'] = mp5
    cfg['player']['bonusStats']['stats'][31] = mp5
    n = opts.iterations
    ref = reference(opts.cli, cfg, n)
    actor = ref['raidMetrics']['parties'][0]['players'][0]
    if 'of 6026 total' not in ref['logs']:
        raise ValueError('WoWSims owner mana differs')
    ref_cost, ref_cast, ref_damage, ref_normal = Counter(), Counter(), Counter(), {}
    for unit in [actor,*actor['pets']]:
        for action in unit['actions']:
            t = action['targets'][0]
            if not t['damage'] and not t['casts']:
                continue
            if 'spellId' not in action['id']:
                continue
            name = SPELLS[action['id']['spellId']]
            ref_cast[name] += t['casts']/n
            ref_damage[name] += t['damage']/n/DURATION
            for k, v in t['ranges'].items():
                if k in ('0','4') and v['avg']:
                    ref_normal[name + ('-tick' if k == '4' else '')] = v['avg']
        for r in unit['resources']:
            if r['type']=='ResourceTypeMana' and r['gain']<0:
                ref_cost[SPELLS[r['id']['spellId']]] -= r['gain']/n

    local_cost, local_cast, damage, hits, counts = (Counter() for _ in range(5))
    dps = 0
    for seed in range(SEED, SEED+n):
        result = api(opts.api,'api/sim/warlock/run',dict(req, seed=seed))
        if result['maximumMana'] != 6026 or result['spellPower'] != (760 if spec=='demonology' else 700):
            raise ValueError('WarcraftSim stats differ')
        dps += result['dps']/n
        for event in result['run']['timeline']:
            key = event['abilityKey']
            if event['type']==4:
                local_cast[key] += 1/n
            if event['type']==8 and event['resourceKey']=='mana' and event['amount'] < 0:
                local_cost[key] -= event['amount']/n
            if event['type']==6:
                damage[key] += event['amount']/n/DURATION
                if event['resultKey']=='hit' and event['amount']:
                    label = key + ('-tick' if event['isPeriodic'] or event['isChannelTick'] else '')
                    counts[label] += 1
                    hits[label] += event['amount']
    if raid:
        if n >= 100 and ref_cost.keys() != local_cost.keys():
            raise ValueError(f"{spec}: paid spell sets differ")
        for name in ref_cost.keys() & local_cost.keys():
            expected = ref_cost[name] / ref_cast[name]
            actual = local_cost[name] / local_cast[name]
            if abs(actual - expected) > .001:
                raise ValueError(f"{name}: mana per cast {actual} vs {expected}")
    for totals, value in [(damage,dps),(ref_damage,actor['dps']['avg'])]:
        if abs(sum(totals.values())-value)>.01:
            raise ValueError('DPS breakdown mismatch')
    return dict(spec=spec, iterations=n, mp5=mp5, gap=100*(dps/actor['dps']['avg']-1),
                reference=dict(dps=actor['dps']['avg'], casts=ref_cast, spellDps=ref_damage, normal=ref_normal, manaSpent=ref_cost),
                warcraftSim=dict(dps=dps, casts=local_cast, spellDps=damage,
                                 normal={k:hits[k]/counts[k] for k in hits}, manaSpent=local_cost))


if __name__=='__main__':
    opts=args()
    for mp5 in (100,600):
        for spec in ('affliction','demonology','destruction'):
            print(json.dumps(measure(opts, spec, mp5)),flush=True)
