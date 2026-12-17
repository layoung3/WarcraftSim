"""Check Warrior raid builds against a running API and the Solo DPS page."""
import copy
import json
import os
import shutil
import sys

from playwright.sync_api import expect, sync_playwright


def check(page, base):
    page.set_default_timeout(30000)
    errors = []
    page.on("pageerror", lambda error: errors.append(str(error)))
    page.goto(base + "/solo-dps.html")
    status = page.locator("#status")

    def export():
        with page.expect_download() as download:
            page.click("#exportBuild")
        return json.loads(download.value.path().read_text())

    def load(build, message="Build imported."):
        page.set_input_files("#file", {"name": "warrior.json", "mimeType": "application/json",
                                      "buffer": json.dumps(build).encode()})
        expect(status).to_contain_text(message)

    expect(status).to_have_attribute("data-build-state", "ready")
    page.select_option("#classKey", "warrior")
    expect(status).to_have_attribute("data-build-state", "ready")
    legacy = export()
    presets = page.request.get(base + "/api/sim/warrior/talent-catalog").json()["raidPresets"]
    assert {p["id"] for p in presets} == {"arms", "fury-2h", "fury-dual"}
    for build in presets:
        page.click("#tab-talents")
        if page.input_value("#spec") != build["preset"]:
            page.select_option("#spec", build["preset"])
            if page.is_visible("#confirmPreset"):
                page.click("#confirmPreset")
            expect(status).to_have_attribute("data-build-state", "ready")
        page.select_option("#warriorPresetChoice", build["id"])
        page.click("#applyWarriorPreset")
        expect(page.locator("#warriorPresetStatus")).to_contain_text(build["name"] + " talents active")
        saved = export()
        assert saved["talents"]["ranks"] == build["talentRanks"]
        load(saved)
        if build["id"] == "arms":
            invalid = copy.deepcopy(saved)
            invalid["talents"]["ranks"]["improved-tactical-mastery"] = 2
            load(invalid, "Anger Management requires 3")
            assert export()["talents"] == saved["talents"]
            strike = page.locator('[data-talent-key="mortal-strike"]')
            strike.click(button="right")
            expect(strike.locator(".talent-rank")).to_have_text("0/1")
            assert "mortal-strike" not in export()["talents"]["ranks"]
            strike.click()
            expect(strike.locator(".talent-rank")).to_have_text("1/1")
        page.click("#tab-encounter")
        page.fill("#duration", "180")
        page.fill("#iterations", "1")
        with page.expect_response("**/api/forever/shared/simulate-iterations") as response:
            page.click("#run")
        assert response.value.ok
        sent = response.value.request.post_data_json["warrior"]
        assert sent["talentRanks"] == build["talentRanks"]
        assert sent["useRaidRotation"] and sent["executePhaseDurationSeconds"] == 36
        assert sent["dualWield"] == build["dualWield"]
        expect(page.locator("#tab-results")).to_have_attribute("aria-selected", "true")
    load(legacy)
    assert export()["talents"] == legacy["talents"]
    expect(page.locator('[data-talent-key="raging-blows"]')).to_have_count(1)
    assert not errors, errors


if __name__ == "__main__":
    with sync_playwright() as pw:
        browser = pw.chromium.launch(executable_path=os.getenv("CHROMIUM") or shutil.which("chromium"))
        check(browser.new_page(), sys.argv[1].rstrip("/"))
        browser.close()
