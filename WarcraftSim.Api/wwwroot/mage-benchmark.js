'use strict';
const byId = id => document.getElementById(id);
const signed = n => (n > 0 ? '+' : '') + n;
function median(values) {
  values.sort((a,b)=>a-b);
  const i = Math.floor(values.length/2);
  return values.length%2 ? values[i] : (values[i-1]+values[i])/2;
}
function cell(row, text) {
  const td = row.insertCell();
  td.textContent = text;
  return td;
}
function download(profile,row) {
  const build = structuredClone(profile);
  if (row.temporaryEnchantSpellId)
    build.gear.items.find(i=>i.slotKey==='main-hand').temporaryEnchantSpellId = row.temporaryEnchantSpellId;
  if (row.enemyType) build.gear.enemyType=row.enemyType;
  build.encounter.classSettings.elementalPurgingPrePullSeconds=row.elementalPurgingPrePullSeconds;
  build.encounter.classSettings.innervateAtSeconds = row.innervateAtSeconds || [];
  build.modifiers = row.modifiers;
  build.encounter.combatItems = row.combatItems;
  Object.assign(build.encounter,{
    duration:row.seconds, soloScript:ForeverRaids.create(row.boss,row.seconds,row.spec), magePriority:row.flags
  });
  const link = document.createElement('a');
  link.download = [row.spec,row.boss,row.fight,row.source].join('-')+'.json';
  link.href = URL.createObjectURL(new Blob([JSON.stringify(build,null,2)],{type:'application/json'}));
  link.click();
  setTimeout(()=>URL.revokeObjectURL(link.href),10000);
}
function inspect(row,profile) {
  const link = byId('log');
  link.href = 'https://forever.warcraftlogs.com/reports/'+row.report+'#fight='+row.fight+'&source='+row.source;
  byId('details').textContent = [
    row.shared+' shared items', 'ilvl '+row.itemLevel, row.secondary+'% outside the largest damage target',
    'Log '+row.dps.toFixed(1)+' DPS', 'Sim '+row.mean.toFixed(1)+' DPS', 'P95 '+row.p95.toFixed(1)
  ].join(' · ');
  const list = keys=>keys.map(key=>key.replaceAll('-',' ')).join(', ');
  byId('support').textContent = 'Pull consumables · '+list(row.modifiers.consumables)+(row.temporaryEnchantSpellId===25121?', Wizard Oil':'')+
    (row.elementalPurgingPrePullSeconds?', Potion of Elemental Purging at −'+row.elementalPurgingPrePullSeconds+'s':'')+
    '. Raid support · '+list([...row.modifiers.buffs,...row.modifiers.targetDebuffs])+
    (row.innervateAtSeconds?.length?', Innervate at '+row.innervateAtSeconds.join('s, ')+'s':'')+'.';
  byId('download').onclick = ()=>download(profile,row);
  const mana = events => events.map(([time,label,gain])=>
    time.toFixed(2)+'s '+label+(gain?' (+'+gain+')':'')).join(' → ') || 'No recorded uses';
  byId('loggedMana').textContent = 'Log · '+mana(row.observedMana);
  byId('modelMana').textContent = 'Sim · '+mana(row.simulatedMana);
  const priorities = row.spec==='fire' ? [row.flags.useScorchFiller?'Scorch filler':'Fireball and Scorch'] :
    row.spec==='frost' ? ['Cone of Cold at five Winter’s Chill stacks', '10 yards'] :
    ['Fire Blast and Pyroblast', 'Rank 7 Arcane Missiles'];
  for (const [flag,label] of [['useArcaneExplosion','Arcane Explosion'],['useFlamestrike','Flamestrike'],
      ['useBlastWave','Blast Wave'],['useBlizzard','Blizzard'],['useFrostNova','Frost Nova']])
    if (row.flags[flag]) priorities.push(label);
  byId('choices').textContent = 'Enabled for this run · '+priorities.join(' · ');
  const {opening,simOpening,observed,simulated} = row.mix;
  byId('observed').textContent = 'Log · '+opening.join(' → ');
  byId('simulated').textContent = 'Sim · '+simOpening.join(' → ');
  const tbody = byId('casts');
  tbody.replaceChildren();
  const keys = new Set([...Object.keys(observed),...Object.keys(simulated)]);
  for (const key of [...keys].sort((a,b)=>(observed[b]||0)-(observed[a]||0))) {
    const tr = tbody.insertRow();
    const actual = observed[key]||0, model = simulated[key]||0;
    for (const value of [key,actual,model,signed(model-actual)]) cell(tr,value);
  }
}
function show({profiles,rows}) {
  const spec = byId('spec').value;
  const tbody = byId('summary');
  tbody.replaceChildren();
  const subset = rows.filter(r=>r.spec===spec);
  for (const boss of new Set(subset.map(r=>r.boss))) {
    const matches = subset.filter(r=>r.boss===boss);
    const tr = tbody.insertRow();
    const button = document.createElement('button');
    button.textContent = boss;
    cell(tr,'').append(button);
    cell(tr,matches.length);
    for (const key of ['dps','mean','p95']) cell(tr,median(matches.map(r=>r[key])).toFixed(1));
    const gaps = matches.map(r=>100*(r.mean/r.dps-1));
    cell(tr,signed(median(gaps).toFixed(1))+'%');
    const error = median(gaps.map(Math.abs));
    const last = cell(tr,error.toFixed(1)+'%');
    if (error>10 || matches.length<3) last.className='warn';
    button.onclick = ()=>{
      tbody.querySelector('.selected')?.classList.remove('selected');
      tr.className='selected';
      byId('boss').textContent=boss;
      const raid=ForeverRaids.describe(boss);
      byId('mechanics').textContent=raid.raid+' · '+raid.notes;
      const select=byId('kill');
      select.replaceChildren(...matches.map((r,i)=>new Option(
        (i+1)+' · '+r.seconds+'s · '+r.rank.toFixed(2)+' percentile',i)));
      select.onchange=()=>inspect(matches[select.selectedIndex],profiles[spec]);
      select.onchange();
    };
  }
  tbody.querySelector('button').click();
}
fetch('/mage-benchmark.json').then(r=>r.json()).then(data=>{
  byId('spec').onchange=()=>show(data);
  show(data);
  byId('results').hidden=false;
  byId('status').textContent=data.rows.length+' saved player kills · 95th percentile and above · Provisional level 60 estimates';
}).catch(()=>{byId('status').textContent='The saved comparisons could not be loaded.';});
