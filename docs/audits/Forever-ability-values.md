# Generated Forever class comparison

From `5524c17639e36b3cdac50a7b4f358200a421831f` to `30719d894e2140f8041bc0dbc976c8dfafbecade`. See [method and interpretation](Forever-all-class-abilities.md).

## Changes in existing spell rows

| Spell | ID | Component | Field | Before | After |
|---|---:|---|---|---:|---:|
| Power Infusion | 10060 | 2 | BasePoints | 0 | 20 |
| Power Infusion | 10060 | 2 | SPCoef | 0 | 1 |
| Power Infusion | 10060 | 3 | BasePoints | 0 | 20 |
| Power Infusion | 10060 | 3 | SPCoef | 0 | 1 |
| Mortal Strike | 12294 | 2 | BasePoints | 0 | 150 |
| Mortal Strike | 12294 | 2 | SPCoef | 0 | 1 |
| Enrage | 12317 | 1 | BasePoints | 0 | 30 |
| Enrage | 12317 | base | ProcChance | 30 | 100 |
| Purification | 16178 | 2 | BasePoints | 0 | -500 |
| Mana Tide | 16191 | 0 | BasePoints | 88 | 110 |
| Mana Tide | 17355 | 0 | BasePoints | 133 | 166 |
| Mana Tide | 17360 | 0 | BasePoints | 197 | 246 |
| Mortal Strike | 21551 | 2 | BasePoints | 0 | 150 |
| Mortal Strike | 21551 | 2 | SPCoef | 0 | 1 |
| Mortal Strike | 21552 | 2 | BasePoints | 0 | 150 |
| Mortal Strike | 21552 | 2 | SPCoef | 0 | 1 |
| Mortal Strike | 21553 | 2 | BasePoints | 0 | 150 |
| Mortal Strike | 21553 | 2 | SPCoef | 0 | 1 |
| Holy Shock | 25903 | 0 | BasePoints | 384 | 768 |
| Holy Shock | 25913 | 0 | BasePoints | 276 | 552 |
| Holy Shock | 25914 | 0 | BasePoints | 187 | 374 |
| Soul Warding | 402000 | 1 | BasePoints | -15 | -60 |
| Penance | 402289 | 0 | BasePoints | 126 | 252 |
| Riptide | 408521 | 1 | SPCoef | 0.1 | 0.2 |
| Riptide | 408521 | 2 | BasePoints | 25 | 50 |
| Riptide | 408521 | base | CategoryCooldownMs | 12000 | 8000 |
| Infusion of Light | 437063 | base | ProcChance | 100 | 0 |
| Riptide | 1239242 | 1 | SPCoef | 0.1 | 0.2 |
| Riptide | 1239242 | 2 | BasePoints | 25 | 50 |
| Riptide | 1239242 | base | CategoryCooldownMs | 12000 | 8000 |
| Riptide | 1239243 | 1 | SPCoef | 0.1 | 0.2 |
| Riptide | 1239243 | 2 | BasePoints | 25 | 50 |
| Riptide | 1239243 | base | CategoryCooldownMs | 12000 | 8000 |
| Penance | 1240723 | 0 | BasePoints | 200 | 400 |
| Penance | 1240724 | 0 | BasePoints | 268 | 536 |
| Spearing Strike | 1310222 | 3 | BasePoints | 0 | 150 |
| Spearing Strike | 1310222 | 3 | SPCoef | 0 | 1 |
| Spearing Strike | 1310222 | base | CooldownMs | 20000 | 15000 |
| Spearing Strike | 1310222 | power | Cost | 150 | 0 |
| Light's Vigil | 1310911 | power | Cost | 730 | 585 |
| Light's Vigil | 1311590 | power | Cost | 1000 | 800 |
| Light's Vigil | 1311595 | power | Cost | 1340 | 1070 |
| Holy Shock | 1311605 | 0 | BasePoints | 137 | 274 |
| Penance | 1316991 | 0 | BasePoints | 425 | 850 |
| Mana Tide | 1325257 | 0 | BasePoints | 290 | 363 |
| Oath of Light | 1328548 | 1 | PPL | 2.91667 | 5.83334 |
| Oath of Light | 1328548 | 2 | PPL | 5.75 | 10 |
| Oath of Light | 1328548 | power | CostPct | 8 | 0 |

## Changed talent curves

| Talent | ID | Before | After |
|---|---:|---|---|
| Iron Will | 12962 | {{3, 6, 9, 12, 15}} | {{5, 10, 15}} |
| Purification | 16178 | {{2, 4, 6, 8, 10}, {2, 4, 6, 8, 10}} | {{2, 4, 6, 8, 10}, {2, 4, 6, 8, 10}, {-100, -200, -300, -400, -500}} |
| Tidal Focus | 16179 | {{-1, -2, -3, -4, -5}, {1, 2, 3, 4, 5}, {1, 2, 3, 4, 5}} | {{-2, -4, -6, -8, -10}, {1, 2, 3, 4, 5}, {1, 2, 3, 4, 5}} |
| Illumination | 20210 | {{20, 40, 60, 80, 100}, {10, 20, 30, 40, 50}} | {{20, 40, 60, 80, 100}, {70, 70, 70, 70, 70}, {70, 70, 70, 70, 70}} |

## Selected runtime constants

| Class | Field | Spell ID | Local | Reference |
|---|---|---:|---:|---:|
| Warrior | Spearing Strike cost (rage) | 1310222 | 15 | 0 |
| Warrior | Spearing Strike cooldown (s) | 1310222 | 20 | 15 |
| Paladin | Light's Vigil mana | 1311595 | 1340 | 1070 |
| Paladin | Oath of Light duration (s) | 1328548 | 300 | 3600 |
| Priest | Penance heal per bolt | 1316991 | 280 | 850 |
| Shaman | Mana Tide per pulse | 1325257 | 290 | 363 |

## Mage direct damage coefficients

| Ability | Spell ID | Local | Reference |
|---|---:|---:|---:|
| ArcaneBlast | 1239700 | 0.4284 | 0.429 |
| ArcaneWrath | 1326082 | 0.857 | 1 |
| Fireball | 25306 | 0.857 | 1 |
| Frostbolt | 25304 | 0.814 | 0.814 |
| FrostfireBolt | 1237313 | 0.857 | 0.814 |
| Pyroblast | 18809 | 1.15 | 1 |
| Scorch | 10207 | 0.429 | 0.429 |
| FireBlast | 10199 | 0.429 | 0.429 |
| IceLance | 1240047 | 0.143 | 0.115 |

## Matched tuning defaults at level 60

| Class | Default | Local | Trained ID | Trained | Book ID | Book |
|---|---|---:|---:|---:|---:|---:|
| Druid | FaerieFireMana | 115 | 9907 | 115 |  |  |
| Druid | HealingTouchCost | 610 | 9889 | 755 | 25297 | 840 |
| Druid | HurricaneMana | 850 | 17402 | 1495 |  |  |
| Druid | InsectSwarmMana | 160 | 24977 | 160 |  |  |
| Druid | InsectSwarmTickDamage | 31 | 24977 | 31 |  |  |
| Druid | MoonfireMana | 375 | 9835 | 375 |  |  |
| Druid | MoonfireDirectDamage | 135 | 9835 | 139.6 |  |  |
| Druid | MoonfireTickDamage | 15 | 9835 | 60 |  |  |
| Druid | RegrowthCost | 520 | 9858 | 525 |  |  |
| Druid | RejuvenationCost | 330 | 9841 | 335 | 25299 | 360 |
| Druid | StarfireMana | 340 | 9876 | 315 | 25298 | 340 |
| Druid | StarfireDamage | 381 | 9876 | 477.4 | 25298 | 533 |
| Druid | TranquilityCost | 1200 | 9863 | 925 |  |  |
| Druid | WildGrowthCost | 710 | 1238215 | 1050 |  |  |
| Druid | WrathMana | 120 | 9912 | 120 |  |  |
| Druid | WrathDamage | 91 | 9912 | 97 |  |  |
| Hunter | AimedShotMana | 310 | 20904 | 310 |  |  |
| Hunter | AimedShotBonusDamage | 350 | 20904 | 350 |  |  |
| Hunter | ArcaneShotDamage | 280 | 14287 | 196 |  |  |
| Hunter | MongooseBiteBonusDamage | 57 | 14271 | 57 |  |  |
| Hunter | MultiShotBonusDamage | 0 | 2643 | 0 |  |  |
| Hunter | RaptorStrikeBonusDamage | 70 | 14266 | 70 |  |  |
| Hunter | SerpentStingMana | 250 | 13555 | 230 | 25295 | 250 |
| Hunter | SerpentStingTickDamage | 135 | 13555 | 100 | 25295 | 135 |
| Hunter | SniperShotMana | 365 | 1310786 | 365 |  |  |
| Hunter | SniperShotBonusDamage | 590 | 1310786 | 590 |  |  |
| Hunter | WingClipDamage | 50 | 14268 | 50 |  |  |
| Mage | ArcaneBlastDamage | 394 | 1239700 | 236 |  |  |
| Mage | ArcaneMissilesMana | 655 | 10212 | 595 | 25345 | 655 |
| Mage | ArcaneWrathMana | 395 | 1326082 | 395 |  |  |
| Mage | ArcaneWrathDamage | 451 | 1326082 | 451 |  |  |
| Mage | FireBlastMana | 340 | 10199 | 340 |  |  |
| Mage | FireBlastDamage | 438 | 10199 | 453 |  |  |
| Mage | FireballMana | 410 | 10151 | 395 | 25306 | 410 |
| Mage | FireballDamage | 483 | 10151 | 451 | 25306 | 483 |
| Mage | FrostboltMana | 290 | 10181 | 260 | 25304 | 290 |
| Mage | FrostboltDamage | 475 | 10181 | 397.6 | 25304 | 475 |
| Mage | FrostfireBoltMana | 370 | 1237313 | 370 |  |  |
| Mage | FrostfireBoltDamage | 292 | 1237313 | 292 |  |  |
| Mage | IceLanceMana | 160 | 1240047 | 160 |  |  |
| Mage | IceLanceDamage | 160 | 1240047 | 148.6 |  |  |
| Mage | PyroblastMana | 440 | 18809 | 440 |  |  |
| Mage | PyroblastDamage | 583 | 18809 | 583 |  |  |
| Mage | ScorchMana | 150 | 10207 | 150 |  |  |
| Mage | ScorchDamage | 178 | 10207 | 181.4 |  |  |
| Priest | DevouringPlagueMana | 790 | 19280 | 985 |  |  |
| Priest | FlashHealCost | 180 | 10917 | 380 |  |  |
| Priest | GreaterHealCost | 410 | 10965 | 655 | 25314 | 710 |
| Priest | HealCost | 230 | 6064 | 305 |  |  |
| Priest | MindBlastMana | 350 | 10947 | 350 |  |  |
| Priest | MindBlastDamage | 490 | 10947 | 490.2 |  |  |
| Priest | MindFlayMana | 205 | 18807 | 205 |  |  |
| Priest | PenanceCost | 240 | 1316995 | 385 |  |  |
| Priest | PrayerOfHealingCost | 540 | 10961 | 1030 | 25316 | 1070 |
| Priest | PrayerOfMendingCost | 240 | 1240827 | 390 |  |  |
| Priest | RenewCost | 230 | 10929 | 365 | 25315 | 410 |
| Priest | ShadowWordDeathMana | 245 | 1309636 | 340 |  |  |
| Priest | ShadowWordDeathDamage | 420 | 1309636 | 458 |  |  |
| Priest | ShadowWordPainMana | 325 | 10894 | 470 |  |  |
| Priest | VampiricEmbraceMana | 40 | 15286 | 40 |  |  |
| Rogue | AmbushBonusDamage | 150 | 11269 | 116 |  |  |
| Rogue | BackstabBonusDamage | 85 | 11281 | 140 | 25300 | 150 |
| Rogue | GarroteTickDamage | 65 | 11290 | 109 |  |  |
| Rogue | HemorrhageBonusDamage | 45 | 16511 | 0 |  |  |
| Rogue | SinisterStrikeBonusDamage | 68 | 11294 | 68 |  |  |
| Shaman | ChainHealMana | 405 | 10623 | 405 |  |  |
| Shaman | ChainLightningMana | 315 | 10605 | 495 |  |  |
| Shaman | ChainLightningDamage | 123 | 10605 | 523.2 |  |  |
| Shaman | FlameShockMana | 400 | 10448 | 345 | 29228 | 410 |
| Shaman | FlameShockDirectDamage | 166 | 10448 | 253.5 | 29228 | 292 |
| Shaman | FlameShockTickDamage | 44 | 10448 | 64 | 29228 | 80 |
| Shaman | HealingWaveMana | 620 | 10396 | 560 | 25357 | 620 |
| Shaman | LesserHealingWaveMana | 380 | 10468 | 380 |  |  |
| Shaman | RiptideMana | 385 | 1239243 | 230 |  |  |
| Warlock | ConflagrateMana | 255 | 18932 | 255 |  |  |
| Warlock | ConflagrateDamage | 282 | 18932 | 282 |  |  |
| Warlock | CorruptionMana | 320 | 11672 | 290 | 25311 | 340 |
| Warlock | DrainLifeMana | 300 | 11700 | 300 |  |  |
| Warlock | ImmolateMana | 380 | 11668 | 370 | 25309 | 380 |
| Warlock | IncinerateMana | 365 | 1293813 | 325 |  |  |
| Warlock | IncinerateDamage | 320 | 1293813 | 217 |  |  |
| Warlock | SearingPainMana | 168 | 17923 | 168 |  |  |
| Warlock | SearingPainDamage | 114 | 17923 | 116.4 |  |  |
| Warlock | ShadowBoltMana | 360 | 11661 | 370 | 25307 | 380 |
| Warlock | ShadowBoltDamage | 268 | 11661 | 251 | 25307 | 268 |
| Warlock | ShadowburnMana | 365 | 18871 | 365 |  |  |
| Warlock | ShadowburnDamage | 266 | 18871 | 273.2 |  |  |
| Warlock | SiphonLifeMana | 365 | 18881 | 365 |  |  |
| Warlock | SoulFireMana | 335 | 17924 | 335 |  |  |
| Warlock | SoulFireDamage | 431 | 17924 | 438.6 |  |  |
| Warlock | WrackMana | 240 | 1316697 | 200 |  |  |
