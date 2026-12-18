"""Exercise all three Rogue raid builds through Solo DPS and a running API."""
import copy
import json
import os
import shutil
import sys

from playwright.sync_api import expect, sync_playwright


def check(page, base):
    expect.set_options(timeout=30000)
    page.set_default_timeout(30000)
    errors = []
    page.on("pageerror", lambda error: errors.append(str(error)))
    page.goto(base + "/solo-dps.html")
    status = page.locator("#status")

    def export(selector="#exportBuild"):
        with page.expect_download() as download:
            page.click(selector)
        return json.loads(download.value.path().read_text())

    def load(build, message="Build imported."):
        page.set_input_files("#file", {"name": "rogue.json", "mimeType": "application/json",
                                       "buffer": json.dumps(build).encode()})
        expect(status).to_contain_text(message)

    expect(status).to_have_attribute("data-build-state", "ready")
    page.select_option("#classKey", "rogue")
    expect(status).to_have_attribute("data-build-state", "ready")
    page.check("#provisional")
    legacy = export()
    for spec, builder in (("assassination", "mutilate"), ("combat", "sinister-strike"),
                          ("subtlety", "hemorrhage")):
        preset = page.request.get(base + "/api/sim/rogue/defaults?spec=" + spec + "&raid=true").json()
        if spec == "combat":
            page.uncheck("#provisional")
        page.click("#tab-talents")
        if page.input_value("#spec") != spec:
            page.select_option("#spec", spec)
            if page.is_visible("#confirmPreset"):
                page.click("#confirmPreset")
            state = "input-required" if spec == "combat" else "ready"
            expect(status).to_have_attribute("data-build-state", state)
        if spec != "subtlety":
            page.click("#applyRoguePreset")
        expect(page.locator("#roguePresetStatus")).to_contain_text("Raid rotation active")
        expect(status).to_have_attribute("data-build-state", "ready")
        saved = export()
        assert saved["talents"] == preset["talents"]
        assert sum(saved["talents"]["ranks"].values()) == 51
        load(saved)
        assert export() == saved
        if spec == "assassination":
            invalid = copy.deepcopy(saved)
            invalid["talents"]["ranks"]["malice"] += 1
            load(invalid, "Imported assassinationPointsSpent differs")
            assert export() == saved
            capstone = page.locator('[data-talent-key="mutilate"]')
            capstone.click(button="right")
            expect(capstone.locator(".talent-rank")).to_have_text("0/1")
            capstone.click()
            expect(capstone.locator(".talent-rank")).to_have_text("1/1")
        page.click("#tab-rotation")
        page.click("#roguePreviewRotation")
        expect(page.locator("#rogueRotationEntries")).to_contain_text(builder.replace("-", " ").title())
        page.click("#tab-encounter")
        page.fill("#duration", "180")
        with page.expect_response("**/api/sim/rogue/run") as response:
            page.click("#run")
        assert response.value.ok
        sent = response.value.request.post_data_json
        assert sent["talents"] == preset["talents"] and sent["useRaidRotation"] and sent["useClassWideTalents"]
        assert response.value.json()["damageByAbility"][builder] > 0
        expect(page.locator("#tab-results")).to_have_attribute("aria-selected", "true")
        report = export("#exportResults")
        assert report["combatSummary"]["dps"] > 0
        assert page.evaluate("r => WarcraftSimComparison.inspectReport(r).dps", report) == report["combatSummary"]["dps"]
        page.click("#replayResult")
        expect(status).to_contain_text("Deterministic replay matched")
    load(legacy)
    assert export() == legacy
    assert not errors, errors


if __name__ == "__main__":
    with sync_playwright() as pw:
        browser = pw.chromium.launch(executable_path=os.getenv("CHROMIUM") or shutil.which("chromium"))
        page = browser.new_page()
        try:
            check(page, sys.argv[1].rstrip("/"))
        finally:
            print(page.locator("#status").text_content())
            browser.close()
