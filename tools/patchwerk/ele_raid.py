"""Elemental 31/4/16 comparison against WoWSims Forever v1.0.80."""
from collections import Counter
import json

from compare import profile
from paired import DURATION, ROOT, SEED, api, args, parse, reference

SPELLS = {15208: "lightning-bolt", 10392: "lightning-bolt-rank8", 10448: "flame-shock",
          10605: "chain-lightning", 10442: "strength-of-earth-totem", 10438: "searing-totem",
          10497: "mana-spring-totem", 10614: "windfury-totem", 1325256: "mana-tide-totem",
          16166: "elemental-mastery", 408510: "water-shield"}
OVERLOAD = {15208: "lightning-overload-bolt", 10392: "lightning-overload-bolt-rank8",
            10605: "lightning-overload-chain"}
PATH = "/api/sim/elemental-shaman/"


def wow(config, cli, n):
    result = reference(cli, config, n)
    if "of 6026 total" not in result["logs"] or "SP: 700.0," not in result["logs"]:
        raise ValueError("WoWSims stat mismatch")
    actor = result["raidMetrics"]["parties"][0]["players"][0]
    damage, casts, normal, spend, costs = Counter(), Counter(), {}, Counter(), {}
    for action in actor["actions"]:
        target = action["targets"][0]
        spell = action["id"]
        if not spell.get("spellId") or not (target["casts"] or target["damage"]):
            continue
        key = (OVERLOAD if spell["tag"] == 6 else SPELLS)[spell["spellId"]]
        if not spell["tag"]:
            casts[key] += target["casts"] / n
        if target["damage"]:
            damage[key] += target["damage"] / DURATION / n
        for category, suffix in (("0", ""), ("4", "-tick")):
            if category in target["ranges"]:
                normal[key + suffix] = target["ranges"][category]["avg"]
    for resource in actor["resources"]:
        if resource["type"] == "ResourceTypeMana" and resource["gain"] < 0:
            key = SPELLS[resource["id"]["spellId"]]
            spend[key] -= resource["gain"] / n
            costs[key] = -resource["gain"] / resource["events"]
    return dict(dps=actor["dps"]["avg"], spellDps=damage, casts=casts, normal=normal,
                spent=sum(spend.values()), spending=spend, costs=costs)


# Positions follow WoWSims proto/shaman.proto. Empty positions must stay unspent.
TREES = (
    "convection concussion - - elemental-alacrity call-of-flame elemental-focus - trial-by-fire "
    "eye-of-the-storm earthbound - call-of-thunder lightning-overload elemental-fury elemental-mastery",
    "- thundering-strikes",
    "- tidal-focus mindfulness natural-grace totemic-focus - - - water-shield - - mana-tide-totem",
)


def local(base, config, n):
    body = api(base, PATH + "defaults?raid=true")
    player = config["player"]
    stats = player["bonusStats"]["stats"]
    ranks = {key: int(rank) for tree, digits in zip(TREES, player["talentsString"].split("-"))
             for key, rank in zip(tree.split(), digits) if rank != "0"}
    if not body["useRaidRotation"] or sum(ranks.values()) != 51 or body["talents"]["ranks"] != ranks:
        raise ValueError("Elemental raid rank mismatch")
    if stats[5] != 700 or stats[31] not in (0, 600) or body["durationSeconds"] != DURATION:
        raise ValueError("Unexpected stat budget or duration")
    matched = profile("elemental", stats[31], False)
    body.update({key: matched[key] for key in ("inputLatencyMs", "character", "spellCritPercent", "maintainCurseOfElements")})
    damage, casts, normal, hits, spend, costs = Counter(), Counter(), Counter(), Counter(), Counter(), {}
    total = 0
    for seed in range(SEED, SEED + n):
        body["seed"] = seed
        result = api(base, PATH + "run", body)
        if result["maximumMana"] != 6026 or result["spellPower"] != 700:
            raise ValueError("WarcraftSim stat mismatch")
        total += result["dps"]
        for e in result["run"]["timeline"]:
            key = e["abilityKey"]
            if e["type"] == 4 and key in SPELLS.values():
                casts[key] += 1
            if e["type"] == 6:
                damage[key] += e["amount"]
                if e["resultKey"] == "hit":
                    name = key + ("-tick" if e["isPeriodic"] else "")
                    normal[name] += e["amount"]
                    hits[name] += 1
            if e["type"] == 8 and e["resourceKey"] == "mana" and e["amount"] < 0:
                spend[key] -= e["amount"]
                costs[key] = -e["amount"]
    return dict(dps=total/n, spellDps={k: v / n / DURATION for k, v in damage.items()},
                casts={k: v / n for k, v in casts.items()}, normal={k: v / hits[k] for k, v in normal.items()},
                spent=sum(spend.values()) / n, spending={k: v / n for k, v in spend.items()}, costs=costs)


if __name__ == "__main__":
    options = args()
    for mp5 in (0, 600):
        config = parse(options.cli, ROOT / "ele-raid.siml")
        config["player"]["bonusStats"]["stats"][31] = mp5
        ref = wow(config, options.cli, options.iterations)
        sim = local(options.api, config, options.iterations)
        for engine in (sim, ref):
            if abs(sum(engine["spellDps"].values()) - engine["dps"]) > .01:
                raise ValueError("Elemental damage does not reconcile")
        if options.iterations >= 100:
            for metric in ("costs", "casts", "spellDps"):
                if sim[metric].keys() != ref[metric].keys():
                    raise ValueError(f"Different actions in {metric}")
        for name in sim["costs"].keys() & ref["costs"].keys():
            if abs(sim["costs"][name] - ref["costs"][name]) > .001:
                raise ValueError(f"Mana price mismatch for {name}")
        print(json.dumps(dict(mp5=mp5, iterations=options.iterations, reference=ref, warcraftSim=sim,
                              gap=100 * (sim["dps"] / ref["dps"] - 1))), flush=True)
