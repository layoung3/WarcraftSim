"""Reconstruct Warlocks from locally saved, report-verified Forever 95+ kills."""
import argparse
from collections import Counter
from datetime import datetime, timezone
from functools import lru_cache
import json
from pathlib import Path
from statistics import mean
from urllib.error import HTTPError
from urllib.request import Request, urlopen

# Node IDs from WarlockSIM 40636fc data/talents.js, using WarcraftSim talent names.
TREES = {
    "affliction": {
        105921: "improved-life-tap", 105925: "suppression", 105924: "improved-corruption",
        105923: "grim-reach", 105922: "soul-harvest", 105920: "improved-drains",
        105919: "improved-bane-of-agony", 105918: "fel-concentration", 105916: "amplify-curse",
        105917: "pandemic", 110876: "malevolence", 105914: "nightfall",
        105913: "curse-of-exhaustion", 105912: "siphon-life", 105911: "soul-siphon",
        105910: "shadow-mastery", 105909: "wrack",
    },
    "demonology": {
        105908: "improved-imp", 105907: "demonic-embrace", 105906: "unholy-power",
        105902: "demonic-aegis", 105904: "improved-voidwalker", 105903: "fel-vitality",
        105899: "demonic-energies", 105901: "improved-sayaad", 105900: "demonic-sacrifice",
        105898: "master-summoner", 105897: "decimation", 105895: "fel-domination",
        105896: "demonic-brand", 105894: "improved-felhunter", 105892: "soul-link",
        105893: "demonic-knowledge", 105891: "master-demonologist", 105890: "demonic-pact",
    },
    "destruction": {
        105881: "destructive-reach", 105889: "improved-shadow-bolt", 105888: "bane",
        105885: "molten-skin", 105887: "cataclysm", 105886: "aftermath", 105883: "ruin",
        105884: "shadowburn", 105882: "intensity", 105879: "agonizing-flames",
        105880: "conflagrate", 105878: "pyroclasm", 105876: "bane-of-havoc",
        105877: "fire-and-brimstone", 105875: "shadow-and-flame", 105874: "incinerate",
    },
}
SLOTS = ("head neck shoulder shirt chest waist legs feet wrist hands finger1 finger2 "
         "trinket1 trinket2 back main-hand off-hand ranged").split()
# Trainer spell IDs from WarlockSIM 40636fc data/spells.js. The normal API
# defaults use book ranks. Matching the spell ID prevents inferred rank swaps.
TRAINER = {
    11661: dict(shadowBoltDamage=251, shadowBoltMana=370),
    11672: dict(corruptionTick=57, corruptionMana=290),
    11668: dict(immolateDirect=146, immolateTick=52, immolateMana=370),
}


def talents(info):
    nodes = {node: (tree, key) for tree, mapping in TREES.items() for node, key in mapping.items()}
    ranks, totals = {}, Counter()
    for selection in info["talentTree"]:
        if not selection["rank"]:
            continue
        tree, key = nodes[selection["nodeID"]]
        if key in ranks:
            raise ValueError("Duplicate talent node")
        ranks[key] = selection["rank"]
        totals[tree] += selection["rank"]
    if sum(totals.values()) != 51:
        raise ValueError("Missing talent ranks")
    return dict(ranks=ranks, **{tree + "PointsSpent": totals[tree] for tree in TREES})


def api(host, path, body=None):
    data = json.dumps(body).encode() if body is not None else None
    req = Request(host.rstrip("/") + "/api/" + path, data, {"Content-Type": "application/json"})
    try:
        with urlopen(req, timeout=45) as response:
            return json.load(response)
    except HTTPError as error:
        raise ValueError(error.read().decode()[:600]) from error


@lru_cache(None)
def enchants(host, item, slot):
    result = api(host, f"forever/equipment/items/{item}/compatible-enchants?slot={slot}")
    return {(e["clientEnchantId"], e["isTemporary"]): e["spellId"]
            for e in result["enchants"] if e["modeled"]}


def equipment(host, info, race):
    items, excluded = [], []
    for slot, gear in zip(SLOTS, info["gear"]):
        item = gear["id"]
        if slot == "shirt" or not item:
            continue
        row = dict(slotKey=slot, itemId=item)
        for key, prop in [("permanentEnchant", "enchantSpellId"),
                          ("temporaryEnchant", "temporaryEnchantSpellId")]:
            if not gear.get(key):
                continue
            spell = enchants(host, item, slot).get((gear[key], key == "temporaryEnchant"))
            if key == "temporaryEnchant" and gear[key] == 2627:  # Wizard Oil
                spell = 25121
            if spell:
                row[prop] = spell
            else:
                excluded.append(f"{slot} {key} {gear[key]}")
        items.append(row)
    result = api(host, "forever/equipment/resolve", dict(
        classKey="warlock", race=race, level=60, equipment=dict(items=items)))
    excluded.extend(e["key"] for e in result["unmodeledEquippedEffects"])
    return dict(items=items), result["stats"]["values"], excluded


CUTOFF = datetime(2026, 12, 15, tzinfo=timezone.utc)
POTIONS = {1251932: "major-spellblasting-potion", 17531: "major-mana-potion"}
CONSUMES = {17628: "flask-of-supreme-power", 17539: "greater-arcane-elixir",
            11474: "elixir-of-shadow-power", 17538: "elixir-of-the-mongoose", 1249520: "baked-salmon"}


def setup(host, snapshot):
    f, p, src = snapshot["fight"], snapshot["player"], snapshot["sourceID"]
    info, events = snapshot["info"], snapshot["events"]
    if not (f["kill"] and f["name"] == "Chillhowl" and p["class"] == "Warlock"
            and 95 <= p["rankPercent"] <= 100 and info["sourceID"] == src
            and snapshot["reportStart"] + f["endTime"] < CUTOFF.timestamp() * 1000):
        raise ValueError("Requires a verified pre-Dec 15 Chillhowl 95+ Warlock kill")
    spec = p["spec"].lower()
    demo = spec == "demonology"
    duration = (f["endTime"] - f["startTime"]) / 1000
    casts = [e for e in events if e["type"] == "cast" and e["sourceID"] == src]
    ids = {e["abilityGameID"] for e in casts}
    resources = Counter()
    for e in events:
        if e["type"] == "resourcechange" and e["targetID"] == src:
            resources[e["abilityGameID"]] += e["resourceChange"]
    auras = {e["ability"] for e in info["auras"]}
    race = "undead" if any(e.get("abilityGameID") == 1260198 and e.get("sourceID") == src
                           for e in events) else "human"
    gear, stats, excluded = equipment(host, info, race)
    request = api(host, "sim/warlock/defaults?spec=" + spec)
    execute = next(((e["timestamp"] - f["startTime"]) / 1000 for e in events
                    if e["type"] == "applybuff" and e.get("abilityGameID") == 440873
                    and e["targetID"] == src), duration * .65)
    # An Amplify Curse prepared before the pull appears as a removal on
    # the first Agony, with no in-fight cast.
    amplify = 18288 in ids or any(e["type"] == "removebuff" and e.get("targetID") == src
                                 and e.get("abilityGameID") == 18288 for e in events)
    request.update(talents=talents(info), durationSeconds=duration, targetMaximumHealth=2000000,
                 useCurseOfTheElements=1311680 in ids, useBaneOfDoom=603 in ids,
                 useBaneOfAgony=11713 in ids, useAmplifyCurse=amplify,
                 useImmolate=11668 in ids, useCorruption=11672 in ids, useSearingPain=17923 in ids,
                 useDeathCoil=17926 in ids, enablePet=demo, petType="imp", startingSoulShards=20,
                 prePullSacrificedDemon="succubus" if spec != "affliction" else "imp", lifeTapBelowManaPercent=12,
                 spellCritPercent=1.7,
                 soloEncounter=dict(enabled=True, bossHealthMilestones=[
                     dict(timeSeconds=execute, healthPercent=34.99)]))
    for spell in ids & TRAINER.keys():
        request["tuning"].update(TRAINER[spell])
    request["character"].update(race=race, equipment=gear)
    request["character"]["baseStats"]["values"] = dict(
        intellect=info["intellect"] - stats.get("intellect", 0) - 20 * (18264 in auras),
        spirit=info["spirit"] - stats.get("spirit", 0),
        mp5=resources[10494] * 5 / duration)
    request["externalModifiers"].update(
        buffs=(["headmasters-charge"] if 18264 in auras else []) +
              (["blessing-of-wisdom"] if resources[19854] else []),
        consumables=[key for spell, key in CONSUMES.items() if spell in auras],
        targetDebuffs=["judgement-of-wisdom"] if resources[20353] else [],
        targetDebuffMode="maintained")
    request["combatItems"].update(
        majorSpellblastingPotionCharges=sum(e["abilityGameID"] == 1251932 for e in casts),
        majorManaPotionCharges=sum(e["abilityGameID"] == 17531 for e in casts),
        manaItemTimings=[dict(itemKey=POTIONS[e["abilityGameID"]],
                              timeSeconds=(e["timestamp"] - f["startTime"]) / 1000)
                         for e in casts if e["abilityGameID"] in POTIONS])
    return request, stats, excluded


def log_metrics(d):
    src = d["sourceID"]
    boss, = [a["id"] for a in d["actors"] if a["name"] == d["fight"]["name"]]
    pets = {a["id"] for a in d["actors"] if a["petOwner"] == src}
    actor, = [a for a in d["actors"] if a["id"] == src]
    if actor["name"] != d["player"]["name"] or actor["subType"] != "Warlock":
        raise ValueError("Ranking character and actor do not match")
    names = {a["gameID"]: a["name"].lower().replace(" ", "-") for a in d["abilities"]}
    values, hits = Counter(), {}
    # WCL reports pre-Cataclysm spell costs. Keep this estimate distinct
    # from direct observations such as Life Tap and Judgement gains.
    cataclysm = talents(d["info"])["ranks"].get("cataclysm", 0)
    reduction = [0, .03, .06, .10][cataclysm]
    destructive = {11661, 11668, 17923, 17924, 1293813, 18932, 18871}
    for e in d["events"]:
        if e["type"] == "cast" and e["sourceID"] == src:
            values["cast " + names[e["abilityGameID"]]] += 1
            for resource in e.get("classResources", []):
                if resource["type"] == 0:
                    values.setdefault("max mana", resource["max"])
                    values.setdefault("pull SP", e["spellPower"])
                    cost = resource.get("cost", 0)
                    values["nominal spend"] += cost
                    values["estimated spend"] += cost * (1 - reduction if e["abilityGameID"] in destructive else 1)
        if e["type"] == "resourcechange" and e["targetID"] == src:
            values["gain " + names[e["abilityGameID"]]] += e["resourceChange"]
        if e["type"] != "damage" or e["targetID"] != boss or e["sourceID"] not in pets | {src}:
            continue
        name = names[e["abilityGameID"]]
        values["total " + name] += e["amount"]
        if e["sourceID"] in pets:
            values["pet damage"] += e["amount"]
        if e.get("hitType") == 1 and e["amount"] > 0:
            hits.setdefault(name + (" tick" if e.get("tick") or name == "wrack" else ""), []).append(e["amount"])
    values.update({"hit " + k: mean(v) for k, v in hits.items()})
    values["dps"] = d["player"]["amount"]
    return values


def simulate(host, request, seeds, school_bonus):
    sums, hits = Counter(), {}
    for seed in range(1, seeds + 1):
        result = api(host, "sim/warlock/run", dict(request, seed=seed, captureTimeline=True))
        sums["dps"] += result["dps"]
        sums["dps squared"] += result["dps"] ** 2
        sums["max mana"] += result["maximumMana"]
        sums["pull SP"] += result["spellPower"] + school_bonus
        sums["pet damage"] += result["petDamage"]
        metrics = result["run"]["customMetrics"]
        sums["estimated spend"] += metrics["warlock-mana-spent"]
        for key in ["life-tap", "judgement-of-wisdom"]:
            sums["gain " + key] += metrics["warlock-mana-" + key]
        for e in result["run"]["timeline"]:
            key = e["abilityKey"]
            if e["type"] == 3 and e["sourceActorKey"] == "warlock":
                sums["cast " + key] += 1
            if e["type"] != 6 or e["targetActorKey"] != "target":
                continue
            key = {"demon-firebolt": "firebolt", "demonic-brand-fire": "demonic-brand"}.get(key, key)
            sums["total " + key] += e["amount"]
            if e["resultKey"] == "hit" and e["amount"] > 0:
                hits.setdefault(key + (" tick" if e["isPeriodic"] or key == "wrack" else ""), []).append(e["amount"])
    values = {k: v / seeds for k, v in sums.items()}
    values["sd"] = max(0, values.pop("dps squared") - values["dps"] ** 2) ** .5
    values.update({"hit " + k: mean(v) for k, v in hits.items()})
    return values


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    parser.add_argument("--host", default="http://127.0.0.1:5539")
    parser.add_argument("--seeds", type=int, default=100)
    args = parser.parse_args()
    if args.seeds < 1:
        parser.error("seeds must be positive")
    for spec in ("Affliction", "Demonology", "Destruction"):
        snapshot = json.loads((args.directory / (spec + ".json")).read_text())
        if snapshot["player"]["spec"] != spec:
            raise ValueError("Wrong specialization")
        request, stats, excluded = setup(args.host, snapshot)
        actual = log_metrics(snapshot)
        school = max(stats.get("shadow-damage", 0) + 40 * (
            "elixir-of-shadow-power" in request["externalModifiers"]["consumables"]),
            stats.get("fire-spell-power", 0))
        model = simulate(args.host, request, args.seeds, school)
        print(spec, snapshot["code"], snapshot["fight"]["id"], request["durationSeconds"],
              snapshot["player"]["rankPercent"], excluded, flush=True)
        print("Metric,log,simulation")
        for key in sorted(model.keys() | actual.keys()):
            print(key, round(actual[key], 2) if key in actual else "",
                  round(model[key], 2) if key in model else "", sep=",", flush=True)


if __name__ == "__main__":
    main()
