"use strict";
const assert = require("node:assert/strict");
const { inspectMage } = require("../WarcraftSim.Api/wwwroot/solo-dps-insights.js");
const mage = { abilities: { evocation: { castStartedCount: 1 } } };
const cast = { sourceActorKey:"mage", type:3, abilityKey:"evocation", timeSeconds:12 };
const gain = { sourceActorKey:"mage", targetActorKey:"mage", type:8, resourceKey:"mana",
  abilityKey:"mage-set-energize", timeSeconds:0, amount:200, resourceTotalAfter:1000 };
const sim = {
  cooldownsByAbility: { "cold-snap":600, evocation:420 },
  run: {
    summary: { actorSummaries:{ mage } },
    timeline: [
      { ...gain, timeSeconds:-2, amount:-200, abilityKey:"mage-armor", resourceTotalAfter:800 },
      gain,
      { ...gain, amount:0 },
      { ...gain, targetActorKey:"target" },
      { ...gain, resourceKey:"rage" },
      cast,
      { ...cast, sourceActorKey:"other" },
      { ...cast, type:28 },
      { ...gain, abilityKey:"evocation", amount:300, resourceTotalAfter:null, timeSeconds:14 }
    ],
    customMetrics: {
      "equipment-slot-a-activations":3,
      "equipment-slot-a-uptime-seconds":12.5,
      "equipment-slot-a-resource":500,
      "equipment-slot-b-damage":167
    }
  }
};
const result = inspectMage(sim);
assert.deepEqual(result.mana.map(s=>[s.time,s.balance]),[[-2,800],[0,1000],[0,1000]]);
assert.deepEqual([...result.returns],[
  ["mage-set-energize",{ amount:200,count:2 }],
  ["evocation",{ amount:300,count:1 }]
]);
assert.deepEqual(result.cooldowns,[
  { key:"evocation",seconds:420,count:1,times:[12] },
  { key:"cold-snap",seconds:600,count:0,times:[] }
]);
assert.deepEqual(result.effects,[
  { key:"slot-a",count:3,uptime:12.5,resource:500,damage:undefined,healing:undefined }
]);
delete sim.run.timeline;
const uncaptured = inspectMage(sim);
assert.equal(uncaptured.mana.length,0);
assert.deepEqual(uncaptured.cooldowns[0],{key:"evocation",seconds:420,count:1,times:[]});
assert.deepEqual(uncaptured.effects,result.effects);
console.log("Mage mana, equipment and cooldown reports passed.");
