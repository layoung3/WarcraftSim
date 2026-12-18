"""Single-target Balance raid priority, including self Innervate and Wrath flight."""
from collections import Counter
import json
from statistics import mean

from paired import DURATION, ROOT, SEED, api, args, parse, reference

PATH = "/api/sim/balance-druid/"
SPELLS = {9835: "moonfire", 24977: "insect-swarm", 9912: "wrath", 9876: "starfire", 29166: "innervate"}
COSTS = {"moonfire": 281.25, "insect-swarm": 120, "wrath": 45, "starfire": 236.25, "innervate": 62}
TREES = (
    "starlight-wrath genesis moonglow moon-and-stars natures-majesty natures-reach "
    "improved-entangling-roots natures-splendor insect-swarm vengeance improved-starfire "
    "overgrowth natures-grace eclipse dreamstate moonkin-form", "",
    "natures-focus heart-of-the-wild naturalist reflection"
)


def profiles(options, supported):
    config = parse(options.cli, ROOT / "balance-raid.siml")
    player = config["player"]
    body = api(options.api, PATH + "defaults?raid=true")
    ranks = {key: int(rank) for tree, digits in zip(TREES, player["talentsString"].split("-"))
             for key, rank in zip(tree.split(), digits) if rank != "0"}
    if sum(ranks.values()) != 51 or ranks != body["talents"]["ranks"] or not body["useRaidRotation"]:
        raise ValueError("Balance rank mismatch")
    stats = player["bonusStats"]["stats"]
    if (player["distanceFromTarget"] != body["projectileDistanceYards"] or
            body["durationSeconds"] != DURATION or stats[5] != 700 or stats[31] != 100):
        raise ValueError("Unexpected Balance simulation inputs")
    if supported:
        stats[5] += 100
        stats[31] += 500
    body["character"].update(race="night-elf", baseStats={"values": {
        "spell-power": stats[5], "mp5": stats[31], "intellect": 300, "spirit": 200,
        "hit-rating": 100, "critical-strike-rating": 42}})
    body.update(inputLatencyMs=0, maintainCurseOfElements=True, majorManaPotionCharges=0, spellCritPercent=1.8,
                conserveManaForEncounter=False, captureTimeline=True)
    return config, body


def wow(result, n, power):
    actor = result["raidMetrics"]["parties"][0]["players"][0]
    if "of 6026 total" not in result["logs"] or f"SP: {power:.1f}," not in result["logs"]:
        raise ValueError("WoWSims mana or spell power mismatch")
    normal, casts, damage, spending = {}, {}, {}, {}
    for action in actor["actions"]:
        target = action["targets"][0]
        if not target["casts"]:
            continue
        key = SPELLS[action["id"]["spellId"]]
        casts[key] = target["casts"] / n
        if target["damage"]:
            damage[key] = target["damage"] / (n * DURATION)
        for category, suffix in (("0", ""), ("4", "-tick")):
            if category in target["ranges"]:
                normal[key + suffix] = target["ranges"][category]["avg"]
    for r in actor["resources"]:
        if r["type"] == "ResourceTypeMana" and r["gain"] < 0:
            key = SPELLS[r["id"]["spellId"]]
            if abs(-r["gain"] / COSTS[key] - round(-r["gain"] / COSTS[key])) > .001:
                raise ValueError(f"Unexpected {key} mana spend")
            spending[key] = -r["gain"] / n
    return dict(dps=actor["dps"]["avg"], spellDps=damage, normal=normal, casts=casts,
                manaSpent=spending, spent=sum(spending.values()))


def local(base, body, n, power):
    damage, casts, spending, normal, counts = (Counter() for _ in range(5))
    dps = []
    for seed in range(SEED, SEED+n):
        body["seed"] = seed
        result = api(base, PATH + "run", body)
        if result["maximumMana"] != 6026 or result["spellPower"] != power:
            raise ValueError("WarcraftSim mana or spell power mismatch")
        dps.append(result["dps"])
        for event in result["run"]["timeline"]:
            key = event["abilityKey"]
            if event["type"] == 4 and key in COSTS:
                casts[key] += 1
            elif event["type"] == 6:
                damage[key] += event["amount"]
                if event["resultKey"] == "hit":
                    name = key + ("-tick" if event["isPeriodic"] else "")
                    normal[name] += event["amount"]
                    counts[name] += 1
            elif event.get("resourceKey") == "mana" and event.get("amount", 0) < 0:
                if -event["amount"] != COSTS[key]:
                    raise ValueError(f"Unexpected {key} mana debit")
                spending[key] -= event["amount"]
        if result["eclipseEmpoweredStarfires"] != sum(
                e["type"] == 4 and e["abilityKey"] == "starfire" for e in result["run"]["timeline"]):
            raise ValueError(f"Unempowered Starfire at seed {seed}")
    return dict(dps=mean(dps), spellDps={k: v/(n*DURATION) for k, v in damage.items()},
                normal={k: v/counts[k] for k, v in normal.items()}, casts={k: v/n for k, v in casts.items()},
                manaSpent={k: v/n for k, v in spending.items()}, spent=sum(spending.values())/n)


if __name__ == "__main__":
    options = args()
    for supported in (False, True):
        config, body = profiles(options, supported)
        power = config["player"]["bonusStats"]["stats"][5]
        n = options.iterations
        ref = wow(reference(options.cli, config, n), n, power)
        sim = local(options.api, body, n, power)
        for run in (ref, sim):
            if abs(sum(run["spellDps"].values()) - run["dps"]) > .01:
                raise ValueError("Damage breakdown does not reconcile")
        if n >= 100 and sim["casts"].keys() != ref["casts"].keys():
            raise ValueError("Different spells used")
        print(json.dumps(dict(spec="balance", supported=supported, iterations=n, reference=ref,
                              warcraftSim=sim, gap=100*(sim["dps"]/ref["dps"]-1))), flush=True)
