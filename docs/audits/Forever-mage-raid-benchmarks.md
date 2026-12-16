# Forever Mage raid benchmarks

Select Mage, set duration in Encounter, choose a raid template and use **Replace script at current duration**. The editor materializes independent target windows, health steps and any boss damage modifiers in the saved build. Changing duration later leaves times in seconds intact. Reapply to regenerate them. Replacing a script disables rotation actions bound to deleted adds.

These are DPS scenarios. Twenty templates now offer [measured Mage kill durations](Forever-Mage-logs.md). Crystallize uses observed timings. Pack sizes and other timing fractions remain provisional. Trigger times, add lifetimes, health progression, positioning, enemy subtypes and biomes should be checked against your own pulls. Onyxia defaults to dragonkin. Ancient of Decay defaults to elemental based on player feedback. Both are editable. Equipped item conditions apply across all targets. Presets consume no incoming boss attacks, movement time or control loss. Health is time-driven. Paired actors have matching initial timelines that can be independently edited and no damage transfer.

## Evidence and implementation

* [Barrow Deeps](https://metammo.com/wow-forever/raids/barrow-deeps) lists the roster and named client spells. Khalith's Life Mate (1308290) and Ravus and Darlissa's Eternal Bondage (1292353/1292357) supply a second target. Elder Tangleclaw has a two-totem wave (1298801) and four Rumblers (1299020), assuming one Earth Totem. Del'lynar's immune images (1297871) are omitted as damage targets.
* [Hyjal Summit](https://metammo.com/wow-forever/raids/hyjal-summit) supplies the other thirteen encounters. [WowFDB](https://wowfdb.com/zones/hyjal-summit/) identifies Stormwraith as Sylvestris's second target. Time-Lost Battalion and Council of Thorns use assumed three-target packs. The Wild King uses up to eight Wild Spirits (1269047), spaced eight seconds apart with an assumed six-second life.
* [Onyxia's Lair](https://wowfdb.com/zones/onyxia-s-lair/bosses/) supplies the 65% and 40% transitions. A Mage retains ranged uptime. Five then three representative whelps model the large and small waves within the general eight-add limit. Mage scripts support up to 32 distinct scheduled adds with individual spell caps.
* See the [paired Mage audit](Forever-Mage-benchmark.md) for Bandalar, Kathris, Well of Sorrow, Elder Minderel and Old Gloomlurker waves. Remaining encounters provide a single-target stepwise HP baseline. Their notes flag unimplemented or unverified effects. All scenarios assume a level 63 boss.
* [WarlockSIM trinket data](https://xnwlk.github.io/WarlockSIM/data/trinkets.js) provides community labels for equipment conditions. Suggested types do not imply every item effect is implemented.

The following primary-target modifiers initially span 40% to 50% of elapsed time except for [Gharalis](Forever-Mage-benchmark.md) and Crystallize, which uses recurring 10s windows starting at 106.1s, 147.5s and every 45s thereafter. Edit, remove or repeat their windows in the Mage editor. Windows include the start and exclude the end. The spell ID fixes the multiplier on the server. Ignite inherits the critical hit's modifier once. The model permits casts during immunity and models the outgoing damage reduction only.

| Boss | Spell | Effect |
|---|---|---|
| Sylvestris Dusksong | Elune’s Grace 1272794 | −99% damage taken |
| Gharalis the Abyssal | Unstable Possession 1287664 | 0.35 s target swap before 54%, then +20% damage taken until 87.5% |
| Elder Minderel | Crystallize 1293889 | +25% Fire damage taken |
| The Wild King | Kingly Conviction 1294510 | −100% damage taken |

Run `node tools/solo-dps-raids.test.cjs` to check template timing and `dotnet test WarcraftSim.Tests --filter FullyQualifiedName~ForeverRaidWindows` to verify Mage multipliers and window validation.
