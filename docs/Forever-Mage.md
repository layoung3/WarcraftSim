# Forever Mage planner

With .NET 10, run `dotnet run --project WarcraftSim.Api --no-launch-profile --urls http://localhost:5080` at the repository root. Open [Solo DPS](http://localhost:5080/solo-dps.html).

## Compare a new drop with Sorcerer’s Regalia

1. Select your Mage spec and race. Choose **Use historical baseline** if there is no verified level-60 record. This uses provisional base stats. Confirm your talent ranks, rotation, buffs, consumable inventory and encounter.
2. In **Equipment → Bulk upgrades**, fill empty slots with Sorcerer’s Regalia. Equip the rest of your gear and adjust enchants, including temporary oils in **Buffs & Consumables**. Save your build. The comparison queue is separate from saved gear and lasts for this page session.
3. Click the slot for your new drop. Search by name or ID. **Add to bulk** queues the specific selection. Use the Enchants tab to add a different version, including variants of your current item. **Add page to bulk** queues eligible search results with the slot’s current enchants. Check for incompatible weapon enchants.
4. Include alternatives you own, can farm or would need from another raid. Check each source label. Drop sources are approximate and unknown sources default to raid. Source means how you can obtain the entire item and enchant combination.
5. Start with three swaps and 20 runs. Every candidate is tested alone and with all selected alternatives up to that depth, with one choice per slot and the same sequence of seeds. Increase runs for close results. Maximums are 32 candidates, six simultaneous changes, 100 runs per build and 10,000 simulations including the baseline.
6. **Compare to equipped** leaves your build intact. Check the direct gain, set losses, easiest positive combination and highest sampled DPS with the item. **Equip this combination** replaces the specified slots after validation. Save the new build separately if you want to keep both.

The planner treats each candidate as the drop you just received. Its recommendation depends on what else you need. A combination must beat the current gear and the best legal subset of its supporting changes without that drop. Hold means no positive contribution in this search. A different enchant, untested item or deeper search could change that. A two-handed swap clears an existing off-hand. To replace a staff with a one-handed weapon and off-hand, queue both.

The live Sorcerer’s set has its last modeled DPS threshold at six pieces. Starting from eight, you can replace two without losing the 23 spell power. Going from six to five sacrifices it. Going from four to three loses the mana proc. Verify the set ID because older versions have different thresholds.

## Interpret results

**Simulate** produces a report. The Mage charts show a representative run. Stat scaling reruns the build with one stat increment at a time. The duration chart retimes scripted phases and adds proportionally. Real cooldowns, item schedules and rotation thresholds retain their times. Damage by target requires timeline capture. The comparison and scaling errors describe seed variability only. Testing many combinations increases the chance of a lucky result. Confirm a close upgrade with a fresh seed and more iterations.

See [gear and conditions](audits/Forever-Mage-gear-conditions.md), [catalog](audits/forever-mage-catalog.md), [encounter assumptions](audits/Forever-mage-raid-benchmarks.md) and [consumables](audits/Forever-Mage-consumables.md) for sources and gaps.

## Reproduce checks

Run `dotnet test -c Release`, `node tools/solo-dps-raids.test.cjs` and `node tools/solo-dps-ui-contract.test.cjs`. With the API running, Python Playwright and Chromium installed, run `python tools/test_forever_mage_workflow.py http://localhost:5080` to exercise all three specializations, the set shortcut, an Onyxia fight, both scaling tools and a multi-slot enchant comparison.

## Custom fights and openers

Under **Encounter**, pick **Custom / clear script** and **Replace script at current duration** to clear a template. Set the duration, target health, enemy type, biome and optional equipment flags. Enable scripted boss health for health milestones and timed add waves. Save or export the build to retain the fight. Replacing the script clears old add windows and resets enemy type.

**Talents → WoWSims Forever talents** offers eight starting builds across three specializations, pinned to [WoWSims Forever 91da52d](https://github.com/wowsims/forever/blob/91da52dadbb1f20782331d737e4e748df5d854c1/ui/specs/mage/dps/presets.ts). Apply replaces talents and custom priority, retains gear and consumes, and uses the local adaptive rotation with selected cooldowns. Exact WoWSims priority conditions, reaction delay, projectile flight and sequences of pre-pull actions are outside this implementation. Change or disable the single opening cast under **Encounter → Mage opening & armor**.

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

The standalone Python helper expects a Warcraft Logs API client for public data. Run `python tools/export_wcl_casts.py --check` from the repository root in a local terminal. Both prompts hide your input. The helper checks OAuth and the public API without saving credentials. For automation, it also accepts WCL_CLIENT_ID and WCL_CLIENT_SECRET from the process environment. Keep credentials out of the browser, shared builds and source control. Run `python tools/export_wcl_casts.py REPORT_CODE FIGHT_ID SOURCE_ID > casts.json` with the 16-character report code, fight number and player's report actor ID. This fetches the fight's cast pages, without adding a rank. Use the JSON importer above. Live service access is unverified. Offline tests cover page traversal and event filtering with mock results.
