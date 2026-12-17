"""Compare full Forever 51-point Warrior presets and explicit raid priorities."""
from collections import Counter
import json

from paired import DURATION, ROOT, SEED, api, args, parse, reference
from warrior import NAMES, profile

PRESETS = {"arms": "arms", "fury": "fury-2h", "dual": "fury-dual"}
ACTIONS = {**NAMES, 25286: "heroic-strike", 11585: "overpower", 20662: "execute",
           11605: "slam", 11574: "rend", 1310222: "spearing-strike", 412609: "deep-wounds",
           1329555: "reckless-swings", 2687: "bloodrage", 18499: "berserker-rage",
           12328: "death-wish", 2457: "enter-battle-stance", 2458: "enter-berserker-stance"}


def name(action):
    if action.get("otherId") == "OtherActionAttack":
        return "off-hand-auto" if action["tag"] == 15 else "main-hand-auto"
    if action["spellId"] == 1680 and action["tag"] == 15:
        return "whirlwind-off"
    return ACTIONS[action["spellId"]]


def average(totals, n):
    return {k: v / n for k, v in totals.items()}


def wow(r, n):
    if "MAP: 1200.0," not in r["logs"] or "of 10000 total" not in r["logs"]:
        raise ValueError("Unexpected reference budget")
    player = r["raidMetrics"]["parties"][0]["players"][0]
    normal, casts, damage = {}, {}, {}
    for action in player["actions"]:
        t = action["targets"][0]
        if not t["damage"] and (not t["casts"] or action["id"].get("otherId")):
            continue
        key = name(action["id"])
        if t["casts"] and key != "deep-wounds":
            casts[key] = t["casts"] / n
        if t["damage"]:
            damage[key] = t["damage"] / n / DURATION
        for category in ("0", "4"):
            if category in t["ranges"]:
                normal[key] = t["ranges"][category]["avg"]
    rage = [r for r in player["resources"] if r["type"] == "ResourceTypeRage"]
    paid = {name(r["id"]): -r["gain"] / n for r in rage if r["gain"] < 0}
    refund = sum(r["actualGain"] for r in rage if r["id"].get("otherId") == "OtherActionRefund")
    return dict(dps=player["dps"]["avg"], casts=casts, normal=normal, spellDps=damage,
                spent=sum(paid.values()), spending=paid, refunded=refund / n)


def raid_profile(base, spec, talent_string):
    builds = api(base, "/api/sim/warrior/talent-catalog")["raidPresets"]
    preset = next(p for p in builds if p["id"] == PRESETS[spec])
    if preset["talentString"] != talent_string or sum(preset["talentRanks"].values()) != 51:
        raise ValueError("Unexpected talent allocation")
    body = profile(spec, 1)
    body.update(useRaidRotation=True, talentMode="tree", talentRanks=preset["talentRanks"],
                maximumHealth=10000, enableStanceDancing=True, maximumRageForOverpowerDance=25,
                stanceSwitchGlobalCooldownSeconds=1, rotationMode="automatic", customRotation=[],
                useSlam=spec != "dual", useRend=spec == "arms", useBloodrage=True,
                useHeroicStrike=True, heroicStrikeMinimumRage=50, useExecute=True,
                executePhaseDurationSeconds=36)
    return body


def local(base, body, n):
    damage, normal, hits, casts, paid = (Counter() for _ in range(5))
    dps = refund = 0
    # A multi-iteration request retains only a representative timeline.
    for seed in range(SEED, SEED + n):
        body["seed"] = seed
        r = api(base, "/api/sim/warrior/run", body)
        if r["effectiveCharacterStats"]["attack-power"] != 1200:
            raise ValueError("Unexpected local attack power")
        dps += r["meanDps"]
        for e in r["batch"]["representativeRun"]["timeline"]:
            key = e["abilityKey"] or ""
            if e["type"] == 4 and key in ACTIONS.values() and key != "deep-wounds":
                casts[key] += 1
            if e["type"] == 6:
                if key.endswith("-auto") or key == "heroic-strike":
                    casts[key] += 1
                elif key == "whirlwind" and e["weaponHandKey"] == "off-hand":
                    key = "whirlwind-off"
                damage[key] += e["amount"]
                if e["resultKey"] == "hit" and e["amount"] > 0:
                    normal[key] += e["amount"]
                    hits[key] += 1
            if e["resourceKey"] == "rage":
                if key.endswith("-refund") or (key == "heroic-strike" and e["amount"] > 0):
                    refund += e["amount"]
                if e["amount"] < 0:
                    paid[key] -= e["amount"]
    return dict(dps=dps / n, casts=average(casts, n), normal={k: v / hits[k] for k, v in normal.items()},
                spellDps=average(damage, n * DURATION), spent=sum(paid.values()) / n,
                spending=average(paid, n), refunded=refund / n)


if __name__ == "__main__":
    options = args()
    for spec in PRESETS:
        config = parse(options.cli, ROOT / f"warrior-raid-{spec}.siml")
        body = raid_profile(options.api, spec, config["player"]["talentsString"])
        ref = wow(reference(options.cli, config, options.iterations), options.iterations)
        sim = local(options.api, body, options.iterations)
        print(json.dumps(dict(spec=spec, iterations=options.iterations, reference=ref, warcraftSim=sim,
                              gap=100 * (sim["dps"] / ref["dps"] - 1))), flush=True)
