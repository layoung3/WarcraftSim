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
  assert.ok(script.addWindows.length<=32);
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
const spans=(boss,seconds)=>JSON.stringify(raids.create(boss,seconds).addWindows.map(w=>[w.spawnTimeSeconds,w.despawnTimeSeconds]));
assert.deepEqual(Array.from(raids.create('Old Gloomlurker',1200).addWindows,a=>a.cleaveGroup),[1,2,3,4,5,6,7,8]);
assert.equal(spans('Old Gloomlurker',90),'[[40,56],[82,90]]');
assert.equal(spans('Well of Sorrow',72),'[[32,47],[32,47],[32,47]]');
assert.equal(spans('Well of Sorrow',120),'[[32,47],[32,47],[32,47],[72,87],[72,87],[72,87],[112,120],[112,120],[112,120]]');
assert.equal(spans('Elder Minderel',130),'[[7,62],[7,88],[66,82],[66,82],[66,82],[66,82],[126,130],[126,130],[126,130],[126,130]]');
assert.equal(raids.create('Bandalar',176).addWindows.length,21);
const haunted=raids.create('Kathris the Haunted',200,'arcane').addWindows;
assert.equal(haunted.length,23);
for(const [start,count] of [[44.8,5],[98.6,8],[159.6,10]])
 assert.equal(haunted.filter(a=>a.spawnTimeSeconds===start).length,count);
assert.ok(haunted.every(a=>a.mageAoe.flamestrikeCoveragePercent===25 && a.mageAoe.excludeBoss && a.mageAoe.mode==='priority' &&
 a.mageAoe.priority[0]==='arcane-explosion'));
assert.ok(raids.create('Kathris the Haunted',200,'fire').addWindows.every(a=>a.mageAoe.mode==='auto'));
assert.equal(raids.create('Ancient of Decay',181).addWindows.length,0);
const [swap,possession]=raids.create('Gharalis the Abyssal',200).damageWindows;
assert.ok(swap.isTransition && swap.start===107.65 && swap.end===possession.start);
assert.equal(possession.end,175);
const battalion=raids.create('Time-Lost Battalion',357.953);
assert.equal(battalion.addWindows.length,0);
assert.deepEqual(Array.from(battalion.bossWindows,w=>w.boss),[1,2,3,3,1,2,3,3]);
assert.deepEqual(Array.from(battalion.bossWindows,w=>w.cleaveFrom).filter(Number.isFinite),[118.33,182.63]);
assert.equal(raids.groupWaves([1,1,2,2].map(cleaveGroup=>({spawnTimeSeconds:10,despawnTimeSeconds:25,cleaveGroup}))).length,2);
