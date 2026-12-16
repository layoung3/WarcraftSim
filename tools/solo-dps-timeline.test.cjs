'use strict';
const assert=require('node:assert/strict');
const {indexEvents,inspect}=require('../WarcraftSim.Api/wwwroot/solo-dps-timeline.js');
const cast={type:3,timeSeconds:-2,abilityKey:'bolt',sourceActorKey:'mage',abilityExecutionId:'abc'};
const impact={...cast,timeSeconds:0,type:6,targetActorKey:'target',amount:30};
const data=indexEvents([cast,{...cast,type:4,timeSeconds:0},impact,
 {...impact,timeSeconds:5,targetActorKey:'target-1',amount:40,isCritical:true},
 {...impact,type:6,sourceActorKey:'target',targetActorKey:'mage',amount:900},
 {...impact,abilityExecutionId:null,sourceActorKey:'pet',targetActorKey:'add-2',amount:12,timeSeconds:9},
 {...impact,abilityExecutionId:null,amount:0,resultKey:'miss',timeSeconds:10}]);
const result=inspect(data,10);
assert.equal(result.damage,82);
assert.equal(result.dps,8.2);
assert.equal(result.count,4);
assert.equal(result.groups.length,3);
assert.equal(result.groups[0].cast.length,2);
assert.equal(result.groups[0].hits.length,2);
assert.equal(result.groups[1].cast.length,0);
assert.deepEqual(result.bins.map(b=>b.damage),[30,52]);
assert.equal(inspect(data,10,{end:5}).count,1);
assert.equal(inspect(data,10,{start:5}).count,3);
assert.equal(inspect(data,10,{start:5,target:'target-1'}).groups[0].cast[0].timeSeconds,-2);
assert.equal(inspect(data,10,{actor:'pet'}).damage,12);
assert.equal(inspect(data,10,{spell:'fireball'}).count,0);
assert.equal(inspect(data,10,{width:4}).bins.at(-1).end,10);
