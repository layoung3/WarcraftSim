# Bulk upgrades

**Exact** simulates every distinct-slot combination to the selected depth with the same sequence of seeds as the equipped gear. One choice is a complete slot including both enchants. Queue multiple variants for a slot to compare them. The queue supports 32 choices and up to eight swaps, enough to replace a complete Sorcerer's set. Both search modes cap the total at 10,000 simulations.

**Screen large queues** trades coverage for more runs on promising builds. For example, ten choices in ten distinct slots at eight swaps give 1,013 builds including equipped gear. At 20 runs each an exact search would cost 20,260 simulations. Screening tries the 1,002 multi-slot combinations on one additional shared seed, leaving room for 449 fully tested builds including the baseline.

1. All single swaps and the equipped build get the full requested runs.
2. Multi-slot combinations are ranked by single-run DPS. A finalist is admitted only if it and every subset can be tested within the remaining budget. This keeps the comparison against the best subset without each item meaningful even when removing a set piece costs DPS. Illegal swaps do not eliminate larger combinations.
3. Finalists are tested with the original seeds. The screening seed is excluded from final DPS and uncertainty. The estimator conservatively reserves enough room to retest one maximum-depth combination and its subsets. Reduce swaps, choices or runs if even this would exceed the budget.

The availability summary compares the strongest tested build using only bag items, then with farmable gear available, then with raid gear available as well. Mark a new drop as **In bags / enchant** to include it in the first row. A tie with equipped gear retains your build. The cards below instead consider each item as if you already had it.

A lucky screening run can displace a real upgrade. Screening may overlook cheaper alternatives, and an invalid result means no legal build was found among the finalists for that item. For close decisions, narrow the queue to the competing pieces, include cheaper alternatives and run Exact with more seeds. Reported errors describe simulation variation, excluding model uncertainty and selection bias. Acquisition labels are suggestions and must be checked against your inventory.
