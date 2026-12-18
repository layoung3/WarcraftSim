"""Replay three archived Chillhowl profiles against a local WarcraftSim API."""
import argparse
import json
import re
import sys
from collections import Counter
from datetime import datetime, timezone
from pathlib import Path
from statistics import mean, stdev

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "patchwerk"))
from paired import api, SEED

CUTOFF = datetime(2026, 12, 15, tzinfo=timezone.utc).timestamp() * 1000
CLASSES = {"Shadow": "priest", "Balance": "druid", "Elemental": "shaman"}


def talents(wow, cls, nodes):
    # Inferred WCL node IDs for the archived Forever branch. Reject table drift.
    index = {}
    for tree in json.loads((wow / f"ui/sim/talents/trees/{cls}.json").read_text()):
        for t in tree["talents"]:
            definition = t["definitionId"]
            offset = 31746 if definition > 140000 else (29530 if cls == "priest" else 29461)
            key = re.sub(r"([A-Z])", r"-\1", t["fieldName"]).lower()
            index[definition - offset] = (tree["name"].split()[0].lower(), key, t["maxPoints"])
    ranks, points = {}, Counter()
    for node in nodes:
        tree, key, cap = index[node["nodeID"]]
        if key == "lightning-mastery":
            key = "elemental-mastery"
        if not 0 < node["rank"] <= cap or key in ranks:
            raise ValueError(f"Check talent node {node}")
        ranks[key] = node["rank"]
        points[tree + "PointsSpent"] += node["rank"]
    if sum(points.values()) != 51:
        raise ValueError("Incomplete talent tree")
    return dict(ranks=ranks, **points)


def gear_stats(db, gear):
    items = {x["id"]: x for x in db["items"]}
    enchants = {x["effectId"]: x for x in db["enchants"]}
    stats, sets, unknown = Counter(), Counter(), []
    for slot, item in enumerate(gear):
        if not item["id"] or slot in (3, 18):
            continue
        data = items.get(item["id"])
        if data:
            stats.update({int(k): v for k, v in data["scalingOptions"]["0"].get("stats", {}).items()})
            if data.get("setName"):
                sets[data["setName"]] += 1
        else:
            unknown.append(item["id"])
        for field in ("permanentEnchant", "temporaryEnchant"):
            effect = item.get(field)
            if effect in enchants:
                stats.update(dict(enumerate(enchants[effect].get("stats", []))))
            elif effect and effect != 2627:  # Wizard Oil is reflected in cast spell power.
                unknown.append(effect)
    for name in ("Feralheart Raiment", "The Five Thunders"):
        if sets[name] >= 3:
            stats[31] += 8
    return stats, sets, unknown


def logged(j, spec):
    f, p, src = j["fight"], j["player"], j["sourceID"]
    if (not f["kill"] or f["name"] != "Chillhowl" or j["reportStart"] + f["endTime"] >= CUTOFF
            or p["spec"] != spec or p["class"].lower() != CLASSES[spec] or not p["rankPercent"] >= 95
            or j["info"]["sourceID"] != src):
        raise ValueError(f"Ineligible {spec} snapshot")
    duration = (f["endTime"] - f["startTime"]) / 1000
    names = {x["gameID"]: x["name"] for x in j["abilities"]}
    counts, normal, hits, damage, support, prices = (Counter() for _ in range(6))
    pets = {x["id"] for x in j["actors"] if x.get("petOwner") == src and "Searing Totem" in x["name"]}
    mana, powers, analyzer = [], [], []
    for e in j["events"]:
        kind = e["type"]
        spell = e.get("abilityGameID")
        name = names.get(spell, str(spell))
        if kind == "resourcechange" and e.get("targetID") == src:
            support[name] += e["resourceChange"] - e.get("waste", 0)
        if kind == "damage" and e.get("sourceID") in pets:
            name = "Searing Totem"
        elif e.get("sourceID") != src:
            continue
        if spell == 1291101 and kind in ("applybuff", "removebuff"):
            analyzer.append(e["timestamp"])
        if e.get("resourceActor") == 1:
            mana.extend(x for x in e.get("classResources", []) if x["type"] == 0)
        if kind == "cast":
            counts[name] += 1
            if e.get("resourceActor") == 1 and e.get("classResources"):
                prices[str(spell)] = max(prices[str(spell)], e["classResources"][0].get("cost", 0))
                if e["targetID"] != src:
                    powers.append(e["spellPower"])
        if kind == "damage" and e["amount"] > 0:
            if spell == 408477:
                name = "Lightning Overload"
            if spell == 8921:
                name = "Moonfire R1"
            damage[name] += e["amount"] / duration
            if e["hitType"] == 1:
                key = name + (" tick" if e.get("tick") else "")
                normal[key] += e["amount"]
                hits[key] += 1
    if len(analyzer) != 2 or len(set(x["max"] for x in mana)) != 1:
        raise ValueError("Check Analyzer windows or dynamic mana pool")
    if abs(sum(damage.values()) - p["amount"]) > .01:
        raise ValueError("Missing or extra damage compared to the ranked total")
    return dict(duration=duration, dps=p["amount"], casts=counts, damage=damage, support=support,
                normal={k: v / hits[k] for k, v in normal.items()}, samples=hits, prices=prices,
                analyzer=(analyzer[1] - analyzer[0]) / 1000, power=mean(powers),
                maximum=mana[0]["max"], last=mana[-1]["amount"])


def prepare(options, spec, j, db, log):
    cls, info = CLASSES[spec], j["info"]
    # The rotations and equipment effects below describe only these snapshots.
    reports = {"Shadow": ("qPftTHjGY4v7kgFr", 10), "Balance": ("vN49Bg1Yxm3MhDHP", 26),
               "Elemental": ("r7ad2vPQpJ69yGtL", 7)}
    if (j["code"], j["fight"]["id"]) != reports[spec]:
        raise ValueError("Review rotation and gear assumptions before adding another report")
    path = f"/api/sim/{spec.lower()}-{cls}/"
    body = api(options.api, path + "defaults?raid=true")
    body["talents"].update(talents(options.wow, cls, info["talentTree"]))
    ranks = body["talents"]["ranks"]
    stats, sets, unknown = gear_stats(db, info["gear"])
    duration = log["duration"]
    body.update(durationSeconds=duration, inputLatencyMs=0, captureTimeline=True,
                targetMaximumHealth=10000000, maintainCurseOfElements=True)
    values = {"spirit": info["spirit"], "hit-rating": stats[17],
              "critical-strike-rating": info["critSpell"], "spell-penetration": stats[12],
              "spell-power": log["power"], "mp5": stats[31] + 5 * sum(log["support"].values()) / duration,
              "spell-critical-chance-percent": 5 * log["analyzer"] / duration}
    body["character"]["baseStats"]["values"] = values
    body["character"]["equipment"]["items"] = items = []
    ids = {x["id"] for x in info["gear"]}
    if spec == "Shadow":
        body["character"]["race"] = "troll"
        values.update(intellect=(info["intellect"] + .01) / (1 + .02 * ranks["mental-strength"]),
                      mana=log["maximum"] - 1396 - 15 * (info["intellect"] - 20))
        health = next(e["maxHitPoints"] for e in j["events"] if e.get("sourceID") == j["sourceID"]
                      and e.get("resourceActor") == 1 and e.get("maxHitPoints"))
        body.update(priestMaximumHealth=health, useVampiricEmbrace=True,
                    targetCreatureType="beast" if options.beast else "other")
    else:
        bonus = ranks["heart-of-the-wild" if spec == "Balance" else "ancestral-knowledge"]
        values["intellect"] = info["intellect"] / (1 + .02 * bonus)
        values["mana"] = log["maximum"] - 1376 - 15 * (info["intellect"] - 20)
        body.update(majorManaPotionCharges=0)
    if spec == "Balance":
        body.update(spellCritPercent=1.8, useInnervate=False, conserveManaForEncounter=False)
        if 272430 in ids:
            items.append(dict(slotKey="ranged", itemKey="272430", itemId=272430, name="Swarming Idol"))
    if spec == "Elemental":
        values["nature-power"] = stats[10]
        values["spell-power"] -= stats[10]
        body.update(spellCritPercent=2.3, useManaSpringTotem=False, useChainLightning=False,
                    useEarthShock=True, allowDownranking=False, searingTotemRank=5,
                    customPriority=["searing-totem", "flame-shock", "elemental-mastery",
                                    "earth-shock", "lightning-bolt"])
        if 23199 in ids:
            items.append(dict(slotKey="relic", itemKey="23199", itemId=23199, name="Totem of the Storm"))
    return body, path, dict(stats=values, sets=sets, unknown=unknown, talents=body["talents"])


def simulate(options, path, body, log):
    dps, mana = [], []
    casts, damage, normal, hits, spending = (Counter() for _ in range(5))
    n = options.iterations
    for seed in range(SEED, SEED + n):
        result = api(options.api, path + "run", dict(body, seed=seed))
        if abs(result["maximumMana"] - log["maximum"]) > .01:
            raise ValueError(f"Mana mismatch {result['maximumMana']}")
        mana.append(result["endingMana"])
        dps.append(result["dps"])
        for e in result["run"]["timeline"]:
            key = e["abilityKey"]
            if e["type"] == 4:
                casts[key] += 1 / n
            if e["type"] == 6 and key != "shadow-word-death-backlash":
                damage[key] += e["amount"] / n / log["duration"]
                if e["resultKey"] == "hit":
                    key += "-tick" if e["isPeriodic"] else ""
                    normal[key] += e["amount"]
                    hits[key] += 1
            if e.get("resourceKey") == "mana" and e.get("amount", 0) < 0:
                spending[key] -= e["amount"] / n
    if abs(sum(damage.values()) - mean(dps)) > .1:
        raise ValueError("Timeline damage disagrees with reported DPS")
    return dict(dps=mean(dps), sd=stdev(dps) if n > 1 else None, ending=mean(mana), casts=casts,
                normal={k: v / hits[k] for k, v in normal.items()}, damage=damage, spending=spending)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("api")
    parser.add_argument("snapshots", type=Path)
    parser.add_argument("wow", type=Path)
    parser.add_argument("--iterations", type=int, default=100)
    parser.add_argument("--spec", choices=CLASSES)
    parser.add_argument("--beast", action="store_true", help="Test the Troll Beast Slaying hypothesis on Shadow")
    options = parser.parse_args()
    if options.iterations < 1:
        parser.error("iterations must be positive")
    db = json.loads((options.wow / "assets/database/db.json").read_text())
    for spec in [options.spec] if options.spec else CLASSES:
        j = json.loads((options.snapshots / f"{spec}.json").read_text())
        log = logged(j, spec)
        body, path, inputs = prepare(options, spec, j, db, log)
        sim = simulate(options, path, body, log)
        print(json.dumps(dict(spec=spec, report=j["code"], fight=j["fight"]["id"],
                              rankPercent=j["player"]["rankPercent"], iterations=options.iterations,
                              targetCreatureType=body.get("targetCreatureType", "other"),
                              inputs=inputs, log=log, sim=sim)), flush=True)


if __name__ == "__main__":
    main()
