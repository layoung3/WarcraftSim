"""Compare Warrior core priorities with WoWSims Forever."""
from collections import Counter
import json

from paired import DURATION, ROOT, SEED, api, args, reference

NAMES = {21553: "mortal-strike", 23894: "bloodthirst", 1680: "whirlwind"}


def profile(spec, iterations):
    if spec == "dual":
        return dict(profile("fury", iterations), useBloodrage=True, dualWield=True, isTwoHanded=False,
                    mainHandMinimumDamage=59, mainHandMaximumDamage=111, mainHandSpeedSeconds=2.6,
                    offHandMinimumDamage=61, offHandMaximumDamage=115, offHandSpeedSeconds=2.3,
                    offHandWeaponType="axe")
    arms = spec == "arms"
    # Align final attack tables. WarriorSimRequest takes sheet values before
    # stance and its own 15-point defense gap adjustment (0.30 crit, 0.60 dodge).
    # Human 80 Agi + racial + rating + Berserker - 4.8 suppression = 13.2%.
    return dict(preset=spec, durationSeconds=DURATION, inputLatencyMs=0, seed=SEED,
                iterations=iterations, captureRepresentativeTimeline=True,
                mainHandMinimumDamage=92, mainHandMaximumDamage=139,
                mainHandSpeedSeconds=3.7, isTwoHanded=True, mainHandWeaponType="axe",
                attackPower=1200, meleeHitPercent=10, meleeCritPercent=10.5,
                targetDodgePercent=5.9, provisionalGlancingDamageMultiplier=.65,
                startingStance="berserker", useRend=False, useExecute=False,
                useBloodrage=False, useHeroicStrike=False, deepWoundsRank=0,
                improvedOverpowerRank=0, improvedRendRank=0, impaleRank=0,
                rotationMode="custom" if arms else "automatic",
                customRotation=[dict(action="mortal-strike"), dict(action="whirlwind")] if arms else [])


def wow(options, spec):
    result = reference(options.cli, ROOT / f"warrior-{spec}.siml", options.iterations)
    if "MAP: 1200.0," not in result["logs"]:
        raise ValueError("Unexpected reference attack power")
    player = result["raidMetrics"]["parties"][0]["players"][0]
    hits, casts = {}, {}
    for action in player["actions"]:
        target = action["targets"][0]
        if not target["damage"]:
            continue
        key = action["id"]
        name = "main-hand-auto" if key.get("otherId") == "OtherActionAttack" else NAMES[key["spellId"]]
        if key["tag"] == 15:
            name = "off-hand-auto" if name == "main-hand-auto" else "whirlwind-off"
        if target["casts"]:
            casts[name] = target["casts"] / options.iterations
        if "0" in target["ranges"]:
            hits[name] = target["ranges"]["0"]["avg"]
    if spec == "dual" and "Spent 337.800 health from {SpellID: 2687}" not in result["logs"]:
        raise ValueError("Unexpected reference Bloodrage cost")
    rage = [r for r in player["resources"] if r["type"] == "ResourceTypeRage"]
    spent = sum(-r["gain"] for r in rage if r["gain"] < 0)
    refund = sum(r["actualGain"] for r in rage if r["id"].get("otherId") == "OtherActionRefund")
    return dict(dps=player["dps"]["avg"], casts=casts, normal=hits, spent=spent/options.iterations, refunded=refund/options.iterations)


def local(options, spec):
    # The batch endpoint retains just one timeline, so aggregate the same
    # consecutive seed sequence in individual runs for payment and damage data.
    body = profile(spec, 1)
    damage, counts, casts = Counter(), Counter(), Counter()
    spent = refund = dps = 0
    for seed in range(SEED, SEED + options.iterations):
        body["seed"] = seed
        result = api(options.api, "/api/sim/warrior/run", body)
        if result["effectiveCharacterStats"]["attack-power"] != 1200:
            raise ValueError("Unexpected local attack power")
        dps += result["meanDps"]
        for e in result["batch"]["representativeRun"]["timeline"]:
            key = e["abilityKey"]
            if e["type"] == 35 and key == "bloodrage" and e["amount"] != -337.8:
                raise ValueError("Unexpected local Bloodrage cost")
            if e["type"] == 6 and key in (*NAMES.values(), "main-hand-auto", "off-hand-auto"):
                if key == "whirlwind" and e["weaponHandKey"] == "off-hand":
                    key = "whirlwind-off"
                else:
                    casts[key] += 1
                if e["resultKey"] == "hit":
                    damage[key] += e["amount"]
                    counts[key] += 1
            if e["resourceKey"] == "rage" and (key or "").endswith("-refund"):
                refund += e["amount"]
            if e["resourceKey"] == "rage" and e["amount"] < 0:
                spent -= e["amount"]
    return dict(dps=dps/options.iterations, casts={k:v/options.iterations for k,v in casts.items()},
                normal={k:v/counts[k] for k,v in damage.items()}, spent=spent/options.iterations, refunded=refund/options.iterations)


if __name__ == "__main__":
    options = args()
    for spec in ("arms", "fury", "dual"):
        ref, sim = wow(options, spec), local(options, spec)
        if ref["casts"].keys() != sim["casts"].keys():
            raise ValueError("Mismatched Warrior abilities")
        print(json.dumps(dict(spec=spec, iterations=options.iterations, reference=ref, warcraftSim=sim,
                              gap=100*(sim["dps"]/ref["dps"]-1))), flush=True)
