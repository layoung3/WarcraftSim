"""Matched ranged Hunter builds, active cooldowns and pets vs WoWSims Forever v1.0.80."""
from collections import Counter
from concurrent.futures import ProcessPoolExecutor
import json

from paired import DURATION, ROOT, SEED, api, args, parse, reference

SPECS = {"bm": "beast-mastery", "mm": "marksmanship", "sv": "survival"}
# Reference tree order at 7f10bcf. Check the ranks in the preset actually served by the API.
TREES = (
    "deadly-aspects endurance-training focused-fire improved-aspect-of-the-monkey improved-revive-pet "
    "pathfinding bestial-swiftness unleashed-fury improved-mend-pet ferocity summon-hawk spirit-bond "
    "intimidation bestial-discipline frenzy bestial-wrath",
    "hawk-eye improved-concussive-shot lethal-attacks improved-stings efficiency careful-aim rapid-killing "
    "improved-arcane-shot lone-wolf trueshot-aura mortal-shots rapid-recuperation barrage scatter-shot "
    "ranged-weapon-specialization sniper-shot",
    "improved-tracking deflection entrapment savage-strikes survivalist improved-wing-clip clever-traps "
    "surefooted deterrence survival-tactics predators-edge counterattack resourcefulness expose-prey "
    "survivalists-discipline strider-kick lightning-reflexes lacerating-strikes",
)
ACTIONS = {
    14322: "aspect-of-the-hawk", 3045: "rapid-fire", 19574: "bestial-wrath",
    25295: "serpent-sting", 14287: "arcane-shot", 20904: "aimed-shot", 2643: "multi-shot",
    1293527: "summon-hawk", 1310786: "sniper-shot", 17261: "pet-bite", 3009: "pet-claw",
    23110: "pet-dash", "OtherActionShoot": "auto-shot",
}
AUTOS = {"auto-shot", "hawk-auto", "pet-melee"}


def profile(base, spec, config, supported, multi=False):
    path = f"/api/sim/{SPECS[spec]}-hunter/"
    body = api(base, path + "defaults?raid=true")
    player = config["player"]
    ranks = {key: int(rank) for tree, digits in zip(TREES, player["talentsString"].split("-"))
             for key, rank in zip(tree.split(), digits) if rank != "0"}
    if sum(ranks.values()) != 51 or ranks != body["talents"]["ranks"] or not body["useRaidRotation"]:
        raise ValueError(f"{spec}: raid talent mismatch")
    stats = player["bonusStats"]["stats"]
    target = config["encounter"]["targets"][0]
    if (player["equipment"]["items"][16]["id"] != 3430 or target["stats"][27] != 3500
            or [stats[i] for i in (15, 17, 18, 30, 31)] != [630, 100, 140, 3611, 100]):
        raise ValueError("Unexpected weapon, armor or stat budget")
    # Permanent, controlled stat deltas. This isolates the priority and mana budget
    # from independently implemented raid buff stacking and armor ramp-up.
    if supported:
        stats[15] += 200
        stats[18] += 70
        stats[31] += 500
        target["stats"][27] -= 5 * 450 + 505 + 505
    body.update(durationSeconds=DURATION, captureTimeline=True, projectileDistanceYards=12,
                targetMaximumHealth=10000000, inputLatencyMs=0, additionalTargets=0,
                applyHuntersMark=True, targetIsTracked=False, useAspectOfTheHawk=True,
                useRapidFire=True, useAimedShot=True,
                useMultiShot=False, useFireTraps=False)
    if spec != "sv":
        body.update(useSerpentSting=True, useArcaneShot=True)
    if multi:
        # Multi-Shot and Aimed Shot share a cooldown. Substitute at the
        # same priority to isolate single-target Multi-Shot and its cost.
        priorities = player["rotation"]["priorityList"]
        aimed, = (entry["action"]["castSpell"] for entry in priorities
                  if entry["action"].get("castSpell", {}).get("spellId", {}).get("spellId") == 20904)
        aimed["spellId"] = {"spellId": 2643}
        body.update(useAimedShot=False, useMultiShot=True)
    # Night Elf level 60. Crit input is after boss suppression, before Lethal Attacks.
    crit = round(130 * .0189 + stats[18] / 14 - 4.8, 3)
    tuning = body["tuning"]
    tuning.update(targetArmor=target["stats"][27], rangedAttackPower=370 + stats[15], agility=130)
    if spec == "bm":
        body.update(useSummonHawk=True, useBestialWrath=True, useIntimidation=False, useMendPet=False)
        tuning.update(hunterMana=6026, hunterSpiritRegenPerSecond=15, hunterWeaponMin=42,
                      hunterWeaponMax=79, hunterWeaponSpeed=3, hunterHitPercent=100,
                      hunterCriticalPercent=crit, hunterMeleeCriticalPercent=0, hunterMp5=stats[31])
    else:
        tuning.update(hitChancePercent=100, criticalChancePercent=crit, maximumMana=6026,
                      spiritRegenPerSecond=15, manaPerFiveSeconds=stats[31])
        if spec == "mm":
            body.update(useSniperShot=True)
            tuning.update(weaponMinDamage=42, weaponMaxDamage=79, weaponSpeedSeconds=3,
                          trueshotAttackPower=90, intellect=65)
        else:
            body.update(combatMode="ranged", scriptedAvoidanceEverySeconds=None)
            tuning.update(rangedWeaponMinDamage=42, rangedWeaponMaxDamage=79, rangedWeaponSpeedSeconds=3)
    if spec == "sv":
        if body["hasPet"]:
            raise ValueError("Lone Wolf requires no pet")
    else:
        pet = tuning if spec == "bm" else body["petTuning"]
        companion = player["hunter"]["options"]["classOptions"]
        family = companion["petType"].lower()
        if family != body["petFamily"] or not body.get("petEnabled", body.get("hasPet")):
            raise ValueError("Pet family mismatch")
        expected_speed = {None: 2, "FasterAttackII": 1.6}[companion.get("petAttackSpeed")]
        if pet["petSwingSeconds"] != expected_speed or companion["petUptime"] != 1:
            raise ValueError("Pet attack speed or uptime mismatch")
        pet.update(petHitPercent=100, petCriticalBonusPercent=0, hunterMeleeCriticalPercent=0,
                   targetArmor=target["stats"][27])
    return path + "run", body


class Metrics:
    def __init__(self):
        self.damage = Counter()
        self.casts = Counter()
        self.normal = Counter()
        self.hits = Counter()
        self.mana = Counter()
        self.focus = Counter()
        self.dps = 0

    def summarize(self, n):
        def mean(totals, scale=1):
            return {key: value / n / scale for key, value in totals.items()}

        damage = mean(self.damage, DURATION)
        if abs(sum(damage.values()) - self.dps / n) > .01:
            raise ValueError("Incomplete Hunter, pet or hawk damage accounting")
        pet = sum(value for key, value in damage.items() if key.startswith("pet-"))
        hawks = damage.get("hawk-auto", 0)
        return dict(dps=self.dps / n, hunterDps=self.dps / n - pet - hawks, petDps=pet,
                    hawkDps=hawks, casts=mean(self.casts), spellDps=damage,
                    normal={key: value / self.hits[key] for key, value in self.normal.items()},
                    spent=sum(self.mana.values()) / n, spending=mean(self.mana),
                    focusSpent=sum(self.focus.values()) / n, focusCosts=mean(self.focus))


def wow(result, n, spec, supported):
    rap = (1295 if spec == "sv" else 1265) + (200 if supported else 0)
    if f"RAP: {rap}.0," not in result["logs"] or "of 6026 total" not in result["logs"]:
        raise ValueError("Unexpected reference attack power or mana")
    player = result["raidMetrics"]["parties"][0]["players"][0]
    m = Metrics()
    m.dps = player["dps"]["avg"] * n
    for actor in [player, *player["pets"]]:
        for action in actor["actions"]:
            key = action["id"].get("spellId") or action["id"]["otherId"]
            target = action["targets"][0]
            # Mark is paid 22s before the pull and fully regenerated before combat.
            if key in (14325, "OtherActionMove") or not (target["damage"] or target["casts"]):
                continue
            if key == "OtherActionAttack":
                name = "hawk-auto" if actor["name"].startswith("Hawk ") else "pet-melee"
            else:
                name = ACTIONS[key]
            m.casts[name] += target["casts"]
            if target["damage"]:
                m.damage[name] += target["damage"]
            for category in ("0", "4"):  # Normal direct hits and ticks, no crits or glances.
                if category in target["ranges"]:
                    metric = target["ranges"][category]
                    hits = metric["aggregatorData"]["n"]
                    m.hits[name] += hits
                    m.normal[name] += metric["avg"] * hits
        for resource in actor["resources"]:
            if resource["gain"] >= 0 or resource["id"].get("spellId") == 14325:
                continue
            costs = {"ResourceTypeMana": m.mana, "ResourceTypeFocus": m.focus}[resource["type"]]
            costs[ACTIONS[resource["id"]["spellId"]]] -= resource["gain"]
    return m.summarize(n)


def local(base, path, body, n):
    m = Metrics()
    for seed in range(SEED, SEED + n):
        body["seed"] = seed
        r = api(base, path, body)
        m.dps += r["dps"]
        for e in r["run"]["timeline"]:
            key = e["abilityKey"]
            if e["type"] == 4:
                m.casts[key] += 1
            if e["type"] == 6:
                if key in AUTOS:
                    m.casts[key] += 1
                if e["amount"] > 0:
                    m.damage[key] += e["amount"]
                    if e["resultKey"] == "hit":
                        m.normal[key] += e["amount"]
                        m.hits[key] += 1
            if e["type"] == 8 and e["amount"] < 0:
                costs = {"mana": m.mana, "focus": m.focus}[e["resourceKey"]]
                costs[key] -= e["amount"]
    return m.summarize(n)


def check_actions(ref, sim, n):
    # A proc may not occur in a very small smoke test. Prices are deterministic
    # even then, whereas total expenditure depends on the realized rotation.
    if n >= 100:
        for key in ("casts", "spellDps", "spending", "focusCosts"):
            missing = ref[key].keys() ^ sim[key].keys()
            if missing:
                raise ValueError(f"Different Hunter or pet actions in {key}: {sorted(missing)}")
    for key in ("spending", "focusCosts"):
        for name in ref[key].keys() & sim[key].keys():
            expected = ref[key][name] / ref["casts"][name]
            actual = sim[key][name] / sim["casts"][name]
            if abs(actual - expected) > .001:
                raise ValueError(f"{name} cost per cast: {actual} vs {expected}")


def compare(options, spec, supported, multi=False):
    config = parse(options.cli, ROOT / f"hunter-raid-{spec}.siml")
    path, body = profile(options.api, spec, config, supported, multi)
    n = options.iterations
    ref = wow(reference(options.cli, config, n), n, spec, supported)
    sim = local(options.api, path, body, n)
    check_actions(ref, sim, n)
    return dict(spec=SPECS[spec], supported=supported, multi=multi, iterations=n, reference=ref,
                warcraftSim=sim, gap=100 * (sim["dps"] / ref["dps"] - 1))


if __name__ == "__main__":
    options = args()
    with ProcessPoolExecutor(max_workers=3) as pool:
        jobs = [pool.submit(compare, options, spec, supported)
                for supported in (False, True) for spec in SPECS]
        jobs.extend(pool.submit(compare, options, spec, True, True) for spec in SPECS)
        for job in jobs:
            print(json.dumps(job.result()), flush=True)
