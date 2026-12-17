"""Replay six verified 95+ caster diagnostics offline against the local simulation API."""
import argparse
from collections import Counter
from http.client import HTTPConnection
import json
from pathlib import Path
from statistics import mean, pstdev
from urllib.parse import urlsplit

BOSSES = {3338: "Old Gloomlurker", 3345: "Gharalis", 3484: "Amethrax"}
ITEMS = {"Major Spellblasting Potion": ("major-spellblasting-potion", "majorSpellblastingPotionCharges"),
         "Demonic Rune": ("demonic-rune", "demonicRuneCharges"),
         "Restore Mana": ("major-mana-potion", "majorManaPotionCharges")}


def encounter(kill, body):
    demo = kill["spec"] == "demonology"
    length = kill["seconds"]
    execute = kill["decimation"][-1] if kill["decimation"] else length * .65
    script = dict(enabled=True, addWindows=[])
    if kill["boss"] == 3345:
        # Character target swaps inferred from casts. The breaks model only a short handoff.
        times = [0, 64, 97, 150, length] if demo else [0, 92, 121, 177, length]
        # Application from 1287664 events. End inferred from the next target switch.
        script["damageWindows"] = [dict(spellId=1287664, start=94.533 if demo else 119.185, end=times[3])]
        script["bossWindows"] = [
            dict(boss=1+i%2, name=["Gharalis", "Possession"][i%2], start=start,
                 end=end if end == length else end-.35)
            for i, (start, end) in enumerate(zip(times, times[1:]))]
        if demo:
            execute = 130.2
    if kill["boss"] == 3338:
        # Separate actors observed in these logs. Add lifetimes approximate player contact.
        spans = [(7, 300), (38, 60), (84, 95), (306, 322)] if demo else [
            (20, 40), (40, 52), (84, 105), (124, 150)]
        if demo:
            execute = 256.4
        for i, (start, end) in enumerate(spans, 1):
            key = f"target-{i}"
            script["addWindows"].append(dict(targetKey=key, spawnTimeSeconds=start, despawnTimeSeconds=end, cleaveGroup=i))
            if demo or i in (2, 3):
                body["afflictionAdditionalTargetPriority"][key] = ["corruption", "bane-of-agony"]
                body["destructionAdditionalTargetPriority"][key] = ["immolate"]
        if not demo:
            body.update(useBaneOfHavoc=True, baneOfHavocTargetKey="target-1")
    script["bossHealthMilestones"] = [dict(timeSeconds=execute, healthPercent=34.99)]
    body.update(soloEncounter=script, additionalTargets=len(script["addWindows"]))


def setup(kill, body):
    if not 95 <= kill["rank"] <= 100 or kill["dps"] <= 0:
        raise ValueError("Requires a verified 95+ kill")
    casts, talents, pet = kill["casts"], kill["talents"], kill["pet"]
    ranks = talents["ranks"]
    shadow = "Shadow Bolt" in casts
    sacrifice = ("imp" if shadow else "succubus") if "demonic-sacrifice" in ranks else None
    body.update(talents=talents, durationSeconds=kill["seconds"], targetMaximumHealth=2000000,
                targetArmor=976, targetDodgePercent=6.5,
                spellCritPercent=5, useCurseOfTheElements="Curse of the Elements" in casts,
                useBaneOfDoom="Bane of Doom" in casts, useBaneOfAgony="Bane of Agony" in casts,
                useAmplifyCurse="Amplify Curse" in casts, useCorruption="Corruption" in casts,
                useSearingPain="Searing Pain" in casts, enablePet=bool(pet), petType=pet or "imp",
                startingSoulShards=20, prePullSacrificedDemon=sacrifice, lifeTapBelowManaPercent=12)
    if pet:
        body["demonTuning"]["demonEngagementDelaySeconds"] = max(0, kill["petFirstHit"]-(2 if pet == "imp" else 0))
    encounter(kill, body)
    if shadow:
        # Shadow Demo uses Searing Pain to keep Brand active while filling with Bolt.
        body["customPriority"] = ["corruption", "bane-of-doom", "bane-of-agony", "immolate",
                                  "searing-pain", "shadow-bolt"]
        body["priorityConditions"] = [
            dict(abilityKey="searing-pain", conditions=[dict(conditionType="target-aura-missing", key="demonic-brand")]),
            dict(abilityKey="bane-of-doom", conditions=[dict(conditionType="encounter-time-remaining-seconds",
                                                            comparisonOperator="greater-than-or-equal", value=60)]),
            dict(abilityKey="bane-of-agony", conditions=[dict(conditionType="encounter-time-remaining-seconds",
                                                             comparisonOperator="less-than", value=60),
                                                        dict(conditionType="target-aura-missing", key="bane-of-doom")])]
    # WCL reports the higher school power. Keep the school's increment separate.
    shadow_power = 40 if 11474 in kill["pullAuras"] else 0
    power = kill["spellPower"] - max(shadow_power, kill["firePower"]) - 20*ranks.get("demonic-knowledge", 0)
    resources = kill["resources"]
    extra = resources.get("Mana Tide", 0) + resources.get("Mana Spring", 0)
    intellect = kill["intellect"]
    mana_delta = kill["mana"] - (1376 + (intellect-20)*15)*(1+.05*ranks.get("fel-vitality", 0))
    body["character"]["baseStats"]["values"] = {
        "intellect": intellect, "spirit": kill["spirit"], "mana": mana_delta, "spell-power": power,
        "fire-spell-power": kill["firePower"], "hit-rating": kill["hitRating"],
        "critical-strike-rating": kill["critRating"], "mp5": extra*5/kill["seconds"]}
    buffs = [name.lower().replace(" ", "-") for name in ("Greater Blessing of Wisdom", "Blessing of Wisdom")
             if name in resources]
    debuffs = ["judgement-of-wisdom"] if "Judgement of Wisdom" in resources else []
    if not body["useCurseOfTheElements"]:
        debuffs.append("curse-of-elements")
    body["externalModifiers"].update(buffs=buffs, consumables=["elixir-of-shadow-power"] if shadow_power else [],
                                     targetDebuffs=debuffs, targetDebuffMode="maintained")
    items = body["combatItems"]
    for name, time in kill["schedule"]:
        if name in ITEMS:
            key, stock = ITEMS[name]
            items[stock] += 1
            items["manaItemTimings"].append(dict(itemKey=key, timeSeconds=time))
    return body


def api(connection, endpoint, request=None):
    connection.request("POST" if request else "GET", "/api/sim/warlock/" + endpoint,
                       json.dumps(request) if request else None, {"Content-Type": "application/json"})
    response = connection.getresponse()
    data = json.load(response)
    if response.status != 200:
        raise RuntimeError(data)
    return data


def measure(connection, kill, seeds):
    body = setup(kill, api(connection, "defaults?spec=" + kill["spec"]))
    results, pets, taps = [], [], []
    uses = Counter()
    for seed in range(1, seeds+1):
        body.update(seed=seed, captureTimeline=False)
        data = api(connection, "run", body)
        if abs(data["maximumMana"] - kill["mana"]) > 1:
            raise ValueError("Mana cap mismatch")
        results.append(data["dps"])
        pets.append(data["petDamage"]/kill["seconds"])
        taps.append(data["lifeTapCasts"])
        uses.update(data["combatItemUses"])
    print(BOSSES[kill["boss"]], kill["spec"], kill["rank"], "logged", round(kill["dps"], 2),
          "mean", round(mean(results), 2), "SD", round(pstdev(results), 2),
          "gap %", round(100*(mean(results)/kill["dps"]-1), 2),
          "pet log/sim", kill["petDps"], round(mean(pets), 2), "Life Taps log/sim", kill["casts"]["Life Tap"], mean(taps), "items", dict(uses), flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("host")
    parser.add_argument("--seeds", type=int, default=50)
    args = parser.parse_args()
    host = urlsplit(args.host)
    connection = HTTPConnection(host.hostname, host.port, timeout=30)
    try:
        for kill in json.loads(Path(__file__).with_suffix(".json").read_text()):
            measure(connection, kill, args.seeds)
    finally:
        connection.close()
