# Forever Mage planner

See the [Mage benchmark and rotation audit](audits/Forever-Mage-benchmark.md) for paired pre-raid comparisons. Open **Encounter → Raid benchmark** to inspect a saved kill and download its simulation build.
[Mage tuning and item effects](audits/Forever-Mage-71427.md) covers the new Arcane Blast cost and charge timing, Clearcasting rolls, glove bonuses and the Soulrip and Prism encounter settings.

With .NET 10, run `dotnet run --project WarcraftSim.Api --no-launch-profile --urls http://localhost:5080` at the repository root. Open [Solo DPS](http://localhost:5080/solo-dps.html).

## Manage and inspect simulations

* **Library** saves named builds and encounter templates in the current browser. Reuse an encounter between Mage specs or within the same spec on other classes. A template includes wave instructions. Check the area spell choices when switching specs. A full build also carries gear, talents, consumables and rotation settings. Use JSON export for a portable copy.
* **Encounter** starts with duration, seed, iteration count, target health and timeline capture. Enable capture for individual casts. Choose multiple seeds for a DPS distribution.
* **Results** shows the mean, P95 and sample damage. Sort or filter the ability table and use **More columns** for per-event and per-start damage, misses, ticks and starts per minute. **Export CSV** includes every ability and column. Cast starts include cancelled attempts. The detailed completion table preserves raw ability keys.
* Select a linked ability to inspect its impacts. Narrow the timeline by source, target and time. Select a bar to inspect its interval, then expand a cast for its timing and hits. Damage with no matching execution ID stays separate. Per-spell totals and the timeline describe the representative run.
* **Compare** accepts the five most recent runs in the open page and exported reports. A/B uses matched seed differences where possible. Check the standard error and the list of changes before treating a small gain as meaningful. Different Innervate schedules change external support and prevent a like-for-like ranking.

## Split packs and rotating bosses

For Mage or Warlock, open **Encounter** and add six enemies at each of two different times. Set each wave's departure and AoE rotation, then select **Split into packs · 3 + 3** on each. The editor now shows four entries. Each pair shares a timer but occupies two separate cleave groups. Select **Focus this pack first** on the second pack of the second wave to switch which three enemies get priority. Use **Boss pack** to put enemies alongside the current boss. Numbered packs are away from the boss and from each other.

Each area cast can hit only its target's group, subject to spell limits. Single-target spells can still target enemies in other packs. Groups describe reachability without yard coordinates or movement time. Compare runs with different focus choices on the same layout. Moving adds to another group changes the encounter and prevents a like-for-like ranking.

For **Time-Lost Battalion**, set duration first. Apply the raid preset on Mage or select **Replace script with Time-Lost Battalion** on Warlock. Edit **Active from**, **Until** and **Cleave from** in seconds from pull. Leave the incoming boss's cleave time blank to keep it separate during overlap. See [the Battalion audit](audits/Forever-Battalion.md) for observed timings and limitations.

## Add waves and AoE

In **Encounter**, apply Kathris the Haunted or add scripted enemies. **Add waves & AoE rotation** groups enemies that share arrival, departure and Mage settings. Edit a group’s size or times together. Edit a single enemy under scripted boss health to split it off.

* **Use normal rotation** keeps the current spell choices. **Skip AoE** keeps the enemies alive for encounter conditions and suppresses Mage area spells during that wave. Single-target spells can still hit the boss.
* **Use spell priority** tries the listed spells from top to bottom before the ordinary rotation. Pick an existing spell to swap places. The list can include Arcane Explosion, Flamestrike, Blizzard, Cone of Cold, Frost Nova and talented Blast Wave. The normal rotation fills gaps when spells are unavailable.
* Delay and early stop use seconds relative to arrival and departure. For example, a wave at 60–75 seconds with a two-second delay and one-second early stop allows AoE from 62 up to 74 seconds. Existing casts, cooldowns, input delay and mana costs still apply. Changing a priority does not cancel a channel already underway.
* **No · adds only** excludes the boss from these area effects. This control applies to shared range. Explicit cleave groups determine boss inclusion when configured.

After a run, open **Compare AoE waves** in Mage analysis. Up to four waves, the simulator tries every on/off combination with the same seeds. For larger encounters it toggles one group at a time. The chart shows mean DPS and the paired change from the saved plan. Use more runs if the gap is small. The representative wave table shows actual adds hit and damage. Change the ordered spells and rerun to compare different rotations.

## Mana and Evocation

**Rotation → Ability priority** includes mana planning and external support.

* **External Innervate at (s)** accepts up to 20 comma-separated times. Leave it blank for no support. Each application gives 20 seconds of fivefold Spirit regeneration while casting. Flat MP5 is unchanged. Overlap extends coverage. Evocation uses its own Spirit ticks during its channel. The planner accounts for the scheduled intervals when estimating wave reserves.

* **Plan mana for add waves** is on by default. The planner estimates each enabled window’s costs using spell priority, cast and channel times, cooldowns and input delay. Skipped waves and permanent cleave targets need no advance reservation. Adaptive rotations favor cheaper spells or pause spending if the next wave needs the mana. Custom spell priorities retain their spending choices.
* Leave **Evocation at (s)** empty for automatic timing. The planner looks for a gap before a high-cost pack, accounting for target count, the eight-second channel and cooldown availability. An earlier pack can take priority if projected mana falls short. Without a planned wave, normal mana thresholds apply. Turn off planning and leave the time empty for the previous threshold behavior.
* Enter an elapsed time such as 177.664 for one manual Evocation. This overrides the mana threshold and automatic timing. A cast, global cooldown or input lock can delay the start. Disabling Evocation clears the time. The results show the actual start and mana at the beginning of each planned AoE window.

In **Encounter → Add waves & AoE rotation**, choose **Flamestrike use → Clearcasting only** to avoid spending mana on Flamestrike. Put Arcane Explosion next to use it when the proc is unavailable. **Flamestrike ground coverage (%)** scales periodic damage to adds only. Use 100 for stationary targets or 0 for an immediate exit. Kathris defaults to 25 based on sampled hits. The model does not simulate individual movement paths or adds walking into an existing ground effect.

## Raid buffs

Mage builds can select Greater Blessing of Kings (+10% to all five primary attributes). The sim combines it multiplicatively with Arcane Mind and rounds down once. Choose Headmaster’s Charge separately when the party has its +20 Intellect effect. The [equipped raid audit](audits/Forever-Mage-impact-audit.md) lists the evidence for each selection.

## Arcane charges and elemental targets

Each [Arcane charge](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/docs/evidence/EV-0190-arcane-blast-counts-the-arcane-charge-it-adds.md) adds 12% of effective Intellect as spell power, up to 48%. Blast pays for the previous stack count and benefits from its own new charge. The first charge starts an 18-second window. The results panel shows the bonuses at starting Intellect and the highest bonus recorded on charge gain.

Select Scroll of Cat Familiar for +12 Intellect before talents. The model assumes it stacks with Arcane Intellect. For an elemental encounter, set the Potion of Elemental Purging lead time to 120 seconds for +105 spell power over the first 180 seconds and a ready potion cooldown at pull. Zero disables the potion. Shorter lead times delay the first in-combat potion. The enemy type applies to the whole encounter. See the [spell data](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/spelldata/spells_auto_gen.go) for spells 1302303 and 1252558.

## Determine BiS

Open **Equipment → Determine BiS** on a Mage, Hunter or Warlock. Set talents, consumes, buffs and the encounter first. The search compares against your equipped gear and current enchants. Empty slots are allowed. You can exclude known raid drops or client-only items from new proposals. Availability and class coverage are incomplete, particularly for Hunter and Warlock.

The planner tries up to 300 builds including rejected combinations, using 1–20 runs per legal build. Static scores shortlist items, then the combat simulator compares whole builds at matched seeds. It tests set thresholds, paired slots, weapon configurations and enchant variants. **Best found** can miss combinations. Only **Equip recommended loadout** changes your equipment. Save your existing build first if you want to restore it later.

## Compare drops with your current gear

1. Select your Mage spec and race. Choose **Use historical baseline** if there is no verified level-60 record. This uses provisional base stats. Confirm your talent ranks, rotation, buffs, consumable inventory and encounter.
2. Equip what you wear, including leveling items, and adjust enchants, including temporary oils in **Buffs & Consumables**. Use **Max required level** to narrow the picker. The character remains level 60. **Optional Mage starter gear** fills empty slots with Sorcerer’s Regalia only if selected. Save your build and verify the item list in **Bulk upgrades**. The comparison queue is separate from saved gear and lasts for this page session.
3. Click the slot for your new drop. Search by name or ID. **Add to bulk** queues the specific selection. Use the Enchants tab to add a different version, including variants of your current item. **Add page to bulk** queues eligible search results with the slot’s current enchants. Check for incompatible weapon enchants.
4. Include alternatives you own, can farm or would need from another raid. Check each source label. Drop sources are approximate and unknown sources default to raid. Source means how you can obtain the entire item and enchant combination.
5. Start with three swaps and 20 runs. In Exact mode every candidate is tested alone and with all selected alternatives up to that depth, with one choice per slot and the same sequence of seeds. Increase runs for close results. Maximums are 32 candidates, eight simultaneous changes, 100 runs per build and 10,000 simulations including the baseline. For large searches see [screening and availability](audits/Forever-Mage-upgrades.md).
6. **Compare to equipped** leaves your build intact. Check the direct gain, set losses, easiest positive combination and highest sampled DPS with the item. **Equip this combination** replaces the specified slots after validation. Save the new build separately if you want to keep both.

The planner treats each candidate as the drop you just received. Its recommendation depends on what else you need. A combination must beat the current gear and the best legal subset of its supporting changes without that drop. Hold means no positive contribution in this search. A different enchant, untested item or deeper search could change that. A two-handed swap clears an existing off-hand. To replace a staff with a one-handed weapon and off-hand, queue both.

The live Sorcerer’s set has its last modeled DPS threshold at six pieces. Starting from eight, you can replace two without losing the 23 spell power. Going from six to five sacrifices it. Going from four to three loses the mana proc. Verify the set ID because older versions have different thresholds.

## Interpret results

**Simulate** produces a report. The Mage charts show a representative run. Enable timeline capture for mana after individual events, cooldown starts and spell outcomes. Interpolated lines omit continuous regeneration details. Interrupted starts count. Stat scaling reruns the build with one stat increment at a time. The duration chart retimes scripted phases and adds proportionally. Real cooldowns, item schedules and rotation thresholds retain their times. Damage by target requires timeline capture. The comparison and scaling errors describe seed variability only. Testing many combinations increases the chance of a lucky result. Confirm a close upgrade with a fresh seed and more iterations.

See [gear and conditions](audits/Forever-Mage-gear-conditions.md), [catalog](audits/forever-mage-catalog.md), [encounter assumptions](audits/Forever-mage-raid-benchmarks.md) and [consumables](audits/Forever-Mage-consumables.md) for sources and gaps.

## Reproduce checks

Run `dotnet test -c Release`, `node tools/solo-dps-raids.test.cjs` and `node tools/solo-dps-ui-contract.test.cjs`. With the API running, Python Playwright and Chromium installed, run `python tools/test_forever_mage_workflow.py http://localhost:5080` to exercise all three specializations, the set shortcut, an Onyxia fight, both scaling tools and a multi-slot enchant comparison.

## Custom fights and openers

Under **Encounter**, pick **Custom / clear script** and **Replace script at current duration** to clear a template. Set the duration, target health, enemy type, biome and optional equipment flags. Enable scripted boss health for health milestones and timed add waves. Save or export the build to retain the fight. Replacing the script clears old add windows and resets enemy type.

**Talents → WoWSims Forever talents** offers eight starting builds across three specializations, pinned to [WoWSims Forever 91da52d](https://github.com/wowsims/forever/blob/91da52dadbb1f20782331d737e4e748df5d854c1/ui/specs/mage/dps/presets.ts). Apply replaces talents and custom priority, retains gear and consumes, and uses the local adaptive rotation with selected cooldowns. See [adaptive priorities and reaction time](audits/Forever-Mage-rotation.md) for modeled conditions. Configure timed preparation buffs and one opening spell under **Encounter → Mage opening & armor**. Under **Encounter → Boss distance and input timing**, use [combat log medians](audits/Forever-Mage-logs.md), enter a distance in yards, or choose instant impact to reproduce the previous timing. The results show the delay for each projectile that dealt damage.

## Check timing and resource use

Enter **Distance from boss** (0–60 yards) to switch to distance-based flight. This uses one fixed distance for all targets. It does not restrict cast range or simulate movement. **Input delay** (0–1,000 ms) controls the next action after the cast or global cooldown. The solo page defaults to zero. Older direct HTTP requests without an explicit `inputLatencyMs` retain the 80 ms default. Explicit delays override either default. Adaptive proc recognition is a separate setting.

In **Rotation**, put a cooldown above a filler. Under **Conditions**, select **Elapsed seconds** and **≥**, set the earliest use and apply the custom order. The engine takes the first eligible action each time it can act. A cooldown becomes eligible again after its actual activation plus its cooldown. Exact equality can miss the action while casting. Select **Use automatic rotation** to restore talent-aware decisions.

In **Buffs & Consumables**, stock a mana gem, potion or rune. Leave the timing field blank for automatic use or enter earliest times separated by commas. Both modes require enough space for the maximum roll, including potion bonuses. Review the [mana item rules](audits/Forever-Mage-consumables.md) and enable the timeline for actual activations.

Run `python tools/test_mage_timing.py http://localhost:5080` for two 210-second browser runs and replay checks on both HTTP routes. The [timing baseline](audits/Forever-Mage-rotation.md) records the reference configuration.

## Compare logs

**Rotation → Analyze a Mage cast log** reads JSON locally. Use complete cast events for one fight, a Warcraft Logs v2 report events response, or a collection like the synthetic example below. Times are milliseconds on the same clock as the pull. The importer ignores cast starts and damage ticks. It separates sources, groups by fight when present, and uses the first cast as the time origin if startTime is absent.

```json
{"parses":[{"label":"Example only","rankPercent":99.2,"sourceID":5,"startTime":1000,
 "events":[{"type":"cast","timestamp":1000,"sourceID":5,"abilityGameID":18809},
           {"type":"cast","timestamp":2500,"sourceID":5,"abilityGameID":10199}]}]}
```

Only supply rankPercent from a matching player, fight, specialization and ranking bracket. A rank is ignored if multiple player/fight groups remain. The 99th percentile filter uses supplied ranks. It does not fetch leaderboards or calculate a parse rank from the simulation's DPS distribution.

Run with timeline capture to compare an exported player's cast counts to the most recent Mage simulation. Compare similar durations and target counts. The optional draft uses the first observed occurrence of each recognized ability. Review filler placement, required talents and cooldowns before applying it. Repeated sequences and conditional decisions cannot be recovered from first use alone.

### Optional public report export

The standalone Python helper expects a Warcraft Logs API client for public data. Run `python tools/export_wcl_casts.py --check` from the repository root in a local terminal. Both prompts hide your input. The helper checks OAuth and the public API without saving credentials. For automation, it also accepts WCL_CLIENT_ID and WCL_CLIENT_SECRET from the process environment. Keep credentials out of the browser, shared builds and source control. Run `python tools/export_wcl_casts.py REPORT_CODE FIGHT_ID SOURCE_ID > casts.json` with the 16-character report code, fight number and player's report actor ID. This fetches the fight's cast pages, without adding a rank. Use the JSON importer above. Public OAuth and report export verified on December 16, 2026.

For automatic ranked import use `python tools/forever_wcl.py 251084 3337 3486 3342 > casts.json`. See the [35-player-fight study](audits/Forever-Mage-logs.md) for sampling, observed cooldowns, equipment and encounter timings. **Replace script at … WCL median** uses the top Mage sample for that encounter.

The [ability audit](audits/Forever-all-class-abilities.md) and [talent audit](audits/Forever-all-class-talents.md) cover all nine classes and identify unresolved December balance changes.
