'use strict';
// Run one independent distribution per verified kill, at its exact duration.
const fs = require('node:fs');
const path = require('node:path');
const assert = require('node:assert/strict');
const vm = require('node:vm');
const gear = require('./mage_benchmark_gear.json');
const support = require('./mage_benchmark_buffs.json');
const kills = require('./mage_benchmark_kills.json');

function browserModule(file, name) {
  const source = fs.readFileSync(path.join(__dirname, '../WarcraftSim.Api/wwwroot', file), 'utf8');
  return vm.runInNewContext(source + ';' + name);
}
const {choices} = browserModule('solo-dps-presets.js', 'ForeverMagePresets');
const raids = browserModule('solo-dps-raids.js', 'ForeverRaids');
const host = process.argv[2] || 'http://localhost:5080';
const output = process.argv[3];
const iterations = 100;
const {analyze,counts} = require('../WarcraftSim.Api/wwwroot/mage-cast-analysis.js');
const {matchConsumes} = require('./mage_benchmark_consumes.cjs');
const excludeWisdom = process.argv.includes('--no-wisdom');

async function api(route, payload) {
  const response = await fetch(host + route, payload && {
    method: 'POST', headers: {'Content-Type': 'application/json'}, body: JSON.stringify(payload)
  });
  if (!response.ok) throw Error(route + ' ' + response.status + ' ' + (await response.text()).slice(0,500));
  return response.json();
}

async function build(spec) {
  const preset = spec === 'arcane'
    ? choices.find(c => c.name === 'Arcane Fire') : choices.find(c => c.spec === spec);
  const {talents} = await api('/api/forever/talents/mage/' + spec);
  const ranks = preset.talents.ranks;
  const modeled = Object.fromEntries(Object.entries(ranks).filter(([key]) =>
    talents.some(t => t.key === key && t.modeled !== false)));
  const defaults = await api('/api/sim/mage/defaults?spec=' + spec);
  return {
    classKey:'mage', specialization:spec, itemizedTalentMode:true, itemizedTalentRanks:ranks,
    mage: {
      ...defaults, ...preset.flags, ...support[spec],
      majorManaPotionBelowManaPercent:support[spec].combatItems.majorManaPotionBelowManaPercent,
      arcaneMissilesRank:7, prePullSpell:null,
      character: {name:'Pre-raid Mage', race:'human', classKey:'mage', specializationKey:spec,
        level:60, rulesetKey:'wow-forever', equipment:gear[spec]},
      talents:{...preset.talents, ranks:modeled}, useProvisionalLevel60Baseline:true,
      rotationPolicy:'adaptive', inputLatencyMs:80, procReactionMilliseconds:150,
      projectileMode:'logs', captureTimeline:false, seed:132001,
      ...(spec === 'frost' ?
        {projectileMode:'distance', projectileDistanceYards:10, useConeOfCold:true,
          prePullActions:[...support.frost.prePullActions,{spell:'ice-barrier',timeSeconds:-16}]} : {})
    }
  };
}

function median(values) {
  const sorted = values.slice().sort((a,b)=>a-b);
  return (sorted[Math.floor((sorted.length-1)/2)] + sorted[Math.floor(sorted.length/2)]) / 2;
}

async function main() {
  const builds = {};
  for (const spec of Object.keys(gear)) builds[spec] = await build(spec);
  const seen = new Set();
  const results = [];
  if (output) fs.mkdirSync(output,{recursive:true});
  for (const kill of kills) {
    const {profile,spec,seconds,report,fight,source,dps} = kill;
    const key = [report,fight,source].join('-');
    assert(!seen.has(key), 'duplicate player kill');
    seen.add(key);
    assert(kill.rank >= 95 && kill.rank <= 100 && dps > 0 && seconds > 0 && seconds <= 900);
    const equipped = [...new Set(gear[spec].items.map(i=>i.itemId))];
    assert.equal(equipped.filter(i=>kill.items.includes(i)).length, kill.shared);
    assert(kill.shared >= 10 && kill.items.filter(i=>i>=226929 && i<=226936).length >= 6);
    const configuration = structuredClone(builds[spec]);
    const soloEncounter = raids.create(profile,seconds,spec);
    Object.assign(configuration.mage, {durationSeconds:seconds, soloEncounter,
      additionalTargets:soloEncounter.addWindows.length});
    const observed = analyze({events:kill.casts.map(([timestamp,abilityGameID]) =>
      ({type:'cast',timestamp,abilityGameID}))})[0].casts.filter(c=>!c.ability.startsWith('#'));
    const used = key=>observed.some(c=>c.ability===key);
    {
      const m = configuration.mage;
      m.innervateAtSeconds = kill.innervateAtSeconds;
      if (kill.temporaryEnchantSpellId)
        m.character.equipment.items.find(i=>i.slotKey==='main-hand').temporaryEnchantSpellId = kill.temporaryEnchantSpellId;
      Object.assign(m,matchConsumes(kill,support[spec],process.argv.includes('--schedule-mana')));
      if (excludeWisdom) m.externalModifiers.targetDebuffs =
        m.externalModifiers.targetDebuffs.filter(k=>k!=='judgement-of-wisdom');
      if (kill.encounter===3344) m.character.equipment.enemyType='elemental';
      m.elementalPurgingPrePullSeconds=kill.reportedElementalPurgingSeconds||0;
      m.useScorchFiller = spec==='fire' && used('scorch') && !used('fireball');
      if (soloEncounter.addWindows.length) {
        m.useArcaneExplosion = used('arcane-explosion');
        m.useFlamestrike = used('flamestrike');
        m.useBlastWave = spec==='fire' && used('blast-wave') && !!m.talents.ranks['blast-wave'];
        m.useBlizzard = spec==='frost' && used('blizzard');
        m.useFrostNova = spec==='frost' && used('frost-nova');
      }
    }
    const cached = output && path.join(output,key+".json");
    if (process.argv.includes("--resume") && cached && fs.existsSync(cached)) {
      const prior = JSON.parse(fs.readFileSync(cached,"utf8"));
      assert.deepEqual(prior.configuration, JSON.parse(JSON.stringify(configuration)));
      assert.equal(prior.samples.length,iterations);
      assert.equal(prior.result.log,dps);
      results.push(prior.result);
      continue;
    }
    const batch = await api('/api/forever/shared/simulate-iterations', {configuration,iterations});
    const samples = batch.samples.map(s=>s.dps).sort((a,b)=>a-b);
    assert.equal(samples.length, iterations);
    assert(samples.every(v=>v>0 && Number.isFinite(v)));
    const sim = batch.representative.sim;
    assert.equal(sim.dps,batch.samples.find(s=>s.seed===batch.representativeSeed).dps);
    const mean = samples.reduce((a,b)=>a+b,0)/iterations;
    const p95 = samples[94]*.95 + samples[95]*.05;
    const simulated = sim.run.timeline.filter(e=>e.sourceActorKey==='mage' && e.timeSeconds>=0 && e.type===3)
      .map(e=>({time:Math.round(1000*e.timeSeconds),ability:e.abilityKey}));
    const mix = {
      observed:Object.fromEntries(counts(observed)), simulated:Object.fromEntries(counts(simulated)),
      opening:observed.slice(0,10).map(c=>c.ability), simOpening:simulated.slice(0,10).map(c=>c.ability)
    };
    const result = {key,profile,spec,seconds,rank:kill.rank,shared:kill.shared,log:dps,mean,p95,
      gap:100*(mean/dps-1), p95Gap:100*(p95/dps-1), max:samples.at(-1)};
    results.push(result);
    if (output) fs.writeFileSync(path.join(output,key+'.json'), JSON.stringify({configuration,mix,
      samples:batch.samples, representativeSeed:batch.representativeSeed, damage:sim.damageByAbility,
      mana:sim.endingMana, items:sim.combatItemUses,
      recovery:sim.run.timeline.filter(e=>e.type===8 && e.resourceKey==='mana' && e.amount>0 &&
        /^(mana-(ruby|citrine|jade|agate)|major-mana-potion|superior-mana-potion|dark-rune|demonic-rune|equipment-robe-of-archmage-mana@chest)$/.test(e.abilityKey))
        .map(e=>[e.timeSeconds,e.abilityKey,e.amount,sim.maximumMana-e.resourceTotalAfter+e.amount]), result},null,2));
  }
  if (output) fs.writeFileSync(path.join(output,'results.json'),JSON.stringify(results,null,2));
  console.log('Boss | Spec | n | seconds | log DPS | sim mean | sim P95 | paired gap | P95 gap');
  for (const profile of new Set(results.map(r=>r.profile))) {
    for (const spec of Object.keys(gear)) {
      const rows = results.filter(r=>r.spec===spec && r.profile===profile);
      if (!rows.length) continue;
      const med = key=>median(rows.map(r=>r[key])).toFixed(1);
      console.log([profile,spec,rows.length,...['seconds','log','mean','p95','gap','p95Gap'].map(med)].join(' | '));
    }
  }
}
main().catch(e=>{console.error(e);process.exitCode=1;});
