"""Old Gloomlurker raid-contact windows from the two cached 99th percentile kills."""

# First raid damage through the millisecond after the last. Separate target
# instances share an NPC ID. Every add stays outside boss and other add cleave range.
WINDOWS = {
    "elemental": [(7.349, 168.876), (7.951, 168.932), (39.938, 50.350),
                  (78.839, 89.910), (126.731, 136.262)],
    "balance": [(13.013, 107.811)],
}


def apply_windows(request, spec):
    """Keep timed targets available individually and use a single-target rotation."""
    request["addWindows"] = [
        dict(targetKey=f"target-{i}", spawnTimeSeconds=start, despawnTimeSeconds=end,
             cleaveGroup=i)
        for i, (start, end) in enumerate(WINDOWS[spec], 1)
    ]
    if spec == "balance":
        request.update(additionalTargets=0, useHurricane=False, hurricaneAtSeconds=None)
    else:
        request.update(targetCount=1, useFireNova=False, useMagmaTotem=False, useSearingTotem=True)
