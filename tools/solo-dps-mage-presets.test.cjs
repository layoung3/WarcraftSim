'use strict';
// Run against a local WarcraftSim.Api host using node tools/solo-dps-mage-presets.test.cjs http://localhost:5081
const assert=require('node:assert/strict'),fs=require('node:fs'),vm=require('node:vm');
const source=fs.readFileSync('WarcraftSim.Api/wwwroot/solo-dps-presets.js','utf8');
const {choices}=vm.runInNewContext(source+';ForeverMagePresets');
assert.equal(choices.length,8);
assert.equal(new Set(choices.map(x=>x.code)).size,8);
for(const {talents,flags,spec} of choices){
 assert.equal(Object.values(talents.ranks).reduce((a,b)=>a+b,0),51);
 assert.equal(flags.useFrostfireBolt,talents.firePointsSpent===29);
 assert.equal(flags.useScorch,spec==='fire');
 assert.equal(flags.useScorchFiller,false);
 assert.equal(flags.useIceBarrier,spec==='frost');
}
async function verifyApplication(){
 const {environment,part}=require('./solo-dps-loading-contract.test.cjs');
 const {c,elements,failures}=environment();
 await c.loadPreset();
 c.request.customPriority=['arcane-missiles'];
 c.request.combatItems.manaRubyCharges=3;
 c.showError=error=>{throw error;};
 vm.runInContext(part('async function applyMagePreset(choice){','function renderTalents(){'),c);
 await c.applyMagePreset(choices[1]);
 assert.equal(c.request.talents.firePointsSpent,16);
 assert.equal(c.request.customPriority.length,0);
 assert.equal(c.request.combatItems.manaRubyCharges,3);
 assert.equal(elements.magePrePullSpell.value,'arcane-wrath');
 assert.equal(elements.rotation.value,'adaptive');
 assert.equal(elements.mageArmor.checked,true);
 assert.equal(elements.mageMissilesRank.value,'7');
 assert.equal(c.request.arcaneMissilesRank,7);
 const fire=environment();
 fire.elements.spec.value='fire';
 await fire.c.loadPreset();
 fire.c.request.useScorch=true;
 fire.c.request.useScorchFiller=true;
 Object.assign(fire.c.request,{evocationTicks:1,evocationTailSeconds:.29,useEarlyFrostBarrage:true,blinkAtSeconds:[2,18],trinket1EarliestSeconds:6.15,
  useArchmageRobe:false,favorWintersChill:true});
 const saved=JSON.parse(JSON.stringify(fire.c.saveConfig()));
 assert.equal(saved.encounter.magePriority.useScorchFiller,true);
 fire.c.request.useScorchFiller=false;
 await fire.c.applyConfig(saved);
 assert.equal(fire.c.request.evocationTicks,1);
 assert.equal(fire.c.request.evocationTailSeconds,.29);
 assert.equal(fire.c.request.useEarlyFrostBarrage,true);
 assert.throws(()=>fire.c.mageUtilityPlan({evocationTicks:4,evocationTailSeconds:.1},60),/Evocation/);
 assert.equal(fire.c.request.useArchmageRobe,false);
 assert.equal(fire.c.request.favorWintersChill,true);
 assert.equal(fire.c.request.trinket1EarliestSeconds,6.15);
 assert.deepEqual([...fire.c.request.blinkAtSeconds],[2,18]);
 assert.throws(()=>fire.c.mageUtilityPlan({blinkAtSeconds:[2,14]},60),/15 seconds/);
 assert.throws(()=>fire.c.mageUtilityPlan({readLeylineAtSeconds:60},60),/Leyline/);
 assert.equal(fire.c.mageUtilityPlan({readLeylineAtSeconds:10},60).readLeylineAtSeconds,10);
 assert.throws(()=>fire.c.mageUtilityPlan({evocationTicks:5},60),/Evocation/);
 assert.equal(fire.c.request.useScorchFiller,true);
 assert.equal(fire.c.request.useScorch,true);
 const before=JSON.stringify(c.request);
 failures.set('/api/forever/talents/mage/arcane/validate','Rejected setup');
 await assert.rejects(c.applyMagePreset(choices[0]),/Rejected setup/);
 assert.equal(JSON.stringify(c.request),before);
}
async function verify(host){
 async function api(path,payload){
  const response=await fetch(host+path,payload?{method:'POST',body:JSON.stringify(payload),
   headers:{'Content-Type':'application/json'}}:{});
  const data=await response.json();
  assert.ok(response.ok,path+' '+JSON.stringify(data));
  return data;
 }
 for(const {spec,talents,flags,label} of choices){
  const path='/api/forever/talents/mage/'+spec;
  const catalog=(await api(path)).talents;
  const typed=structuredClone(talents);
  typed.ranks=Object.fromEntries(Object.entries(talents.ranks).filter(([key])=>
   catalog.some(row=>row.key===key&&row.modeled!==false)));
  await api(path+'/validate-itemized',talents);
  await api(path+'/validate',typed);
  const defaults=await api('/api/sim/mage/defaults?spec='+spec);
  const result=await api('/api/sim/mage/run',{...defaults,...flags,talents:typed,
   durationSeconds:60,baseSpellHitPercent:100,rotationPolicy:'adaptive'});
  assert.ok(result.damageDone>0);
  assert.ok(result.damageByAbility[flags.prePullSpell]>0,label);
  if(flags.useFrostfireBolt)assert.ok(result.damageByAbility['frostfire-bolt']>0,label);
  console.log(label,Math.round(result.dps),'DPS');
 }
}
verifyApplication().then(()=>process.argv[2]&&verify(process.argv[2])).catch(error=>{console.error(error);process.exitCode=1;});
