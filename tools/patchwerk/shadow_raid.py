"""Pair the human 14/3/34 Shadow priority with a controlled WoWSims Forever run."""
from collections import Counter
import json

from paired import ROOT, SEED, DURATION, api, args, parse, reference

PATH = "/api/sim/shadow-priest/"
SPELLS = {10894: "shadow-word-pain", 19280: "devouring-plague", 10947: "mind-blast",
          18807: "mind-flay", 1309636: "shadow-word-death", 14751: "inner-focus"}
# Node order in WoWSims Forever ui/sim/talents/trees/priest.json up to the final spent point.
TREES = ("power-in-light wand-specialization twin-disciplines silent-resolve holy-precision "
         "mental-strength martyrdom mental-agility inner-focus improved-power-word-shield meditation",
         "twilight-focus",
         "shadow-focus blackout spirit-tap improved-mind-blast improved-shadow-word-pain shadow-reach "
         "improved-psychic-scream mind-flay improved-mind-flay dark-inspiration vampiric-embrace "
         "shadow-weaving silence devouring-contagion early-demise darkness shadowform")


class Totals:
    def __init__(self):
        self.casts, self.damage, self.mana, self.normal, self.hits = [Counter() for _ in range(5)]

    def report(self, n):
        def avg(m):
            return {k: round(v / n, 3) for k, v in sorted(m.items())}
        return dict(dps=round(sum(self.damage.values()) / n / DURATION, 3), casts=avg(self.casts),
                    spent=round(sum(self.mana.values()) / n, 3), mana=avg(self.mana),
                    spellDps=avg({k: v / DURATION for k, v in self.damage.items()}),
                    normal={k: round(v / self.hits[k], 3) for k, v in self.normal.items() if self.hits[k]})


def compare(options, supported):
    body = api(options.api, PATH + "defaults?raid=true")
    body["inputLatencyMs"] = 0
    config = parse(options.cli, ROOT / "shadow-raid.siml")
    ranks = {k: int(v) for digits, tree in zip(config["player"]["talentsString"].split("-"), TREES, strict=True)
             for k, v in zip(tree.split(), digits, strict=True) if v != "0"}
    if sum(ranks.values()) != 51 or ranks != body["talents"]["ranks"] or not body["useRaidRotation"]:
        raise ValueError("Shadow talent mismatch")
    stats = config["player"]["bonusStats"]["stats"]
    if supported:
        stats[31] += 500
        stats[18] += 70
        body["character"]["baseStats"]["values"].update({"mp5": 600, "critical-strike-rating": 112})
    n = options.iterations
    # Report the original clock as well as the same half-open event window.
    inclusive = reference(options.cli, config, n)["raidMetrics"]["parties"][0]["players"][0]
    ref = reference(options.cli, config, n, end_exclusive=True)
    if "of 6221 total" not in ref["logs"] or "SP: 700.0," not in ref["logs"]:
        raise ValueError("Incorrect starting stats")
    actor = ref["raidMetrics"]["parties"][0]["players"][0]
    wow, sim = Totals(), Totals()
    for action in actor["actions"]:
        target = action["targets"][0]
        if not (target["damage"] or target["casts"]):
            continue
        key = SPELLS[action["id"]["spellId"]]
        wow.casts[key] += target["casts"]
        if target["damage"]:
            wow.damage[key] += target["damage"]
            wow.normal[key] += target["damage"] - target["critDamage"]
            wow.hits[key] += target["hits"] + target["ticks"]
    for resource in actor["resources"]:
        if resource["type"] == "ResourceTypeMana" and resource["gain"] < 0:
            wow.mana[SPELLS[resource["id"]["spellId"]]] -= resource["gain"]
    for seed in range(SEED, SEED + n):
        body["seed"] = seed
        result = api(options.api, PATH + "run", body)
        if result["maximumMana"] != 6221 or result["spellPower"] != 700 or result["priestDied"]:
            raise ValueError("Invalid starting stats or priest death")
        sim.damage.update(result["damageByAbility"])
        for event in result["run"]["timeline"]:
            key = event["abilityKey"]
            if event["type"] == 4:
                sim.casts[key] += 1
            if event["type"] == 6 and event["targetActorKey"] == "target" and event["resultKey"] == "hit":
                sim.normal[key] += event["amount"]
                sim.hits[key] += 1
            if event["resourceKey"] == "mana" and (event["amount"] or 0) < 0:
                sim.mana[key] -= event["amount"]
    if wow.casts.keys() != sim.casts.keys() or abs(sum(wow.damage.values()) / n / DURATION - actor["dps"]["avg"]) > .01:
        raise ValueError("Shadow actions or damage accounting mismatch")
    inclusive_spent = sum(-x["gain"] / n for x in inclusive["resources"]
                          if x["type"] == "ResourceTypeMana" and x["gain"] < 0)
    return dict(supported=supported, iterations=n, reference=wow.report(n), warcraftSim=sim.report(n),
                inclusiveReference=dict(dps=round(inclusive["dps"]["avg"], 3), spent=round(inclusive_spent, 3)),
                gap=round(100 * (sum(sim.damage.values()) / sum(wow.damage.values()) - 1), 3))


if __name__ == "__main__":
    options = args()
    for supported in (False, True):
        print(json.dumps(compare(options, supported)), flush=True)
