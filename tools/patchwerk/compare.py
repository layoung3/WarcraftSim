"""Run matched 180-second single-target checks against the WoWSims Forever CLI."""
import argparse
import json
import statistics
import subprocess
import tempfile
from collections import Counter
from pathlib import Path
from urllib.request import Request, urlopen

ROOT = Path(__file__).resolve().parent
SPELLS = {9835: "moonfire", 24977: "insect-swarm", 9912: "wrath", 9876: "starfire",
          10448: "flame-shock", 10605: "chain-lightning", 15208: "lightning-bolt"}
COPIES = {15208: "lightning-overload-bolt", 10605: "lightning-overload-chain"}
SEED = 41001
DURATION = 180


def reference(cli, spec, iterations, mp5, filler, adaptive=False):
    config = "balance-adaptive" if adaptive else spec
    parsed = json.loads(subprocess.check_output(
        [cli, "siml", "parse", "-json", ROOT / f"{config}.siml"]))
    player = parsed["player"]
    # WoWSims proto StatMP5. Reject unexpected stat layouts.
    stats = player["bonusStats"]["stats"]
    if stats[31] != 600 or stats[5] != 700 or parsed["encounter"]["duration"] != DURATION:
        raise ValueError("Unexpected SIML settings")
    stats[31] = mp5
    if filler:
        rows = player["rotation"]["priorityList"]
        player["rotation"]["priorityList"] = [rows[-1]]
    payload = dict(raid=dict(parties=[dict(players=[player])], debuffs=parsed["debuffs"]),
                   encounter=parsed["encounter"],
                   simOptions=dict(iterations=iterations, randomSeed=SEED, debugFirstIteration=True))
    with tempfile.TemporaryDirectory() as tmp:
        path = Path(tmp) / "input.json"
        path.write_text(json.dumps(payload))
        result = json.loads(subprocess.check_output([cli, "sim", "--infile", path]))
    if result["error"] or result["iterationsDone"] != iterations:
        raise RuntimeError(result["error"] or "Incomplete reference run")
    if "of 6026 total" not in result["logs"] or "SP: 700.0," not in result["logs"]:
        raise ValueError("Reference mana or spell power mismatch")
    actor = result["raidMetrics"]["parties"][0]["players"][0]
    normal = {}
    damage, casts = Counter(), Counter()
    for action in actor["actions"]:
        target = action["targets"][0]
        if not target["damage"]:
            continue
        spell = action["id"]
        name = (COPIES if spell["tag"] == 6 else SPELLS)[spell["spellId"]]
        for category, suffix in (("0", ""), ("4", "-tick")):
            if category in target["ranges"]:
                normal[name + suffix] = target["ranges"][category]["avg"]
        if spell["tag"] != 6:
            casts[name] += target["casts"] / iterations
        damage[name] += target["damage"] / iterations / DURATION
    spend = {SPELLS[r["id"]["spellId"]]: -r["gain"] / iterations
             for r in actor["resources"] if r["type"] == "ResourceTypeMana" and r["gain"] < 0}
    return dict(normal=normal, manaSpent=spend, dps=actor["dps"]["avg"], sd=actor["dps"]["stdev"], casts=casts, spellDps=damage)


def profile(spec, mp5, filler):
    druid = spec == "balance"
    stats = {"intellect": 300 if druid else 330, "spirit": 200, "spell-power": 700,
             "hit-rating": 100, "critical-strike-rating": 42, "mp5": mp5}
    character = dict(classKey="druid" if druid else "shaman", specializationKey=spec, level=60,
                     race="night-elf" if druid else "orc", rulesetKey="wow-forever",
                     baseStats=dict(values=stats), equipment=dict(items=[]))
    common = dict(inputLatencyMs=0, durationSeconds=DURATION, captureTimeline=True, targetMaximumHealth=10000000,
                  character=character, baseSpellHitPercent=83, spellCritPercent=1.8 if druid else 2.3,
                  maintainCurseOfElements=True, majorManaPotionCharges=0)
    if druid:
        ranks = {"starlight-wrath": 5, "genesis": 5, "moonglow": 3, "moon-and-stars": 2,
                 "natures-majesty": 2, "natures-reach": 2, "natures-splendor": 1, "insect-swarm": 1,
                 "vengeance": 5, "natures-grace": 1, "eclipse": 3, "dreamstate": 2, "moonkin-form": 1,
                 "natures-focus": 5, "heart-of-the-wild": 5, "naturalist": 5, "reflection": 3}
        return dict(common, talents=dict(useBuild71427=True, balancePointsSpent=33,
                    restorationPointsSpent=18, ranks=ranks), useInnervate=False,
                    rotationPolicy="legacy", starfireOnlyWithEclipse=True, conserveManaForEncounter=False,
                    customPriority=["wrath"] if filler else [], useSpiritBasedManaRegen=True,
                    tuning=dict(starfireDamage=477.4, starfireMana=315))
    ranks = {"convection": 5, "concussion": 5, "elemental-alacrity": 3, "call-of-flame": 3,
             "elemental-focus": 1, "trial-by-fire": 2, "eye-of-the-storm": 3, "call-of-thunder": 1,
             "lightning-overload": 3, "elemental-fury": 5, "elemental-mastery": 1,
             "thundering-strikes": 5, "tidal-focus": 5, "mindfulness": 3,
             "natural-grace": 1, "totemic-focus": 5}
    return dict(common, talents=dict(elementalPointsSpent=32, enhancementPointsSpent=5,
                restorationPointsSpent=14, ranks=ranks), useSpiritManaRegen=True,
                useElementalMastery=False, useSearingTotem=False, useManaSpringTotem=False,
                useLavaBurst=False, tuning=dict(flameShockDirectDamage=253.5,
                flameShockTickDamage=64, flameShockMana=345),
                customPriority=["lightning-bolt"] if filler else ["flame-shock", "chain-lightning", "lightning-bolt"])


def local(base, spec, iterations, mp5, filler, adaptive=False):
    endpoint = "balance-druid" if spec == "balance" else "elemental-shaman"
    url = base.rstrip("/") + "/api/sim/" + endpoint + "/run"
    body = profile(spec, mp5, filler)
    if adaptive:
        body["rotationPolicy"] = "adaptive"
    damage, casts = Counter(), Counter()
    values, mana = [], []
    normal, counts, spend = Counter(), Counter(), Counter()
    for seed in range(SEED, SEED + iterations):
        body["seed"] = seed
        with urlopen(Request(url, json.dumps(body).encode(), {"Content-Type": "application/json"}), timeout=30) as response:
            result = json.load(response)
        if result["maximumMana"] != 6026 or result["spellPower"] != 700:
            raise ValueError("WarcraftSim mana or spell power mismatch")
        if spec == "balance" and not filler:
            completed = sum(event["type"] == 4 and event["abilityKey"] == "starfire"
                            for event in result["run"]["timeline"])
            if result["eclipseEmpoweredStarfires"] != completed:
                raise ValueError(f"Unempowered Starfire on seed {seed}")
        values.append(result["dps"])
        mana.append(result["endingMana"])
        for event in result["run"]["timeline"]:
            if event["type"] == 6:
                damage[event["abilityKey"]] += event["amount"]
                if event["resultKey"] == "hit":
                    name = event["abilityKey"] + ("-tick" if event["isPeriodic"] else "")
                    normal[name] += event["amount"]
                    counts[name] += 1
            elif event["type"] == 4 and event["abilityKey"] in SPELLS.values():
                casts[event["abilityKey"]] += 1
            elif event.get("resourceKey") == "mana" and event.get("amount", 0) < 0:
                spend[event["abilityKey"]] -= event["amount"]
    return dict(dps=statistics.mean(values), sd=statistics.pstdev(values),
                casts={k: v / iterations for k, v in casts.items()},
                normal={k: v / counts[k] for k, v in normal.items()},
                manaSpent={k: v / iterations for k, v in spend.items()},
                spellDps={k: v / iterations / DURATION for k, v in damage.items()},
                endingMana=statistics.mean(mana))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("api")
    parser.add_argument("cli")
    parser.add_argument("--iterations", type=int, default=500)
    parser.add_argument("--adaptive-balance", action="store_true",
                        help="Run just the current Balance priorities at both regeneration rates")
    args = parser.parse_args()
    if args.iterations < 1:
        parser.error("iterations must be positive")
    cases = [(100, False), (600, False)] if args.adaptive_balance else [(600, False), (600, True), (100, False)]
    for mp5, filler in cases:
        for spec in (("balance",) if args.adaptive_balance else ("elemental", "balance")):
            ref = reference(args.cli, spec, args.iterations, mp5, filler, args.adaptive_balance)
            sim = local(args.api, spec, args.iterations, mp5, filler, args.adaptive_balance)
            for run in (ref, sim):
                if abs(sum(run["spellDps"].values()) - run["dps"]) > .01:
                    raise ValueError("Damage breakdown does not reconcile")
                if run["casts"].keys() != ref["casts"].keys():
                    raise ValueError("The engines used different spells")
            print(json.dumps(dict(spec=spec, adaptive=args.adaptive_balance, mp5=mp5, filler=filler, iterations=args.iterations,
                                  reference=ref, warcraftSim=sim, gap=100*(sim["dps"]/ref["dps"]-1))), flush=True)
