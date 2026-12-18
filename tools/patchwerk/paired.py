"""Shared transport for the 180-second WoWSims Forever cross-checks."""
import argparse
import json
import subprocess
import tempfile
from pathlib import Path
from urllib.request import Request, urlopen
from urllib.error import HTTPError

ROOT = Path(__file__).resolve().parent
SEED = 41001
DURATION = 180


def args():
    parser = argparse.ArgumentParser()
    parser.add_argument("api")
    parser.add_argument("cli")
    parser.add_argument("--iterations", type=int, default=500)
    options = parser.parse_args()
    if options.iterations < 1:
        parser.error("iterations must be positive")
    return options


def api(base, path, body=None):
    req = Request(base.rstrip("/") + "/" + path.lstrip("/"),
                  None if body is None else json.dumps(body).encode(),
                  {"Content-Type": "application/json"})
    try:
        with urlopen(req, timeout=90) as response:
            return json.load(response)
    except HTTPError as err:
        raise RuntimeError(err.read().decode()[:1200]) from err


def parse(cli, path):
    return json.loads(subprocess.check_output([cli, "siml", "parse", "-json", path]))


def reference(cli, config, iterations=500, *, end_exclusive=False):
    """Accept parsed SIML or its path. Return the complete CLI response."""
    if not isinstance(config, dict):
        config = parse(cli, config)
    encounter = config["encounter"]
    if encounter["duration"] != DURATION or len(encounter["targets"]) != 1:
        raise ValueError("Expected one target for 180 seconds")
    # WarcraftSim runs [0, duration). WoWSims accepts casts on the exact
    # boundary. A one-microsecond cutoff excludes them without changing the
    # caller's SIML configuration or any existing comparison by default.
    if end_exclusive:
        encounter = dict(encounter, duration=encounter["duration"] - 1e-6)
    raid = dict(parties=[dict(players=[config["player"]])], debuffs=config.get("debuffs", {}))
    payload = dict(raid=raid, encounter=encounter,
                   simOptions=dict(iterations=iterations, randomSeed=SEED, debugFirstIteration=True))
    with tempfile.TemporaryDirectory() as tmp:
        path = Path(tmp) / "input.json"
        path.write_text(json.dumps(payload))
        result = json.loads(subprocess.check_output([cli, "sim", "--infile", path]))
    if result["error"] or result["iterationsDone"] != iterations:
        raise RuntimeError(result["error"] or "Incomplete reference run")
    return result


def validate_raid_talents(base, class_key, spec, trees, code):
    """Check the SIML ranks against the same itemized validator as Solo DPS."""
    ranks = {}
    for tree, digits in zip(trees, code.split("-"), strict=True):
        keys = tree.split()
        if len(digits) > len(keys):
            raise ValueError(f"Unexpected talent position in {code}")
        ranks.update({k: int(v) for k, v in zip(keys, digits) if v != "0"})
    result = api(base, f"api/forever/talents/{class_key}/{spec}/validate-itemized", {"ranks": ranks})
    if not result["valid"] or result["pointsSpent"] != 51 or result["remaining"]:
        raise ValueError(f"Incomplete {spec} raid build")
    return ranks
