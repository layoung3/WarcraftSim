"""Exercise a saved Kathris build through the real encounter editor and simulation API."""
import csv
import json
import math
import os
from pathlib import Path
import shutil
import sys
import tempfile

from playwright.sync_api import expect, sync_playwright


def check(page, base, folder):
    errors = []
    page.on("pageerror", lambda error: errors.append(str(error)))
    page.goto(base + "/mage-benchmark.html")
    page.select_option("#spec", "arcane")
    page.get_by_role("button", name="Kathris the Haunted", exact=True).click()
    build = folder / "wave.json"
    with page.expect_download() as download:
        page.click("#download")
    download.value.save_as(build)

    def load():
        page.goto(base + "/solo-dps.html")
        expect(page.locator("#status")).to_have_attribute("data-build-state", "ready", timeout=15000)
        page.set_input_files("#file", build)
        expect(page.locator("#status")).to_contain_text("Build imported", timeout=15000)
        page.click("#tab-encounter")

    def field(name):
        return page.get_by_label(name, exact=True)

    load()
    page.check("#timeline")
    for i, size in enumerate([5, 8, 10], 1):
        expect(field(f"Wave {i} Adds")).to_have_value(str(size))
    field("Wave 1 AoE rotation").select_option("skip")
    field("Wave 2 Spell 2").select_option("flamestrike")
    field("Wave 2 Spell 1").select_option("flamestrike")
    expect(field("Wave 2 Flamestrike ground coverage (%)")).to_have_value("25")
    field("Wave 2 Flamestrike use").select_option("free")
    for name, value in [("Wave 2 Flamestrike ground coverage (%)", "47.5"), ("Wave 2 Delay from spawn (s)", "1.5"), ("Wave 3 Adds", "11")]:
        field(name).fill(value)
        field(name).press("Tab")
    page.click("#tab-rotation")
    expect(page.locator("#planWaveMana")).to_be_checked()
    page.uncheck("#planWaveMana")
    page.fill("#innervateAtSeconds", "70,131.78")
    page.fill("#evocationAtSeconds", "177.664")
    with page.expect_download() as download:
        page.click("#exportBuild")
    download.value.save_as(build)
    adds = json.loads(build.read_text())["encounter"]["soloScript"]["addWindows"]
    assert len(adds) == 24 and adds[0]["mageAoe"]["mode"] == "skip"
    assert adds[5]["mageAoe"]["priority"] == ["flamestrike", "arcane-explosion"]
    load()
    expect(field("Wave 1 AoE rotation")).to_have_value("skip")
    expect(field("Wave 2 Delay from spawn (s)")).to_have_value("1.5")
    expect(field("Wave 2 Boss in AoE range")).to_have_value("no")
    expect(field("Wave 2 Flamestrike use")).to_have_value("free")
    expect(field("Wave 2 Flamestrike ground coverage (%)")).to_have_value("47.5")
    page.click("#tab-rotation")
    expect(page.locator("#planWaveMana")).not_to_be_checked()
    expect(page.locator("#evocationAtSeconds")).to_have_value("177.664")
    expect(page.locator("#innervateAtSeconds")).to_have_value("70, 131.78")
    page.check("#planWaveMana")
    with page.expect_response("**/shared/simulate-iterations", timeout=45000) as result:
        page.click("#run")
    assert result.value.ok, result.value.text()[:500]
    assert result.value.request.post_data_json["configuration"]["mage"]["soloEncounter"]["addWindows"] == adds
    mage = result.value.request.post_data_json["configuration"]["mage"]
    assert mage["innervateAtSeconds"] == [70, 131.78]
    assert mage["planWaveMana"] and mage["evocationAtSeconds"] == 177.664
    metrics = result.value.json()["representative"]["sim"]["run"]["customMetrics"]
    assert 177.664 <= metrics["mage-evocation-start"] < 183
    expect(page.locator("#mageInsights")).to_contain_text("Manual request at 177.66 s")
    sim = result.value.json()["representative"]["sim"]
    expect(page.locator("#runHeadline")).to_contain_text("Mean DPS")
    expect(page.locator("#mageInsights")).to_contain_text("External Innervate")
    page.fill("#spellSearch", "arcane explosion")
    expect(page.locator("#spellRows tr")).to_have_count(1)
    page.click("#toggleStats")
    page.click("#spellRows button")
    expect(page.locator("#damageTimeline select").nth(1)).to_have_value("arcane-explosion")
    page.locator(".dt-chart button").first.click()
    expect(page.locator(".dt-stats")).to_contain_text("0s –")
    with page.expect_download() as download:
        page.click("#spellCsv")
    with download.value.path().open() as stream:
        rows = list(csv.DictReader(stream))
    assert len(rows) == len(sim["damageByAbility"])
    assert math.isclose(sum(float(r["Damage"]) for r in rows), sim["damageDone"])
    assert math.isclose(sum(float(r["DPS"]) for r in rows), sim["dps"])
    field("Runs per point").fill("2")
    page.get_by_text("Compare AoE waves", exact=True).click()
    panel = page.locator("#mageInsights")
    expect(panel).to_contain_text("All on/off combinations tested", timeout=45000)
    expect(panel).to_contain_text("Waves 2, 3 · current")
    assert errors == [], errors


if __name__ == "__main__":
    with sync_playwright() as playwright, tempfile.TemporaryDirectory() as tmp:
        browser = playwright.chromium.launch(executable_path=os.getenv("CHROMIUM") or shutil.which("chromium"))
        check(browser.new_page(), sys.argv[1].rstrip("/"), Path(tmp))
        browser.close()
