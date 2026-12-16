"""Exercise two split waves in the Solo DPS editor, import, and real combat engine."""
import os
from pathlib import Path
import shutil
import sys
import tempfile

from playwright.sync_api import sync_playwright, expect


def run(page, base, folder, caster):
    errors = []
    page.on("pageerror", lambda error: errors.append(str(error)))
    page.goto(base + "/solo-dps.html")
    ready = lambda: expect(page.locator("#status")).to_have_attribute("data-build-state", "ready", timeout=25000)
    ready()
    if caster == "warlock":
        page.select_option("#classKey", caster)
        ready()
    page.check("#provisional")
    page.click("#tab-encounter")
    page.check("#timeline")
    if caster == "mage":
        page.click("#tab-rotation")
        page.fill("#innervateAtSeconds","10, 25")
        page.click("#tab-encounter")
    else:
        page.click("#warlockSettings summary")
        page.check("#wl-assumeExternalHealingForLifeTap")
        page.check("#wl-useBaneOfDoom")
        page.fill("#warlockShards", "17")
        page.fill("#warlockPurging", "120")
        page.check("#wl-useMajorSpellstone")
    page.fill("#duration", "45")
    page.click("#scriptedBossSection summary")
    page.fill("#soloAddGroupCount", "6")
    field = lambda name: page.get_by_label(name, exact=True)
    for number, start in [(1, 3), (2, 23)]:
        page.click("#addSoloEnemy")
        for name, value in [("Spawns at (s)", start), ("Leaves at (s)", start+11)]:
            control = field(f"Wave {number} {name}")
            control.fill(str(value))
            control.press("Tab")
        field(f"Wave {number} AoE rotation").select_option("priority" if caster == "mage" else "rain-of-fire")
    field("Wave 2 split into two packs").click()
    field("Wave 1 split into two packs").click()
    field("Wave 4 Focus this pack first").check()
    with page.expect_download() as download:
        page.click("#exportBuild")
    build = folder / (caster + ".json")
    download.value.save_as(build)
    page.set_input_files("#file", build)
    expect(page.locator("#status")).to_contain_text("Build imported", timeout=25000)
    with page.expect_response("**/character/simulate-level60", timeout=25000) as response:
        page.click("#run")
    assert response.value.ok, response.value.text()[:200]
    request = response.value.request.post_data_json[caster]
    if caster == "warlock":
        assert request["assumeExternalHealingForLifeTap"] and request["useBaneOfDoom"]
        assert request["startingSoulShards"] == 17
        assert request["elementalPurgingPrePullSeconds"] == 120
        assert request["useMajorSpellstone"] and request["clipWrackForDots"]
    adds = request["soloEncounter"]["addWindows"]
    assert [a["cleaveGroup"] for a in adds] == [1]*3 + [2]*3 + [1]*3 + [2]*3
    spell = "arcane-explosion" if caster == "mage" else "rain-of-fire"
    hits = [e for e in response.value.json()["sim"]["run"]["timeline"] if e["type"] == 6 and e["abilityKey"] == spell]
    for start, first in [(3, 1), (23, 10)]:
        pack = {e["targetActorKey"] for e in hits if start <= e["timeSeconds"] < start+11}
        assert pack == {f"target-{i}" for i in range(first, first+3)}, (caster, start, pack)
    assert all(e["targetActorKey"] != "target" for e in hits)
    assert not errors, errors
    print(caster, len(hits), "damage events across two isolated packs", flush=True)


    page.click("#tab-encounter")
    page.fill("#duration", "358")
    if caster == "mage":
        page.select_option("#raidProfile", "Time-Lost Battalion")
        page.click("#applyRaid")
    else:
        page.click("#applyBattalion")
    with page.expect_response("**/character/simulate-level60", timeout=25000) as response:
        page.click("#run")
    assert response.value.ok, response.value.text()[:200]
    script = response.value.request.post_data_json[caster]["soloEncounter"]
    assert len(script["bossWindows"]) == 8 and not script["addWindows"]
    timeline = response.value.json()["sim"]["run"]["timeline"]
    for boss, key in enumerate(("target", "boss-2", "boss-3"), 1):
        windows = [w for w in script["bossWindows"] if w["boss"] == boss]
        times = [e["timeSeconds"] for e in timeline if e["type"] == 6 and e["targetActorKey"] == key]
        assert times and all(any(w["start"] <= t < w["end"] for w in windows) for t in times), (caster, key, times)
    assert not errors, errors
    print(caster, "Battalion switches and downtime passed", flush=True)


if __name__ == "__main__":
    with sync_playwright() as playwright, tempfile.TemporaryDirectory() as tmp:
        browser = playwright.chromium.launch(executable_path=os.getenv("CHROMIUM") or shutil.which("chromium"))
        for cls in ("mage", "warlock"):
            run(browser.new_page(), sys.argv[1].rstrip("/"), Path(tmp), cls)
        browser.close()
