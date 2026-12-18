'use strict';
(()=>{
 const $=id=>document.getElementById(id);
 function node(tag,text,cls){
  const el=document.createElement(tag);
  if(text!=null)el.textContent=text;
  if(cls)el.className=cls;
  return el;
 }
 const human=name=>name.replaceAll('-',' ').replace(/\b\w/g,c=>c.toUpperCase());
 const fmt=(n,digits=1)=>Number.isFinite(n)?n.toLocaleString('en-US',{maximumFractionDigits:digits}):'—';
 const columns=['Ability','Damage','DPS','Share %','Starts','Events','Crits','Crit %','Misses','Damage / start','Damage / event','Starts / min','Periodic','Channel ticks','Cancelled'];
 let inspectSpell;
 let rows=[],sort=1,descending=true,expanded=false;
 function renderTable(){
  const head=node('tr'),body=$('spellRows'),count=expanded?columns.length:7;
  $('spellHeaders').replaceChildren(head);
  columns.slice(0,count).forEach((name,i)=>{
   const th=node('th'),button=node('button',name);
   if(i===sort)th.setAttribute('aria-sort',descending?'descending':'ascending');
   button.onclick=()=>{descending=i===sort?!descending:i!==0;sort=i;renderTable();};
   th.append(button);head.append(th);
  });
  rows.sort((a,b)=>{
   if(a[sort]==null||b[sort]==null)return Number(a[sort]==null)-Number(b[sort]==null);
   return (descending?-1:1)*(sort?a[sort]-b[sort]:a[0].localeCompare(b[0]));
  });
  body.replaceChildren();
  const query=$('spellSearch').value.trim().toLowerCase().replaceAll('-',' ');
  for(const row of rows){
   if(!row[0].toLowerCase().includes(query))continue;
   const tr=node('tr');
   row.slice(0,count).forEach((v,i)=>{
    const td=node('td',i===0?v:fmt(v,i===1?0:1));
    if(i===0&&row.canInspect){
     const button=node('button',v,'spell-link');
     button.title='Inspect '+v+' in the timeline';
     button.onclick=()=>inspectSpell(row.key,row.actor);
     td.replaceChildren(button);
    }
    if(i===3)td.style.setProperty('--share',Math.min(100,v||0)+'%');
    tr.append(td);
   });
   body.append(tr);
  }
  if(!body.children.length){
   const tr=node('tr'),cell=node('td','No matching damage sources');
   cell.colSpan=count;tr.append(cell);body.append(tr);
  }
 }
 $('spellSearch').oninput=renderTable;
 $('toggleStats').onclick=()=>{
  expanded=!expanded;
  $('toggleStats').setAttribute('aria-pressed',String(expanded));
  $('toggleStats').textContent=expanded?'Fewer columns':'More columns';
  if(!expanded&&sort>=7){sort=1;descending=true;}
  renderTable();
 };
 $('spellCsv').onclick=()=>{
  const csv=[columns,...rows].map(row=>row.map(v=>typeof v==='string'?'"'+v.replaceAll('"','""')+'"':v).join(',')).join('\r\n');
  const link=node('a');link.download='ability-damage.csv';
  link.href=URL.createObjectURL(new Blob([csv],{type:'text/csv'}));link.click();
  setTimeout(()=>URL.revokeObjectURL(link.href),10000);
 };
 function hunterMetrics(report,duration,multi){
  if(report.build.classKey!=='hunter')return [];
  const combat=report.combatSummary,run=report.rawServerResponse.sim.run;
  const label=multi?'Sample ':'';
  const metrics=[[label+'Hunter DPS',fmt(combat.ownerDamage/duration)]];
  if(combat.petDamage>0)metrics.push([label+'Pet DPS',fmt(combat.petDamage/duration)]);
  if(combat.hawkDamage>0)metrics.push([label+'Hawk DPS',fmt(combat.hawkDamage/duration)]);
  if(run?.timeline?.length){
   const spent=run.timeline.reduce((sum,e)=>e.type===8&&e.sourceActorKey==='hunter'&&
    e.resourceKey==='mana'&&e.amount<0?sum-e.amount:sum,0);
   metrics.push([label+'Mana spent',fmt(spent)]);
  }
  metrics.push([label+'Ending mana',fmt(combat.endingMana)]);
  return metrics;
 }
 function headline(report,duration,total){
  const batch=report.iterationStatistics, multi=batch?.iterations>1, root=$('runHeadline');
  const dps=report.combatSummary.dps;
  root.replaceChildren();
  for(const [label,value] of [
   [multi?'Mean DPS':'DPS',fmt(multi?batch.dps.mean:dps)],
   ...(multi?[['P95 DPS',fmt(batch.dps.percentile95)],['Runs',batch.iterations]]:[]),
   [multi?'Sample damage':'Damage',fmt(total,0)],['Fight length',fmt(duration,3)+' s'],
   ...hunterMetrics(report,duration,multi)
  ]){
   const card=node('div');card.append(node('span',label),node('strong',value));root.append(card);
  }
  $('spreadDetails').hidden=!multi;
  if(!multi)return;
  const samples=(batch.samples||[]).map(s=>s.dps).filter(Number.isFinite);
  if(samples.length<2)return;
  const lo=Math.min(...samples),hi=Math.max(...samples);
  const bins=Array(lo===hi?1:Math.ceil(Math.sqrt(samples.length))).fill(0);
  const width=(hi-lo)/bins.length;
  for(const d of samples)bins[Math.min(bins.length-1,Math.floor((d-lo)/width)||0)]++;
  const chart=node('div',null,'sample-bars');
  for(const [i,n] of bins.entries()){
   const bar=node('span',n);
   bar.title=fmt(lo+i*width)+' – '+fmt(lo+(i+1)*width)+' DPS · '+n+' runs';
   bar.setAttribute('aria-label',bar.title);
   bar.style.setProperty('--fill',100*n/Math.max(...bins)+'%');
   chart.append(bar);
  }
  const graph=node('figure');
  graph.append(chart,node('figcaption',fmt(lo)+' – '+fmt(hi)+' DPS · runs by DPS range'));
  root.append(graph);
 }
 function jumps(){
  const nav=$('reportNav');nav.replaceChildren();
  const insights=$('mageInsights');
  for(const [label,target] of [['Damage',$('spellReport')],['Timeline',$('damageTimeline')],
   ['Mana & procs',insights.querySelector(':scope > h2')],['Experiments',insights.querySelector('.toolbar')],
   ['Events',$('combatEventsHeading')],['Compare',$('compareHeading')]]){
   if(!target||target.closest('[hidden]'))continue;
   const button=node('button',label,'subtle');
   button.onclick=()=>{
    target.tabIndex=-1;target.focus({preventScroll:true});
    target.scrollIntoView({block:'start'});
   };
   nav.append(button);
  }
 }
 document.addEventListener('warcraftsim:simulation-complete',({detail:report})=>{
  const raw=report.rawServerResponse.sim;
  const sim=raw.batch?.representativeRun?{...raw,run:raw.batch.representativeRun}:raw;
  const summary=sim.run?.summary||{},combat=report.combatSummary;
  const duration=summary.durationSeconds||Number(report.build.encounter.duration);
  const damage=Object.keys(combat.damageByAbility||{}).length?combat.damageByAbility:summary.damageDoneByAbility||{};
  const total=combat.damageDone??Object.values(damage).reduce((s,v)=>s+v,0);
  headline(report,duration,total);
  const timeline=$('damageTimeline');timeline.replaceChildren();
  const windows=report.build.encounter?.soloScript?.bossWindows||[];
  const bosses=new Map(windows.map(w=>[w.boss===1?'target':'boss-'+w.boss,w.name]));
  inspectSpell=window.SoloDpsTimeline.render(timeline,sim,duration,bosses);
  const captured=new Set((sim.run?.timeline||[]).filter(e=>e.type===6).map(e=>e.abilityKey));
  rows=Object.entries(damage).map(([key,value])=>{
   // BM prefixes all damage keys with actor names. Other Hunter runners
   // prefix only pets and hawks. The timeline always records them separately.
   const parts=report.build.classKey==='hunter'?key.split(':'):[key];
   const spell=parts.pop(),actor=parts[0]==='pet'?'hunter-pet':parts[0];
   const a=combat.abilityMetrics?.[key]||combat.abilities?.[key]||summary.abilities?.[key]||{};
   const n=a.damageOccurrenceCount,c=a.castStartedCount;
   const row=[human(key),value,value/duration,total?100*value/total:null,c,n,a.criticalDamageCount,
    n?100*a.criticalDamageCount/n:null,a.resultCounts?a.resultCounts.miss||0:null,
    c?value/c:null,n?value/n:null,c==null?null:60*c/duration,a.periodicOccurrenceCount,a.channelTickOccurrenceCount,a.castCancelledCount];
   row.key=spell;row.actor=actor;row.canInspect=!!inspectSpell&&captured.has(spell);
   return row;
  });
  $('spellNote').textContent=(report.iterationStatistics?.iterations>1?'Representative run · '+fmt(total/duration)+' DPS. ':'')+
   'Events count each target, miss and tick. Crit % uses all damage events. CSV includes all abilities and columns.';
  $('spellSearch').value='';renderTable();
  $('resultWarningsHeading').textContent='Warnings & modeling notes ('+$('resultWarningList').children.length+')';

  jumps();
  const top=document.querySelector('.topbar');
  const offset=getComputedStyle(top).position==='sticky'?top.offsetHeight+12:10;
  $('view-results').style.setProperty('--report-offset',offset+'px');
  if($('view-results').getBoundingClientRect().top<offset)
   $('view-results').scrollIntoView({block:'start'});
 });
})();
