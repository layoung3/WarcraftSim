"use strict";
// Roster and spell IDs from https://metammo.com/wow-forever/raids/{zone}.
// Fractional templates are assumptions. Crystallize uses measured event times.
const ForeverRaids=(()=>{
 const barrow="Barrow Deeps",hyjal="Hyjal Summit",onyxia="Onyxia’s Lair";
 const roster=[
  [barrow,"Deepscar Matriarch"],
  [barrow,"Khalith the Dreadspinner","Life Mate (1308290). Both targets remain active.", "pair"],
  [barrow,"Elder Tangleclaw","Summon Totem (1298801) and Earth Totem (1299020). One two-totem wave with four Rumblers.", "totems"],
  [barrow,"Well of Sorrow","Three adds from 32s every 40s. Assumes 15s uptime, up to ten full waves.","well"],
  [barrow,"Amethrax","Amethyst Attunement (1304518) has no confirmed player damage coefficient."],
  [barrow,"Del'lynar Songwood","Astral Presence (1297871) excludes immune images. Time Stop is outside this benchmark."],
  [barrow,"Ravus and Darlissa","Eternal Bondage (1292353, 1292357). Both targets remain active.", "pair"],
  [barrow,"Sonya Darkhallow"],
  [hyjal,"Bandalar","Seven adds per wave, first contacts at 26s and 88s. Staggered arrivals, estimated 18s uptime.","guardian"],
  [hyjal,"Ancient of Decay","Marked for Detonation (1258041). No movement penalty assumed."],
  [hyjal,"Time-Lost Battalion","Vaelorian, Basaltus and Astraea rotate twice. Short overlaps and Prismatic Aegis gaps estimated from Colomage’s 357.953 s kill. Soldiers omitted.", "battalion"],
  [hyjal,"Sylvestris Dusksong","Stormwraith shares health (1272446). Elune’s Grace reduces boss damage taken by 99%.","pair",1272794],
  [hyjal,"Old Gloomlurker","Renewing Fog (1289927). Assumes successful kiting out of healing range. One add every 42s from 40s for 16s, up to eight. Each stays outside cleave range.","fog"],
  [hyjal,"Gharalis the Abyssal","A 0.35s target swap just before Unstable Possession, then +20% damage until the estimated second swap. One active damage target.",null,1287664],
  [hyjal,"Kathris the Haunted","Aura of Fear (1294620). Waves of 5, 8 and 10 adds outside boss AoE range. No control loss assumed.","haunted"],
  [hyjal,"Elder Minderel","Crystallize increases Fire damage taken by 25%. Estimated from 8 kills, first window at 106.1s (observed 97–253s). Two early adds plus four adds per wave every 60s from 66s, up to seven waves.","elders",1293889],
  [hyjal,"Anara Chillwind","Singularity (1293989). Assumes successful avoidance."],
  [hyjal,"Tracker Stillwind"],
  [hyjal,"Council of Thorns","Council size and co-target uptime are assumptions.","pack"],
  [hyjal,"The Wild King","Kingly Conviction prevents boss damage. Convoke (1269047) summons spirits every 8s. First eight modeled.", "spirits",1294510],
  [hyjal,"Nythus the Dreambound","Unstable Dream (1270810) mana bonus excluded pending uptime."],
  [onyxia,"Onyxia","Dragonkin. Air phase at 65–40% with two whelp waves. Mage retains ranged uptime. Fear and movement excluded.","whelps"]
 ];
 // WCL zones 3001–3003, 2026-12-16. Seconds, distinct kills, players.
 // See docs/audits/Forever-Mage-logs.md for selection and limitations.
 const samples=new Map(Object.entries({
  "Onyxia": [607.0, 92, 40],
  "Bandalar": [176.2, 98, 20],
  "Old Gloomlurker": [154.7, 87, 20],
  "Gharalis the Abyssal": [175.9, 97, 20],
  "Kathris the Haunted": [229.0, 97, 20],
  "Ancient of Decay": [181.0, 98, 20],
  "Time-Lost Battalion": [308.4, 97, 20],
  "Sylvestris Dusksong": [269.3, 95, 20],
  "Anara Chillwind": [134.3, 97, 20],
  "Elder Minderel": [310.8, 93, 20],
  "Tracker Stillwind": [238.6, 89, 20],
  "Council of Thorns": [288.9, 79, 20],
  "Nythus the Dreambound": [282.8, 79, 20],
  "The Wild King": [470.5, 66, 20],
  "Elder Tangleclaw": [177.7, 99, 10],
  "Khalith the Dreadspinner": [183.4, 100, 10],
  "Well of Sorrow": [161.4, 99, 10],
  "Amethrax": [179.0, 99, 10],
  "Del'lynar Songwood": [235.8, 97, 10],
  "Ravus and Darlissa": [298.3, 75, 10]
}));
 function describe(name){
  const [raid,,notes,pattern,id]=roster.find(r=>r[1]===name)||[];
  const path=raid===barrow?'barrow-deeps':raid===hyjal?'hyjal-summit':'onyxias-lair';
  return {raid,pattern,id,sample:samples.get(name),notes:notes||'No confirmed damage mechanic. Single-target benchmark only.',
   url:raid===onyxia?'https://wowfdb.com/zones/onyxia-s-lair/bosses/':'https://metammo.com/wow-forever/raids/'+path};
 }
 function create(profile,duration,spec){
  if(!profile)return {enabled:false,startingHealthPercent:100,bossHealthMilestones:[],addWindows:[]};
  const {raid,pattern,id}=describe(profile);
  if(!raid||!Number.isFinite(duration)||duration<1||duration>1200)throw Error('Check raid and fight duration.');
  const time=f=>Number((duration*f).toFixed(3));
  const bossHealthMilestones=(pattern==='whelps'?[65,40,20]:[75,50,35,20]).map(healthPercent=>({
   healthPercent,timeSeconds:time(1-healthPercent/100)
  }));
  const addWindows=[];
  if(pattern==='battalion'){
   // Positive raid damage and Aegis events from cTYmq62BCG4F978Z, fight 37.
   // Only allow cleave where one source hit both bosses together.
   const names=['Vaelorian','Basaltus','Astraea'];
   const scale=t=>time(t/357.953);
   const bossWindows=[
    [1,0,50.70],[2,38.85,122.80],[3,112.56,140.96,118.33],
    [3,155.85,185.87],[1,180.30,241.37,182.63],[2,244.96,286.54],
    [3,289.67,318.51],[3,335.07,352.63]
   ].map(([boss,from,to,join])=>({boss,name:names[boss-1],start:scale(from),end:scale(to),
    cleaveFrom:join===undefined?null:scale(join)}));
   return {profile,enabled:true,startingHealthPercent:100,bossHealthMilestones,addWindows,bossWindows,damageWindows:[]};
  }
  function wave(count,spawnTimeSeconds,despawnTimeSeconds){
   for(let i=0;i<count;i++)addWindows.push({targetKey:'target-'+(addWindows.length+1),spawnTimeSeconds,
    despawnTimeSeconds,startingHealthPercent:100,healthMilestonesRelativeToSpawn:false,
    healthMilestones:pattern==='pair'?bossHealthMilestones.map(p=>({...p})):[]});
  }
  // Observed damage spans are proxies for availability, not exact spawns.
  // Sample and limitations: docs/audits/Forever-Mage-benchmark.md.
  function timed(count,start,end){
   if(start<duration)wave(Math.min(count,32-addWindows.length),start,Math.min(end,duration));
  }
  switch(pattern){
   case 'guardian':
    for(let start=26;start<duration&&addWindows.length<28;start+=62)
     for(const offset of [0,2,4,5,7,9,10])timed(1,start+offset,start+offset+18);
    break;
   case 'haunted':
    // Median first damage and individual add lifetimes across six kills.
    for(const [count,fraction,life] of [[5,.224,14],[8,.493,15],[10,.798,13]]){
     const start=time(fraction);
     timed(count,start,start+life);
    }
    for(const add of addWindows)add.mageAoe={
     mode:spec==='arcane'?'priority':'auto',priority:['arcane-explosion'],
     excludeBoss:true,delaySeconds:0,stopEarlySeconds:0,flamestrikeCoveragePercent:25
    };
    break;
   case 'fog':
    for(let start=40;start<duration&&addWindows.length<8;start+=42)timed(1,start,start+16);
    addWindows.forEach((add,i)=>{add.cleaveGroup=i+1;});
    break;
   case 'well':
    for(let start=32;start<duration&&addWindows.length<30;start+=40)timed(3,start,start+15);
    break;
   case 'elders':
    timed(1,7,62);timed(1,7,88);
    for(let start=66;start<duration&&addWindows.length<30;start+=60)timed(4,start,start+16);
    break;
   case 'pair':wave(1,0,duration);break;
   case 'pack':wave(2,0,duration);break;
   case 'totems':wave(2,time(.25),time(.45));wave(4,time(.3),time(.5));break;
   case 'whelps':wave(5,time(.35),time(.45));wave(3,time(.5),time(.6));break;
   case 'spirits':for(let t=8;t<duration&&t<=64;t+=8)wave(1,t,Math.min(duration,t+6));break;
  }
  const damageWindows=[];
  if(id===1293889){
   // Crystallize first application varies by pull. Later intervals stabilize.
   for(let start=106.1;start<duration;start=start===106.1?147.5:start+45)
    damageWindows.push({spellId:id,start,end:Math.min(duration,start+10)});
  }else if(id===1287664){
   const start=time(.54);
   damageWindows.push({spellId:id,start:Number((start-.35).toFixed(3)),end:start,isTransition:true},
    {spellId:id,start,end:time(.875)});
  }else if(id)damageWindows.push({spellId:id,start:time(.4),end:time(.5)});
  return {profile,enabled:true,startingHealthPercent:100,bossHealthMilestones,addWindows,damageWindows};
 }
 function groupWaves(windows){
  const groups=new Map();
  for(const add of windows){
   const key=JSON.stringify([add.spawnTimeSeconds,add.despawnTimeSeconds,add.cleaveGroup,!!add.preferCleaveGroup,add.mageAoe,add.warlockAoe]);
   if(!groups.has(key))groups.set(key,[]);
   groups.get(key).push(add);
  }
  return [...groups.values()].sort((a,b)=>a[0].spawnTimeSeconds-b[0].spawnTimeSeconds);
 }
 return {roster,describe,create,groupWaves};
})();
