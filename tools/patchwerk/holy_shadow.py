"""Compare Retribution and Shadow single-target damage, casts and mana use."""
import json
from collections import Counter

from paired import ROOT, SEED, DURATION, api, args, parse, reference

NAMES = {10894: "shadow-word-pain", 19280: "devouring-plague", 10947: "mind-blast",
         18807: "mind-flay", 1309636: "shadow-word-death", 20293: "seal-of-righteousness",
         20271: "judgement", 20286: "judgement-righteousness", 25713: "seal-proc-righteousness",
         10333: "holy-strike", 20924: "consecration", 1280349: "consecration", "OtherActionAttack": "main-hand-auto"}
BUILDS = "/api/forever/shared/class-builds/"
PRIEST = "/api/sim/shadow-priest/"


def profile(base, spec, mp5):
    if spec == "shadow":
        req = api(base, PRIEST + "defaults")
        req.update(inputLatencyMs=0, durationSeconds=DURATION, targetMaximumHealth=10000000,
                   maintainCurseOfElements=True, spellCritOverridePercent=10.344)
        req["talents"].update(shadowPointsSpent=37, disciplinePointsSpent=13, holyPointsSpent=1)
        req["talents"]["ranks"]["meditation"] = 3
        req["character"]["race"] = "human"
        req["character"]["baseStats"]["values"] = {
            "intellect": 330, "spirit": 200, "mana": -20, "spell-power": 700,
            "mp5": mp5, "hit-rating": 100, "critical-strike-rating": 42}
        return PRIEST + "run", req, req
    build = api(base, BUILDS + "paladin/catalog")["defaultBuild"]
    build["acceptPartialCoverage"] = True
    player = build["character"]
    player["baselineMode"] = "historical-provisional"
    player["classSettings"].update(useManualWeaponInputs=True, weaponMinDamage=92,
                                   weaponMaxDamage=139, weaponSpeedSeconds=3.7,
                                   manaRegenPerSecond=16.5)
    player["rotation"] = dict(mode="custom", priority=["seal-of-righteousness", "judgement",
                                                        "holy-strike", "consecration"])
    player["encounter"].update(durationSeconds=DURATION, targetMaximumHealth=10000000, targetArmor=0)
    return BUILDS + "simulate", build, player["encounter"]


def average(totals, n):
    return {k: round(v / n, 3) for k, v in sorted(totals.items())}


def run(options, spec, mp5):
    config = parse(options.cli, ROOT / (spec + ".siml"))
    if spec == "shadow":
        config["player"]["bonusStats"]["stats"][31] = mp5
    n = options.iterations
    ref = reference(options.cli, config, n)
    mana = 6026 if spec == "shadow" else 2367
    if f"of {mana} total" not in ref["logs"]:
        raise ValueError("Reference starting mana mismatch")
    actor = ref["raidMetrics"]["parties"][0]["players"][0]
    rd, rc, rm = Counter(), Counter(), Counter()
    for action in actor["actions"]:
        t = action["targets"][0]
        if not (t["damage"] or t["casts"]):
            continue
        name = NAMES.get(action["id"].get("spellId", action["id"].get("otherId")))
        if not name:
            if t["damage"]:
                raise ValueError(action["id"])
            continue
        rd[name] += t["damage"] / DURATION
        if t["casts"]:
            rc["judgement" if name == "judgement-righteousness" else name] += t["casts"]
    for res in actor["resources"]:
        if res["type"] == "ResourceTypeMana" and res["gain"] < 0:
            rm[NAMES[res["id"]["spellId"]]] -= res["gain"]
    path, body, encounter = profile(options.api, spec, mp5)
    ld, lc, lm = Counter(), Counter(), Counter()
    for seed in range(SEED, SEED + n):
        encounter["seed"] = seed
        local = api(options.api, path, body)
        local = local.get("simulation", local)
        if local["maximumMana"] != mana or local.get("priestDied"):
            raise ValueError("Invalid local resource state")
        for key, damage in local["damageByAbility"].items():
            ld[key] += damage / DURATION
        for event in local["run"]["timeline"]:
            key = event["abilityKey"]
            if event["type"] == 4 or (event["type"] == 6 and key == "main-hand-auto"):
                lc[key] += 1
            if event["resourceKey"] == "mana" and (event["amount"] or 0) < 0:
                lm[key] -= event["amount"]
    if abs(sum(rd.values()) / n - actor["dps"]["avg"]) > .01:
        raise ValueError("Unaccounted reference damage")
    def metrics(damage, casts, spent):
        return dict(dps=round(sum(damage.values()) / n, 2), spells=average(damage, n),
                    casts=average(casts, n), spent=average(spent, n))
    return dict(spec=spec, mp5=mp5, iterations=n, reference=metrics(rd, rc, rm),
                warcraftSim=metrics(ld, lc, lm), gap=round(100*(sum(ld.values())/sum(rd.values())-1), 2))


if __name__ == "__main__":
    options = args()
    for case in [("retribution", 0), ("shadow", 100), ("shadow", 600)]:
        print(json.dumps(run(options, *case)), flush=True)
