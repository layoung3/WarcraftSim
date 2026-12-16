"""Download one build per spec from the saved comparison and replay it in Solo DPS."""
import os
import shutil
import sys
import tempfile
from pathlib import Path

from playwright.sync_api import sync_playwright, expect


def replay(page, base, folder):
    errors = []
    page.on("pageerror", lambda error: errors.append(str(error)))
    rows = page.request.get(base + "/mage-benchmark.json").json()["rows"]
    for spec, boss in (("arcane", "Ancient of Decay"), ("arcane", "Kathris the Haunted"),
                       ("arcane", "Bandalar"), ("fire", "Bandalar"), ("frost", "Bandalar")):
        page.goto(base + "/mage-benchmark.html")
        page.select_option("#spec", spec)
        bosses = list(dict.fromkeys(r["boss"] for r in rows if r["spec"] == spec))
        expect(page.locator("#summary button")).to_have_text(bosses)
        page.get_by_role("button", name=boss, exact=True).click()
        matches = [r for r in rows if r["spec"] == spec and r["boss"] == boss]
        index = next((i for i,r in enumerate(matches) if r["combatItems"].get("darkRuneCharges") or r["combatItems"].get("demonicRuneCharges")), 0)
        if boss == "Kathris the Haunted":
            index = next(i for i, r in enumerate(matches) if len(r["innervateAtSeconds"]) == 3)
        if boss == "Ancient of Decay":
            index = next(i for i, r in enumerate(matches) if r["elementalPurgingPrePullSeconds"] == 120)
        row = matches[index]
        page.select_option("#kill", str(index))
        expect(page.locator("#modelMana")).to_contain_text("Robe of the Archmage")
        expect(page.locator("#boss")).to_have_text(boss)
        expect(page.locator("#observed")).to_contain_text(row["mix"]["opening"][0])
        with page.expect_download() as download:
            page.click("#download")
        build = folder / (spec + ".json")
        download.value.save_as(build)
        page.goto(base + "/solo-dps.html")
        expect(page.locator("#status")).to_have_attribute("data-build-state", "ready", timeout=15000)
        page.set_input_files("#file", build)
        expect(page.locator("#status")).to_contain_text("Build imported", timeout=15000)
        with page.expect_response("**/shared/simulate-iterations", timeout=30000) as result:
            page.click("#run")
        response = result.value
        assert response.ok, response.text()[:500]
        mage = response.request.post_data_json["configuration"]["mage"]
        assert mage["innervateAtSeconds"] == row["innervateAtSeconds"]
        samples = response.json()["samples"]
        mean = sum(s["dps"] for s in samples) / len(samples)
        print(spec, boss, len(samples), mean, row["mean"], flush=True)
        assert len(samples) == 100 and abs(mean-row["mean"]) < 1e-6
    assert not errors, errors


if __name__ == "__main__":
    with sync_playwright() as playwright, tempfile.TemporaryDirectory() as tmp:
        browser = playwright.chromium.launch(executable_path=os.getenv("CHROMIUM") or shutil.which("chromium"))
        replay(browser.new_page(), sys.argv[1].rstrip("/"), Path(tmp))
        browser.close()
