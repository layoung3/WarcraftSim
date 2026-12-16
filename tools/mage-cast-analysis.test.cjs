const assert=require('node:assert/strict');
const {analyze,counts}=require('../WarcraftSim.Api/wwwroot/mage-cast-analysis.js');
const data=[
 {type:'cast',sourceID:1,timestamp:3000,abilityGameID:10151},
 {type:'cast',sourceID:1,timestamp:1000,ability:{guid:18809}},
 {type:'begincast',sourceID:1,timestamp:1200,abilityGameID:10151},
 {type:'cast',sourceID:2,timestamp:0,abilityGameID:10181},
 {type:'cast',sourceID:1,timestamp:5000,ability:{name:'Fireball'}},
 {type:'cast',sourceID:1,timestamp:6000,abilityGameID:12051}
];
const [a,b]=analyze({rankPercent:99,data:{reportData:{report:{events:{data}}}}});
assert.equal(a.rank,null);
assert.deepEqual(b.priority,['frostbolt']);
const [log]=analyze({parses:[{sourceID:1,startTime:2000,rankPercent:99.8,events:data}]});
assert.equal(log.rank,99.8);
assert.equal(log.casts[0].time-log.start,-1000);
assert.deepEqual(log.priority,['pyroblast','fireball']);
assert.equal(counts(log.casts).get('fireball'),2);
assert.throws(()=>analyze({events:{nextPageTimestamp:6001,data}}),/paginated/);
assert.throws(()=>analyze([]),/No completed/);
console.log('Cast order, rank, source attribution, pagination and unknown-event checks passed.');
