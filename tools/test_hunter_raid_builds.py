"""Exercise raid talent builds, companions, imports and results in Solo DPS."""
import copy
import json
import os
import shutil
import sys

from playwright.sync_api import expect, sync_playwright


def check(page, base):
    expect.set_options(timeout=20000)
    page.set_default_timeout(20000)
    errors = []
    page.on("pageerror", lambda error: errors.append(str(error)))
    page.goto(base + "/solo-dps.html")
    status = page.locator("#status")

    def export(selector="#exportBuild"):
        with page.expect_download() as download:
            page.click(selector)
        return json.loads(download.value.path().read_text())

    def load(build, message="Build imported."):
        page.set_input_files("#file", {"name": "hunter.json", "mimeType": "application/json",
                                       "buffer": json.dumps(build).encode()})
        expect(status).to_contain_text(message)
        expect(status).to_have_attribute("data-build-state", "ready")

    expect(status).to_have_attribute("data-build-state", "ready")
    page.select_option("#classKey", "hunter")
    expect(status).to_have_attribute("data-build-state", "ready")
    page.check("#provisional")
    legacy = export()
    for spec, family in (("marksmanship", "raptor"), ("beast-mastery", "cat"), ("survival", None)):
        preset = page.request.get(base + "/api/sim/" + spec + "-hunter/defaults?raid=true").json()
        page.click("#tab-talents")
        if page.input_value("#spec") != spec:
            page.select_option("#spec", spec)
            if page.is_visible("#confirmPreset"):
                page.click("#confirmPreset")
            expect(status).to_have_attribute("data-build-state", "ready")
        page.click("#applyHunterPreset")
        expect(page.locator("#hunterPresetStatus")).to_contain_text("Raid build active")
        saved = export()
        assert saved["talents"] == preset["talents"]
        assert sum(saved["talents"]["ranks"].values()) == 51
        enc = saved["encounter"]
        assert enc["hunterRaid"] and enc["companionEnabled"] == bool(family)
        if family:
            assert enc["petFamily"] == family
        assert enc["classSettings"]["hunterAspect"] == "hawk"
        assert enc["classSettings"]["hunterDelay"] == preset["petEngagementDelaySeconds"]
        assert enc["hunterSurvival"]["projectileDistanceYards"] == 12
        load(saved)
        assert export() == saved
        if spec == "marksmanship":
            invalid = copy.deepcopy(saved)
            invalid["talents"]["ranks"]["sniper-shot"] += 1
            load(invalid, "Imported marksmanshipPointsSpent differs")
            assert export() == saved
            capstone = page.locator('[data-talent-key="sniper-shot"]')
            capstone.click(button="right")
            expect(capstone.locator(".talent-rank")).to_have_text("0/1")
            capstone.click()
            expect(capstone.locator(".talent-rank")).to_have_text("1/1")
        page.click("#tab-rotation")
        page.click("#loadPriority")
        expect(page.locator("#priorityStatus")).to_contain_text("engine-generated")
        assert "aimed-shot" in page.input_value("#priorityText")
        page.click("#tab-encounter")
        page.fill("#duration", "180")
        page.fill("#iterations", "1")
        page.check("#timeline")
        with page.expect_response("**/api/forever/character/simulate-level60") as response:
            page.click("#run")
        assert response.value.ok, response.value.text()[:500]
        sent = response.value.request.post_data_json["beastMastery" if spec == "beast-mastery" else spec]
        assert sent["useRaidRotation"] and sent["talents"]["ranks"] == preset["talents"]["ranks"]
        assert sent["projectileDistanceYards"] == 12
        expect(page.locator("#tab-results")).to_have_attribute("aria-selected", "true")
        report = export("#exportResults")
        combat = report["combatSummary"]
        assert (combat["petDamage"] > 0) == bool(family)
        assert (combat["hawkDamage"] > 0) == (spec == "beast-mastery")
        assert combat["ownerDamage"] > 0 and combat["endingMana"] >= 0
        assert all(k in combat["abilityMetrics"] for k in combat["damageByAbility"])
        expect(page.locator("#runHeadline")).to_contain_text("Mana spent")
        inspected = page.evaluate("r => WarcraftSimComparison.inspectReport(r)", report)
        assert inspected["dps"] == combat["dps"] and not inspected["integrityWarnings"]
        if family:
            page.locator("#spellRows button", has_text="Pet Melee").first.click()
            assert page.locator("#damageTimeline select").nth(0).input_value() == "hunter-pet"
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
