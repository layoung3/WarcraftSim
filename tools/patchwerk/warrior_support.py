"""Second Warrior pass with equivalent permanent raid support in both engines."""
import json

from paired import ROOT, api, args, parse, reference
from warrior_raid import PRESETS, raid_profile


def supported(options, spec):
    config = parse(options.cli, ROOT / f"warrior-raid-{spec}.siml")
    body = raid_profile(options.api, spec, config["player"]["talentsString"])
    body.update(raidBuffIds=["battle-shout", "blessing-of-might", "leader-of-the-pack"],
                consumableIds=["elixir-of-giants", "elixir-of-the-mongoose"],
                bossDebuffIds=["sunder-armor", "faerie-fire", "curse-of-recklessness"],
                sunderArmorStacks=5, iterations=options.iterations, captureRepresentativeTimeline=False)
    # Forever common.proto. Supply the same final bonuses without introducing
    # another shout cast or waiting for Sunder to ramp up in the reference.
    stats = config["player"]["bonusStats"]["stats"]
    stats[14] += 139 + 133 + 50
    stats[18] += (3 + 2 + 25 / 20) * 14
    config["encounter"]["targets"][0]["stats"][27] -= 5 * 450 + 505 + 505
    result = api(options.api, "/api/sim/warrior/run", body)
    sheet = result["effectiveCharacterStats"]
    if (sheet["attack-power"] != 1522 or result["effectiveBossArmor"] != 240 or
            sheet["attack-critical-chance-percent"] != (26.75 if spec == "arms" else 21.75)):
        raise ValueError((sheet, result["effectiveBossArmor"]))
    ref = reference(options.cli, config, options.iterations)
    if "MAP: 1522.0," not in ref["logs"]:
        raise ValueError("Unexpected reference attack power")
    expected = ref["raidMetrics"]["dps"]["avg"]
    return dict(spec=spec, iterations=options.iterations, reference=expected,
                warcraftSim=result["meanDps"], gap=100*(result["meanDps"]/expected-1))


if __name__ == "__main__":
    options = args()
    for spec in PRESETS:
        print(json.dumps(supported(options, spec)), flush=True)
