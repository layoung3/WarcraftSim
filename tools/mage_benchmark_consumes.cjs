'use strict';
// WCL reports pull auras, not food recipes. Map Well Fed by the stat granted.
// 17539 is the Greater Arcane Elixir aura, distinct from its use spell.
const pullItems = new Map([
  [17628,'flask-of-supreme-power'], [17539,'greater-arcane-elixir'],
  [17538,'elixir-of-the-mongoose'], [1249520,'baked-salmon'], [1249523,'grilled-squid'],
  [22790,'kreegs-stout-beatdown'], [25804,'rumsey-rum-black-label'], [22789,'gordok-green-grog'],
  [10692,'cerebral-cortex-compound'], [10693,'gizzard-gum'], [10668,'lung-juice-cocktail'],
  [21920,'elixir-of-frost-power'], [3593,'elixir-of-lesser-fortitude'], [12175,'scroll-of-protection-iv'],
  [1250948,'greater-mageblood-elixir'], [1250920,'elixir-of-the-phalanx'], [1250981,'elixir-of-the-whale'],
  [1302303,'scroll-of-cat-familiar']
]);
const recovery = new Map([
  [17531,'major-mana-potion'],[17530,'superior-mana-potion'],
  [10058,'mana-ruby'],[10057,'mana-citrine'],[10052,'mana-jade'],[5405,'mana-agate'],
  [16666,'demonic-rune'],[27869,'dark-rune']
]);
const spellPotions = new Map([[1251932,'major-spellblasting-potion'],[1251931,'superior-spellblasting-potion']]);
const explosives = new Map([[13241,'goblin-sapper'],[15239,'crystal-charge'],[23063,'dense-dynamite'],
  [17291,'stratholme-holy-water'],[19769,'thorium-grenade'],[4068,'iron-grenade']]);
const inventory = new Map([...recovery,...spellPotions,...explosives,
  [17534,'major-healing-potion'],[11732,'major-healthstone']]);
function charges(key) {
  return key.replace(/-([a-z])/g,(_,letter)=>letter.toUpperCase())+'Charges';
}

function matchConsumes(kill, base, scheduleMana=false) {
  const auras = new Set(kill.pullAuras);
  if (!auras.size) throw Error('Missing CombatantInfo pull auras. Refresh this kill before comparing.');
  if (kill.reportedCatFamiliar) auras.add(1302303);
  const externalModifiers = structuredClone(base.externalModifiers);
  externalModifiers.consumables = [...pullItems].filter(([id])=>auras.has(id)).map(([,key])=>key);
  if (kill.inferredKings || auras.has(20217) || auras.has(25898))
    externalModifiers.buffs.push('greater-blessing-of-kings');
  if (auras.has(18264)) externalModifiers.buffs.push('headmasters-charge');

  // Derive quantities from logged uses. Do not grant unobserved gems or spare potions.
  const combatItems = {restorationPolicy:'conservative-no-overcap',manaRubyBelowManaPercent:70,
    majorManaPotionBelowManaPercent:100,runeBelowManaPercent:40,minimumHealthToUseRune:1200,
    manaItemTimings:[]};
  for (const [timestamp,id] of kill.casts) {
    const key = inventory.get(id);
    if (!key) continue;
    const field = charges(key);
    combatItems[field] = (combatItems[field]||0)+1;
    const timeSeconds = Math.max(0,timestamp/1000);
    if (spellPotions.has(id) || (scheduleMana && recovery.has(id)))
      combatItems.manaItemTimings.push({itemKey:key,timeSeconds});
    if (explosives.has(id)) {
      combatItems.firstExplosiveUseSeconds ??= timeSeconds;
      const skill = {13241:205,23063:250,19769:260,4068:175}[id];
      if (skill) combatItems.engineeringSkill = Math.max(skill,combatItems.engineeringSkill||0);
    }
  }
  return {externalModifiers,combatItems};
}

module.exports = {matchConsumes,inventory,charges};
