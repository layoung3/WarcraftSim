'use strict';
const assert = require('node:assert/strict');
const {matchConsumes} = require('./mage_benchmark_consumes.cjs');
const support = require('./mage_benchmark_buffs.json').arcane;
const snapshot = {
  pullAuras:[17628,17539,17538,22790,10693,18264,1249520],
  casts:[[1234,1251932],[9910,10058],[129002,17531],[135000,27869],[260010,17531]]
};
const {externalModifiers,combatItems} = matchConsumes(snapshot,support);
assert.deepEqual(externalModifiers.consumables,['flask-of-supreme-power','greater-arcane-elixir',
  'elixir-of-the-mongoose','baked-salmon','kreegs-stout-beatdown','gizzard-gum']);
assert.ok(externalModifiers.buffs.includes('headmasters-charge'));
assert.equal(combatItems.majorManaPotionCharges,2);
assert.equal(combatItems.manaRubyCharges,1);
assert.equal(combatItems.darkRuneCharges,1);
assert.equal(combatItems.majorSpellblastingPotionCharges,1);
assert.deepEqual(combatItems.manaItemTimings,[{itemKey:'major-spellblasting-potion',timeSeconds:1.234}]);
const scheduled = matchConsumes(snapshot,support,true);
assert.deepEqual(scheduled.combatItems.manaItemTimings.map(t=>t.timeSeconds),[1.234,9.91,129.002,135,260.01]);
assert.throws(()=>matchConsumes({casts:[]},support),/CombatantInfo/);
const other = matchConsumes({pullAuras:[1249523],casts:[]},support);
assert.deepEqual(other.externalModifiers.consumables,['grilled-squid']);
assert.ok(!other.externalModifiers.buffs.includes('headmasters-charge'));
assert.ok(!Object.keys(other.combatItems).some(key=>key.endsWith('Charges')));
console.log('Per-kill pull auras, inventory, timing and isolation passed.');
