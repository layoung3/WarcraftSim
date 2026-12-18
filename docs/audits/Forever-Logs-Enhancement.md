# Enhancement • Chillhowl follow-up

Replayed [the original 99th percentile kill](https://forever.warcraftlogs.com/reports/9KtPcfVrmTdRjnZA#fight=48&source=5) for 125.837 seconds with seeds 41001–41050. Use the [hybrid reproduction instructions](Forever-Logs-Hybrids.md). The current automatic rotation averaged **864.61 DPS** (SD 56.24) versus 900.74 observed, improving from −21.0% originally and −6.2% after the first pass to **−4.0%**. The simulated 95th percentile was 967.04 DPS and 14 of 50 runs met or exceeded the logged result. One selected kill cannot establish accuracy.

| Action | Log count | Sim count | Log DPS | Sim DPS |
|---|---:|---:|---:|---:|
| Main hand | 58 | 58.52 | 185.58 | 190.11 |
| Stormstrike | 13 | 13.38 | 56.31 | 56.13 |
| Windfury Weapon | 28 | 23.28 | 114.26 | 105.95 |
| Windfury Totem | 19 | 13.44 | 69.80 | 50.76 |
| Maelstrom Bolt | 7 | 7.80 | 108.70 | 105.52 |
| Earth Shock | 12 | 13.54 | 116.41 | 109.48 |
| Flame Shock | 5 | 5.68 | 66.19 | 66.62 |
| Fire Nova | 14 | 15.92 | 69.62 | 65.16 |
| Magma Totem | 4 | 3.98 | 53.85 | 60.19 |

## Evidence and assumptions

* Pummeler expires at 30.558 seconds. Spell 23454 first appears at 38.52 seconds. [WoWSims Forever](https://github.com/wowsims/forever/blob/7f10bcf/sim/common/forever/stat_bonus_procs_auto_gen.go) links the stun to The Unstoppable Force. The adapter assumes item 19323 at expiration, 152–255 damage, 3.6 seconds, +28 crit rating and separate mean AP budgets before and after. The two Arcanums of Rapidity and Minor Haste explain the observed 2.69-second Flurry cadence (3.6 / 1.3 / 1.01³). Exact weapon scaling remains unconfirmed. Armor follows changes observed at main-hand hits, including the loss and reapplication of armor debuffs after movement. Windfury, auto attacks, Stormstrike and Maelstrom PPM use the replacement weapon.
* Melee resumes at 2.48, 53.191 and 102.854 seconds. Ghost Wolf windows suspend the ordinary priority until form exit, cost 100 mana each in combat and permit casting before melee resumes. This models observed travel rather than choosing movement. Shadow Oil is observed on Pummeler and inferred after swapping from continued procs.
* The adapter uses item 22395 (+2% shocks), spell 1318944 (+5 crit points for 20s), Flame Lash, Shadow Oil and Dragonbreath Chili. Their simulated DPS is 11.24, 20.70 and 17.38 for the three damage procs versus 11.44, 20.41 and 22.35 observed. Two pre-pull Lightning Shield discharges at observed times deal 5.37 versus 5.83 DPS. Spell 26363 uses 178 + 26.7% of live spell power. The adapter supplies the times and the simulator computes the damage. The Furious Storm grants 65 spell power for ten seconds from 14.249 and 86.058 seconds. The assumed Curse of Elements matches 1.10× magic hits and 1.32× Nature hits with Stormstrike.
* The observed 391 opening spell power equals 143 gear + 23 set + 150 flask + 35 arcane elixir + 40 shadow elixir. The adapter assumes the resource snapshot omits Mental Quickness, applies 30% of Intellect once and restricts the shadow elixir to Shadow Oil. Buff attribution remains provisional. Normal Earth Shock (919 vs 1026) and Lightning Bolt (1558 vs 1688) still run low. Windfury Totem and Windfury Weapon extra attacks together account for 27 of the 36 missing DPS. Both rolled more often on the selected kill. No proc rate or damage multiplier was fitted to it.

## Mana

The first mana snapshot shows 5,851 of 6,235 at 0.553 seconds. The adapter replays 5,708 mana from Judgement of Wisdom, Mana Spring and Greater Blessing of Wisdom at their logged times. It excludes a 10-mana tick predating the opening snapshot. The second Ghost Wolf travel window isolates 76 passive mana over 3.686 seconds after the 100-mana cost and external returns. Removing half of Spirit regeneration under Improved Stormstrike implies **30 MP5**. The helmet and set explain 10 MP5. The other 20 remain unattributed.

* **Logged rotation check.** The adapter integrates Spirit, MP5, observed Stormstrike windows, five-second rule resets, mana returns and nominal spell costs discounted by 45% on focused shocks. Projected mana at 124.408 seconds is 1,073 versus 1,088 observed. The calculation is conditional on the measured regeneration input. Small discrepancies remain from timing, fractions and rounding.
* **Automatic rotation.** Mean spend is 13,599 versus 13,118 estimated from the log (+3.7%). Simulated ending mana is 574, with a 481-mana spending difference accounting for most of the 514-mana gap. Most excess spend comes from additional shocks. The last resource observation is 1.429 seconds before fight end. The simulator still needs independent checks of shock timing and proc frequency on further kills.
