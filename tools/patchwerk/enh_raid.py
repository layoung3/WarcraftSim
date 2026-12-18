"""Compare full 17/33/1 Enhancement against WoWSims Forever v1.0.80."""
from collections import Counter
import json
from paired import DURATION, ROOT, SEED, api, args, parse, reference

NAMES = {17364: "stormstrike", 10414: "earth-shock", 15208: "maelstrom-lightning-bolt",
         425336: "rage-of-the-farseer", 10448: "flame-shock", 10587: "magma-totem",
         408345: "fire-nova", 439440: "windfury-weapon-extra"}
PATH = "/api/sim/enhancement-shaman/"


# Occupied slots in the three upstream trees through the last allocated point.
TREES = (
    "convection concussion elemental-devastation reverberation elemental-alacrity call-of-flame "
    "elemental-focus elemental-warding trial-by-fire",
    "earths-grasp thundering-strikes ancestral-knowledge guardian-totems mental-dexterity improved-lightning-shield "
    "elemental-weapons shamanistic-focus anticipation toughness flurry stormstrike improved-ghost-wolf "
    "spirit-weapons mental-quickness improved-stormstrike maelstrom-weapon rage-of-the-farseer",
    "improved-healing-wave tidal-focus",
)


def profile(base, supported):
    body = api(base, PATH + "defaults?raid=true")
    if not body["useRaidRotation"] or not body["useClassWideTalents"] or body["mainHandImbue"] != "windfury":
        raise ValueError("Missing Enhancement raid settings")
    body.update(inputLatencyMs=0, captureTimeline=True, targetArmor=240 if supported else 3500,
                weaponMinDamage=152, weaponMaxDamage=255, weaponSpeedSeconds=3.6,
                useManualCombatAssumptions=True, baseMeleeHitPercent=100,
                baseSpellHitPercent=93, criticalChancePercent=1.7 + 49 * .0508 + 12 - 4.8)
    body["tuning"]["spellCritPercent"] = 2.3 + 363 * .0169 + 12
    body["tuning"]["manaRegenPerSecond"] = 6.25 + 103 / 8
    body["character"]["race"] = "orc"
    # WoWSims includes the first 20 Intellect in base mana. The local formula
    # starts above 20, so -144 here matches the reference's -164 adjustment.
    body["character"]["baseStats"]["values"] = {
        "attack-power": 1318 if supported else 1118, "spell-power": 800 if supported else 700,
        "intellect": 330, "mp5": 600 if supported else 100, "mana": -144}
    return body


def local(base, supported, n, body):
    damage, casts, paid, amounts, hits = (Counter() for _ in range(5))
    for seed in range(SEED, SEED + n):
        body["seed"] = seed
        result = api(base, PATH + "run", body)
        expected = (1681, 908.9, 6521) if supported else (1481, 808.9, 6521)
        if (result["attackPower"], result["spellPower"], result["maximumMana"]) != expected:
            raise ValueError("Unexpected Enhancement stat budget")
        damage.update(result["damageByAbility"])
        for e in result["run"]["timeline"]:
            key = e["abilityKey"]
            if e["type"] == 4:
                casts[key] += 1
            if e["type"] == 6:
                if key in ("main-hand-auto", "windfury-weapon-extra"):
                    casts[key] += 1
                if e["resultKey"] == "hit":
                    name = key + ("-tick" if e["isPeriodic"] and key == "flame-shock" else "")
                    hits[name] += 1
                    amounts[name] += e["amount"]
            if e["type"] == 8 and e["resourceKey"] == "mana" and e["amount"] < 0:
                paid[key] -= e["amount"]
    return dict(dps=sum(damage.values()) / n / DURATION,
                casts={k: v / n for k, v in casts.items()},
                normal={k: amounts[k] / hits[k] for k in hits},
                spellDps={k: v / n / DURATION for k, v in damage.items()},
                spent={k: v / n for k, v in paid.items()})


def benchmark(cli, supported, n, body):
    config = parse(cli, ROOT / "enh-raid.siml")
    player = config["player"]
    ranks = {key: int(rank) for tree, digits in zip(TREES, player["talentsString"].split("-"), strict=True)
             for key, rank in zip(tree.split(), digits, strict=True) if rank != "0"}
    if ranks != body["talents"]["ranks"] or sum(ranks.values()) != 51:
        raise ValueError("Talent ranks differ between profiles")
    if (player["equipment"]["items"][14]["id"] != 19323 or
            player["enhancementShaman"]["options"]["classOptions"]["imbueMh"] != "WindfuryWeapon"):
        raise ValueError("Expected The Unstoppable Force with Windfury")
    if supported:
        stats = player["bonusStats"]["stats"]
        stats[14] += 200
        stats[5] += 100
        stats[31] += 500
        config["encounter"]["targets"][0]["stats"][27] = 240
    result = reference(cli, config, n)
    expected = "MAP: 1681.0, RAP: 0.0, SP: 908.9," if supported else "MAP: 1481.0, RAP: 0.0, SP: 808.9,"
    if expected not in result["logs"] or "of 6521 total" not in result["logs"]:
        raise ValueError("Unexpected WoWSims stat budget")
    actor = result["raidMetrics"]["parties"][0]["players"][0]
    casts, normal, damage = Counter(), {}, Counter()
    for action in actor["actions"]:
        t = action["targets"][0]
        if not t["casts"] and not t["damage"]:
            continue
        key = "main-hand-auto" if "otherId" in action["id"] else NAMES[action["id"]["spellId"]]
        casts[key] += (t["hits"] + t["crits"] + t["dodges"] + t["misses"]
                       if key == "windfury-weapon-extra" else t["casts"]) / n
        damage[key] += t["damage"] / n / DURATION
        for category, suffix in (("0", ""), ("4", "-tick")):
            if category in t["ranges"]:
                normal[key + suffix] = t["ranges"][category]["avg"]
    paid = {NAMES[r["id"]["spellId"]]: -r["gain"] / n for r in actor["resources"]
            if r["type"] == "ResourceTypeMana" and r["gain"] < 0}
    return dict(dps=actor["dps"]["avg"], casts=casts, normal=normal, spellDps=damage, spent=paid)


if __name__ == "__main__":
    opts = args()
    for support in (False, True):
        request = profile(opts.api, support)
        ref = benchmark(opts.cli, support, opts.iterations, request)
        sim = local(opts.api, support, opts.iterations, request)
        if opts.iterations >= 100 and (ref["casts"].keys() != sim["casts"].keys() or
                                       ref["spent"].keys() != sim["spent"].keys()):
            raise ValueError("Action or resource sets differ")
        print(json.dumps(dict(spec="enhancement", supported=support, iterations=opts.iterations, reference=ref,
                              warcraftSim=sim, gap=100 * (sim["dps"] / ref["dps"] - 1))), flush=True)
