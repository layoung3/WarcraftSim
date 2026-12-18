"""Fixed Night Elf Cat raid builds, matched to WoWSims Forever's Adaptive Cat priority."""
from collections import Counter
import json

from paired import api, args, DURATION, parse, reference, ROOT, SEED

TREES = (
    "starlight-wrath genesis moonglow moon-and-stars natures-majesty natures-reach",
    "ferocity furor feral-swiftness feral-instinct brutal-impact thick-hide shredding-attacks "
    "savage-fury feral-charge sharpened-claws predatory-strikes lacerate predatory-discipline "
    "blood-frenzy leader-of-the-pack natural-instinct rend-and-tear natural-reaction primal-bite shifting-power",
    "natures-focus heart-of-the-wild naturalist")
SPELLS = {9907: "faerie-fire", 9904: "rake", 9830: "shred", 9896: "rip", 22829: "ferocious-bite",
          1322605: "shifting-power", 29166: "innervate", 768: "cat-form", 17056: "furor"}
PATH = "/api/sim/feral-druid/"


def profile(opts, supported):
    config = parse(opts.cli, ROOT / "feral-raid.siml")
    body = api(opts.api, PATH + "defaults?raid=true")
    player = config["player"]
    ranks = {key: int(rank) for tree, digits in zip(TREES, player["talentsString"].split("-"))
             for key, rank in zip(tree.split(), digits) if rank != "0"}
    if sum(ranks.values()) != 51 or ranks != body["talents"]["ranks"] or not body["useRaidRotation"]:
        raise ValueError("Expected Cat 8/33/10")
    stats = player["bonusStats"]["stats"]
    armor = config["encounter"]["targets"][0]["stats"]
    if [stats[k] for k in (14, 17, 18, 31)] != [800, 100, 140, 0] or armor[27] != 3500:
        raise ValueError("Unexpected attack budget")
    if supported:
        stats[14] += 200
        stats[18] += 70
        stats[31] += 500
        armor[27] -= 5 * 450 + 505  # Sunder and Recklessness. The Cat adds Faerie Fire.
    body.update(inputLatencyMs=0, captureTimeline=True, durationSeconds=DURATION, targetArmor=armor[27],
                raidCasterAttackPower=140 + stats[14], raidMp5=stats[31], targetMaximumHealth=10000000)
    body["tuning"].update(attackPower=325 + stats[14], meleeCritPercent=1.35 + stats[18] / 14)
    return config, body


def wow(result, n):
    actor = result["raidMetrics"]["parties"][0]["players"][0]
    casts, normal, damage = {}, {}, {}
    for action in actor["actions"]:
        target = action["targets"][0]
        if not target["casts"]:
            continue
        key = ("feral-auto" if action["id"].get("otherId") == "OtherActionAttack"
               else SPELLS[action["id"]["spellId"]])
        casts[key] = target["casts"] / n
        damage[key] = target["damage"] / n / DURATION
        for cat, suffix in (("0", ""), ("4", "-tick")):
            if cat in target["ranges"]:
                normal[key + suffix] = target["ranges"][cat]["avg"]
    spent = {SPELLS[r["id"]["spellId"]]: -r["gain"] / n for r in actor["resources"]
             if r["type"] in ("ResourceTypeMana", "ResourceTypeEnergy") and r["gain"] < 0}
    return summarize(actor["dps"]["avg"], casts, normal, damage, spent)


def local(opts, body):
    n = opts.iterations
    damage, casts, spent, hits, amounts = (Counter() for _ in range(5))
    for seed in range(SEED, SEED + n):
        body["seed"] = seed
        res = api(opts.api, PATH + "run", body)
        damage.update(res["damageByAbility"])
        for e in res["run"]["timeline"]:
            key = e["abilityKey"]
            if e["type"] == 4 or (e["type"] == 6 and key == "feral-auto"):
                casts[key] += 1
            if e["type"] == 6 and e["resultKey"] == "hit" and e["amount"] > 0:
                name = key + ("-tick" if e["isPeriodic"] else "")
                hits[name] += 1
                amounts[name] += e["amount"]
            if e["type"] == 8 and e["resourceKey"] in ("mana", "energy") and e["amount"] < 0:
                spent[key] -= e["amount"]
    return summarize(sum(damage.values()) / n / DURATION, {k: v / n for k, v in casts.items()},
                     {k: amounts[k] / hits[k] for k in hits}, {k: v / n / DURATION for k, v in damage.items()},
                     {k: v / n for k, v in spent.items()})


def summarize(dps, casts, normal, damage, spent):
    mana = 0
    for key, cost in (("shifting-power", 684), ("cat-form", 684), ("innervate", 62)):
        if abs(spent.get(key, 0) - cost * casts.get(key, 0)) > .001:
            raise ValueError(f"Unexpected cost per cast for {key}")
        mana += spent.get(key, 0)
    energy = sum(spent.values()) - mana - spent.get("furor", 0)
    return dict(dps=dps, casts=casts, normal=normal, spellDps=damage, spent=spent, mana=mana, energy=energy)


if __name__ == "__main__":
    opts = args()
    for supported in (False, True):
        config, body = profile(opts, supported)
        result = reference(opts.cli, config, opts.iterations)
        if f'MAP: {body["tuning"]["attackPower"] + 106}.0,' not in result["logs"]:
            raise ValueError("Unexpected Cat attack power")
        ref = wow(result, opts.iterations)
        sim = local(opts, body)
        print(json.dumps(dict(spec="feral", supported=supported, iterations=opts.iterations, reference=ref,
                              warcraftSim=sim, gap=100 * (sim["dps"] / ref["dps"] - 1))), flush=True)
