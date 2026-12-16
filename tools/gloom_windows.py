"""Old Gloomlurker raid-contact windows from the two cached 99th percentile kills."""

# First raid damage through the millisecond after the last. Separate target
# instances share an NPC ID. Only the two Foglurkers are in the boss pack.
WINDOWS = {
    "elemental": [(7.349, 168.876), (7.951, 168.932), (39.938, 50.350),
                  (78.839, 89.910), (126.731, 136.262)],
    "balance": [(7.793, 169.325), (11.592, 169.325), (38.346, 47.883),
                (78.568, 95.395), (125.239, 137.692)],
}


def apply_windows(request, spec):
    """Set the typed runner's add windows and observed area-spell strategy."""
    request["addWindows"] = [
        dict(targetKey=f"target-{i}", spawnTimeSeconds=start, despawnTimeSeconds=end,
             cleaveGroup=0 if i <= 2 else 1)
        for i, (start, end) in enumerate(WINDOWS[spec], 1)
    ]
    if spec == "balance":
        request.update(additionalTargets=0, useHurricane=True, hurricaneAtSeconds=35.808)
    else:
        request.update(targetCount=3, useFireNova=True, useMagmaTotem=True)
