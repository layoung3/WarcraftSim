# Adaptive Mage rotation

The [WoWSims Forever priority lists](https://github.com/wowsims/forever/tree/91da52dadbb1f20782331d737e4e748df5d854c1/ui/specs/mage/dps/apls) document simulator decisions. Their ordering is a reference for the following local choices. Rankings and in-game performance have to be tested independently.

* **Arcane** follows the Wrath → Fire Blast → Arcane Blast order from `arcane.apl.json` after reactive Missiles. When Wrath is learned, Presence of Mind waits for Wrath to be ready and affordable, including after a precast. Other enabled actions can still intervene. The existing user stack ceiling and lower thresholds on long fights remain in effect. An unaffordable Arcane Blast now permits the cheaper filler if available.
* **Fire** uses `deepFire.apl.json` for Pyroblast and Fire Blast ahead of Scorch, then Arcane Blast buff maintenance and Missile Barrage before Fireball. Learned Arcane Blast is refreshed when missing or when the remaining buff is shorter than its cast. The local stack timer runs for 18 seconds from the first application. When maintaining Improved Scorch, Combustion waits for five actual stacks.
* **Frostfire Bolt** follows the Scorch-first opener in `ffb.apl.json` when Improved Scorch is enabled. The local six-second refresh allowance and existing Fingers of Frost handling remain. Fire Blast does not check for two Fingers charges.
* **Frost** retains its existing Cold Snap and Ice Lance policy. Frostbolt travels after launch. The queued Lance interaction in `frost.apl.json` remains provisional.

In **Rotation**, set **Adaptive proc reaction (ms)** to an integer from 0 through 2000. This is a user assumption. The default 0 retains immediate recognition. Newly gained Missile Barrage, Fingers of Frost and Heating Up thresholds become visible to adaptive decisions after this delay. The effects themselves are immediate. A decision during the delay can start another cast, which may consume a charge. The simulator does not stop to wait out the delay. Replenishing an already visible charge does not hide it. Legacy and explicit custom priorities bypass the delay.

This is partial alignment. Cast queueing, movement, distinct Arcane Fire mana curves and specialized Evocation cancel conditions remain outside these rules. The selected Evocation threshold is preserved.

## Fingers of Frost and channels

[EV-0029](https://github.com/wowsims/forever/blob/30719d894e2140f8041bc0dbc976c8dfafbecade/docs/evidence/EV-0029-fingers-of-frost-blizzard-tick-crit.md) found 6.6% Blizzard tick crits without charges and 6.7% when charges were present at cast. [EV-0030](https://github.com/wowsims/forever/blob/30719d894e2140f8041bc0dbc976c8dfafbecade/docs/evidence/EV-0030-fingers-of-frost-blizzard-spends-no-charge.md) reports seven charged Blizzard casts without charge consumption. WarcraftSim keeps charges through Blizzard and excludes its ticks from Fingers-based Shatter. Improved Blizzard ticks can still grant charges.

Arcane Missiles checks Shatter separately for each missile. A landed missile spends one charge and a miss keeps it. This follows the upstream author's observations without published counts. Neither source records the game build. Per-missile delays are estimated and spell batching remains unverified.

## Browser timing baseline

The Arcane 35/13/3 preset uses the solo page's estimated level-60 Gnome baseline, empty gear, a 210-second fight, no pre-cast, 18 yards, 125 ms input delay and one Major Mana Potion. The test checks the full ordered timeline against replays through the shared and direct Mage APIs, replacing only generated GUIDs with stable identifiers.

| Setting | Manual priority | Automatic priority |
|---|---|---|
| First action | Fireball | Mage Armor |
| Arcane Power | Held until ≥ 5 s, used at 6.25 and 186.792 s | 1.625 and 181.625 s |
| Major Mana Potion | Requested at 35 s, used at 48.75 s | 45% threshold, used at 11.375 s |
| Timeline events | 215 | 212 |

The manual priority is Arcane Power followed by Fireball. Five Accelerant ranks make Fireball a three-second cast. It starts at 0 and 3.125 seconds, then Arcane Power takes the next input at 6.25 seconds. Fireball resumes at 6.375 seconds. Each projectile takes 18 / 24 = 0.75 seconds in flight, independent of that input delay.

The geared workflow separately exercises three 51-point builds with eight set pieces and a 120-second Onyxia script. The Arcane build includes unmodeled Arcane Geometry and Improved Counterspell. The Frost build includes unmodeled Arctic Reach and Wand Specialization. The Fire build passes all selected ranks through to the engine. Reproducibility checks establish consistent execution for these inputs. They cannot establish live DPS accuracy or complete talent coverage.
