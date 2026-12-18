# Enhancement • Chillhowl follow-up

Replayed [the original 99th percentile kill](https://forever.warcraftlogs.com/reports/9KtPcfVrmTdRjnZA#fight=48&source=5) for 125.837 seconds with seeds 41001–41050. Use the [hybrid reproduction instructions](Forever-Logs-Hybrids.md). The current automatic rotation averaged **859.48 DPS** (SD 48.17) versus 900.74 observed, a **−4.6%** difference. The previous revision was −4.0%. Removing unearned Maelstrom stacks reduced mean Bolt count from 7.80 to 6.80 against seven observed. The simulated 95th percentile was 932.26 DPS and 10 of 50 runs met or exceeded the logged result. One selected kill cannot establish accuracy.

| Action | Log count | Sim count | Log DPS | Sim DPS |
|---|---:|---:|---:|---:|
| Main hand | 58 | 58.42 | 185.58 | 193.02 |
| Stormstrike | 13 | 13.00 | 56.31 | 55.54 |
| Windfury Weapon | 28 | 22.88 | 114.26 | 108.52 |
| Windfury Totem | 19 | 12.52 | 69.80 | 52.46 |
| Maelstrom Bolt | 7 | 6.80 | 108.70 | 92.88 |
| Earth Shock | 12 | 13.46 | 116.41 | 108.24 |
| Flame Shock | 5 | 5.84 | 66.19 | 67.81 |
| Fire Nova | 14 | 16.00 | 69.62 | 66.35 |
| Magma Totem | 4 | 3.86 | 53.85 | 58.34 |

## Evidence and assumptions

* Pummeler expires at 30.558 seconds. Spell 23454 first appears at 38.52 seconds. [WoWSims Forever](https://github.com/wowsims/forever/blob/7f10bcf/sim/common/forever/stat_bonus_procs_auto_gen.go) links the stun to The Unstoppable Force. The adapter assumes item 19323 at expiration, 152–255 damage, 3.6 seconds, +28 crit rating and separate mean AP budgets before and after. The two Arcanums of Rapidity and Minor Haste explain the observed 2.69-second Flurry cadence (3.6 / 1.3 / 1.01³). Exact weapon scaling remains unconfirmed. Armor follows changes observed at main-hand hits, including the loss and reapplication of armor debuffs after movement. Windfury, auto attacks, Stormstrike and Maelstrom PPM use the replacement weapon.
* Melee resumes at 2.48, 53.191 and 102.854 seconds. Ghost Wolf windows suspend the ordinary priority until form exit, cost 100 mana each in combat and permit casting before melee resumes. This models observed travel rather than choosing movement. Shadow Oil is observed on Pummeler and inferred after swapping from continued procs.
* Seven matched Lightning Bolt casts and impacts give a 387 ms median flight time. The replay uses that delay. Other profiles use distance divided by 20 yards per second for spell 15208. Stormstrike and Magma Totem wait for melee re-entry in the ten-yard movement windows. Ranged actions remain available after Ghost Wolf ends.
* [Windfury Totem](https://github.com/wowsims/forever/blob/7f10bcf/sim/core/buffs/drivers.go) has a 100 ms proc cooldown. Its extra attacks use the special melee table and [cannot grant Maelstrom](https://github.com/wowsims/forever/blob/7f10bcf/sim/shaman/talents_enhancement.go). Windfury Weapon can still grant stacks.
* The adapter uses item 22395 (+2% shocks), spell 1318944 (+5 crit points for 20s), Flame Lash, Shadow Oil and Dragonbreath Chili. Their simulated DPS is 11.73, 20.76 and 18.48 for the three damage procs versus 11.44, 20.41 and 22.35 observed. Two pre-pull Lightning Shield discharges at observed times deal 5.37 versus 5.83 DPS. Spell 26363 uses 178 + 26.7% of live spell power. The adapter supplies the times and the simulator computes the damage. The Furious Storm grants 65 spell power for ten seconds from 14.249 and 86.058 seconds. The assumed Curse of Elements matches 1.10× magic hits and 1.32× Nature hits with Stormstrike.
* The observed 391 opening spell power equals 143 gear + 23 set + 150 flask + 35 arcane elixir + 40 shadow elixir. The adapter assumes the resource snapshot omits Mental Quickness, applies 30% of Intellect once and restricts the shadow elixir to Shadow Oil. Buff attribution remains provisional. Normal Earth Shock (921 vs 1026) and Lightning Bolt (1576 vs 1688) still run low. Windfury Totem and Windfury Weapon extra attacks together account for 23 of the 41 missing DPS. Both rolled more often on the selected kill. No proc rate or damage multiplier was fitted to it.

## Diagnostic sensitivity

The first Lightning Shield discharge has 324 unmitigated damage. Under the assumed coefficient it implies about 547 spell power, 97 above the profile. A separate 50-seed run adding 97 spell power gave 891.89 DPS, normal Earth Shock 970 and Lightning Bolt 1733. It also overshot normal Shadow Oil (445 vs 394) and Dragonbreath Chili (687 vs 627). No matching buff has been verified. The main comparison excludes this inferred bonus.

## Mana

The first mana snapshot shows 5,851 of 6,235 at 0.553 seconds. The adapter replays 5,708 mana from Judgement of Wisdom, Mana Spring and Greater Blessing of Wisdom at their logged times. It excludes a 10-mana tick predating the opening snapshot. The second Ghost Wolf travel window isolates 76 passive mana over 3.686 seconds after the 100-mana cost and external returns. Removing half of Spirit regeneration under Improved Stormstrike implies **30 MP5**. The helmet and set explain 10 MP5. The other 20 remain unattributed.

* **Logged rotation check.** The adapter integrates Spirit, MP5, observed Stormstrike windows, five-second rule resets, mana returns and nominal spell costs discounted by 45% on focused shocks. Projected mana at 124.408 seconds is 1,073 versus 1,088 observed. The calculation is conditional on the measured regeneration input. Small discrepancies remain from timing, fractions and rounding.
* **Automatic rotation.** Mean spend is 13,528 versus 13,118 estimated from the log (+3.1%). Simulated ending mana is 620, with a 411-mana spending difference accounting for most of the 468-mana gap. Earth Shock accounts for +233 mana, Flame Shock +232, Fire Nova +38 and Magma Totem −91 before rounding. Stormstrike and Ghost Wolf spend match. One cast of each shock cost zero mana in the log. Fire Nova's count includes zero-cost triggers, so the two extra events account for only a small share of the spending gap. The last resource observation is 1.429 seconds before fight end. The simulator still needs independent checks of shock timing and proc frequency on further kills.
