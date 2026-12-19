# WoW Forever raid performance

[Live report](https://layoung3.github.io/WarcraftSim/) · [Study branch](https://github.com/layoung3/WarcraftSim/tree/raid-performance)

## Handoff for a separate Codex conversation

> Work only on the layoung3/WarcraftSim branch raid-performance. Read README.md. Refresh the 95+ Warcraft Logs study for all 22 Hyjal and Barrow Deeps bosses through the current UTC time. Preserve the December 10 start and December 17 split, report coverage gaps and Bandalar Arcane counts, and verify the filtered CSV against the data. Keep the simulator independent. Publish only the checked index.html to gh-pages.

The study branch has its own source and data snapshot. Open it as the starting branch for the next task. The historical simulator copy is frozen. Never merge this branch into the simulator. The published branch contains only the site and .nojekyll.

## Scope and interpretation

* Kills must start at or after 2026-12-10 00:00 UTC and finish before December 17 00:00 UTC, or start at or after December 17 04:00 UTC and finish before the snapshot end. Midnight on December 10 approximates the first patch day. The precise time is unknown. The Wild King HP dropped about 40% between 01:47 and 02:48 UTC on December 17 in US reports. The page links the evidence and offers a stricter 10:00 UTC cutoff.
* Count DPS-role parses with a Warcraft Logs report rankPercent from 95 through 100. Each boss and group uses one best DPS per character per window. Distinguish raw parses, characters, fights, and reports. Percentiles can change after collection.
* The old site showed eight Arcane parses on Bandalar from six reports. Only five fights overlapped a cached Arcane leaderboard page containing 96 entries across 94 in-window fights. bandalar.json contains those public fight references. Leaderboard position does not prove a 95+ parse. Check the individual report rankings. Targeted collection creates selection bias, so use the Mage exclusion filter.
* Public report listings and leaderboards can omit reports. This is a partial sample. Do not infer a population count from a completed page scan. Distinct character IDs are replaced with local numbers that may change between builds. Count each character in each report fight once, regardless of how close other fights start. A known duplicate upload is excluded. Additional uploads of the same kill can inflate parse counts. The paired comparison uses the median individual percentage change in best DPS for characters in both windows on the same boss and group. It requires at least three matched characters and describes a selected subset. The public snapshot retains report links.
* Use the daily coverage panel under a boss to see which dates contribute. Empty days indicate missing observations. The UTC snapshot end is a filter boundary. It does not guarantee that all eligible reports have been indexed.

## Refresh

Python 3.11+ and WCL_CLIENT_ID and WCL_CLIENT_SECRET are needed for online collection. Use environment secrets. The private cache contains player identities. Keep it outside the checkout and reuse it between runs. A new environment can rehydrate it from public report references and the zone index at additional API cost.

```sh
python3 collect.py ../raid-private --audit --fetch --wait
python3 periods.py ../raid-private/combined.json --check
python3 periods.py --check
```

The combined command checks the fixed Arcane Bandalar leads and prints the distribution of Arcane DPS percentiles for all players in those fights. Run with --audit alone for this step. The --fetch stage discovers public reports by zone in UTC day slices, then recovers additional fights from the published snapshot. If a fresh cache is missing old fights, the build refuses to replace the snapshot. Continue with --fetch. Use --wait to honor quota resets automatically. Without it, exit status 2 indicates a pause. Resume using the same directory. Use --end with a fixed epoch millisecond value to keep the same exclusive cutoff across restarts. To include late uploads from older days, move the relevant zone-*.json listing files out of the cache before refreshing. Remove stale report files from the cache only if refetching those rankings is intended. Run collect.py with only the cache path to rebuild offline. Always review the collection log for unranked or inaccessible reports.

Install Python Playwright and Chromium for --check. This verifies all spec and class CSV cells, daily Arcane counts, controls, and narrow screens. Check counts against the previous release. Commit the study files to raid-performance, then copy only index.html to a clean gh-pages worktree, commit and push normally. Verify the latest Pages build matches the pushed commit. Never publish credentials or caches.

## Broad discovery and interim publication

Use `--fetch --pages 1 --wait` to include a page of fight rankings for every boss, independent of class. Increase the depth up to the API limit of 20. Use the same `--end` when resuming a scan. Cached leaderboard pages are private. Fast kills are overrepresented, and additional pages or later uploads may change the results. Full report downloads include every available ranking and are filtered locally. Recovery of older class-selected references requests just the original fights unless the same report was also discovered independently.

During quota pauses, run `python3 collect.py ../raid-private --interim --end EPOCH_MS` before the checked build. Interim pages show only rechecked data. The previous anonymous baseline remains embedded for recovery until every earlier fight has been checked. The CSV and daily chart use only the current snapshot. Each table has sortable columns with a period selector and one active direction arrow. Sorting never changes which rows are exported.

The December 18 audit found 99 qualifying Arcane parses in 94 distinct Bandalar fights, including one at 95, two at 97, 15 at 98 and 81 at 99. All 94 fights had at least one qualifying Arcane character. These results count all Arcane characters in the referenced fights. The saved references lack player identifiers for matching the 96 original leaderboard rows one to one.

For broader discovery run `python3 collect.py ../raid-private --fetch --pages 1 --spec-boards --wait --end EPOCH_MS` with the same end as the other scans. The first page for each of 22 bosses and 20 DPS specializations supplies report leads. Reports covering several leaderboards are processed first among the additional leads. Neither leaderboard rank nor inclusion on a page qualifies a parse. Download the report rankings to check percentiles. Some reports may be unavailable. These 440 lists cover a subset of the population and can favor high DPS, even when every spec is represented.

## Continuous collection

Partial clears count. The collector checks each individual kill, even a single boss in an otherwise unsuccessful raid. Neither the number of bosses killed nor their order determines eligibility.

Run `python3 -u refresh.py ../raid-private --end EPOCH_MS --publisher /absolute/path/to/local-publisher` with one fixed cutoff for a collection cycle. Restart with the same arguments after interruption. Run only one collector per cache. The local publisher must be an executable that accepts the cutoff in milliseconds, builds the interim snapshot, runs both checked builds, pushes the study and publishes only index.html to gh-pages. The worker invokes it on a changed cache at quota pauses and at completion. A failed publisher stops the worker without marking that pass published.

This worker scans all 440 boss and DPS spec combinations in successive pages, plus boss fight rankings and the zone index. It requests up to 32 new spec pages per pass to leave quota for report verification. It retains prior spec leads and requests full reports, including those previously selected only through class searches. It follows pagination until the list ends or the 20-page cap is reached. The private progress file records completion of the accessible queue. Unavailable reports are retried twice and recorded privately. Listings can omit reports, and page order can change during collection. No scan establishes a population total.

## December 10–15 coverage

For a temporary focus on the first six UTC days, add `--early-passes 4` once to the continuous collection command. Restart without that option to preserve the remaining pass count. Only changed, published passes count. The collector rotates across all six days and checks public guild and zone listings first. It retains the usual queue, including older references to individual fights. Overlapping reports can start on December 9. Only actual fight times determine each parse’s window.

The guild sample uses a fixed list from previously downloaded raid reports. It can uncover slower kills and partial clears missed by the leaderboards, but it favors guilds already represented. After the temporary priority ends, the normal queue resumes and up to eight additional guild listing pages are checked per pass until that list is exhausted. Guild IDs and report discovery files remain in the private cache.
