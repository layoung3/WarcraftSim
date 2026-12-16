"use strict";
window.createBulkPlanner = function({$, human, setup, equipment, catalog, enchants, api, apply}) {
 const panel=$('bulkPanel'), output=$('bulkResults'), run=$('bulkRun');
 const queues=new Map(), tierIds=Array.from({length:8},(_,i)=>226929+i);
 let queue=[], controller=null;
 const classKey=()=>$('classKey').value;
 const supported=()=>['mage','hunter','warlock'].includes(classKey());
 const status=message=>{$('bulkStatus').textContent=message;};
 const node=(tag,text)=>{const el=document.createElement(tag);el.textContent=text;return el;};
 const label=c=>[human(c.slotKey),catalog().find(i=>i.id===c.itemId)?.name||'#'+c.itemId,
  ...[c.enchantSpellId,c.temporaryEnchantSpellId].filter(Boolean).map(id=>enchants().find(e=>e.spellId===id)?.name||'#'+id)
 ].join(' · ');
 const delta=value=>(value>0?'+':'')+value.toFixed(2);
 const same=(a,b)=>a.slotKey===b.slotKey&&a.itemId===b.itemId&&
   (a.enchantSpellId||0)===(b.enchantSpellId||0)&&(a.temporaryEnchantSpellId||0)===(b.temporaryEnchantSpellId||0);
 const mode=node('select',''), modeLabel=node('label','Search ');
 mode.id='bulkMode';
 mode.add(new Option('Exact','exact'));
 mode.add(new Option('Screen large queues','screen'));
 modeLabel.append(mode);
 $('bulkEstimate').before(modeLabel);
 mode.onchange=invalidate;
 const options=()=>({screen:mode.value==='screen',iterations:$('bulkRuns').valueAsNumber,maxChanges:$('bulkDepth').valueAsNumber});
 function estimate(){
  const {iterations,maxChanges,screen}=options();
  const valid=['bulkDepth','bulkRuns'].every(id=>$(id).value&&$(id).validity.valid);
  // Count combinations of distinct slots, including one unchanged baseline.
  const counts=new Map();
  for(const c of queue)counts.set(c.slotKey,(counts.get(c.slotKey)||0)+1);
  const ways=[1,0,0,0,0,0,0,0,0];
  for(const count of counts.values())for(let n=8;n>0;n--)ways[n]+=ways[n-1]*count;
  const builds=ways.slice(0,maxChanges+1).reduce((a,b)=>a+b,0);
  const multi=builds-1-queue.length, depth=Math.min(maxChanges,counts.size);
  const minimum=screen?multi+(queue.length+2**depth-depth)*iterations:builds*iterations;
  const over=minimum>10000;
  const confirmed=Math.min(builds,Math.floor((10000-multi)/iterations));
  $('bulkEstimate').textContent=!valid?'Choose 1–8 swaps and 1–100 runs':
    over?minimum.toLocaleString()+' simulations required · reduce to 10,000 or fewer'+(screen?'':' or try screening'):
    screen?'Screen '+multi+' combinations once. Up to '+(confirmed-1)+' alternatives get full runs, including all singles. Screening may miss upgrades.':
    minimum.toLocaleString()+' simulations';
  run.disabled=!valid||!queue.length||over||!!controller;
 }
 function invalidate(){
  controller?.abort();
  if(output.childElementCount){output.replaceChildren();status('Settings changed. Run again to update the comparison.');}
  estimate();
 }
 function refresh(){
  panel.hidden=!supported();
  if(!queues.has(classKey()))queues.set(classKey(),[]);
  queue=queues.get(classKey());
  invalidate();
  $('bulkCount').textContent=queue.length?'· '+queue.length+' selected':'';
  $('bulkClear').hidden=!queue.length;
  const list=$('bulkQueue');list.replaceChildren();
  queue.forEach((candidate,index)=>{
   const row=node('div',''), source=node('select',''), name=label(candidate);
   source.setAttribute('aria-label','Availability of '+name);
   for(const [value,title] of [['owned','In bags / enchant'],['dungeon','Dungeon / quest / farm'],['raid','Raid']])
    source.add(new Option(title,value));
   source.value=candidate.source;
   source.onchange=()=>{candidate.source=source.value;invalidate();};
   const remove=node('button','Remove');remove.type='button';remove.className='subtle';
   remove.setAttribute('aria-label','Remove '+name);
   remove.onclick=()=>{queue.splice(index,1);refresh();};
   row.append(node('strong',name),source,remove);list.append(row);
  });
  const equipped=equipment().items;
  $('bulkBaselineLabel').textContent=equipped.length?
   'Comparing against current gear · '+equipped.length+' equipped · view items and enchants':
   'Comparing against empty slots · equip your gear for a personal comparison';
  $('bulkEquipped').replaceChildren(...equipped.map(item=>node('li',label(item))));
  $('gearStarter').hidden=classKey()!=='mage';
  $('bulkTier').disabled=!tierItems().length;
  $('bulkSet').textContent=classKey()==='mage'?
   equipped.filter(c=>(tierIds.includes(c.itemId)||c.itemId>=226937&&c.itemId<=226944)).length+' / 8 Forever Sorcerer pieces equipped':'';
 }
 function tierItems(){
  return catalog().filter(i=>tierIds.includes(i.id)).map(i=>({itemId:i.id,slotKey:i.allowedSlots[0]}))
   .filter(c=>c.slotKey&&!equipment().items.some(e=>e.slotKey===c.slotKey));
 }
 // A page is small enough to review in the picker before adding it.
 // Preserve the slot enchant when possible. The server checks weapon
 // restrictions on each combination and reports incompatible variants.
 function offerPage(root,slotKey,rows){
  if(classKey()!=='mage'||!rows.length)return;
  const button=node('button','Add page to bulk'),feedback=node('span');
  button.type='button';button.className='subtle';
  button.title='Queue eligible items with the enchants currently in this slot.';
  feedback.setAttribute('role','status');
  button.onclick=()=>{
   const current=equipment().items.find(c=>c.slotKey===slotKey);
   const before=queue.length;
   for(const item of rows){
    if(queue.length===32)break;
    const candidate={slotKey,itemId:item.id,source:['dungeon','quest'].includes(item.acquisition)?'dungeon':'raid',
     enchantSpellId:current?.enchantSpellId||null,temporaryEnchantSpellId:current?.temporaryEnchantSpellId||null};
    if(!catalog().some(i=>i.id===item.id&&i.allowedSlots.includes(slotKey))||current&&same(current,candidate)||queue.some(c=>same(c,candidate)))continue;
    queue.push(candidate);
   }
   refresh();panel.open=true;
   feedback.textContent=(queue.length-before)+' added with current slot enchants'+(queue.length===32?' · queue full':'');
  };
  root.append(button,feedback);
 }
 function offer(root,item,slotKey,selection,compatible=[]){
  if(!supported())return;
  const button=node('button','Add to bulk');button.type='button';button.className='subtle';
  const feedback=node('span','');feedback.setAttribute('role','status');
  const temporary=node('select');
  temporary.setAttribute('aria-label','Temporary enchant for bulk comparison');
  temporary.add(new Option('No temporary enchant',''));
  for(const e of compatible.filter(e=>e.isTemporary&&e.modeled))temporary.add(new Option(e.name,e.spellId));
  if(temporary.options.length>1){
   temporary.value=String(selection().temporary||'');
   const label=node('label','Bulk comparison only ');label.append(temporary);root.append(label);
  }
  function add(permanent){
   const current=equipment().items.find(c=>c.slotKey===slotKey);
   const candidate={slotKey,itemId:item.id,source:current?.itemId===item.id?'owned':['dungeon','quest'].includes(item.acquisition)?'dungeon':'raid',
    enchantSpellId:permanent||null,temporaryEnchantSpellId:temporary.options.length>1?Number(temporary.value)||null:selection().temporary||null};
   if(current&&same(current,candidate))return 'Already equipped. Try a different enchant.';
   if(queue.some(c=>same(c,candidate)))return 'Already in bulk upgrades.';
   if(queue.length>=32)return 'Remove a candidate first (32 maximum).';
   queue.push(candidate);return '';
  }
  function added(){
   refresh();panel.open=true;feedback.textContent='Added · '+queue.length+' selected';
  }
  button.onclick=()=>{
   const error=add(selection().permanent);
   if(error)feedback.textContent=error;else added();
  };
  const variants=compatible.filter(e=>!e.isTemporary&&e.modeled&&Object.keys(e.stats||{}).some(k=>/spell|intellect|spirit|mp5|mana|haste/.test(k)));
  if(classKey()==='mage'&&variants.length){
   const all=node('button','Add caster enchants ('+variants.length+')');all.className='subtle';all.type='button';
   all.onclick=()=>{
    const before=queue.length;
    for(const e of variants)add(e.spellId);
    added();feedback.textContent=(queue.length-before)+' new versions added'+(queue.length===32?' · queue full':'');
   };
   root.append(all);
  }
  root.append(button,feedback);
 }
 const snapshot=()=>({setup:setup(),candidates:queue,...options()});
 async function equip(items){
  const key=JSON.stringify(snapshot());
  await api('/api/forever/equipment/resolve',{method:'POST',headers:{'Content-Type':'application/json'},
   body:JSON.stringify({classKey:classKey(),race:$('race').value,level:60,equipment:{...equipment(),items}})});
  if(key!==JSON.stringify(snapshot()))throw Error('Build changed. No gear applied.');
  apply(items);status('Equipment updated. Check your enchants before comparing again.');
 }
 $('bulkTier').onclick=()=>equip([...equipment().items,...tierItems()]).catch(e=>status(e.message));
 function show(report,key){
  output.replaceChildren();
  status((report.screened?'Screened '+report.screened+' combinations once ('+report.screenRejected+' rejected). Only fully retested builds appear below. Screening may miss upgrades. ':'')+'Equipped '+report.baselineDps.toFixed(2)+' DPS · '+report.loadoutsTested+' alternatives · '+
   report.invalidLoadouts+' invalid · '+report.iterations+' runs each. ± shows one standard error of the change. Rerun close calls with more samples.');
  const labels={now:'Wear now',owned:'Rearrange gear or enchants',dungeon:'Farm first',raid:'Needs another raid drop',hold:'Hold for now',invalid:report.screened?'No legal combination confirmed':'No legal combination'};
  output.append(node('strong','Highest sampled DPS by availability'));
  for(const [source,title] of [['owned','In bags'],['dungeon','Including farms and quests'],['raid','Including raids']]){
   const p=report.bestBySource[source];
   output.append(node('p',title+' · '+(!p?'Keep equipped gear':p.dps.toFixed(2)+' DPS ('+delta(p.delta)+
    (p.standardError==null?' · one run':' ± '+p.standardError.toFixed(2))+') · '+p.changes.map(i=>label(queue[i])).join(' + ')+
    (p.removedSlots.length?' · remove '+p.removedSlots.map(human).join(', '):'')+
    (p.lostBonuses.length?' · loses '+p.lostBonuses.join(', '):''))));
  }
  output.append(node('strong','If each drop were in your bags'));
  for(const result of report.results){
   const card=node('article',''), direct=result.direct;
   card.append(node('strong',label(queue[result.candidateIndex])+' — '+labels[result.status]));
   const current=equipment().items.find(i=>i.slotKey===queue[result.candidateIndex].slotKey);
   card.append(node('p','Currently equipped · '+(current?label(current):'Empty slot')));
   if(direct){
    const uncertain=direct.standardError==null||Math.abs(direct.delta)<2*direct.standardError;
    card.append(node('p','Alone '+delta(direct.delta)+' DPS'+(direct.standardError==null?'':' ± '+direct.standardError.toFixed(2))+
     (uncertain?' · low confidence':'')+(direct.lostBonuses?.length?' · loses '+direct.lostBonuses.join(', '):'')));
   }
   if(result.error)card.append(node('p',result.error));
   function plan(title,p){
    const names=p.changes.map(i=>label(queue[i])+' ('+queue[i].source+')');
    const score=node('p',title+' · '+p.dps.toFixed(2)+' DPS ('+delta(p.delta)+
     (p.standardError==null?'':' ± '+p.standardError.toFixed(2))+') · gain over best subset without this drop '+delta(p.marginalDelta));
    if(p.marginalDelta>0)score.className='gain';
    card.append(score,node('p',names.join(' + ')));
    if(p.removedSlots.length)card.append(node('p','Remove '+p.removedSlots.map(human).join(', ')));
    for(const [verb,bonuses] of [['Lose',p.lostBonuses],['Gain',p.gainedBonuses]])
     if(bonuses?.length)card.append(node('p',verb+' '+bonuses.join(', ')));
    if(p.marginalDelta<=0)return;
    const use=node('button','Equip this combination');use.type='button';use.className='subtle';
    use.onclick=async()=>{
     try{
      if(JSON.stringify(snapshot())!==key)throw Error('Build changed. Compare again before applying.');
      const replacements=p.changes.map(i=>{const {source,...item}=queue[i];return item;});
      const slots=new Set([...p.removedSlots,...replacements.map(c=>c.slotKey)]);
      await equip([...equipment().items.filter(c=>!slots.has(c.slotKey)),...replacements]);
     }catch(e){status(e.message);}
    };
    card.append(use);
   }
   if(result.recommended)plan('Easiest upgrade',result.recommended);
   if(result.best&&String(result.best.changes)!==String(result.recommended?.changes))plan('Highest DPS with this drop',result.best);
   output.append(card);
  }
 }
 run.onclick=async()=>{
  output.replaceChildren();
  controller=new AbortController();$('bulkCancel').hidden=false;estimate();status('Comparing builds with matched seeds…');
  try{
   const key=JSON.stringify(snapshot());
   const report=await api('/api/forever/character/bulk-upgrades',{method:'POST',headers:{'Content-Type':'application/json'},body:key,signal:controller.signal});
   if(controller.signal.aborted||key!==JSON.stringify(snapshot()))throw Error('Build changed. Run the comparison again.');
   show(report,key);
  }catch(e){status(controller.signal.aborted?'Comparison stopped.':e.message);}
  finally{controller=null;$('bulkCancel').hidden=true;estimate();}
 };
 $('bulkCancel').onclick=()=>controller?.abort();
 for(const id of ['bulkDepth','bulkRuns'])$(id).oninput=invalidate;
 document.addEventListener('change',event=>{if(!panel.contains(event.target)&&!$('itemDialog').contains(event.target))invalidate();});
 $('bulkClear').onclick=()=>{queue.length=0;refresh();status('Queue cleared. Equipped items unchanged.');};
 return {refresh,offer,offerPage};
};
