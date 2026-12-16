'use strict';
const SoloLibrary = (() => {
 const prefix='warcraftsim-library-v1/';
 const $=id=>document.getElementById(id);
 const key=(type,name)=>prefix+type+'/'+name.toLowerCase();
 // Only these settings travel with an encounter. The existing build schema
 // stores many character choices under encounter, including combat items.
 function settings(build){
  const e=build.encounter;
  if(!e){
   const {durationSeconds,targetMaximumHealth,targetArmor}=build.scenario;
   return {scenario:{durationSeconds,targetMaximumHealth,targetArmor}};
  }
  const {duration,targetHealth,soloScript,shadowTargetInitialHealth}=e;
  const result={encounter:{duration,targetHealth,soloScript,shadowTargetInitialHealth}};
  if(build.classKey==='mage'){
   const {targetHasMana,projectileMode,projectileDistanceYards}=e;
   const {enemyType='',biome='',modifiers=[]}=build.gear;
   Object.assign(result.encounter,{targetHasMana,projectileMode,projectileDistanceYards});
   result.gear={enemyType,biome,modifiers};
  }
  if(build.classKey==='warrior')result.encounter.warrior={targetArmor:e.warrior.targetArmor};
  return result;
 }
 function matches(row){
  return row.classKey===$('classKey').value &&
    (row.classKey==='mage'||row.specialization===$('spec').value);
 }
 function combine(build,source){
  const data=settings({...source,classKey:build.classKey});
  if(data.scenario)Object.assign(build.scenario,data.scenario);
  else{
   const {warrior,...encounter}=data.encounter;
   Object.assign(build.encounter,encounter);
   if(data.gear)Object.assign(build.gear,data.gear);
   if(warrior)Object.assign(build.encounter.warrior,warrior);
  }
  return build;
 }
 function init({current,load,note}){
  const dialog=$('libraryDialog'),form=$('libraryForm'),type=$('libraryType'),name=$('libraryName');
  const status=message=>{$('libraryStatus').textContent=message;};
  function guard(action){
   return async event=>{
    event.preventDefault();
    try{await action();}
    catch(error){if(dialog.open)status(error.message);else note(error.message);}
   };
  }
  function render(){
   const scope=type.value;
   $('libraryHint').textContent=scope==='build'
    ?'Save character, gear, rotation, encounter and run settings together. Quick Save stays separate.'
    :'Reuse fight length, target and scripted waves, including AoE choices. Mage encounters also include distance, travel mode and enemy conditions. Keep your character, cooldowns, input delay and run settings.';
   const list=$('libraryRows');
   list.replaceChildren();
   const keys=Object.keys(localStorage).filter(k=>k.startsWith(prefix+scope+'/'));
   const entries=keys.map(k=>[k,JSON.parse(localStorage.getItem(k))]).sort((a,b)=>b[1].saved-a[1].saved);
   if(!entries.length)list.textContent=scope==='build'?'No named builds yet.':'No saved encounters yet.';
   for(const [id,row] of entries){
    const item=document.createElement('div'),label=document.createElement('div');
    item.className='library-row';
    const title=document.createElement('strong'),summary=document.createElement('small');
    title.textContent=row.name;
    const e=row.data.encounter;
    const compatible=matches(row);
    summary.textContent=[row.specialization+' '+row.classKey,e?.soloScript?.profile,
     (e?.duration??row.data.scenario.durationSeconds)+'s',new Date(row.saved).toLocaleDateString()].filter(Boolean).join(' · ');
    label.append(title,summary);item.append(label);
    function button(text,action,enabled=true){
     const b=document.createElement('button');
     b.type='button';b.className='subtle';b.textContent=text;b.disabled=!enabled;
     b.addEventListener('click',guard(action));item.append(b);
    }
    async function restore(encounterOnly){
     const previous=current();
     const incoming=encounterOnly?combine(structuredClone(previous),row.data):row.data;
     const target=encounterOnly?'the current encounter':'the entire current build';
     if(!confirm('Replace '+target+' with “'+row.name+'”? Unsaved changes to it will be lost.'))return;
     dialog.close();
     try{await load(incoming);}
     catch(error){
      await load(previous);
      throw Error('Previous build restored. '+error.message);
     }
     note('Loaded '+(encounterOnly?'encounter':'build')+' · '+row.name);
    }
    if(scope==='build')button('Load build',()=>restore(false));
    if(compatible)button('Apply encounter',()=>restore(true));
    else if(scope==='encounter')summary.textContent+=' · Switch to this class and spec to apply';
    button('Delete',()=>{
     if(!confirm('Delete “'+row.name+'” from this browser?'))return;
     localStorage.removeItem(id);render();status('Deleted '+row.name+'.');
    });
    list.append(item);
   }
  }
  $('library').addEventListener('click',guard(()=>{
   dialog.showModal();status('');render();name.focus();
  }));
  $('closeLibrary').onclick=()=>dialog.close();
  type.addEventListener('change',guard(()=>{status('');render();}));
  form.addEventListener('submit',guard(()=>{
   const title=name.value.trim();
   if(!title)throw Error('Enter a name.');
   const build=current(),id=key(type.value,title);
   const data=type.value==='build'?build:settings(build);
   if(localStorage.getItem(id)!==null&&!confirm('Replace “'+title+'” in this browser?'))return;
   localStorage.setItem(id,JSON.stringify({name:title,saved:Date.now(),classKey:build.classKey,
    specialization:build.specialization,data}));
   name.value='';render();status('Saved '+title+'.');
  }));
 }
 return {init};
})();
