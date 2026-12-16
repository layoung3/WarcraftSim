"use strict";
// Source talent strings and the positional talent key order are pinned together.
// https://github.com/wowsims/forever/blob/91da52dadbb1f20782331d737e4e748df5d854c1/ui/specs/mage/dps/presets.ts
// https://github.com/wowsims/forever/blob/91da52dadbb1f20782331d737e4e748df5d854c1/ui/sim/talents/trees/mage.json
const ForeverMagePresets=(()=>{
 const trees=[
  'wand-specialization improved-channeling arcane-resilience arcane-subtlety magic-absorption arcane-concentration missile-barrage arcane-geometry arcane-impact arcane-blast arcane-shielding improved-counterspell arcane-meditation arcane-wrath presence-of-mind arcane-mind arcane-instability arcane-power',
  'incineration accelerant ignite flame-throwing impact burning-soul improved-flamestrike pyroblast improved-fire-blast improved-scorch improved-fire-ward heating-up master-of-elements critical-mass blast-wave fire-power combustion',
  'frost-warding improved-frostbolt precision ice-shards frostbite improved-frost-nova permafrost frost-channeling improved-blizzard ice-lance arctic-reach ice-block shatter improved-cone-of-cold cold-snap fingers-of-frost winters-chill ice-barrier'
 ].map(tree=>tree.split(' '));
 const choices=[
  ['arcane','Arcane','050205223101311531-5500003-003'],
  ['arcane','Arcane Fire','050205203100311531-525000012001-003'],
  ['fire','Fire','0502052001001-55500001230133031-003'],
  ['fire','Frostfire Bolt','-5550000123011303-2035010311013002'],
  ['fire','Fire Skyborne · under 180s','0502052011001-54500001230133031-003'],
  ['fire','Fire Skyborne · over 180s','0502052001002-54500001230133031-003'],
  ['frost','Frost Incineration','203205-5-053500011121331251'],
  ['frost','Frost Meditation','2032250100003--053500001121331251']
 ].map(([spec,name,code])=>{
  const ranks={};
  const totals=code.split('-').map((digits,i)=>[...digits].reduce((sum,digit,j)=>{
   if(Number(digit))ranks[trees[i][j]]=Number(digit);
   return sum+Number(digit);
  },0));
  const [arcanePointsSpent,firePointsSpent,frostPointsSpent]=totals;
  const talents={arcanePointsSpent,firePointsSpent,frostPointsSpent,ranks};
  const flags={
   arcaneMissilesRank:name==='Arcane Fire'?7:8,
   prePullSpell:{arcane:'arcane-wrath',fire:'pyroblast',frost:'frostbolt'}[spec],
   useArcanePower:!!ranks['arcane-power'],usePresenceOfMind:!!ranks['presence-of-mind'],
   useScorch:!!ranks['improved-scorch'],useScorchFiller:false,useCombustion:!!ranks.combustion,
   useFrostfireBolt:name==='Frostfire Bolt',useColdSnap:!!ranks['cold-snap'],
   useIceBarrier:!!ranks['ice-barrier'],useMageArmor:true,useEvocation:true,
   useArcaneExplosion:false,useFlamestrike:false,useBlastWave:false,useFrostNova:false,useBlizzard:false
  };
  return {spec,name,code,talents,flags,label:name+' · '+totals.join('/')};
 });
 function render(spec,apply){
  const root=document.getElementById('magePresetPanel');
  root.hidden=!spec;
  if(!spec)return;
  const select=document.getElementById('magePresetChoice');
  const options=choices.filter(x=>x.spec===spec);
  if(select.dataset.spec!==spec){
   select.dataset.spec=spec;
   select.replaceChildren(...options.map(x=>new Option(x.label,x.code)));
  }
  const button=document.getElementById('applyMagePreset');
  button.onclick=async()=>{
   button.disabled=true;
   try{await apply(options.find(x=>x.code===select.value));}
   finally{button.disabled=false;}
  };
 }
 return {choices,render};
})();
