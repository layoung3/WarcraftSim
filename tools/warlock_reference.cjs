'use strict';
// Run against a separate, unmodified WarlockSIM checkout at 40636fc.
// Stat-controlled comparison of priorities. No report credentials required.
const path = require('node:path');
const root = path.resolve(process.argv[2]);
const {load} = require(path.join(root,'tools/load-wl.js'));
const profiles = {
  affliction: ['Wrack DS', 649,166,310,232,6604,93,12],
  destruction: ['Incinerate DS',654,40,313,216,6656,93,12],
  demonology: ['Fire Demo',726,40,346,211,7587,89,12]
};
for (const row of require('./warlock_ancient.json')) {
  if (!(row.rank >= 95 && row.rank <= 100)) throw Error('Requires a verified 95+ kill');
  const wl = load(root);
  const [name,sp,shadow,int,spi,maxMana,hitPct,critPct] = profiles[row.spec];
  const build = structuredClone(wl.BUILDS.find(b=>b.short===name));
  build.talents = Object.fromEntries(Object.entries(row.talents.ranks)
    .map(([k,v])=>[k.replace(/-([a-z])/g,(_,ch)=>ch.toUpperCase()),v]));
  const cfg = wl.DEFAULT_CONFIG;
  Object.assign(cfg.fight,{duration:row.seconds,durationVarSec:0,durationVarPct:0});
  cfg.debuffs.judgementOfWisdom.on = row.spec!=='destruction';
  const original = wl.computeStats;
  wl.computeStats = (...args)=>Object.assign(original(...args),{
    sp,schoolSp:{shadow,fire:0},int,spi,maxMana,hitPct,hitPctUncapped:hitPct,critPct,
    mp5:36,mp5Tick:36,hastePct:0
  });
  const result = wl.simulate(build,row.spec==='destruction'?'undead':'human',cfg,{iterations:100,log:false});
  console.log(name,row.seconds,result.dps);
}
