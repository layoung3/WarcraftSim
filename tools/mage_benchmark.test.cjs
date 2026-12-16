'use strict';
// The shipped comparison must stay paired with the compact log snapshot.
const assert = require('node:assert/strict');
const kills = require('./mage_benchmark_kills.json');
const {profiles,rows} = require('../WarcraftSim.Api/wwwroot/mage-benchmark.json');
const gear = require('./mage_benchmark_gear.json');
const {analyze,counts} = require('../WarcraftSim.Api/wwwroot/mage-cast-analysis.js');
const {matchConsumes} = require('./mage_benchmark_consumes.cjs');
const support = require('./mage_benchmark_buffs.json');
const seen = new Set();
assert.equal(rows.length,kills.length);
for (const [index,kill] of kills.entries()) {
  const row = rows[index];
  const key = [kill.report,kill.fight,kill.source].join('-');
  assert.ok(!seen.has(key),key);
  seen.add(key);
  for (const field of ['spec','seconds','dps','rank','shared','itemLevel','report','fight','source'])
    assert.equal(row[field],kill[field],key);
  assert.equal(row.boss,kill.profile);
  assert.deepEqual(row.innervateAtSeconds,kill.innervateAtSeconds||[],key);
  assert.equal(row.modifiers.targetDebuffMode,'maintained');
  assert.ok(row.modifiers.targetDebuffs.includes('judgement-of-wisdom'));
  assert.equal(row.enemyType==='elemental',kill.profile==='Ancient of Decay');
  assert.equal(row.elementalPurgingPrePullSeconds,kill.reportedElementalPurgingSeconds||0);
  assert.equal(row.modifiers.consumables.includes('scroll-of-cat-familiar'),
    !!kill.reportedCatFamiliar || kill.pullAuras.includes(1302303));
  assert.equal(row.temporaryEnchantSpellId,kill.temporaryEnchantSpellId);
  assert.ok(row.rank>=95 && row.rank<=100 && row.dps>0 && row.mean>0 && row.p95>0);
  const build = profiles[row.spec];
  assert.deepEqual(build.gear,gear[row.spec]);
  const ids = new Set(build.gear.items.map(i=>i.itemId));
  assert.equal(row.shared,kill.items.filter(id=>ids.has(id)).length);
  assert.ok(row.shared>=10 && kill.items.filter(id=>id>=226929 && id<=226936).length>=6);
  const {casts} = analyze({events:kill.casts.map(([timestamp,abilityGameID])=>
    ({type:'cast',timestamp,abilityGameID}))})[0];
  const observed = casts.filter(c=>!c.ability.startsWith('#'));
  assert.deepEqual(row.mix.observed,Object.fromEntries(counts(observed)));
  assert.deepEqual(row.mix.opening,observed.slice(0,10).map(c=>c.ability));
  assert.equal(row.flags.useScorchFiller,
    row.spec==='fire' && !!row.mix.observed.scorch && !row.mix.observed.fireball);
  assert.equal(row.flags.useConeOfCold,row.spec==='frost');
  const matched = matchConsumes(kill,support[row.spec],true);
  assert.deepEqual(row.modifiers,matched.externalModifiers,key);
  assert.deepEqual(row.combatItems,matched.combatItems,key);
  assert.equal(row.combatItems.majorManaPotionCharges||0,kill.casts.filter(c=>c[1]===17531).length);
  assert.equal(row.combatItems.manaRubyCharges||0,kill.casts.filter(c=>c[1]===10058).length);
  assert.equal(row.modifiers.consumables.includes('kreegs-stout-beatdown'),kill.pullAuras.includes(22790));
  assert.equal(row.modifiers.buffs.includes('headmasters-charge'),kill.pullAuras.includes(18264));
  assert.equal(row.modifiers.buffs.includes('greater-blessing-of-kings'),
    !!kill.inferredKings || kill.pullAuras.some(id=>id===20217 || id===25898));
  assert.equal(row.modifiers.consumables.includes('cerebral-cortex-compound'),kill.pullAuras.includes(10692));
  assert.equal(row.modifiers.consumables.includes('gizzard-gum'),kill.pullAuras.includes(10693));
  const remaining = [...row.combatItems.manaItemTimings];
  for (const [time,name] of row.simulatedMana) {
    if (name==='Robe of the Archmage') continue;
    const index = remaining.findIndex(t=>t.itemKey===name.replaceAll(' ','-'));
    assert.ok(index>=0,key+' unprepared '+name);
    assert.ok(time>=remaining[index].timeSeconds,key+' early '+name);
    remaining.splice(index,1);
  }
}
console.log(rows.length+' player kills paired with saved simulation inputs and cast counts.');
