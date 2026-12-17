"""Compare three level 60 stationary ranged profiles with WoWSims Forever."""
from collections import Counter
import json
from paired import ROOT, SEED, DURATION, args, api, parse, reference

PROFILES = {
    "marksmanship": ("hunter.siml", {"improved-concussive-shot": 5, "improved-stings": 3, "efficiency": 5}),
    "survival": ("hunter-sv.siml", {"deflection": 5, "survivalist": 5, "surefooted": 3}),
    "beast-mastery": ("hunter-bm.siml", {"deadly-aspects": 5, "endurance-training": 5, "unleashed-fury": 5}),
}
NAMES = {25295: "serpent-sting", 14287: "arcane-shot", 20904: "aimed-shot",
         17261: "pet-bite", 3009: "pet-claw", 23110: "dash",
         "OtherActionShoot": "auto-shot", "OtherActionAttack": "pet-auto"}


def setup(base, spec, mp5):
    path = f"/api/sim/{spec}-hunter/"
    body = api(base, path+"defaults")
    body.update(inputLatencyMs=0, projectileDistanceYards=12, durationSeconds=DURATION, additionalTargets=0,
                captureTimeline=True, targetMaximumHealth=10000000,
                useMultiShot=False, useRapidFire=False, useFireTraps=False,
                applyHuntersMark=False, targetIsTracked=False)
    body["talents"]["ranks"] = PROFILES[spec][1]
    t = body["tuning"]
    t.update(targetArmor=0, rangedAttackPower=1000)
    if spec == "beast-mastery":
        body.update(useSummonHawk=False, useBestialWrath=False, useIntimidation=False,
                    usePetSpecial=False, petEngagementDelaySeconds=.5)
        # Level-60 creature table and EV-0071 split 30% AP and 70% weapon damage.
        dps = 72.54349517822266
        t.update(hunterMana=6026, hunterSpiritRegenPerSecond=15, hunterWeaponMin=42, hunterWeaponMax=79, hunterWeaponSpeed=3,
                 hunterHitPercent=100, hunterCriticalPercent=0, hunterMeleeCriticalPercent=0, hunterMp5=mp5,
                 petBaseAttackPower=.3*14*dps, petDamageMin=.7*2*.8*dps, petDamageMax=.7*2*1.2*dps,
                 petHitPercent=100, petAvoidancePercent=6.5, petAttacksFromBehind=True)
    else:
        t.update(hitChancePercent=100, criticalChancePercent=0, maximumMana=6026, spiritRegenPerSecond=15, manaPerFiveSeconds=mp5)
        if spec == "survival":
            body.update(combatMode="ranged", scriptedAvoidanceEverySeconds=None)
            t.update(rangedWeaponMinDamage=42, rangedWeaponMaxDamage=79, rangedWeaponSpeedSeconds=3)
        else:
            body["talents"].update(marksmanshipPointsSpent=13, beastMasteryPointsSpent=0)
            body.update(useSniperShot=False)
            t.update(weaponMinDamage=42, weaponMaxDamage=79, weaponSpeedSeconds=3)
    return path+"run", body


def metrics(dps, casts, damage, hits, costs, n):
    return dict(dps=round(dps, 3), counts={k: v/n for k,v in casts.items()},
                meanDamage={k: round(v/hits[k], 3) for k,v in damage.items() if hits[k]},
                spend={k: round(v/n, 3) for k,v in costs.items()})


def simulate(base, spec, mp5, n):
    path, body = setup(base, spec, mp5)
    casts, damage, hits, costs = Counter(), Counter(), Counter(), Counter()
    dps = 0
    for i in range(n):
        body["seed"] = SEED+i
        result = api(base, path, body)
        dps += result["dps"]
        for event in result["run"]["timeline"]:
            key = event["abilityKey"]
            if key == "pet-melee":
                key = "pet-auto"
            if event["type"] == 4:
                casts[key] += 1
            if event["type"] == 6 and key in ("auto-shot", "pet-auto"):
                casts[key] += 1
            if event["type"] == 6 and event["amount"] > 0:
                hits[key] += 1
                damage[key] += event["amount"]
            if event["type"] == 8 and event["amount"] < 0:
                costs[key] -= event["amount"]
    if abs(sum(damage.values())/DURATION-dps) > .01*n:
        raise ValueError("Timeline damage mismatch")
    return metrics(dps/n, casts, damage, hits, costs, n)


def compare(cli, spec, mp5, n):
    config = parse(cli, ROOT / PROFILES[spec][0])
    stats = config["player"]["bonusStats"]["stats"]
    assert stats[31] == 100
    stats[31] = mp5
    result = reference(cli, config, n)
    if "of 6026 total" not in result["logs"] or "RAP: 1000.0," not in result["logs"]:
        raise ValueError("Reference mana or ranged attack power mismatch")
    player = result["raidMetrics"]["parties"][0]["players"][0]
    casts, damage, hits, costs = Counter(), Counter(), Counter(), Counter()
    for actor in [player, *player["pets"]]:
        for action in actor["actions"]:
            target = action["targets"][0]
            if target["damage"]:
                key = NAMES[action["id"].get("spellId") or action["id"]["otherId"]]
                damage[key] += target["damage"]
                casts[key] += target["casts"]
                hits[key] += sum(v["aggregatorData"]["n"] for v in target["ranges"].values())
        for resource in actor["resources"]:
            if resource["gain"] < 0:
                costs[NAMES[resource["id"]["spellId"]]] -= resource["gain"]
    return metrics(player["dps"]["avg"], casts, damage, hits, costs, n)


if __name__ == "__main__":
    options = args()
    for mp5 in (100, 600):
        for spec in PROFILES:
            ref = compare(options.cli, spec, mp5, options.iterations)
            local = simulate(options.api, spec, mp5, options.iterations)
            print(json.dumps(dict(spec=spec, mp5=mp5, iterations=options.iterations,
                                  reference=ref, warcraftSim=local,
                                  gap=round(100*(local["dps"]/ref["dps"]-1), 2))), flush=True)
