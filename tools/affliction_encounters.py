"""Compare Affliction against four archived 99th percentile kills via the local API."""
import argparse
from collections import Counter
from http.client import HTTPConnection
import json
from pathlib import Path
from statistics import mean, pstdev
from urllib.parse import urlsplit

from warlock_other_encounters import BOSSES, ITEMS, api

ENCOUNTERS = {3344: "Ancient of Decay", **BOSSES}
STOCK = {**ITEMS, "Dark Rune": ("dark-rune", "darkRuneCharges")}
DOTS = ("Wrack", "Bane of Agony", "Siphon Life", "Corruption", "Bane of Doom")


def setup(kill, body, purging=False, no_clip=False):
    if not 95 <= kill["rank"] <= 100 or kill["dps"] <= 0:
        raise ValueError("Requires a verified 95+ kill")
    casts, talents, seconds = kill["casts"], kill["talents"], kill["seconds"]
    body.update(talents=talents, durationSeconds=seconds, targetMaximumHealth=2000000,
                spellCritPercent=5, useCurseOfTheElements="Curse of the Elements" in casts,
                useAmplifyCurse="Amplify Curse" in casts, enablePet=False,
                assumeExternalHealingForLifeTap=True, prePullSacrificedDemon="imp",
                startingSoulShards=20, lifeTapBelowManaPercent=12, useMajorSpellstone=True,
                clipWrackForDots=not no_clip, useBaneOfDoom=False)
    body["tuning"].update(corruptionTick=57, corruptionMana=290, shadowBoltDamage=251, shadowBoltMana=370)
    if purging and kill["boss"] in (3344, 3338):
        body["character"]["equipment"]["enemyType"] = "elemental"
        body["elementalPurgingPrePullSeconds"] = 120
    if kill["boss"] == 3345:
        # The first casts after switches were at 75.62, 107.94 and 180.02 seconds.
        times = [0, 75.62, 107.94, 180.02, seconds]
        # Logged Unstable Possession application through the next inferred switch.
        body["soloEncounter"]["damageWindows"] = [dict(spellId=1287664, start=106.17, end=180.02)]
        body["soloEncounter"].update(enabled=True, bossWindows=[
            dict(boss=1+i%2, name=["Gharalis", "Possession"][i%2], start=start,
                 end=end if end == seconds else end-.35)
            for i, (start, end) in enumerate(zip(times, times[1:]))])
    if kill["boss"] == 3338:
        # First secondary cast at 26.88s, last damage (Doom) at 96.93s.
        body["additionalTargets"] = 1
        body["soloEncounter"].update(enabled=True, addWindows=[
            dict(targetKey="target-1", spawnTimeSeconds=26.88, despawnTimeSeconds=97)])
        body["afflictionAdditionalTargetPriority"]["target-1"] = ["corruption", "bane-of-doom"]
    resources = kill["resources"]
    extra = resources.get("Mana Tide", 0) + resources.get("Mana Spring", 0)
    intellect = kill["intellect"]
    vitality = talents["ranks"].get("fel-vitality", 0)
    mana_delta = kill["mana"] - (1376 + (intellect-20)*15)*(1+.05*vitality)
    # The modal shadow power includes the Spellstone and all observed static buffs.
    body["character"]["baseStats"]["values"] = {
        "intellect": intellect, "spirit": kill["spirit"], "mana": mana_delta,
        "spell-power": kill["spellPower"]-21, "hit-rating": kill["hitRating"],
        "critical-strike-rating": kill["critRating"], "mp5": extra*5/seconds + kill["passiveMp5"]}
    buffs = [name.lower().replace(" ", "-") for name in ("Greater Blessing of Wisdom", "Blessing of Wisdom")
             if name in resources]
    debuffs = ["judgement-of-wisdom"] if "Judgement of Wisdom" in resources else []
    if not body["useCurseOfTheElements"]:
        debuffs.append("curse-of-elements")
    body["externalModifiers"].update(buffs=buffs, targetDebuffs=debuffs, targetDebuffMode="maintained")
    items = body["combatItems"]
    for name, time in kill["schedule"]:
        key, stock = STOCK[name]
        items[stock] += 1
        items["manaItemTimings"].append(dict(itemKey=key, timeSeconds=time))
    return body


def measure(connection, kill, args):
    body = setup(kill, api(connection, "defaults?spec=affliction"), args.purging, args.no_clip)
    results, casts, ticks, uses = [], Counter(), Counter(), Counter()
    mana = Counter()
    if args.auto_mana:
        items = body["combatItems"]
        items["manaItemTimings"] = [t for t in items["manaItemTimings"]
                                    if t["itemKey"] == "major-spellblasting-potion"]
    if args.no_passive:
        body["character"]["baseStats"]["values"]["mp5"] -= kill["passiveMp5"]
    for seed in range(1, args.seeds+1):
        body.update(seed=seed, captureTimeline=False)
        data = api(connection, "run", body)
        if abs(data["maximumMana"] - kill["mana"]) > 1:
            raise ValueError("Mana cap mismatch")
        results.append(data["dps"])
        for key in ("spent", "life-tap", "judgement-of-wisdom", "other-gains"):
            mana[key] += data["run"]["customMetrics"]["warlock-mana-" + key]
        mana["ending"] += data["endingMana"]
        uses.update(data["combatItemUses"])
        abilities = data["run"]["summary"]["abilities"]
        for name in (*DOTS, "Shadow Bolt", "Life Tap"):
            key = name.lower().replace(" ", "-")
            ability = abilities.get(key, {})
            casts[name] += ability.get("castStartedCount", 0)
            counts = ability.get("resultCounts", {})
            ticks[name] += counts.get("hit", 0) + counts.get("critical", 0) - ability.get("healingOccurrenceCount", 0)
    print(ENCOUNTERS[kill["boss"]], kill["rank"], "logged", round(kill["dps"], 2),
          "mean", round(mean(results), 2), "SD", round(pstdev(results), 2),
          "gap %", round(100*(mean(results)/kill["dps"]-1), 2), "items", dict(uses))
    returns = kill["resources"]
    print("  Mana log", {"spent": kill["manaSpent"], "life-tap": returns["Life Tap"],
                         "judgement-of-wisdom": returns["Judgement of Wisdom"]},
          "sim", {key: round(value/args.seeds) for key, value in mana.items()})
    for name in casts:
        if name in kill["casts"] or casts[name]:
            print(" ", name, "casts log/sim", kill["casts"].get(name, 0), round(casts[name]/args.seeds, 2),
                  "landed ticks log/sim %d %.2f" % (kill["ticks"].get(name, 0), ticks[name]/args.seeds)
                  if name in DOTS else "", flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("host")
    parser.add_argument("--seeds", type=int, default=50)
    parser.add_argument("--auto-mana", action="store_true", help="Let the sim time mana potions and runes")
    parser.add_argument("--no-passive", action="store_true", help="Omit passive MP5 inferred from cast balances")
    parser.add_argument("--purging", action="store_true", help="Assume pre-pull Elemental Purging on Ancient and Gloom")
    parser.add_argument("--no-clip", action="store_true", help="Disable Wrack clipping for DoTs")
    args = parser.parse_args()
    if args.seeds < 1:
        parser.error("--seeds must be positive")
    host = urlsplit(args.host)
    connection = HTTPConnection(host.hostname, host.port, timeout=30)
    try:
        for kill in json.loads(Path(__file__).with_suffix(".json").read_text()):
            measure(connection, kill, args)
    finally:
        connection.close()
