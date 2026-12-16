"use strict";
const assert=require("node:assert/strict"),fs=require("node:fs"),vm=require("node:vm");
const raids=vm.runInNewContext(fs.readFileSync("WarcraftSim.Api/wwwroot/solo-dps-raids.js","utf8")+"\nForeverRaids");
assert.equal(new Set(raids.roster.map(row=>row[1])).size,22);
for(const [,name] of raids.roster){
 for(const duration of [1,45,120,1200]){
  const script=raids.create(name,duration);
  assert.ok(script.enabled);
  assert.equal(script.profile,name);
  let last=0;
  for(const {timeSeconds} of script.bossHealthMilestones){
   assert.ok(last<timeSeconds&&timeSeconds<duration);
   last=timeSeconds;
  }
  assert.ok(script.addWindows.length<=8);
  script.addWindows.forEach(({targetKey,spawnTimeSeconds,despawnTimeSeconds},i)=>{
   assert.equal(targetKey,"target-"+(i+1));
   assert.ok(spawnTimeSeconds>=0&&spawnTimeSeconds<despawnTimeSeconds&&despawnTimeSeconds<=duration);
  });
  for(const {spellId,start,end} of script.damageWindows){
   assert.ok([1272794,1287664,1293889,1294510].includes(spellId));
   assert.ok(start>=0&&end>start&&end<=duration);
  }
 }
}
const dragon=raids.create("Onyxia",100);
assert.equal(dragon.bossHealthMilestones[0].healthPercent,65);
assert.equal(dragon.bossHealthMilestones[1].healthPercent,40);
assert.ok(dragon.addWindows.every(a=>a.spawnTimeSeconds>=35&&a.despawnTimeSeconds<=60));
assert.equal(raids.create("The Wild King",120).addWindows[7].spawnTimeSeconds,64);
assert.equal(raids.create("",120).enabled,false);
console.log("22 Forever encounter presets passed at four fight lengths.");
assert.equal(raids.roster.filter(([,name])=>raids.describe(name).sample).length,20);
assert.deepEqual(Array.from(raids.describe("Onyxia").sample),[607,92,40]);
assert.equal(raids.describe("Sonya Darkhallow").sample,undefined);
assert.equal(raids.describe("Deepscar Matriarch").sample,undefined);
const crystal=raids.create("Elder Minderel",195).damageWindows;
assert.equal(JSON.stringify(crystal.map(w=>[w.start,w.end])),JSON.stringify([[106.1,116.1],[147.5,157.5],[192.5,195]]));
assert.equal(raids.create("Elder Minderel",90).damageWindows.length,0);
