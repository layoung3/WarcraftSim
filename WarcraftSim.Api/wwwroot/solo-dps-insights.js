"use strict";
(()=>{
 const node=(tag,text='',cls='')=>{const el=document.createElement(tag);el.textContent=text;el.className=cls;return el;};
 const human=text=>text.replaceAll('-',' ').replace(/\b\w/g,x=>x.toUpperCase());
 const fmt=value=>Number(value).toFixed(2);
 const signed=value=>(value>0?'+':'')+fmt(value);
 function inspectMage(sim){
  const mana=[],returns=new Map(),starts=new Map();
  const metrics=sim.run.customMetrics||{},abilities=sim.run.summary.actorSummaries.mage.abilities||{};
  for(const event of sim.run.timeline||[]){
   const key=event.abilityKey||event.effectKey||'unknown';
   // Channels also emit a cast start. Counting the channel event would duplicate uses.
   if(event.type===3&&event.sourceActorKey==='mage'){
    if(!starts.has(key))starts.set(key,[]);
    starts.get(key).push(event.timeSeconds);
   }
   if(event.type!==8||event.resourceKey!=='mana'||(event.targetActorKey??event.sourceActorKey)!=='mage')continue;
   if(Number.isFinite(event.resourceTotalAfter))
    mana.push({key,time:event.timeSeconds,balance:event.resourceTotalAfter,delta:event.amount});
   if(event.amount>0||key==='mage-set-energize'){
    const gain=returns.get(key)||{amount:0,count:0};
    gain.amount+=event.amount??0;
    gain.count++;
    returns.set(key,gain);
   }
  }
  const cooldowns=Object.entries(sim.cooldownsByAbility||{}).map(([key,seconds])=>{
   const times=starts.get(key)||[];
   return {key,seconds,times,count:abilities[key]?.castStartedCount??times.length};
  }).sort((a,b)=>b.count-a.count||a.key.localeCompare(b.key));
  const effects=[];
  for(const [metric,count] of Object.entries(metrics)){
   const match=/^equipment-(.+)-activations$/.exec(metric);
   if(!match)continue;
   const key=match[1],prefix='equipment-'+key+'-';
   effects.push({key,count,uptime:metrics[prefix+'uptime-seconds'],damage:metrics[prefix+'damage'],
    resource:metrics[prefix+'resource'],healing:metrics[prefix+'healing']});
  }
  return {mana,returns,cooldowns,effects};
 }
 if(typeof module!=='undefined'&&module.exports)module.exports={inspectMage};
 if(typeof document==='undefined')return;
 function detailsTable(parent,title,headers,rows,note){
  if(!rows.length)return;
  const details=node('details'),table=node('table'),wrap=node('div','','table-wrap');
  details.append(node('summary',title),node('p',note,'inline-note'));
  for(const [i,values] of [headers,...rows].entries()){
   const row=node('tr');
   for(const value of values)row.append(node(i?'td':'th',value));
   table.append(row);
  }
  wrap.append(table);details.append(wrap);parent.append(details);
 }
 function manaPlot(panel,samples,maximum,duration){
  if(!samples.length)return;
  const svg=(name,attributes)=>{
   const el=document.createElementNS('http://www.w3.org/2000/svg',name);
   for(const [attr,value] of Object.entries(attributes))el.setAttribute(attr,value);
   return el;
  };
  const start=Math.min(0,samples[0].time),peak=samples.reduce((p,s)=>Math.max(p,s.balance),Math.max(1,maximum));
  const x=s=>1000*(s.time-start)/(duration-start),y=s=>150*(1-s.balance/peak);
  const plot=svg('svg',{viewBox:'0 -4 1000 158',preserveAspectRatio:'none',role:'img','aria-label':'Recorded mana balances over time'});
  const marker=svg('line',{y1:0,y2:150,stroke:'#ffcf76','stroke-width':3});
  plot.append(svg('polyline',{points:samples.map(s=>x(s)+','+y(s)).join(' '),fill:'none',stroke:'#79bbdc','stroke-width':2,'vector-effect':'non-scaling-stroke'}),marker);
  const picker=node('select'),label=node('label','Inspect mana event ');
  for(const s of samples)picker.append(node('option',fmt(s.time)+' s · '+human(s.key)+' · '+signed(s.delta)+' → '+fmt(s.balance)));
  function show(i){
   picker.selectedIndex=i;
   for(const attr of ['x1','x2'])marker.setAttribute(attr,x(samples[i]));
  }
  picker.onchange=()=>show(picker.selectedIndex);
  plot.onclick=e=>{
   const bounds=plot.getBoundingClientRect(),at=1000*(e.clientX-bounds.left)/bounds.width;
   show(samples.reduce((best,s,i)=>Math.abs(x(s)-at)<Math.abs(x(samples[best])-at)?i:best,0));
  };
  const low=samples.reduce((best,s,i)=>s.balance<samples[best].balance?i:best,0);
  show(low);
  label.append(picker);
  const axis=node('div','','mana-axis');
  axis.append(node('span',start+' s'),node('span','0 – '+fmt(peak)+' mana'),node('span',duration+' s'));
  panel.append(node('h2','Mana timeline'),node('p','Lowest recorded balance '+fmt(samples[low].balance)+' at '+fmt(samples[low].time)+' s. Lines connect resource events. Passive regeneration between events is approximate.','inline-note'),plot,axis,label);
 }
 function renderDetails(panel,sim,duration){
  const {mana,returns,cooldowns,effects}=inspectMage(sim);
  if(!sim.run.timeline?.length)panel.append(node('p','Enable timeline capture in Encounter for mana history and exact cast times.','inline-note'));
  manaPlot(panel,mana,sim.maximumMana,duration);
  if(returns.size)chart(panel,'Recorded mana gains',[...returns].map(([key,g])=>
   [human(key),g.amount,fmt(g.amount)+' mana · '+g.count+' events']));
  detailsTable(panel,'Cooldown usage',['Ability','Personal cooldown','Starts','Start times (s)'],
   cooldowns.map(c=>[human(c.key),c.seconds+' s',c.count,c.times.map(fmt).join(', ')||'—']),
   'Includes interrupted starts. Shared cooldowns, resets, inventory and rotation settings affect availability. Unused spells may be disabled.');
  const amount=v=>v==null?'—':fmt(v);
  detailsTable(panel,'Equipment procs and activations',['Effect','Triggers','Uptime','Damage','Resource','Healing'],
   effects.map(e=>[human(e.key),e.count,e.uptime==null?'—':fmt(e.uptime)+' s',amount(e.damage),amount(e.resource),amount(e.healing)]),
   'Only effects with recorded activations appear. A dash means the engine supplied no value.');
  const spells=Object.entries(sim.run.summary.actorSummaries.mage.abilities||{}).filter(([,s])=>s.damageOccurrenceCount>0);
  detailsTable(panel,'Projectile timing',['Ability','Travel time (ms)'],
   spells.flatMap(([key])=>{
    const seconds=sim.run.customMetrics?.['mage-'+key+'-travel-seconds'];
    return seconds>0?[[human(key),fmt(seconds*1000)]]:[];
   }),
   'Delay from cast completion or each missile launch to impact. Travel overlaps your next action.');
  detailsTable(panel,'Damage event breakdown',['Ability','Cast starts','Events','Critical','Periodic','Channel ticks','Damage / event'],
   spells.sort((a,b)=>b[1].damageDone-a[1].damageDone).map(([key,s])=>
    [human(key),s.castStartedCount,s.damageOccurrenceCount,s.criticalDamageCount,s.periodicOccurrenceCount,s.channelTickOccurrenceCount,fmt(s.damageDone/s.damageOccurrenceCount)]),
   'Each target and tick counts separately. The average includes missed damage events.');
 }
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
  if(mage.innervateAtSeconds)mage.innervateAtSeconds=mage.innervateAtSeconds.filter(t=>t<duration);
  if(mage.evocationAtSeconds!=null&&mage.evocationAtSeconds>=duration){
   mage.evocationAtSeconds=null;
   mage.useEvocation=false;
  }
  const scale=t=>Math.round(t*ratio*1000)/1000;
  for(const phase of script?.bossHealthMilestones||[])phase.timeSeconds=scale(phase.timeSeconds);
  for(const add of script?.addWindows||[]){
   if(add.mageAoe){
    add.mageAoe.delaySeconds=scale(add.mageAoe.delaySeconds||0);
    add.mageAoe.stopEarlySeconds=scale(add.mageAoe.stopEarlySeconds||0);
   }
   add.spawnTimeSeconds=scale(add.spawnTimeSeconds);
   if(add.despawnTimeSeconds!=null)add.despawnTimeSeconds=scale(add.despawnTimeSeconds);
   for(const phase of add.healthMilestones||[])phase.timeSeconds=scale(phase.timeSeconds);
  }
  for(const win of script?.bossWindows||[]){
   win.start=scale(win.start);win.end=scale(win.end);
   if(win.cleaveFrom!=null)win.cleaveFrom=scale(win.cleaveFrom);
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
  const duration=setup.mage.durationSeconds;
  const events=(sim.run.timeline||[]).filter(e=>e.type===6&&e.sourceActorKey==='mage');
  if(events.length){
   const targets=new Map();
   for(const event of events)targets.set(event.targetActorKey,(targets.get(event.targetActorKey)||0)+event.amount);
   const targetPanel=node('details');
   targetPanel.append(node('summary','Damage by target · '+targets.size+' targets'));panel.append(targetPanel);
   const names=new Map((setup.mage.soloEncounter?.bossWindows||[]).map(w=>[w.boss===1?'target':'boss-'+w.boss,w.name]));
   chart(targetPanel,'Damage by target',[...targets].map(([key,v])=>[names.get(key)||(key==='target'?'Boss':human(key||'Unknown')),v,fmt(v)+' damage']));
   panel.append(node('p',events.filter(e=>e.resultKey==='miss').length+' misses across '+events.length+' damage events, including periodic ticks.','inline-note'));
  }
  const script=setup.mage.soloEncounter;
  const waves=script?.enabled ? ForeverRaids.groupWaves(script.addWindows||[]) : [];
  if(waves.length && events.length){
   const rows=waves.map((group,i)=>{
    const ids=new Set(group.map(add=>add.targetKey));
    const hits=events.filter(e=>ids.has(e.targetActorKey)&&e.amount>0);
    const damage=hits.reduce((sum,e)=>sum+e.amount,0);
    const targets=new Set(hits.map(e=>e.targetActorKey));
    const spells=new Map();
    for(const e of hits)spells.set(e.abilityKey,(spells.get(e.abilityKey)||0)+e.amount);
    const start=Number((group[0].spawnTimeSeconds+(group[0].mageAoe?.delaySeconds||0)).toFixed(6));
    const mana=sim.run.customMetrics?.['mage-wave-mana-at-'+start];
    return [i+1,fmt(group[0].spawnTimeSeconds),mana==null?'—':fmt(mana),targets.size+' / '+group.length,fmt(damage),
     [...spells].sort((a,b)=>b[1]-a[1]).map(([key])=>human(key||'Unknown')).join(', ')||'—'];
   });
   detailsTable(panel,'Add waves · representative run',['Wave','Spawn (s)','Mana at AoE start','Adds hit','Damage','Spells by damage'],
    rows,'Mana is sampled when the planned AoE window opens after any delay. Damage includes only the listed adds.');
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
  panel.append(metrics);
  const values=sim.run.customMetrics||{};
  if(setup.mage.innervateAtSeconds?.length)
   panel.append(node('p','External Innervate · '+setup.mage.innervateAtSeconds.map(t=>t+' s').join(', ')+
    ' · Increases Spirit regeneration. Passive gains are included in the mana balance.','inline-note'));
  const requested=values['mage-evocation-requested'],actual=values['mage-evocation-start'],wave=values['mage-evocation-wave-start'];
  if(requested!=null||actual!=null){
   const reason=requested!=null?'Manual request at '+fmt(requested)+' s':wave!=null?'Planned for AoE at '+fmt(wave)+' s':'Automatic';
   panel.append(node('p','Evocation · '+reason+' · '+(actual==null?'No legal start before the fight ended':'Channel started at '+fmt(actual)+' s'),'inline-note'));
  }
  if(values['mage-arcane-peak-stacks']){
   const per=values['mage-arcane-base-bonus-per-stack'];
   panel.append(node('h3','Arcane Blast charges'),
    node('p','Bonus spell power at starting Intellect · '+[1,2,3,4].map(n=>n+'× +'+fmt(n*per)).join(' · ')),
    node('p','Peak at charge gain · '+values['mage-arcane-peak-stacks']+' stacks · +'+fmt(values['mage-arcane-peak-bonus-spell-power'])+' spell power. Charges expire 18 seconds after the first stack.','inline-note'));
  }
  if('mage-elemental-purging-seconds' in values)
   panel.append(node('p','Elemental Purging · '+fmt(values['mage-elemental-purging-seconds'])+' s against elementals · potion ready at '+fmt(values['mage-pre-pull-potion-lockout-seconds'])+' s.','inline-note'));
  renderDetails(panel,sim,summary.durationSeconds||duration);
  panel.append(node('h2','Explore this build'),node('p','Uses the saved run above, including gear, talents and fight settings. Fight length scales phase and add timings proportionally. Cooldowns keep their normal lengths.','inline-note'));
  const controls=node('div','','toolbar'),label=node('label','Runs per point'),count=node('input');
  count.type='number';count.min=1;count.max=100;count.value=detail.iterationStatistics?.iterations||10;
  label.append(count);
  const stats=node('button','Stat scaling','subtle'),length=node('button','DPS by fight length','subtle'),stop=node('button','Stop','subtle');
  stop.hidden=true;stop.onclick=()=>pending?.abort();
  const compare=node('button','Compare AoE waves','subtle'),waveResults=node('div');
  compare.hidden=!waves.length;
  controls.append(label,stats,length,compare,stop);
  const message=node('p','','inline-note'),scaling=node('div'),lengths=node('div');
  message.setAttribute('role','status');panel.append(controls,message,waveResults,scaling,lengths);
  async function calculate(mode){
   if(!count.value||!count.reportValidity())return;
   const iterations=count.valueAsNumber,controller=new AbortController();
   pending=controller;stats.disabled=length.disabled=compare.disabled=count.disabled=true;stop.hidden=false;
   const post=async(route,data)=>{
    const r=await fetch('/api/forever/'+route,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(data),signal:controller.signal});
    const result=await r.json();if(!r.ok)throw Error(result.error||JSON.stringify(result));return result;
   };
   try{
    if(mode==='waves'){
     const current=waves.map(group=>group[0].mageAoe?.mode!=='skip');
     const plans=[current];
     if(waves.length<=4){
      for(let mask=0;mask<2**waves.length;mask++){
       const plan=current.map((_,i)=>!!(mask&(1<<i)));
       if(plan.some((v,i)=>v!==current[i]))plans.push(plan);
      }
     }else{
      // Bound the cost for staggered encounters with many independent spawns.
      current.forEach((_,i)=>plans.push(current.map((on,j)=>i===j?!on:on)));
     }
     const results=[];
     waveResults.replaceChildren();
     for(const [index,plan] of plans.entries()){
      message.textContent='Comparing AoE plans '+(index+1)+' / '+plans.length+'…';
      const configuration=structuredClone(setup);
      const groups=ForeverRaids.groupWaves(configuration.mage.soloEncounter.addWindows);
      groups.forEach((group,i)=>{
       if(plan[i]===current[i])return;
       for(const add of group){
        const p=add.mageAoe??={};
        p.mode=plan[i]?(p.priority?.length?'priority':'auto'):'skip';
       }
      });
      const data=await post('shared/simulate-iterations',{configuration,iterations});
      const selected=plan.flatMap((on,i)=>on?[i+1]:[]);
      const name=waves.length>4?(index?'Toggle '+index:'Current'):
       (selected.length?'Waves '+selected.join(', '):'Skip all')+(index?'':' · current');
      results.push({name,mean:data.dps.mean,samples:data.samples});
     }
     const base=results[0],paired=new Map(base.samples.map(s=>[s.seed,s.dps]));
     const rows=results.sort((a,b)=>b.mean-a.mean).map(r=>{
      const delta=r.mean-base.mean,n=r.samples.length;
      const error=n>1?Math.sqrt(r.samples.reduce((v,s)=>v+(s.dps-paired.get(s.seed)-delta)**2,0)/(n*(n-1))):null;
      return [r.name,delta,fmt(r.mean)+' DPS · '+signed(delta)+(error==null?'':' ± '+fmt(error))];
     });
     chart(waveResults,'AoE plans · '+iterations+' runs per plan',rows);
     waveResults.append(node('p','Mean DPS and change from the current plan ± one paired standard error. '+
      (waves.length>4?'Each row toggles one wave. ':'All on/off combinations tested. ')+
      'Re-enabled waves use their saved spell list when available. Your build stays unchanged.','inline-note'));
    }else if(mode==='stats'){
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
   finally{stats.disabled=length.disabled=compare.disabled=count.disabled=false;stop.hidden=true;}
  }
  compare.onclick=()=>calculate('waves');
  stats.onclick=()=>calculate('stats');length.onclick=()=>calculate('length');
 });
})();
