"""Offline 95+ Chillhowl probes for three melee hybrids. No WCL requests or player names."""
import argparse
from collections import Counter, defaultdict
from datetime import datetime, timezone
import json
from pathlib import Path
import re
from statistics import mean, stdev
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "patchwerk"))
from paired import api, SEED
import enh_raid
import feral_raid
import ret_raid
import retribution


SPECS = {
    "Feral": ("druid", "feral-druid", {**feral_raid.SPELLS, 1: "feral-auto"}),
    "Enhancement": ("shaman", "enhancement-shaman",
                    {**enh_raid.NAMES, 27655: "flame-lash", 15851: "dragonbreath-chili",
                     350026: "shadow-oil", 26363: "lightning-shield", 1238640: "ghost-wolf", 1: "main-hand-auto", 408428: "fire-nova", 10581: "magma-totem"}),
    "Retribution": ("paladin", "retribution-paladin",
                    {**ret_raid.NAMES, 1: "main-hand-auto", 20966: "judgement-command"}),
}
CUTOFF = datetime(2026, 12, 15, tzinfo=timezone.utc).timestamp() * 1000


def validate(d, spec):
    f, p, i = d["fight"], d["player"], d["info"]
    actor = next(a for a in d["actors"] if a["id"] == d["sourceID"])
    if (not f["kill"] or f["name"] != "Chillhowl" or p["spec"] != spec or
            not 95 <= p["rankPercent"] <= 100 or actor["name"] != p["name"] or
            i["sourceID"] != d["sourceID"] or i["fight"] != f["id"] or
            d["reportStart"] + f["endTime"] >= CUTOFF):
        raise ValueError("Expected a matched 95+ pre-nerf Chillhowl kill")
    return (f["endTime"] - f["startTime"]) / 1000


def allocation(cls, info, root):
    trees = json.loads((root / f"ui/sim/talents/trees/{cls}.json").read_text())
    definitions = {t["definitionId"]: (tree, t)
                   for tree, group in enumerate(trees) for t in group["talents"]}
    # Inferred ID blocks for the frozen Forever talent trees. Reject unknown IDs or point counts.
    special = {113563: 145859, 110882: 142634, 113630: 145961, 113629: 145960}
    ranks, totals = {}, [0, 0, 0]
    for row in info["talentTree"]:
        node = row["nodeID"]
        offset = 29461 if cls != "paladin" else 29530 if node >= 105692 else 29525 if node >= 105627 else 29495
        tree, talent = definitions[special.get(node, node + offset)]
        key = re.sub("([A-Z])", r"-\1", talent["fieldName"]).lower().replace("twohanded", "two-handed")
        if key in ranks or not 0 < row["rank"] <= talent["maxPoints"]:
            raise ValueError(f"Invalid talent {key}")
        ranks[key] = row["rank"]
        totals[tree] += row["rank"]
    if sum(totals) != 51:
        raise ValueError("Incomplete talent snapshot")
    return ranks, totals


def budget(d, db, seconds):
    info, source = d["info"], d["sourceID"]
    names = {a["gameID"]: a["name"] for a in d["abilities"]}
    events = d["events"]
    # Damage records show the TARGET's attack power. Use only owner resource snapshots.
    owner = [x for x in events if x.get("sourceID") == source and x.get("resourceActor") == 1
             and x.get("classResources")]
    armor = [e["armor"] for e in events if e["type"] == "damage" and e.get("sourceID") == source
             and e.get("resourceActor") == 2 and e.get("armor") and e["abilityGameID"] == 1]
    gains = Counter()
    for e in events:
        if (e["type"] == "resourcechange" and e.get("targetID") == source and
                e["resourceChangeType"] == 0 and names[e["abilityGameID"]] != "Sanctified Judgement"):
            gains[names[e["abilityGameID"]]] += e["resourceChange"]
    items = {a["id"]: a for a in db["items"]}
    enchants = {a["effectId"]: a for a in db["enchants"]}
    hit, missing = 0, []
    for slot, item in enumerate(info["gear"]):
        if slot in (3, 18) or not item["id"]:
            continue
        opt = items.get(item["id"], {}).get("scalingOptions", {}).get("0", {})
        if opt.get("ilvl") != item["itemLevel"]:
            missing.append(item["id"])
        hit += opt.get("stats", {}).get("17", 0)
        if enchant := item.get("permanentEnchant"):
            if enchant not in enchants:
                missing.append(f"ench-{enchant}")
            stats = enchants.get(enchant, {}).get("stats", [])
            if len(stats) > 17:
                hit += stats[17]
    weapon = items[info["gear"][15]["id"]]
    opt = weapon["scalingOptions"]["0"]
    result = dict(attackPower=mean(e["attackPower"] for e in owner),
                spellPower=mean(e["spellPower"] for e in owner),
                maximumMana=max(r["max"] for e in owner for r in e["classResources"] if r["type"] == 0),
                armor=mean(armor), externalMana=gains, mp5=sum(gains.values()) * 5 / seconds,
                hit=hit, missing=missing, weapon=weapon["name"], speed=weapon["weaponSpeed"],
                low=opt["weaponDamageMin"], high=opt["weaponDamageMax"])
    if d["player"]["spec"] == "Retribution":
        retribution.weapon_range(d, db, result)
    return result


def enhancement_mana_ledger(owner, events, elapsed, gains, mp5, spirit_rate, focus):
    """Integrate the logged cast schedule separately from the automatic rotation."""
    start, stop = elapsed(owner[0]), elapsed(owner[-1])
    paid = Counter()
    actions = []
    for e in events:
        at = elapsed(e)
        if not start <= at <= stop:
            continue
        if e.get("abilityGameID") == 1238931 and e["type"] in ("applybuff", "removebuff"):
            actions.append((at, "regen", e["type"] == "applybuff"))
        if e["type"] != "cast" or e.get("resourceActor") != 1:
            continue
        cost = e["classResources"][0].get("cost", 0)
        if focus and e["abilityGameID"] in (10414, 10448):
            cost *= .55
        if cost:
            paid[e["abilityGameID"]] += cost
            actions.append((at, "payment", cost))
            if at + 5 < stop:
                actions.append((at + 5, "expiry", 0))
    actions += [(x["atSeconds"], "return", x["amount"]) for x in gains if x["atSeconds"] <= stop]
    mana = owner[0]["classResources"][0]["amount"]
    previous, expires, stormstrike = start, start, False
    for at, kind, value in sorted(actions + [(stop, "end", 0)]):
        fraction = 1 if previous >= expires else .5 if stormstrike else 0
        mana += (at - previous) * (mp5 / 5 + spirit_rate * fraction)
        if kind == "regen":
            stormstrike = value
        elif kind == "payment":
            mana -= value
            expires = at + 5
        elif kind == "return":
            mana += value
        mana = min(mana, owner[0]["classResources"][0]["max"])
        previous = at
    return dict(atSeconds=stop, spend=round(sum(paid.values()), 2), projectedMana=round(mana, 2),
                observedMana=owner[-1]["classResources"][0]["amount"])


def profile(base, spec, d, seconds, b, ranks, totals, *, ret_strength=True, ret_timed=False):
    route = "/api/sim/" + SPECS[spec][1]
    body = api(base, route + "/defaults?raid=true")
    info = d["info"]
    intellect, agi, crit = info["intellect"], info["agility"], info["critMelee"]
    args = dict(captureTimeline=True, durationSeconds=seconds, targetArmor=b["armor"])
    weapon = dict(weaponMinDamage=b["low"], weaponMaxDamage=b["high"], weaponSpeedSeconds=b["speed"])
    path = route + "/run"
    windfury = any(e.get("sourceID") == d["sourceID"] and e["type"] == "damage" and
                   e["abilityGameID"] == 10610 for e in d["events"])
    if spec != "Retribution":
        body["raidWindfuryTotem"] = windfury
    if d["info"]["gear"][15]["id"] == 9449:
        uses = [e for e in d["events"] if e["type"] == "applybuff" and e["abilityGameID"] == 13494
                and e["targetID"] == d["sourceID"]]
        if len(uses) != 1:
            raise ValueError("Expected one observed Manual Crowd Pummeler activation")
        body["manualCrowdPummelerAtSeconds"] = (uses[0]["timestamp"] - d["fight"]["startTime"]) / 1000
    encounter = body
    if spec == "Feral":
        body.update(**args, raidWeaponMin=b["low"], raidWeaponMax=b["high"], raidWeaponSpeedSeconds=b["speed"],
                    raidMp5=b["mp5"], raidCasterAttackPower=b["attackPower"] - agi - 90,
                    raidSpellHitPercent=min(99, 83 + b["hit"] / 10))
        body["targetArmor"] += 505  # Cat applies Faerie Fire itself.
        body["talents"]["ranks"] = ranks
        body["tuning"].update(baseStrength=info["strength"] / 1.1, baseIntellect=intellect / 1.1,
                              meleeCritPercent=1.35 + (agi - 75) / 20 + crit / 14,
                              meleeHitPercent=min(93.5, 84.5 + b["hit"] / 10),
                              weaponDps=(b["low"] + b["high"]) / 2 / b["speed"])
    elif spec == "Enhancement":
        own = [e for e in d["events"] if e.get("sourceID") == d["sourceID"]]
        def elapsed(e):
            return (e["timestamp"] - d["fight"]["startTime"]) / 1000

        times = lambda spell, kind: [elapsed(e) for e in own if e["type"] == kind and e["abilityGameID"] == spell]
        # The post-Pummeler stun (23454) belongs to The Unstoppable Force.
        swap, = times(13494, "removebuff")
        if not times(23454, "damage") or min(times(23454, "damage")) <= swap:
            raise ValueError("Missing weapon swap evidence")
        powers = [(elapsed(e), e["attackPower"]) for e in own if e.get("resourceActor") == 1 and e.get("classResources")]
        b["attackPower"] = mean(ap for t, ap in powers if t < swap)
        delta = mean(ap for t, ap in powers if t >= swap) - b["attackPower"]
        ids = {i["id"] for i in info["gear"]}
        swings = times(1, "damage")
        starts = [0] + times(1238640, "applybuff")
        movement = [dict(startSeconds=start, castResumeSeconds=end, meleeResumeSeconds=next(t for t in swings if t >= end),
                         ghostWolf=start > 0) for start, end in zip(starts, times(1238640, "removebuff"), strict=True)]
        owner = [e for e in own if e.get("resourceActor") == 1 and e.get("classResources")]
        b["lastObservedMana"] = owner[-1]["classResources"][0]["amount"]
        names = {a["gameID"]: a["name"] for a in d["abilities"]}
        gains = [dict(atSeconds=elapsed(e), amount=e["resourceChange"],
                      source=names[e["abilityGameID"]].lower().replace(" ", "-"))
                 for e in d["events"] if e["type"] == "resourcechange" and e.get("targetID") == d["sourceID"]
                 and e["resourceChangeType"] == 0 and e["timestamp"] > owner[0]["timestamp"]]
        # Measure standing MP5 independently of final mana. During short Ghost Wolf the
        # five-second rule stays active with Improved Stormstrike and no intervening casts.
        spirit_rate = min(info["spirit"], 50) / 4 + max(info["spirit"] - 50, 0) / 8
        casts = [e for e in owner if e["type"] == "cast"]
        wolf, follow = next((x, y) for x, y in zip(casts, casts[1:])
                            if x["abilityGameID"] == 1238640 and 2 < elapsed(y) - elapsed(x) < 5)
        returned = sum(g["amount"] for g in gains if elapsed(wolf) < g["atSeconds"] <= elapsed(follow))
        start = wolf["classResources"][0]
        natural = follow["classResources"][0]["amount"] - start["amount"] + start["cost"] - returned
        b["mp5"] = round((natural / (elapsed(follow) - elapsed(wolf)) - .5 * spirit_rate) * 5)
        b["manaLedger"] = enhancement_mana_ledger(owner, own, elapsed, gains, b["mp5"], spirit_rate,
                                                  ranks.get("shamanistic-focus", 0))
        armor = [(elapsed(e), e["armor"]) for e in own if e["type"] == "damage" and e.get("resourceActor") == 2
                 and e.get("armor") and e["abilityGameID"] == 1]
        args["targetArmor"] = b["armor"] = armor[0][1]
        changes = [dict(atSeconds=t, armor=amount) for (_, prev), (t, amount) in zip(armor, armor[1:]) if amount != prev]
        # A melee swing can land at >5 yd center-to-center range on this boss.
        # Pair casts and impacts in order and use the median observed flight time.
        flights = sorted(round(end - start, 3) for start, end in
                         zip(times(15208, "cast"), times(15208, "damage"), strict=True))
        if not flights or not 0 < flights[0] <= flights[-1] <= 2:
            raise ValueError("Unpaired or invalid Lightning Bolt flights")
        body["raidEvents"] = dict(startingMana=owner[0]["classResources"][0]["amount"],
                                  boltTravelSeconds=mean((flights[(len(flights)-1)//2], flights[len(flights)//2])),
                                  targetArmorChanges=changes,
                                  manaReturns=gains, furiousStormAtSeconds=times(27775, "applybuff"),
                                  prepullShieldDischargesAtSeconds=times(26363, "damage"),
                                  shadowOil=info["gear"][15].get("temporaryEnchant") == 25,
                                  movement=movement, totemOfRage=22395 in ids, heartOfWyrmthalak=22321 in ids,
                                  dragonbreathChili=bool(times(15851, "damage")),
                                  blackhandsBreadthAtSeconds=times(1318944, "cast")[0],
                                  weaponSwap=dict(atSeconds=swap, speedSeconds=3.6, minimum=152, maximum=255,
                                                  attackPowerDelta=delta, critDeltaPercent=28/14))
        b["raidEvents"] = body["raidEvents"]
        body["externalModifiers"] = {"targetDebuffs": ["curse-of-elements"]}
        body.update(**args, **weapon, useManualCombatAssumptions=True, baseMeleeHitPercent=min(100, 91 + b["hit"] / 10),
                    baseSpellHitPercent=min(99, 83 + b["hit"] / 10),
                    criticalChancePercent=1.7 + agi * .0508 + crit / 14 - 4.8)
        body["talents"] = dict(ranks=ranks, elementalPointsSpent=totals[0],
                               enhancementPointsSpent=totals[1], restorationPointsSpent=totals[2])
        body["tuning"].update(spellCritPercent=2.3 + intellect * .0169 + crit / 14,
                              manaRegenPerSecond=spirit_rate)
        # 391 pull SP equals gear (143), set (23), flask (150), elixir (35) and Shadow Power (40).
        # This field omits Mental Quickness. Keep Shadow Power restricted to shadow attacks.
        shadow = 40 if any(a["ability"] == 11474 for a in info["auras"]) else 0
        b["spellPower"] = owner[0]["spellPower"] + intellect * .15 * ranks.get("mental-quickness", 0) - shadow
        # Two Arcanums of Rapidity and Minor Haste. Their 1% effects multiply.
        enchants = [gear.get("permanentEnchant") for gear in info["gear"]]
        haste = 100 * (1.01 ** sum(e in (2543, 931) for e in enchants) - 1)
        stats = body["character"]["baseStats"]["values"] = {
            "intellect": intellect / 1.06, "mp5": b["mp5"], "shadow-damage": shadow, "haste-percent": haste}
    else:
        path = "/api/forever/shared/class-builds/simulate"
        body["acceptPartialCoverage"] = True
        p = body["character"]
        p.update(itemizedTalents=ranks, baselineMode="historical-provisional")
        encounter = p["encounter"]
        encounter.update(**args)
        p["classSettings"].update(**weapon, useWindfuryTotem=windfury, useManualWeaponInputs=True)
        # Use observed swing cadence, gaps and the opening debuff. The database
        # damage range is still a proxy when it has only the level-70 version.
        own = [e for e in d["events"] if e.get("sourceID") == d["sourceID"]]
        def elapsed(e):
            return (e["timestamp"] - d["fight"]["startTime"]) / 1000

        swings = [elapsed(e) for e in own if e["type"] == "cast" and e["abilityGameID"] == 1]
        from statistics import median
        gaps = list(zip(swings, swings[1:]))
        speed = round(median(y-x for x, y in gaps), 1)
        b["observedSpeed"] = speed
        ids = {i["id"] for i in info["gear"]}
        # Curse of the Elements inferred from the common 10% magic damage taken
        # modifier on Flame Lash, Shadow Bolt and Light in the Dark.
        p["modifiers"] = dict(targetDebuffs=["curse-of-elements"])
        # Soulforge Armor (1673) grants 8 MP5 at three pieces, spell 18378.
        soulforge = len(ids.intersection(range(226968, 226976))) >= 3
        # Remove timed Wisdom gains from continuous MP5. No raid-wide Wisdom
        # casts on other players are credited to this character.
        wisdom = [e for e in own if e["type"] == "resourcechange" and e.get("targetID") == d["sourceID"]
                  and e["abilityGameID"] == 20353]
        if any(e["resourceChange"] != 59 for e in wisdom):
            raise ValueError("Unsupported external Judgement rank")
        mp5 = (sum(b["externalMana"].values()) - 59 * len(wisdom)) * 5 / seconds
        spirit = info["spirit"]
        regen = min(50, spirit) / 4 + max(0, spirit - 50) / 8
        # The post-Crusader seal cast gives the unprocced owner's AP and SP.
        # Holy Strength and Crusader's Wrath windows use actor stats, never damage.
        opening = next(e for e in own if e["type"] == "cast" and e["abilityGameID"] == 20920)
        b["attackPower"], b["spellPower"] = opening["attackPower"], opening["spellPower"]
        windows = []
        for spell, ap, sp in ((20007, 242, 0), (27499, 0, 65)):
            for event in own:
                if event["type"] != "applybuff" or event["abilityGameID"] != spell:
                    continue
                end = next((elapsed(e) for e in own if e["type"] == "removebuff" and e["abilityGameID"] == spell
                            and e["timestamp"] > event["timestamp"]), seconds)
                windows.append(dict(start=elapsed(event), end=end, attackPower=ap, spellPower=sp))
        if ret_strength:
            # Assume continuous rank 6 Battle Shout and rank 1
            # Greater Might, with 40 static AP from Mark of Fordring and Don Julio.
            if not {15411, 19325}.issubset(ids):
                raise ValueError("Strength comparison requires the pinned Chillhowl equipment")
            b["ownerAttackPower"] = b["attackPower"]
            b["attackPower"] = 160 + 2*info["strength"] + 40 + 112 + 116
            windows.extend(dict(start=elapsed(e), end=elapsed(e)+300, attackPower=180, spellPower=0)
                           for e in own if e["type"] == "applybuff" and e["abilityGameID"] == 1252559)
        retribution.check_weapon_rolls(own, elapsed, b, windows)
        # Judgement can resume at 10 yards, ahead of the first subsequent swing.
        judgements = [elapsed(e) for e in own if e["type"] == "cast" and e["abilityGameID"] == 20271]
        pauses = [dict(start=x+speed/2, end=next((t for t in judgements if x+speed/2 < t < y), y))
                  for x, y in gaps if y-x > 1.5*speed]
        # Compare actual debits, not the nominal costs printed on WCL casts.
        owner = [e for e in own if e.get("resourceActor") == 1 and e.get("classResources")]
        spent = 0
        for e in owner:
            if e["type"] != "cast":
                continue
            cost = e["classResources"][0].get("cost", 0)
            if e["abilityGameID"] in (20924, 24239):
                cost *= 1 - .2*ranks.get("holy-conduit", 0)
            if e["abilityGameID"] != 24239:
                cost *= 1 - .02*ranks.get("benediction", 0)
            spent += cost
        b["manaLedger"] = dict(start=owner[0]["classResources"][0]["amount"], spend=round(spent, 2),
            last=owner[-1]["classResources"][0]["amount"], lastAt=elapsed(owner[-1]),
            sanctified=sum(e["resourceChange"] for e in own if e["type"] == "resourcechange"
                           and e["abilityGameID"] == 1311077), wisdom=59*len(wisdom))
        b["mp5"] = mp5 + b["gearMp5"] + (8 if soulforge else 0)
        p["classSettings"].update(additionalManaPerFiveSeconds=b["mp5"],
            manaRegenPerSecond=regen, raidOptions=dict(
            wisdomReturnSeconds=[elapsed(e) for e in wisdom], buffWindows=windows, judgementPauses=pauses,
            holdMeleeActionsDuringPauses=not ret_timed,
            prepullCrusader=any(e["type"] == "applydebuff" and e["abilityGameID"] == 20303
                                and elapsed(e) < 2 for e in own),
            libramOfFervor=23203 in ids, heartOfWyrmthalak=22321 in ids,
            abysswalkerGreathammer=280206 in ids,
            shadowOil=info["gear"][15].get("temporaryEnchant") == 25,
            dragonbreathChili=any(e.get("abilityGameID") == 15851 for e in own),
            firstSwingSeconds=swings[0],
            swingPauses=[dict(start=x + speed / 2, end=y) for x, y in gaps if y-x > 1.5*speed],
            firstConsecrationSeconds=next(elapsed(e) for e in own
                                          if e["type"] == "cast" and e["abilityGameID"] == 20924)))
        if ret_timed:
            # Triggered damage spells (including Command 20424) are never
            # player casts. All selected actions in this build are instant.
            plan = [dict(atSeconds=elapsed(e), abilityKey=ret_raid.NAMES[e["abilityGameID"]])
                    for e in own if e["type"] == "cast"
                    and e["abilityGameID"] in (20293, 20920, 20271, 10333, 20924, 24239)]
            p["classSettings"]["raidOptions"]["castPlan"] = plan
            b["plannedCasts"] = len(plan)
        # The owner's WCL field appears to omit Champion (see the spell-by-spell
        # cross-check in Forever-Logs-Retribution.md). Retain the talent when
        # subtracting the provisional runner's intrinsic stats below.
        b["ownerSpellPower"] = b["spellPower"]
        b["championContribution"] = intellect * .12 * ranks.get("champion-of-the-light", 0)
        b["spellPower"] += b["championContribution"]
        # Rapidity and Minor Haste change swing timing without reducing the
        # main hand's base weapon speed used for AP scaling or PPM rolls.
        haste = 100 * (1.01 ** sum(g.get("permanentEnchant") in (2543, 931) for g in info["gear"]) - 1)
        # Human provisional base in forever-cp173-level60-baselines.json.
        stats = {"hit-rating": b["hit"], "critical-strike-rating": crit, "haste-percent": haste,
                 "agility": agi - 65, "intellect": intellect / 1.1 - 70}
        p["equipment"]["items"] = [dict(slotKey="head", itemKey="aggregate", name="Aggregate", stats=dict(values=stats))]

    def run(seed):
        encounter["seed"] = seed
        result = api(base, path, body)
        return result.get("simulation", result)

    # Remove the runner's intrinsic contributions before adding logged final stat totals.
    # Damage, resource expenditure and cast counts never enter this calculation.
    probe = run(SEED)
    if spec == "Feral":
        metrics = probe["run"]["customMetrics"]
        body["maximumMana"] += b["maximumMana"] - metrics["feral-heart-of-the-wild-maximum-mana"]
        body["tuning"]["attackPower"] += b["attackPower"] - metrics["feral-heart-of-the-wild-attack-power"] - 90
    else:
        for field, key in [("attackPower", "attack-power"), ("spellPower", "spell-power"), ("maximumMana", "mana")]:
            stats[key] = b[field] - probe[field]
    return run


class Metrics:
    def __init__(self):
        self.casts, self.damage, self.paid, self.hits, self.normal = (Counter() for _ in range(5))

    def hit(self, key, amount, normal, periodic):
        self.damage[key] += amount
        if amount and normal:
            if periodic and key in ("rake", "flame-shock"):
                key += "-tick"
            self.hits[key] += 1
            self.normal[key] += amount

    def summarize(self, seconds, samples=1):
        def avg(series, denom=samples):
            return {key: round(value / denom, 2) for key, value in sorted(series.items())}
        return dict(casts=avg(self.casts), dps=avg(self.damage, samples * seconds),
                    cost=avg(self.paid), normal={k: round(v / self.hits[k], 2) for k, v in self.normal.items()},
                    normals=avg(self.hits))


def observed(d, spec, seconds):
    m = Metrics()
    names = {a["gameID"]: a["name"] for a in d["abilities"]}
    source = d["sourceID"]
    boss = {a["id"] for a in d["actors"] if a["name"] == d["fight"]["name"]}
    owners = {source} | {a["id"] for a in d["actors"] if a.get("petOwner") == source}
    for e in d["events"]:
        if e.get("sourceID") not in owners or e["type"] not in ("cast", "damage"):
            continue
        spell = e["abilityGameID"]
        key = "windfury-totem-extra" if spell == 10610 else SPECS[spec][2].get(spell) or names[spell]
        if e["type"] == "damage" and e["targetID"] in boss:
            m.hit(key, e["amount"], e["hitType"] == 1, e.get("tick"))
            if spell in (1, 439440, 10610):
                m.casts[key] += 1
        if e["type"] == "cast" and e["sourceID"] == source and spell not in (1, 20424, 439440):
            m.casts[key] += 1
            if e.get("resourceActor") == 1:
                for r in e["classResources"]:
                    if r["type"] in (0, 3) and r.get("cost"):
                        m.paid[key] += r["cost"]
    if abs(sum(m.damage.values()) / seconds - d["player"]["amount"]) > .1:
        raise ValueError("Events do not account for ranked boss DPS")
    return m.summarize(seconds)


def simulated(run, seconds, iterations, reference):
    m, totals, mana = Metrics(), [], []
    for seed in range(SEED, SEED + iterations):
        result = run(seed)
        if result.get("endingMana") is not None:
            mana.append(result["endingMana"])
        totals.append(sum(result["damageByAbility"].values()) / seconds)
        for e in result["run"]["timeline"]:
            key = (e["abilityKey"] or "unattributed").replace("unsealed-", "seal-proc-")
            if e["type"] == 4 or e["type"] == 6 and key in ("feral-auto", "main-hand-auto", "windfury-weapon-extra", "windfury-totem-extra"):
                m.casts[key] += 1
            if e["type"] == 6:
                m.hit(key, e["amount"], e["resultKey"] == "hit", e["isPeriodic"])
            if e["type"] == 8 and e["resourceKey"] in ("mana", "energy") and e["amount"] < 0:
                m.paid[key] -= e["amount"]
    summary = m.summarize(seconds, iterations)
    summary["p95"] = sorted(totals)[(95*iterations+99)//100-1]
    summary["runsAtOrAboveLog"] = sum(value >= reference for value in totals)
    if mana:
        summary["endingMana"] = round(mean(mana), 2)
    return summary, round(mean(totals), 2), round(stdev(totals), 2)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("api")
    parser.add_argument("snapshots", type=Path)
    parser.add_argument("wowsims", type=Path)
    parser.add_argument("--iterations", type=int, default=50)
    parser.add_argument("--spec", action="append", choices=tuple(SPECS))
    parser.add_argument("--ret-timed", action="store_true", help="Replay legal Retribution casts at logged times")
    ap = parser.add_mutually_exclusive_group()
    ap.add_argument("--ret-strength", action="store_true", default=True, help="Use reconstructed AP and a Beast target (default)")
    ap.add_argument("--ret-owner-ap", dest="ret_strength", action="store_false", help="Control using the unadjusted resource AP field")
    args = parser.parse_args()
    if args.iterations < 2:
        parser.error("At least two iterations required")
    db = json.loads((args.wowsims / "assets/database/db.json").read_text())
    for spec, (cls, _, _) in SPECS.items():
        if args.spec and spec not in args.spec:
            continue
        d = json.loads((args.snapshots / (spec + ".json")).read_text())
        seconds = validate(d, spec)
        log = observed(d, spec, seconds)
        b = budget(d, db, seconds)
        ranks, totals = allocation(cls, d["info"], args.wowsims)
        run = profile(args.api, spec, d, seconds, b, ranks, totals, ret_strength=args.ret_strength, ret_timed=args.ret_timed)
        sim, avg, sd = simulated(run, seconds, args.iterations, d["player"]["amount"])
        print(json.dumps(dict(spec=spec, duration=seconds, percentile=d["player"]["rankPercent"],
                              raidDps=d["player"]["amount"], simDps=avg, simSd=sd, iterations=args.iterations,
                              trees=totals, budget=b, auras=[a["name"] for a in d["info"]["auras"]],
                              observed=log, simulated=sim)), flush=True)


if __name__ == "__main__":
    main()
