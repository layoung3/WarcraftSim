'use strict';
(function(root){
 const phases={3:'Started',4:'Cast',16:'Cancelled',28:'Channel started',30:'Channel ended',31:'Channel cancelled'};
 const fmt=new Intl.NumberFormat('en-US',{maximumFractionDigits:1});
 const label=key=>key==='target'?'Boss':key.replaceAll('-',' ').replace(/\b\w/g,c=>c.toUpperCase());
 const seconds=t=>Number(t.toFixed(3))+'s';
 const total=events=>events.reduce((sum,e)=>sum+(e.amount??0),0);

 function indexEvents(events){
  const casts=new Map(),damage=[];
  for(const e of events){
   if(e.type===6 && /^(target|add|boss)(-\d+)?$/.test(e.targetActorKey||'')) damage.push(e);
   if(!phases[e.type] || !e.abilityExecutionId)continue;
   if(!casts.has(e.abilityExecutionId))casts.set(e.abilityExecutionId,[]);
   casts.get(e.abilityExecutionId).push(e);
  }
  return {casts,damage};
 }

 // Select impacts by arrival time. Retain the original start of a cast
 // even when it precedes the selected interval.
 function inspect(index,duration,{actor='',spell='',target='',start=0,end=duration,width=5}={}){
  const groups=new Map();
  const bins=Array.from({length:Math.ceil(duration/width)},(_,i)=>({
   start:i*width,end:Math.min(duration,(i+1)*width),damage:0
  }));
  const selected=[];
  for(const e of index.damage){
   if((actor && actor!==e.sourceActorKey)||(spell && spell!==e.abilityKey)||
      (target && target!==e.targetActorKey)||e.timeSeconds<0||e.timeSeconds>duration)continue;
   const bin=bins[Math.min(bins.length-1,Math.floor(e.timeSeconds/width))];
   bin.damage+=e.amount??0;
   if(e.timeSeconds<start || e.timeSeconds>end || (e.timeSeconds===end && end!==duration))continue;
   selected.push(e);
   const linked=index.casts.get(e.abilityExecutionId);
   // DoTs, auto-attacks and passive effects may have no execution record.
   // Never attach them to the nearest cast based on timing alone.
   const key=linked?e.abilityExecutionId:e;
   if(!groups.has(key))groups.set(key,{cast:linked||[],hits:[]});
   groups.get(key).hits.push(e);
  }
  const damage=total(selected);
  return {bins,groups:[...groups.values()],damage,dps:damage/(end-start),count:selected.length,
   crits:selected.filter(e=>e.isCritical).length};
 }

 function node(tag,text='',cls=''){
  const el=document.createElement(tag);
  el.textContent=text;
  el.className=cls;
  return el;
 }

 function receipt({cast,hits},bosses){
  const first=hits[0],source=cast[0]||first;
  const item=node('details'),summary=node('summary');
  const critical=hits.filter(e=>e.isCritical).length;
  const result=hits.length===1?(first.resultKey||'Impact'):hits.length+' events · '+critical+' crit';
  summary.append(node('span',seconds(first.timeSeconds)),node('strong',label(source.abilityKey||'Unknown')),
   node('span',cast.length?label(source.sourceActorKey||'Unknown'):'Unlinked'),
   node('span',label(result),critical?'dt-crit':''),node('b',fmt.format(total(hits))));
  item.append(summary);
  item.addEventListener('toggle',()=>{
   if(!item.open||item.children.length>1)return;
   item.append(node('p',cast.length?cast.map(e=>phases[e.type]+' '+seconds(e.timeSeconds)).join(' → '):
    'No cast ID match. This damage event is listed separately.'));
   for(const hit of hits){
    const detail=[seconds(hit.timeSeconds),label(hit.sourceActorKey||'Unknown'),label(hit.abilityKey||'Unknown'),
     bosses.get(hit.targetActorKey)||label(hit.targetActorKey),hit.schoolKey,hit.isPeriodic?'periodic':hit.isChannelTick?'channel tick':'direct',
     hit.resultKey,fmt.format(hit.amount??0)+' damage',hit.mitigatedAmount?fmt.format(hit.mitigatedAmount)+' mitigated':'',
     hit.absorbedAmount?fmt.format(hit.absorbedAmount)+' absorbed':''];
    item.append(node('p',detail.filter(Boolean).join(' · ')));
   }
  });
  return item;
 }

 function render(container,sim,duration,bosses=new Map()){
  const events=sim?.run?.timeline||sim?.batch?.representativeRun?.timeline||[];
  const index=indexEvents(events);
  const panel=node('section','','damage-timeline');
  container.replaceChildren(panel);
  panel.append(node('h2','Damage timeline'));
  if(!index.damage.length||!(duration>0)){
   panel.append(node('p',events.length?'No outgoing damage events recorded.':'Enable timeline capture in Encounter and simulate again.'));
   return;
  }
  const filters=node('div','','dt-filters');
  function field(name,control){
   const wrap=node('label',name);
   wrap.append(control);
   filters.append(wrap);
   control.addEventListener('change',draw);
   return control;
  }
  function choice(name,values,all){
   const select=node('select');
   if(all)select.add(new Option(all,''));
   for(const key of values)select.add(new Option(typeof key==='number'?key+'s':(name==='Target'&&bosses.get(key))||label(key),key));
   return field(name,select);
  }
  function options(key){
   return [...new Set(index.damage.map(e=>e[key]).filter(Boolean))].sort((a,b)=>a.localeCompare(b,'en',{numeric:true}));
  }
  const actor=choice('Source',options('sourceActorKey'),'All sources');
  const spell=choice('Ability',options('abilityKey'),'All abilities');
  const target=choice('Target',options('targetActorKey'),'All targets');
  const widths=[1,2,5,10,15,30,60].filter(w=>Math.ceil(duration/w)<=150);
  const width=choice('Interval',widths);
  const defaultWidth=widths.find(w=>Math.ceil(duration/w)<=60);
  function time(name){
   const input=node('input');
   input.type='number';input.min=0;input.max=duration;input.step='any';input.required=true;
   return field(name,input);
  }
  const from=time('From (s)'),to=time('To (s)');
  const reset=node('button','Reset','subtle');
  reset.type='button';
  filters.append(reset);
  const stats=node('div','','dt-stats'),chart=node('div','','dt-chart'),axis=node('div','','dt-axis');
  const hint=node('span','Select a bar to inspect that interval.');
  stats.setAttribute('role','status');
  axis.append(node('span','0s'),hint,node('span',seconds(duration)));
  const list=node('div','','dt-list');
  panel.append(filters,stats,chart,axis,node('p','Representative run · Bars show DPS by interval. Expand a row for cast timing and impacts. Times and totals use only matching impacts.'),list);

  function draw(){
   list.replaceChildren();
   chart.replaceChildren();
   hint.textContent='Select a bar to inspect that interval.';
   const start=from.valueAsNumber,end=to.valueAsNumber;
   if(!from.validity.valid||!to.validity.valid||start>=end){
    stats.textContent='Choose an increasing time range within 0–'+duration+' seconds.';
    return;
   }
   const data=inspect(index,duration,{start,end,actor:actor.value,spell:spell.value,target:target.value,width:Number(width.value)});
   stats.replaceChildren(node('strong',fmt.format(data.dps)+' DPS'),node('span',fmt.format(data.damage)+' damage'),
    node('span',data.count+' events'),node('span',data.crits+' critical'),node('span',seconds(start)+' – '+seconds(end)));
   const rates=data.bins.map(b=>b.damage/(b.end-b.start)),peak=Math.max(1,...rates);
   data.bins.forEach((b,i)=>{
    const bar=node('button');
    bar.type='button';
    bar.style.setProperty('--height',rates[i]/peak*100+'%');
    bar.classList.toggle('outside',b.end<=start||b.start>=end);
    const text=seconds(b.start)+' – '+seconds(b.end)+' · '+fmt.format(rates[i])+' DPS';
    bar.setAttribute('aria-label',text);
    bar.tabIndex=i===Math.floor(start/Number(width.value))?0:-1;
    bar.onmouseenter=bar.onfocus=()=>{hint.textContent=text;};
    bar.onkeydown=e=>{
     if(!['ArrowLeft','ArrowRight'].includes(e.key))return;
     e.preventDefault();
     chart.children[i+(e.key==='ArrowLeft'?-1:1)]?.focus();
    };
    bar.onclick=()=>{
     from.value=b.start;to.value=b.end;
     draw();
     chart.children[i].focus({preventScroll:true});
    };
    chart.append(bar);
   });
   if(!data.count)list.append(node('p','No matching impacts. Adjust the filters or reset.'));
   for(const group of data.groups)list.append(receipt(group,bosses));
   list.scrollTop=0;
  }
  reset.onclick=()=>{
   actor.value=spell.value=target.value='';
   width.value=defaultWidth;from.value=0;to.value=duration;
   draw();
  };
  reset.onclick();
  return (key,source)=>{
   reset.onclick();
   if(source)actor.value=source;
   spell.value=key;
   draw();
   spell.focus({preventScroll:true});
   container.scrollIntoView({block:'start'});
  };
 }
 const api={indexEvents,inspect,render};
 if(typeof module!=='undefined')module.exports=api;
 if(root)root.SoloDpsTimeline=api;
})(typeof window==='undefined'?null:window);
