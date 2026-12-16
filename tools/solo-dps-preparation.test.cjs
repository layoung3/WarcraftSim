'use strict';
const assert=require('node:assert/strict');
const {environment}=require('./solo-dps-loading-contract.test.cjs');
(async()=>{
 const {c,elements}=environment();
 await c.loadPreset();
 const old=c.saveConfig();
 delete old.encounter.classSettings.mageMissilesRank;
 assert.equal(old.encounter.classSettings.elementalPurgingPrePullSeconds,0);
 delete old.encounter.classSettings.elementalPurgingPrePullSeconds;
 elements.elementalPurgingPrePullSeconds.value='120.5';
 elements.mageMissilesRank.value='7';
 elements['prep-mana-shield'].value='-9.5';
 elements['prep-mage-armor'].value='-12';
 const saved=JSON.parse(JSON.stringify(c.saveConfig()));
 assert.deepEqual(saved.encounter.classSettings.magePrePullActions,[
  {spell:'mage-armor',timeSeconds:-12},{spell:'mana-shield',timeSeconds:-9.5}
 ]);
 delete old.encounter.classSettings.magePrePullActions;
 assert.equal(saved.encounter.classSettings.mageMissilesRank,7);
 assert.equal(saved.encounter.classSettings.elementalPurgingPrePullSeconds,120.5);
 await c.applyConfig(old);
 assert.equal(elements.mageMissilesRank.value,'8');
 assert.equal(elements.elementalPurgingPrePullSeconds.value,'');
 assert.equal(elements['prep-mage-armor'].value,'');
 await c.applyConfig(saved);
 assert.equal(elements.mageMissilesRank.value,'7');
 assert.equal(elements.elementalPurgingPrePullSeconds.value,'120.5');
 for(const invalid of [-1,0.5,300.1,'120',true,null]){
  const bad=structuredClone(saved);
  bad.encounter.classSettings.elementalPurgingPrePullSeconds=invalid;
  await assert.rejects(c.applyConfig(bad),/Potion of Elemental Purging/);
 }
 saved.encounter.classSettings.mageMissilesRank=6;
 await assert.rejects(c.applyConfig(saved),/Arcane Missiles rank/);
 assert.equal(Number(elements['prep-mana-shield'].value),-9.5);
 console.log('Mage preparation save, legacy import and restore passed.');
})().catch(e=>{console.error(e);process.exitCode=1;});
