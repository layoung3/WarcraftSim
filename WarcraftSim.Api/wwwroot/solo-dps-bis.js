"use strict";
window.createBisPlanner = function({$,human,setup,equipment,catalog,enchants,api,apply}){
 const panel=$('bisPanel'),controls=$('bisControls');
 const node=(tag,text='',id='')=>{
  const el=document.createElement(tag);
  if(id)el.id=id;
  if(tag==='button')el.type='button';
  el.textContent=text;
  return el;
 };
 const runs=node('input','','bisRuns'),label=node('label','Runs per build ');
 runs.type='number';runs.required=true;runs.min='1';runs.max='20';runs.step='1';runs.value='5';
 runs.style.width='5rem';
 label.append(runs);
 const run=node('button','Determine BiS','bisRun'),cancel=node('button','Stop','bisCancel');
 cancel.className='subtle';cancel.hidden=true;
 const toolbar=node('div'),status=node('p','','bisStatus'),output=node('div','','bisResults');
 toolbar.className='toolbar';toolbar.style.flexWrap='wrap';toolbar.style.alignItems='center';
 function filter(id,text){
  const input=node('input','',id),caption=node('label');
  input.type='checkbox';input.onchange=invalidate;
  caption.append(input,' '+text);toolbar.append(caption);
  return input;
 }
 const excludeRaid=filter('bisExcludeRaid','Exclude known raid drops');
 const excludeClientOnly=filter('bisExcludeClientOnly','Exclude client-only items');
 toolbar.append(label,run,cancel);
 status.setAttribute('role','status');
 const intro=node('p','Search modeled gear and enchants for your current character, rotation and encounter. Filters apply to candidates. Acquisition data is incomplete, so some raid drops may remain. The search can miss combinations. Rerun close results with a different seed.');
 intro.className='inline-note';
 controls.append(intro,toolbar,status,output);
 const supported=()=>['mage','warlock','hunter'].includes($('classKey').value);
 const snapshot=()=>JSON.stringify({setup:setup(),iterations:runs.valueAsNumber,
  excludeRaid:excludeRaid.checked,excludeClientOnly:excludeClientOnly.checked});
 const post=(path,body,signal)=>api('/api/forever/'+path,{method:'POST',headers:{'Content-Type':'application/json'},body,signal});
 let active=null;
 function stop(){
  active?.abort();
  active=null;run.disabled=false;cancel.hidden=true;
 }
 function invalidate(){
  if(active||output.childElementCount){
   stop();output.replaceChildren();
   status.textContent='Settings changed. Search again to update the recommendation.';
  }
 }
 function refresh(){
  panel.hidden=!supported();
  invalidate();
  if(panel.hidden)status.textContent='';
 }
 runs.oninput=invalidate;
 document.addEventListener('change',event=>{
  if(!panel.contains(event.target)&&!$('itemDialog').contains(event.target))invalidate();
 });
 cancel.onclick=()=>{stop();output.replaceChildren();status.textContent='Search stopped. Equipment unchanged.';};

 function show(report,key){
  const delta=report.bestDps-report.baselineDps,err=report.standardError;
  status.textContent='Best found '+report.bestDps.toFixed(2)+' DPS · equipped '+report.baselineDps.toFixed(2)+
   ' DPS · change '+(delta>0?'+':'')+delta.toFixed(2)+(err==null?'':' ± '+err.toFixed(2))+' DPS';
  output.append(node('p',report.eligibleItems+' eligible items · '+report.tested+' loadouts tested · '+report.invalid+
   ' invalid · '+report.iterations+' runs per build.'));
  if(report.budgetReached)output.append(node('strong','Search limit reached. Some candidates remain untested.'));
  if(err!=null)output.append(node('p','± shows one standard error of the change. Searching many builds can favor lucky results.'));
  if(report.iterations===1||delta>0&&err!=null&&delta<2*err)
   output.append(node('strong','Low confidence. Increase the run count before changing gear.'));
  for(const [verb,bonuses] of [['Lose',report.lostBonuses],['Gain',report.gainedBonuses]])
   if(bonuses?.length)output.append(node('p',verb+' '+bonuses.join(', ')));
  const equipped=new Map(equipment().items.map(i=>[i.slotKey,i]));
  const best=new Map(report.items.map(i=>[i.slotKey,i]));
  const slots=new Set([...equipped.keys(),...best.keys()]);
  const same=(a,b)=>a&&b&&a.itemId===b.itemId&&(a.enchantSpellId||0)===(b.enchantSpellId||0)&&
   (a.temporaryEnchantSpellId||0)===(b.temporaryEnchantSpellId||0);
  function describe(item){
   if(!item)return 'Empty';
   const gear=catalog().find(i=>i.id===item.itemId);
   const parts=[(gear?.name||'Item')+' #'+item.itemId];
   for(const id of [item.enchantSpellId,item.temporaryEnchantSpellId]){
    if(id)parts.push((enchants().find(e=>e.spellId===id)?.name||'Enchant')+' #'+id);
   }
   return parts.join(' · ');
  }
  const changed=[...slots].filter(slot=>!same(equipped.get(slot),best.get(slot)));
  function gearTable(id,keys,compare){
   const wrap=node('div','',id),table=node('table'),header=node('tr');
   wrap.className='table-wrap';
   header.append(node('th','Slot'));
   if(compare)header.append(node('th','Equipped'));
   header.append(node('th','Best found'));table.append(header);
   for(const slot of keys){
    const row=node('tr');
    row.append(node('th',human(slot)));
    if(compare)row.append(node('td',describe(equipped.get(slot))));
    row.append(node('td',describe(best.get(slot))));
    table.append(row);
   }
   wrap.append(table);
   return wrap;
  }
  if(changed.length){
   output.append(node('h2',changed.length===1?'1 slot change':changed.length+' slot changes'),gearTable('bisChanges',changed,true));
  }else output.append(node('strong','Keep your current equipment. No upgrade found in this search.'));
  const full=node('details');
  full.append(node('summary','Full recommended loadout · '+best.size+' equipped'),gearTable('bisLoadout',best.keys(),false));
  output.append(full);
  if(!changed.length||delta<=0)return;
  const equip=node('button','Equip recommended loadout','bisEquip');
  output.append(node('p','This replaces your equipped items and enchants. Save the current build first if you want to keep it.'),equip);
  equip.onclick=async()=>{
   const controller=new AbortController();
   active=controller;run.disabled=true;equip.disabled=true;cancel.hidden=false;
   try{
    if(key!==snapshot())throw Error('Build changed. Search again before equipping.');
    status.textContent='Validating equipment…';
    await post('equipment/resolve',JSON.stringify({classKey:$('classKey').value,race:$('race').value,
     level:60,equipment:{...equipment(),items:report.items}}),controller.signal);
    if(controller.signal.aborted)return;
    if(key!==snapshot())throw Error('Build changed. No equipment applied.');
    stop();apply(report.items);output.replaceChildren();
    status.textContent='Equipment updated. Simulate to review the new build.';
   }catch(e){
    if(!controller.signal.aborted){stop();equip.disabled=false;status.textContent=e.message;}
   }
  };
 }
 run.onclick=async()=>{
  if(!supported()||!runs.reportValidity()||active)return;
  output.replaceChildren();
  const controller=new AbortController();
  active=controller;run.disabled=true;cancel.hidden=false;
  status.textContent='Searching eligible gear and enchant combinations…';
  try{
   const key=snapshot();
   const report=await post('character/best-in-slot',key,controller.signal);
   if(controller.signal.aborted)return;
   if(key!==snapshot())throw Error('Build changed. Search again for the new settings.');
   show(report,key);
  }catch(e){if(!controller.signal.aborted)status.textContent=e.message;}
  finally{if(active===controller)stop();}
 };
 return {refresh};
};
