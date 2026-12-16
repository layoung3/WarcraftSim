"use strict";
(()=>{
 const node=(tag,text='',cls='')=>{const el=document.createElement(tag);el.textContent=text;el.className=cls;return el;};
 const human=text=>text.replaceAll('-',' ').replace(/\b\w/g,x=>x.toUpperCase());
 const fmt=value=>Number(value).toFixed(2);
 const signed=value=>(value>0?'+':'')+fmt(value);
 function chart(parent,heading,rows){
  parent.append(node('h2',heading));
  const peak=Math.max(.001,...rows.map(r=>Math.abs(r[1])));
  for(const [label,value,summary] of rows){
   const row=node('div','','chart-row'),bar=node('i');
   bar.style.width=100*Math.abs(value)/peak+'%';
   if(value<0)bar.style.background='#ea9b85';
   row.append(node('span',label),bar,node('span',summary));parent.append(row);
  }
 }
 // Maintain the same relative phase, vulnerability and add timings across
 // durations. Cooldowns and rotation thresholds stay in real seconds.
 function rescale(config,duration){
  const copy=structuredClone(config),mage=copy.mage,script=mage.soloEncounter;
  const ratio=duration/mage.durationSeconds;
  mage.durationSeconds=duration;mage.captureTimeline=false;
  const scale=t=>Math.round(t*ratio*1000)/1000;
  for(const phase of script?.bossHealthMilestones||[])phase.timeSeconds=scale(phase.timeSeconds);
  for(const add of script?.addWindows||[]){
   add.spawnTimeSeconds=scale(add.spawnTimeSeconds);
   if(add.despawnTimeSeconds!=null)add.despawnTimeSeconds=scale(add.despawnTimeSeconds);
   for(const phase of add.healthMilestones||[])phase.timeSeconds=scale(phase.timeSeconds);
  }
  for(const win of script?.damageWindows||[]){win.start=scale(win.start);win.end=scale(win.end);}
  return copy;
 }
 let pending;
 document.addEventListener('warcraftsim:simulation-complete',({detail})=>{
  pending?.abort();
  const panel=document.getElementById('mageInsights'),setup=detail.originalSimulationRequest;
  panel.replaceChildren();panel.hidden=!setup?.mage;
  if(panel.hidden)return;
  const sim=detail.rawServerResponse.sim,summary=sim.run.summary,actor=summary.actorSummaries.mage;
  const duration=setup.mage.durationSeconds,damage=Object.entries(sim.damageByAbility||{}).filter(([,v])=>v>0);
  const total=damage.reduce((v,[,amount])=>v+amount,0);
  chart(panel,'Damage by spell · representative run',damage.sort((a,b)=>b[1]-a[1]).map(([key,v])=>
   [human(key),v,fmt(v/duration)+' DPS · '+fmt(100*v/total)+'%']));
  const events=(sim.run.timeline||[]).filter(e=>e.type===6&&e.sourceActorKey==='mage');
  if(events.length){
   const targets=new Map();
   for(const event of events)targets.set(event.targetActorKey,(targets.get(event.targetActorKey)||0)+event.amount);
   chart(panel,'Damage by target',[...targets].map(([key,v])=>[key==='target'?'Boss':human(key||'Unknown'),v,fmt(v)+' damage']));
   panel.append(node('p',events.filter(e=>e.resultKey==='miss').length+' misses across '+events.length+' damage events, including periodic ticks.','inline-note'));
  }
  panel.append(node('h2','Mana & procs'));
  const metrics=node('div','','result-metrics');
  for(const [label,value] of [
   ['Mana left',fmt(sim.endingMana)+' / '+fmt(sim.maximumMana)],
   ['First mana shortage',actor.firstResourceStarvedAtSeconds==null?'Never':fmt(actor.firstResourceStarvedAtSeconds)+' s'],
   ['Mana starved',fmt(actor.resourceStarvedSeconds)+' s'],['Evocation mana',fmt(sim.manaRestoredByEvocation)],
   ['Potion mana',fmt(sim.manaRestoredByPotions)],['Clearcasting used',sim.clearcastingConsumed+' / '+sim.clearcastingProcs],
   ['Missile Barrage',sim.missileBarrageProcs],['Fingers of Frost',sim.fingersOfFrostProcs],
   ['Heating Up Pyroblasts',sim.heatingUpPyroblasts],['Ignite damage',fmt(sim.igniteDamage)]]){
    const cell=node('div');cell.append(node('span',label),node('strong',value));metrics.append(cell);
  }
  panel.append(metrics,node('h2','Explore this build'),node('p','Uses the saved run above, including gear, talents and fight settings. Fight length scales phase and add timings proportionally. Cooldowns keep their normal lengths.','inline-note'));
  const controls=node('div','','toolbar'),label=node('label','Runs per point'),count=node('input');
  count.type='number';count.min=1;count.max=100;count.value=detail.iterationStatistics?.iterations||10;
  label.append(count);
  const stats=node('button','Stat scaling','subtle'),length=node('button','DPS by fight length','subtle'),stop=node('button','Stop','subtle');
  stop.hidden=true;stop.onclick=()=>pending?.abort();
  controls.append(label,stats,length,stop);
  const message=node('p','','inline-note'),scaling=node('div'),lengths=node('div');
  message.setAttribute('role','status');panel.append(controls,message,scaling,lengths);
  async function calculate(mode){
   if(!count.value||!count.reportValidity())return;
   const iterations=count.valueAsNumber,controller=new AbortController();
   pending=controller;stats.disabled=length.disabled=count.disabled=true;stop.hidden=false;
   const post=async(route,data)=>{
    const r=await fetch('/api/forever/'+route,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(data),signal:controller.signal});
    const result=await r.json();if(!r.ok)throw Error(result.error||JSON.stringify(result));return result;
   };
   try{
    if(mode==='stats'){
     message.textContent='Running six paired stat comparisons…';
     const report=await post('character/mage-scaling',{setup,iterations});
     scaling.replaceChildren();
     chart(scaling,'Stat scaling · '+iterations+' runs · '+fmt(report.baselineDps)+' baseline DPS',
      report.results.map(r=>['+'+r.amount+(r.stat.endsWith('percent')?'% ':' ')+human(r.stat.replace('-percent','')),r.delta,
       signed(r.delta)+' DPS'+(r.standardError==null?'':' ± '+fmt(r.standardError))]));
     scaling.append(node('p','Change in mean DPS ± one standard error. Small changes can be lost in sampling noise.','inline-note'));
    }else{
     const points=[...new Set([.5,.75,1,1.25,1.5,2].map(f=>Math.min(1200,Math.max(1,Math.round(duration*f*1000)/1000))))];
     const rows=[];
     for(const seconds of points){
      message.textContent='Simulating '+seconds+' seconds…';
      const data=await post('shared/simulate-iterations',{configuration:rescale(setup,seconds),iterations});
      rows.push([seconds+' s',data.dps.mean,fmt(data.dps.mean)+' DPS']);
     }
     lengths.replaceChildren();chart(lengths,'Fight length · '+iterations+' runs per duration',rows);
    }
    message.textContent='';
   }catch(e){message.textContent=controller.signal.aborted?'Analysis stopped.':e.message;}
   finally{stats.disabled=length.disabled=count.disabled=false;stop.hidden=true;}
  }
  stats.onclick=()=>calculate('stats');length.onclick=()=>calculate('length');
 });
})();
