'use strict';
// The shipped comparison must stay paired with the compact log snapshot.
const assert = require('node:assert/strict');
const kills = require('./mage_benchmark_kills.json');
const {profiles,rows} = require('../WarcraftSim.Api/wwwroot/mage-benchmark.json');
const gear = require('./mage_benchmark_gear.json');
const {analyze,counts} = require('../WarcraftSim.Api/wwwroot/mage-cast-analysis.js');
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
  assert.equal(row.runes.darkRuneCharges,kill.casts.filter(c=>c[1]===27869).length);
  assert.equal(row.runes.demonicRuneCharges,kill.casts.filter(c=>c[1]===16666).length);
  const sequence = row.simulatedMana.map(event=>event[1]);
  const robe = sequence.indexOf('Robe of the Archmage');
  if (robe >= 0) {
    const prior = sequence.slice(0,robe);
    assert.ok(prior.includes('major mana potion') && prior.includes('mana ruby'), key);
    if (row.runes.darkRuneCharges || row.runes.demonicRuneCharges)
      assert.ok(prior.some(item=>item.endsWith('rune')),key);
  }
}
console.log(rows.length+' player kills paired with saved simulation inputs and cast counts.');
