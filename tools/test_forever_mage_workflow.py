"""Run against a running API with Python Playwright and Chromium.

python tools/test_forever_mage_workflow.py http://localhost:5093
"""
import json
import os
import shutil
import sys

from playwright.sync_api import sync_playwright, expect
from test_mage_timing import trace


def run(browser, origin, spec):
    page = browser.new_page()
    page.set_default_timeout(45000)
    errors = []
    page.on("pageerror", lambda exc: errors.append(str(exc)))
    page.goto(origin.rstrip("/") + "/solo-dps.html")
    find = page.locator
    expect(find("#enableMageEstimate")).to_be_visible(timeout=45000)
    if spec != "arcane":
        page.select_option("#spec", spec)
        expect(find("#spec")).to_be_enabled(timeout=45000)
    page.click("#enableMageEstimate")
    expect(find("#statStatus")).to_have_text("Up to date", timeout=45000)
    page.click("#bulkPanel summary")
    expect(find("#bulkBaselineLabel")).to_contain_text("empty slots")
    if spec == "arcane":
        page.click('[data-slot="chest"]')
        page.fill("#itemMaxLevel", "5")
        page.fill("#itemSearch", "2572")
        page.click('.picker-item[data-item-id="2572"]')
        page.get_by_role("button", name="Equip item", exact=True).click()
        expect(find("#bulkEquipped")).to_contain_text("Red Linen Robe")
        page.click("#bisPanel > summary")
        page.fill("#bisRuns", "2")
        page.check("#bisExcludeRaid")
        page.click("#bisRun")
        expect(find("#bisStatus")).to_contain_text("Best found", timeout=90000)
        expect(find("#bisChanges")).to_contain_text("Red Linen Robe")
        expect(find("#bulkEquipped li")).to_have_count(1)
        page.click("#bisPanel > summary")
        page.click('[data-slot="chest"]')
        page.click("#unequip")
        expect(find("#bulkEquipped li")).to_have_count(0)
    page.click("#gearStarter summary")
    page.click("#bulkTier")
    expect(find("#bulkEquipped li")).to_have_count(8)
    expect(find("#bulkBaselineLabel")).to_contain_text("current gear")
    expect(find("#bulkSet")).to_contain_text("8 / 8")
    expect(find("#gearThresholds")).to_contain_text("23 spell power")
    page.click("#tab-talents")
    page.click("#applyMagePreset")
    expect(find("#status")).to_contain_text("applied with adaptive priorities")
    page.click("#tab-encounter")
    opener = {"arcane": "arcane-wrath", "fire": "pyroblast", "frost": "frostbolt"}[spec]
    expect(find("#magePrePullSpell")).to_have_value(opener)
    page.check("#timeline")
    page.select_option("#raidProfile", "Onyxia")
    page.click("#applyLogDuration")
    expect(find("#duration")).to_have_value("607")
    page.fill("#duration", "120")
    page.click("#applyRaid")
    expect(find("#raidEnemy")).to_have_value("dragonkin")
    expect(find("#mageFlight")).to_have_value("logs")
    if spec == "fire":
        page.select_option("#mageFlight", "distance")
        page.fill("#mageRange", "18")
    expect(find("#raidTargetMana")).not_to_be_checked()
    page.check("#raidTargetMana")
    page.click("#save")
    assert page.evaluate("JSON.parse(localStorage.getItem('warcraftsim-solo-dps-v1')).encounter.targetHasMana")
    if spec == "fire":
        saved = page.evaluate("JSON.parse(localStorage.getItem('warcraftsim-solo-dps-v1')).encounter")
        assert saved["projectileMode"] == "distance" and saved["projectileDistanceYards"] == 18
    page.uncheck("#raidTargetMana")
    if spec == "frost":
        page.click("#mageSettings summary")
        page.fill("#prep-mage-armor", "-12")
    with page.expect_response("**/character/simulate-level60") as response:
        page.click("#run")
    expect(find("#mageInsights")).to_contain_text("Mana & procs", timeout=45000)
    expect(find("#mageInsights svg")).to_be_visible()
    find("#mageInsights select").select_option(index=0)
    assert float(find("#mageInsights svg line").get_attribute("x1")) >= 0
    for heading, column in [("Projectile timing", "Travel time (ms)"), ("Cooldown usage", "Evocation"), ("Damage event breakdown", "Damage / event")]:
        section = find("#mageInsights details").filter(has_text=heading)
        section.locator("summary").click()
        expect(section.locator("table")).to_contain_text(column)
        section.locator("summary").click()
    report = json.loads(find("#raw").text_content())
    sim = response.value.json()["sim"]
    assert report["sim"]["damageDone"] == sim["damageDone"]
    timeline = sim["run"]["timeline"]
    payload = response.value.request.post_data_json
    assert payload["mage"]["elementalPurgingPrePullSeconds"] == 0
    assert sum(payload["itemizedTalentRanks"].values()) == 51
    print(spec, "unmodeled selections", sorted(payload["itemizedTalentRanks"].keys() - payload["mage"]["talents"]["ranks"].keys()))
    assert not any(e["type"] == 16 for e in timeline)
    assert timeline[-1]["timeSeconds"] == 120
    for path, body in [("/api/forever/character/simulate-level60", payload),
                       ("/api/sim/mage/run", payload["mage"])]:
        replay = page.request.post(origin.rstrip("/") + path, data=body)
        assert replay.ok, replay.text()[:500]
        data = replay.json()
        other = data.get("sim", data)
        assert trace(sim) == trace(other) and sim["damageDone"] == other["damageDone"], spec
    if spec == "frost":
        assert any(e["timeSeconds"] == -12 and e["type"] == 4 and e["abilityKey"] == "mage-armor" for e in timeline)
    assert any(e["timeSeconds"] == 0 and e["type"] == 4 and e["abilityKey"] == opener for e in timeline)
    launch = next(e for e in timeline if e["timeSeconds"] == 0 and e["type"] == 4 and e["abilityKey"] == opener)
    impact = next(e for e in timeline if e["type"] == 6 and e.get("abilityExecutionId") == launch["abilityExecutionId"])
    assert impact["timeSeconds"] == {"arcane": 1.25, "fire": .75, "frost": 1.076}[spec], impact
    print(spec, find("#metrics").inner_text().splitlines()[:2])
    if spec == "arcane":
        find("#mageInsights input").fill("2")
        for action, result in [("Stat scaling", "baseline DPS"), ("DPS by fight length", "240 s")]:
            find("#mageInsights").get_by_text(action, exact=True).click()
            expect(find("#mageInsights")).to_contain_text(result, timeout=60000)
        page.click("#tab-rotation")
        page.click("#mageCasts summary")
        sample = {"parses": [{"rankPercent": rank, "sourceID": 1, "events": [
            {"sourceID": 1, "abilityGameID": 1326082, "type": "cast", "timestamp": 0},
            {"sourceID": 1, "abilityGameID": 1239700, "type": "cast", "timestamp": 1500}
        ]} for rank in [95, 99.3]]}
        find("#castFile").set_input_files({"name": "sample.json", "mimeType": "application/json",
                                          "buffer": json.dumps(sample).encode()})
        page.check("#castTop")
        expect(find("#castPlayer option")).to_have_count(1)
        expect(find("#castAnalysis")).to_contain_text("Last simulation")
        page.click("#castDraft")
        expect(find("#priorityText")).to_have_value("arcane-wrath\narcane-blast")
        page.click("#resetPriority")
        page.click("#tab-equipment")
        for slot in ("head", "chest", "hands"):
            page.click(f'[data-slot="{slot}"]')
            find(".picker-item").first.click()
            find("#pickerDetails").get_by_text("Add to bulk", exact=True).click()
            if slot == "hands":
                page.click("#pickerTabEnchants")
                find("#pickerEnchantDetails").get_by_text("Add caster enchants", exact=False).click()
            page.click("#closePicker")
        find("#bulkQueue select").first.select_option("dungeon")
        page.fill("#bulkRuns", "2")
        page.click("#bulkRun")
        expect(find("#bulkStatus")).to_contain_text("alternatives", timeout=60000)
        assert find("#bulkResults article").count() == find("#bulkQueue select").count() > 3
        expect(find("#bulkSet")).to_contain_text("8 / 8")
        expect(find("#bulkResults")).to_contain_text("Highest sampled DPS by availability")
        exact = find("#bulkResults").inner_text()
        page.select_option("#bulkMode", "screen")
        expect(find("#bulkEstimate")).to_contain_text("Screen")
        expect(find("#bulkResults article")).to_have_count(0)
        page.click("#bulkRun")
        expect(find("#bulkStatus")).to_contain_text("Screened", timeout=60000)
        # This small queue fits in the confirmation budget. The screening
        # sample must not affect any displayed DPS or recommendation.
        assert find("#bulkResults").inner_text() == exact
        print(find("#bulkStatus").inner_text())
    if spec == "frost":
        page.click("#tab-effects")
        page.click('[data-modifier-key="scroll-of-cat-familiar"]')
        page.click("#tab-encounter")
        page.select_option("#raidProfile", "Ancient of Decay")
        page.click("#applyRaid")
        expect(find("#raidEnemy")).to_have_value("elemental")
        expect(find("#elementalPurgingPrePullSeconds")).to_have_value("")
        page.fill("#elementalPurgingPrePullSeconds", "120")
        page.click("#save")
        saved = page.evaluate("JSON.parse(localStorage.getItem('warcraftsim-solo-dps-v1')).encounter")
        assert saved["classSettings"]["elementalPurgingPrePullSeconds"] == 120
        with page.expect_response("**/character/simulate-level60") as ancient:
            page.click("#run")
        assert ancient.value.ok, ancient.value.text()[:500]
        mage = ancient.value.request.post_data_json["mage"]
        assert mage["elementalPurgingPrePullSeconds"] == 120
        assert "scroll-of-cat-familiar" in mage["externalModifiers"]["consumables"]
        assert mage["character"]["equipment"]["enemyType"] == "elemental"
        updated = ancient.value.json()["sim"]
        assert updated["maximumMana"] > sim["maximumMana"]
        assert updated["run"]["customMetrics"]["mage-elemental-purging-seconds"] == 120
    assert not errors, errors
    page.close()


if __name__ == "__main__":
    with sync_playwright() as playwright:
        executable = os.environ.get("CHROMIUM") or shutil.which("chromium")
        browser = playwright.chromium.launch(executable_path=executable)
        for specialization in ("arcane", "fire", "frost"):
            run(browser, sys.argv[1], specialization)
        browser.close()
