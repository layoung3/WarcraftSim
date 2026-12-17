"""Paired diagnostics for Cat and two-handed Enhancement trainer ranks."""
from collections import Counter
import json

from paired import DURATION, ROOT, SEED, api, args, parse, reference

NAMES = {9904: "rake", 9830: "shred", 9850: "claw", 9896: "rip",
         22829: "ferocious-bite", 17364: "stormstrike", 10414: "earth-shock",
         15208: "lightning-bolt"}


def local_profile(base, spec, mp5):
    cat = spec == "feral"
    path = "/api/sim/" + ("feral-druid" if cat else "enhancement-shaman")
    body = api(base, path + "/defaults")
    body.update(durationSeconds=DURATION, inputLatencyMs=0, captureTimeline=True,
                targetMaximumHealth=10000000, targetArmor=0)
    if cat:
        # 56.6084 table DPS gives a 45–68 Cat paw, 1125 AP including form.
        body["tuning"].update(attackPower=1125, weaponDps=56.5, meleeHitPercent=93.5,
                              meleeCritPercent=11.35, shapeshiftMana=0)
        body["maximumMana"] = 2464
    else:
        body.update(weaponMinDamage=152, weaponMaxDamage=255, weaponSpeedSeconds=3.6,
                    useWindfuryWeapon=False, useWindfuryTotem=False, useRageOfTheFarseer=False,
                    useMaelstromLightningBolt=False, baseMeleeHitPercent=100,
                    baseSpellHitPercent=93, criticalChancePercent=1.7 + 49 * .0508 + 12 - 4.8)
        body["tuning"]["spellCritPercent"] = 2.3 + 330 * .0169 + 12
        body["tuning"]["manaRegenPerSecond"] = 6.25 + 103 / 8
        body["character"]["race"] = "orc"
        body["character"]["baseStats"]["values"] = {
            "attack-power": 1118, "spell-power": 700, "intellect": 330, "mp5": mp5}
        body["talents"]["ranks"] = {"stormstrike": 1}
    return path + "/run", body


def local(base, spec, mp5, n):
    path, body = local_profile(base, spec, mp5)
    damage, casts, paid, hits, amounts = (Counter() for _ in range(5))
    for seed in range(SEED, SEED + n):
        body["seed"] = seed
        result = api(base, path, body)
        if spec == "enhancement":
            if (result["attackPower"], result["spellPower"], result["maximumMana"]) != (1118, 700, 6026):
                raise ValueError("Unexpected Enhancement budget")
        damage.update(result["damageByAbility"])
        for e in result["run"]["timeline"]:
            key = e["abilityKey"]
            if e["type"] == 4 and key in NAMES.values():
                casts[key] += 1
            if e["type"] == 6:
                if key.endswith("-auto"):
                    casts[key] += 1
                if e["resultKey"] == "hit":
                    name = key + ("-tick" if e["isPeriodic"] else "")
                    hits[name] += 1
                    amounts[name] += e["amount"]
            if e["type"] == 8 and e["resourceKey"] in ("mana", "energy") and e["amount"] < 0:
                paid[key] -= e["amount"]
    return dict(dps=sum(damage.values()) / n / DURATION,
                casts={k: v / n for k, v in casts.items()},
                normal={k: amounts[k] / hits[k] for k in hits},
                spellDps={k: v / n / DURATION for k, v in damage.items()},
                spent={k: v / n for k, v in paid.items()})


def benchmark(cli, spec, mp5, n):
    config = parse(cli, ROOT / (spec + ".siml"))
    if spec == "enhancement":
        config["player"]["bonusStats"]["stats"][31] = mp5
    result = reference(cli, config, n)
    if ("MAP: 1125.0," if spec == "feral" else "MAP: 1118.0,") not in result["logs"]:
        raise ValueError("Unexpected WoWSims attack power")
    actor = result["raidMetrics"]["parties"][0]["players"][0]
    casts, normal, damage = {}, {}, {}
    for action in actor["actions"]:
        target = action["targets"][0]
        if not target["casts"]:
            continue
        if action["id"].get("otherId") == "OtherActionAttack":
            key = "feral-auto" if spec == "feral" else "main-hand-auto"
        else:
            key = NAMES[action["id"]["spellId"]]
        casts[key] = target["casts"] / n
        damage[key] = target["damage"] / n / DURATION
        for cat, suffix in (("0", ""), ("4", "-tick")):
            if cat in target["ranges"]:
                normal[key + suffix] = target["ranges"][cat]["avg"]
    paid = {NAMES[r["id"]["spellId"]]: -r["gain"] / n for r in actor["resources"]
            if r["type"] in ("ResourceTypeMana", "ResourceTypeEnergy") and r["gain"] < 0}
    return dict(dps=actor["dps"]["avg"], casts=casts, normal=normal, spellDps=damage, spent=paid)


if __name__ == "__main__":
    opts = args()
    for name, rate in [("feral", None), ("enhancement", 100), ("enhancement", 600)]:
        ref = benchmark(opts.cli, name, rate, opts.iterations)
        sim = local(opts.api, name, rate, opts.iterations)
        print(json.dumps(dict(spec=name, mp5=rate, iterations=opts.iterations, reference=ref,
                              warcraftSim=sim, gap=100 * (sim["dps"] / ref["dps"] - 1))), flush=True)
