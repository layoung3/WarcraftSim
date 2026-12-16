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
