# Retribution on Chillhowl

[December pre-nerf P99 kill](https://forever.warcraftlogs.com/reports/vxAF21PDykcnNL8Z#fight=10&source=16), 126.519 s. The [hybrid adapter](../../tools/real_raid/hybrids.py) reruns the same 12/8/31 build and seeds 41001–41050 as the [first check](Forever-Logs-Hybrids.md). Mean DPS improved from 730.27 to **813.80 ± 62.55** (one run standard deviation) versus 856.89 logged. The remaining gap is −5.0%.

| Metric | Log | Simulation |
|---|---:|---:|
| Main swings | 31 | 31 |
| Judgements | 16 | 16 |
| Consecration casts | 10 | 11 |
| Consecration DPS | 56.75 | 62.54 |
| Windfury swings | 14 | 8.08 |
| Judgement of Command normal hit | 737 | 730 |
| Seal of Command normal hit | 906 | 1,100 |
| Flame Lash normal hit | 157 | 152 |
| Light in the Dark normal hit | 217 | 220 |
| Shadow Oil normal hit | 402 | 412 |

**Champion of the Light remains a provisional interpretation.** Treating the resource record's 414.59 average spell power as the finished value yields 765.28 DPS. Retaining the five-point [Champion contribution](https://github.com/wowsims/forever/blob/7f10bcf/sim/paladin/talents_retribution.go) adds 60% of 257 Intellect (154.2 spell power). It brings Judgement of Command from 630 to 730 versus 737 logged, Hammer of Wrath from 995 to 1,084 versus 1,102, Consecration ticks from 84 to 93 versus 93 and Shadow Oil from 317 to 412 versus 402. The formula is independent of the sampled damage. The adapter uses this interpretation, but attribution still needs a second fight. Physical hits remain high at 781 versus 627, with corresponding excess on weapon-based Holy Strike and Seal of Command.

Observed first swing, 3.5 s cadence, two pauses and first Consecration anchor the automatic priority. The exact start of movement is inferred halfway to the next missed swing. Pre-pull Crusader is supported by its application 0.717 s after combat began and 44 refreshes. Libram 23203 adds 33 to the holy vulnerability and 48 to Seal AP. The shared Curse of the Elements is inferred from the common 1.10 multiplier on three magic effects.

Shadow Oil, Chili, Light in the Dark and Flame Lash contribute 62.63 DPS versus 65.68 observed. Proc rates, bonuses and ICDs follow [WoWSims spell data](https://github.com/wowsims/forever/blob/7f10bcf/sim/core/spelldata/spells_auto_gen.go) and [item definitions](https://github.com/wowsims/forever/blob/7f10bcf/sim/common/forever/stat_bonus_procs_auto_gen.go). Activation is explicit through Paladin raid options. Weapon damage still uses an ilvl 70 proxy for the ilvl 65 hammer.

Both pools start with a 5,087 cap. The adapter includes 8 MP5 from Soulforge and spreads 3,186 Wisdom mana over the kill. The final logged Judgement shows 1,884 mana before settlement, versus a simulated ending mean of 1,495. Extra Consecration costs 305.1 after discounts. Logged costs are nominal. Extra Hammer casts and fewer seals also affect the balance. One exceptional kill, uncertain spell power attribution and incomplete buff timing preclude validation.
