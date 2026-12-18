# Enhancement • Chillhowl follow-up

Replayed [the original 99th percentile kill](https://forever.warcraftlogs.com/reports/9KtPcfVrmTdRjnZA#fight=48&source=5) for 125.837 seconds with seeds 41001–41050. Use the [hybrid reproduction instructions](Forever-Logs-Hybrids.md). The current automatic rotation averaged **845.03 DPS** (SD 56.28) versus 900.74 observed, improving from −21.0% to **−6.2%**. The gap is about one simulation standard deviation. One selected kill cannot establish accuracy.

| Action | Log count | Sim count | Log DPS | Sim DPS |
|---|---:|---:|---:|---:|
| Main hand | 58 | 56.96 | 185.58 | 187.14 |
| Stormstrike | 13 | 13.52 | 56.31 | 55.89 |
| Windfury Weapon | 28 | 22.96 | 114.26 | 104.65 |
| Windfury Totem | 19 | 11.90 | 69.80 | 46.80 |
| Maelstrom Bolt | 7 | 7.72 | 108.70 | 105.75 |
| Earth Shock | 12 | 13.12 | 116.41 | 105.75 |
| Flame Shock | 5 | 5.80 | 66.19 | 66.76 |
| Fire Nova | 14 | 15.34 | 69.62 | 63.43 |
| Magma Totem | 4 | 3.56 | 53.85 | 58.44 |

## Evidence and assumptions

* Pummeler expires at 30.558 seconds. Spell 23454 first appears at 38.52 seconds. [WoWSims Forever](https://github.com/wowsims/forever/blob/7f10bcf/sim/common/forever/stat_bonus_procs_auto_gen.go) links the stun to The Unstoppable Force. The adapter assumes item 19323 at expiration, 152–255 damage, 3.6 seconds, +28 crit rating and separate mean AP budgets before and after. The 2.69-second Flurry cadence suggests 3.5 seconds. Exact weapon scaling remains unconfirmed. Windfury, auto attacks, Stormstrike and Maelstrom PPM use the replacement weapon.
* Melee resumes at 2.48, 53.191 and 102.854 seconds. Ghost Wolf windows suspend the ordinary priority until form exit, cost 100 mana each in combat and permit casting before melee resumes. This models observed travel rather than choosing movement. Shadow Oil is observed on Pummeler and inferred after swapping from continued procs.
* The adapter uses item 22395 (+2% shocks), spell 1318944 (+5 crit points for 20s), Flame Lash, Shadow Oil and Dragonbreath Chili. Their simulated DPS is 11.66, 21.63 and 17.14 for the three damage procs versus 11.44, 20.41 and 22.35 observed. The two observed Lightning Shield hits (5.83 DPS) remain absent. The assumed Curse of Elements matches 1.10× magic hits and 1.32× Nature hits with Stormstrike.
* The observed 391 opening spell power equals 143 gear + 23 set + 150 flask + 35 arcane elixir + 40 shadow elixir. The adapter assumes the resource snapshot omits Mental Quickness, applies 30% of Intellect once and restricts the shadow elixir to Shadow Oil. Buff attribution remains provisional. Normal Earth Shock is still low (927 vs 1026), and the physical normal-hit sample is sensitive to weapon timing and crit variance.

## Mana

Starting mana was 5,851 of 6,235. Nominal shock costs need the 45% Shamanistic Focus discount. Estimated log spend is 13,117.5 mana including Ghost Wolf and free casts versus 13,289.6 simulated (+1.3%). The final observed resource record at 124.408 seconds shows 1,088 mana versus 338 at simulated fight end. The adapter includes 8 MP5 from The Five Thunders and evenly distributes 5,718 external mana. Remaining differences include external proc timing, regeneration, starting buff state and excess casts. No proc probability or damage multiplier was fitted to the selected kill.
