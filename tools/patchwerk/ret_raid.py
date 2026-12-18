"""Matched Unsealed Wrath Retribution, with timed Hammer execute and seal twists."""
from collections import Counter
import json

from paired import ROOT, SEED, DURATION, api, args, parse, reference

NAMES = {20293: "seal-of-righteousness", 20920: "seal-of-command", 20271: "judgement",
         20286: "judgement-righteousness", 20968: "judgement-command",
         25713: "seal-proc-righteousness", 20424: "seal-proc-command", 10333: "holy-strike",
         20924: "consecration", 1280349: "consecration", 24239: "hammer-of-wrath",
         "OtherActionAttack": "main-hand-auto"}
TREES = ("spiritual-focus divine-strength healing-light reverence improved-seals purifying-power "
         "divine-favor illumination holy-conduit", "divine-intellect redoubt precision",
         "deflection benediction improved-judgement conviction sanctified-judgement vindication "
         "unyielding-faith seal-of-command pursuit-of-justice eye-for-an-eye sacred-arbiter "
         "two-handed-weapon-specialization turn-evil repentance vengeance champion-of-the-light unsealed-wrath")


class Metrics:
    def __init__(self):
        self.damage, self.casts, self.mana, self.normal, self.hits = (Counter() for _ in range(5))

    def summarize(self, n):
        def avg(values):
            return {key: round(value / n, 4) for key, value in sorted(values.items())}
        return dict(dps=round(sum(self.damage.values()) / n / DURATION, 3),
                    spent=round(sum(self.mana.values()) / n, 3),
                    casts=avg(self.casts), mana=avg(self.mana),
                    normal={k: round(v / self.hits[k], 3) for k, v in sorted(self.normal.items())},
                    spellDps=avg({key: v / DURATION for key, v in self.damage.items()}))


def wow(ref, n):
    if "of 2367 total" not in ref["logs"] or "MAP: 231.0, RAP: 0.0, SP: 46.2" not in ref["logs"]:
        raise ValueError("Reference starting stat mismatch")
    actor = ref["raidMetrics"]["parties"][0]["players"][0]
    m = Metrics()
    for action in actor["actions"]:
        t = action["targets"][0]
        if not (t["damage"] or t["casts"]):
            continue
        name = NAMES[action["id"].get("spellId", action["id"].get("otherId"))]
        if action["id"]["tag"] in (1311703, 1311704):
            name = name.replace("seal-proc-", "unsealed-")
        if t["damage"]:
            m.damage[name] += t["damage"]
        if t["casts"]:
            m.casts["judgement" if name.startswith("judgement-") else name] += t["casts"]
        for category in ("0", "4"):
            if category in t["ranges"]:
                metric = t["ranges"][category]
                hits = metric["aggregatorData"]["n"]
                m.hits[name] += hits
                m.normal[name] += metric["avg"] * hits
    for res in actor["resources"]:
        if res["type"] == "ResourceTypeMana" and res["gain"] < 0:
            m.mana[NAMES[res["id"]["spellId"]]] -= res["gain"]
    if abs(sum(m.damage.values()) / DURATION / n - actor["dps"]["avg"]) > .01:
        raise ValueError("Unaccounted reference damage")
    return m.summarize(n)


def run(options, supported):
    config = parse(options.cli, ROOT / "ret-raid.siml")
    build = api(options.api, "/api/sim/retribution-paladin/defaults?raid=true")
    build["acceptPartialCoverage"] = True
    player = build["character"]
    ranks = {key: int(rank) for tree, digits in zip(TREES, config["player"]["talentsString"].split("-"))
             for key, rank in zip(tree.split(), digits) if rank != "0"}
    if sum(ranks.values()) != 51 or ranks != player["itemizedTalents"]:
        raise ValueError("Unsealed Wrath allocation mismatch")
    player["baselineMode"] = "historical-provisional"
    mp5, armor = (600, 240) if supported else (100, 3500)
    config["player"]["bonusStats"]["stats"][31] = mp5
    config["encounter"]["targets"][0]["stats"][27] = armor
    player["classSettings"].update(useManualWeaponInputs=True, weaponMinDamage=92,
                                   weaponMaxDamage=139, weaponSpeedSeconds=3.7,
                                   additionalManaPerFiveSeconds=mp5)
    player["encounter"].update(targetArmor=armor, captureTimeline=True)
    target = config["encounter"]["targets"][0]
    if (config["encounter"]["executeProportion20"] != player["classSettings"]["executeProportion"] or
            target["stats"][29] != player["encounter"]["targetMaximumHealth"] or
            config["encounter"]["duration"] != player["encounter"]["durationSeconds"]):
        raise ValueError("Retribution encounter mismatch")
    n = options.iterations
    ref = wow(reference(options.cli, config, n), n)
    m = Metrics()
    for seed in range(SEED, SEED + n):
        player["encounter"]["seed"] = seed
        sim = api(options.api, "/api/forever/shared/class-builds/simulate", build)["simulation"]
        if (sim["maximumMana"], sim["attackPower"], sim["spellPower"]) != (2367, 231, 46.2):
            raise ValueError("Unexpected local stat budget")
        m.damage.update(sim["damageByAbility"])
        for e in sim["run"]["timeline"]:
            key = e["abilityKey"]
            if e["type"] == 4 or (e["type"] == 6 and key == "main-hand-auto"):
                m.casts[key] += 1
            if e["resourceKey"] == "mana" and (e["amount"] or 0) < 0:
                m.mana[key] -= e["amount"]
            if e["type"] == 6 and e["resultKey"] == "hit" and e["amount"] > 0:
                m.normal[key] += e["amount"]
                m.hits[key] += 1
    local = m.summarize(n)
    if n >= 100 and set(local["spellDps"]) != set(ref["spellDps"]):
        raise ValueError("Different damage sources")
    for key in local["mana"].keys() & ref["mana"].keys():
        if abs(local["mana"][key] / local["casts"][key] - ref["mana"][key] / ref["casts"][key]) > .001:
            raise ValueError(f"Different mana costs for {key}")
    return dict(spec="retribution", supported=supported, iterations=n, reference=ref, warcraftSim=local,
                gap=round(100 * (local["dps"] / ref["dps"] - 1), 3))


if __name__ == "__main__":
    options = args()
    for enabled in (False, True):
        print(json.dumps(run(options, enabled)), flush=True)
