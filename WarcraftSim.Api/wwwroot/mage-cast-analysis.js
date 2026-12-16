"use strict";
(function(){
 // Rank IDs aligned with wowsims/forever 91da52d, sim/mage/spell_data_auto_gen.go.
 const spells={
  "arcane-blast":[400574, 1239696, 1239697, 1239699, 1239700],
  "arcane-explosion":[1449, 8437, 8438, 8439, 10201, 10202],
  "arcane-missiles":[5143, 5144, 5145, 8416, 8417, 10211, 10212, 25345],
  "arcane-power":[12042],
  "arcane-wrath":[1326079, 1326080, 1326081, 1326082],
  "blast-wave":[11113, 13018, 13019, 13020, 13021],
  "blizzard":[10, 6141, 8427, 10185, 10186, 10187],
  "cold-snap":[12472],
  "combustion":[11129],
  "cone-of-cold":[120, 8492, 10159, 10160, 10161],
  "evocation":[12051],
  "fire-blast":[2136, 2137, 2138, 8412, 8413, 10197, 10199],
  "fireball":[133, 143, 145, 3140, 8400, 8401, 8402, 10148, 10149, 10150, 10151, 25306],
  "flamestrike":[2120, 2121, 8422, 8423, 10215, 10216],
  "frost-nova":[122, 865, 6131, 10230],
  "frostbolt":[116, 205, 837, 7322, 8406, 8407, 8408, 10179, 10180, 10181, 25304],
  "frostfire-bolt":[401502, 1237312, 1237313],
  "ice-barrier":[11426, 13031, 13032, 13033],
  "ice-block":[11958],
  "ice-lance":[1312002, 400640, 1240044, 1240045, 1240046, 1240047],
  "mage-armor":[6117, 22782, 22783],
  "mana-shield":[1463, 8494, 8495, 10191, 10192, 10193],
  "presence-of-mind":[12043],
  "pyroblast":[11366, 12505, 12522, 12523, 12524, 12525, 12526, 18809],
  "scorch":[2948, 8444, 8445, 8446, 10205, 10206, 10207],
 };
 const byId=new Map(Object.entries(spells).flatMap(([key,ids])=>ids.map(id=>[id,key])));
 const orderable=new Set(Object.keys(spells).filter(k=>k!=='evocation'));
 // WCL emits triggered events alongside player actions. In the sampled
 // Forever reports 10274 occurs in bursts of up to five missiles.
 function actions(group){
  let lastPulse=-Infinity,pulses=0;
  group.pulses=0;group.barrages=0;
  group.casts=group.casts.filter(c=>{
   if(c.id===400589){group.barrages++;return false;}
   if(c.id!==10274)return true;
   group.pulses++;
   if(c.time-lastPulse>1200||pulses===5)pulses=0;
   lastPulse=c.time;
   c.ability='arcane-missiles';
   return ++pulses===1;
  });
 }
 function analyze(input){
  const parses=input?.parses??[input],result=[];
  if(!Array.isArray(parses))throw Error('Expected an array of parses.');
  for(const [index,parse] of parses.entries()){
   const report=parse?.data?.reportData?.report??parse;
   const events=report?.events??report;
   if(events?.nextPageTimestamp!=null)throw Error('This export is paginated. Combine all pages of the fight first.');
   const rows=events?.data??events;
   if(!Array.isArray(rows))throw Error('Expected a list of cast events or report.events.data.');
   const groups=new Map();
   for(const event of rows){
    if(event?.type!=='cast'||!Number.isFinite(event.timestamp))continue;
    const source=String(event.sourceID??event.source?.id??'unknown');
    if(parse.sourceID!=null&&String(parse.sourceID)!==source)continue;
    const key=source+'/'+(event.fight??event.fightID??'');
    if(!groups.has(key))groups.set(key,{source,casts:[],fight:event.fight??event.fightID});
    const id=event.abilityGameID??event.ability?.guid;
    const name=event.ability?.name??event.abilityName;
    const ability=byId.get(Number(id))||String(name??('#'+(id??'?'))).trim().toLowerCase().replace(/\s+/g,'-');
    groups.get(key).casts.push({time:event.timestamp,ability,id:Number(id)});
   }
   for(const group of groups.values()){
    group.casts.sort((a,b)=>a.time-b.time);
    actions(group);
    if(!group.casts.length)continue;
    if(groups.size===1){
     if(Number.isFinite(parse.dps)&&parse.dps>=0)group.dps=parse.dps;
     if(Number.isFinite(parse.endTime)&&Number.isFinite(parse.startTime)&&parse.endTime>parse.startTime)
      group.duration=(parse.endTime-parse.startTime)/1000;
    }
    const rank=parse.rankPercent;
    // Never propagate one rank to unrelated players/fights in the same report.
    group.rank=groups.size===1&&Number.isFinite(rank)&&rank>=0&&rank<=100?rank:null;
    group.label=[parse.label||'Parse '+(index+1),group.fight!=null?'Fight '+group.fight:'',
     'Source '+group.source,group.rank==null?'Unranked':group.rank+' percentile'].filter(Boolean).join(' · ');
    group.start=Number.isFinite(parse.startTime)?parse.startTime:group.casts[0].time;
    group.hasPull=Number.isFinite(parse.startTime);
    group.priority=[...new Set(group.casts.map(e=>e.ability).filter(k=>orderable.has(k)))];
    result.push(group);
   }
  }
  if(!result.length)throw Error('No completed casts. Expected type "cast" and timestamps in milliseconds.');
  return result;
 }
 function counts(events){
  const map=new Map();
  for(const {ability} of events)map.set(ability,(map.get(ability)||0)+1);
  return map;
 }
 if(typeof module!=='undefined'){module.exports={analyze,counts};return;}
 const $=id=>document.getElementById(id);
 const player=$('castPlayer'),file=$('castFile'),draft=$('castDraft'),root=$('castAnalysis');
 let parses=[],sim=null,revision=0;
 const node=(tag,text)=>{const el=document.createElement(tag);el.textContent=text;return el;};
 function draw(){
  root.replaceChildren();draft.disabled=true;
  const group=parses[player.value];
  if(!group)return;
  const {casts,start,priority}=group;
  const logCounts=counts(casts),compared=counts(sim?.casts||[]);
  const opener=casts.slice(0,12).map(c=>((c.time-start)/1000).toFixed(1)+'s '+c.ability).join(' → ');
  root.append(node('h3','Opener from '+(group.hasPull?'pull':'first cast')),node('p',opener),
   node('p',casts.length+' completed casts · '+((casts.at(-1).time-casts[0].time)/1000).toFixed(1)+'s from first to last cast. '+
    (sim?'Last simulation · '+sim.spec+' · '+sim.duration+'s. Compare raw counts only for similar fight lengths.':'Run with timeline capture to compare counts.')));
  if(group.dps!=null){
   const comparison=Number.isFinite(sim?.dps)?' · Simulation '+sim.dps.toFixed(1)+' DPS. Gear, buffs, targets and scoring can differ.':'';
   root.append(node('p','Log '+group.dps.toFixed(1)+' DPS'+(group.duration?' over '+group.duration.toFixed(1)+'s':'')+comparison));
  }
  if(group.pulses||group.barrages)root.append(node('p',group.barrages+' Missile Barrage events excluded. '+
   group.pulses+' missile pulses grouped into estimated channels of up to five. Timing uses the first pulse.'));
  const wrap=node('div','');wrap.className='table-wrap';
  const table=node('table','');
  const header=table.createTHead().insertRow();
  for(const title of ['Ability','Log casts','Log share','Sim casts','First use'])header.append(node('th',title));
  const body=table.createTBody(),first=new Map();
  for(const c of casts)if(!first.has(c.ability))first.set(c.ability,c.time);
  for(const key of new Set([...logCounts.keys(),...compared.keys()])){
   const row=body.insertRow(),n=logCounts.get(key)||0;
   for(const value of [key,n,(100*n/casts.length).toFixed(1)+'%',sim?compared.get(key)||0:'—',
     n?((first.get(key)-start)/1000).toFixed(2)+'s':'—'])row.insertCell().textContent=value;
  }
  wrap.append(table);root.append(wrap);
  const skipped=[...logCounts.keys()].filter(key=>!orderable.has(key));
  root.append(node('p','Draft follows first use, once per supported ability. '+(skipped.length?'Excluded from draft · '+skipped.join(', '):'')));
  draft.disabled=!priority.length;
 }
 function filter(){
  player.replaceChildren();
  parses.forEach((group,i)=>{if(!$('castTop').checked||group.rank>=99)player.add(new Option(group.label,i));});
  $('castStatus').textContent=player.length+' of '+parses.length+' player logs. Supplied percentiles are unverified.';
  draw();
 }
 file.onchange=async()=>{
  const token=++revision,selected=file.files[0];
  parses=[];filter();
  if(!selected)return;
  try{
   if(selected.size>25*1024*1024)throw Error('Choose a JSON export under 25 MB.');
   const text=await selected.text();
   if(token!==revision)return;
   parses=analyze(JSON.parse(text));filter();
  }catch(e){if(token===revision)$('castStatus').textContent=e.message;}
 };
 $('castTop').onchange=filter;player.onchange=draw;
 draft.onclick=()=>{
  const field=$('priorityText');
  field.value=parses[player.value].priority.join('\n');
  field.dispatchEvent(new Event('input',{bubbles:true}));
  $('priorityStatus').textContent='Log draft only. Put the filler last and review learned spells before Apply. Custom priorities can change proc behavior.';
  field.closest('details').open=true;field.focus();
 };
 document.addEventListener('warcraftsim:simulation-complete',({detail})=>{
  const setup=detail.originalSimulationRequest?.mage;
  const casts=(detail.rawServerResponse?.sim?.run?.timeline||[]).filter(e=>e.type===4&&e.sourceActorKey==='mage')
   .map(e=>({ability:e.abilityKey}));
  sim=setup&&casts.length?{casts,spec:setup.specialization,duration:setup.durationSeconds,dps:detail.combatSummary?.dps}:null;
  draw();
 });
 const sync=()=>{$('mageCasts').hidden=$('mageSettings').hidden;};
 new MutationObserver(sync).observe($('mageSettings'),{attributes:true,attributeFilter:['hidden']});sync();
})();
