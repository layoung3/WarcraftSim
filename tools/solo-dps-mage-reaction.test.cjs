'use strict';
const assert=require('node:assert/strict');
const {environment}=require('./solo-dps-loading-contract.test.cjs');
(async()=>{
 const {c,responses}=environment();
 responses.set('/api/sim/mage/defaults?spec=arcane',{
  seed:42,durationSeconds:30,targetMaximumHealth:200000,captureTimeline:true,
  talents:{ranks:{}},combatItems:{majorManaPotionCharges:0,majorHealingPotionCharges:0},
  procReactionMilliseconds:0
 });
 await c.loadPreset();
 assert.equal(c.request.procReactionMilliseconds,0);
 c.request.procReactionMilliseconds=275;
 const saved=JSON.parse(JSON.stringify(c.saveConfig()));
 assert.equal(saved.encounter.rotationConditions.procReactionMilliseconds,275);
 c.request.procReactionMilliseconds=0;
 await c.applyConfig(saved);
 assert.equal(c.request.procReactionMilliseconds,275);
 for(const invalid of [-1,1.5,2001]){
  saved.encounter.rotationConditions.procReactionMilliseconds=invalid;
  await assert.rejects(()=>c.applyConfig(saved),/invalid rotation condition/);
 }
 console.log('Mage reaction time round-trip and range checks passed.');
})().catch(e=>{console.error(e);process.exitCode=1;});
