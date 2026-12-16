'use strict';
// Publish paired results and the exact, importable inputs without raw WCL reports.
const fs = require('node:fs');
const path = require('node:path');
const assert = require('node:assert/strict');
const kills = require('./mage_benchmark_kills.json');
const [current, target] = process.argv.slice(2);
const load = (dir,key) => JSON.parse(fs.readFileSync(path.join(dir,key+'.json'),'utf8'));

function profile(configuration) {
  const {mage:m, itemizedTalentRanks:ranks} = configuration;
  const priority = ['useConeOfCold','useArcaneExplosion','useBlastWave','useFlamestrike',
    'useBlizzard','useFrostNova','useIceBarrier','useColdSnap','useCombustion',
    'useFrostfireBolt','useScorch','useScorchFiller','useEvocation'];
  return {
    schema:'warcraftsim.solo-dps-build', version:1, itemizedMode:true, classKey:'mage',
    specialization:m.specialization, race:m.character.race, provisional:true,
    gear:m.character.equipment, modifiers:m.externalModifiers, talents:{...m.talents,ranks},
    encounter:{
      seed:m.seed, iterations:100, targetHealth:m.targetMaximumHealth, timeline:false,
      rotation:m.rotationPolicy, useArcanePower:m.useArcanePower, usePresenceOfMind:m.usePresenceOfMind,
      projectileMode:m.projectileMode, projectileDistanceYards:m.projectileDistanceYards,
      inputLatencyMs:m.inputLatencyMs, combatItems:m.combatItems,
      rotationConditions:{majorManaPotionBelowManaPercent:m.combatItems.majorManaPotionBelowManaPercent,
        evocationBelowManaPercent:m.evocationBelowManaPercent,procReactionMilliseconds:m.procReactionMilliseconds},
      magePriority:Object.fromEntries(priority.map(k=>[k,!!m[k]])),
      targetHasMana:m.targetHasMana,
      classSettings:{mageMissilesRank:m.arcaneMissilesRank,mageArmor:m.useMageArmor,magePrePullActions:m.prePullActions,magePrePullSpell:m.prePullSpell}
    }
  };
}

const manaItems = new Map([
  [17530,'Superior Mana Potion'],[17531,'Major Mana Potion'],[10058,'Mana Ruby'],[10057,'Mana Citrine'],
  [10052,'Mana Jade'],[5405,'Mana Agate'],[18385,'Robe of the Archmage'],
  [16666,'Demonic Rune'],[27869,'Dark Rune']
]);
const {inventory} = require('./mage_benchmark_consumes.cjs');
const itemKeys = new Set([...inventory.values(),'goblin-sapper-charge']);
const profiles = {};
const rows = kills.map(kill=>{
  const {report,fight,source,spec,seconds,profile:boss,dps,rank,shared,itemLevel} = kill;
  const key = [report,fight,source].join('-');
  const run = load(current,key);
  assert.equal(run.samples.length,100);
  assert.equal(run.result.key,key);
  assert.equal(run.result.log,dps);
  assert.equal(run.result.seconds,seconds);
  assert.equal(run.configuration.mage.soloEncounter.profile,boss);
  assert.equal(run.configuration.specialization,spec);
  const build = profile(run.configuration);
  const weapon = build.gear.items.find(i=>i.slotKey==='main-hand');
  const {temporaryEnchantSpellId} = weapon;
  assert.equal(temporaryEnchantSpellId,kill.temporaryEnchantSpellId);
  delete weapon.temporaryEnchantSpellId;
  const enemyType = build.gear.enemyType;
  delete build.gear.enemyType;
  const {elementalPurgingPrePullSeconds,innervateAtSeconds=[]} = run.configuration.mage;
  assert.deepEqual(innervateAtSeconds,kill.innervateAtSeconds||[],key);
  const flags = build.encounter.magePriority;
  delete build.encounter.magePriority;
  const combatItems = build.encounter.combatItems;
  const modifiers = build.modifiers;
  // A shared spec profile must never inherit the first player's inventory.
  delete build.encounter.combatItems;
  delete build.modifiers;
  if (profiles[spec]) assert.deepEqual(profiles[spec],build);
  else profiles[spec]=build;
  // The log decoder recognizes spells only. Exclude simulated inventory uses.
  for (const key of Object.keys(run.mix.simulated))
    if (itemKeys.has(key)) delete run.mix.simulated[key];
  run.mix.simOpening = run.mix.simOpening.filter(k=>k in run.mix.simulated);
  assert.ok(Object.keys(run.mix.simulated).length);
  return {spec,boss,seconds,dps,rank,shared,itemLevel,report,fight,source,flags,
    secondary:kill.secondaryShare,mean:run.result.mean,p95:run.result.p95,
    enemyType,elementalPurgingPrePullSeconds,innervateAtSeconds,mix:run.mix,combatItems,modifiers,temporaryEnchantSpellId,
    observedMana:kill.casts.filter(c=>manaItems.has(c[1])).map(([t,id])=>[t/1000,manaItems.get(id)]),
    simulatedMana:run.recovery.map(([time,key,amount])=>[
      time,key.startsWith('equipment-')?'Robe of the Archmage':key.replaceAll('-',' '),Math.round(amount)])};
});
const data = '{"profiles":'+JSON.stringify(profiles,null,2)+',\n"rows":[\n'+
  rows.map(r=>'  '+JSON.stringify(r)).join(',\n')+'\n]}\n';
fs.writeFileSync(target || path.join(__dirname,'../WarcraftSim.Api/wwwroot/mage-benchmark.json'),data);
