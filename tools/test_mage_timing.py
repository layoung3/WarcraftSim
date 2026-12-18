"""Exercise the solo page and replay its Mage timeline through both HTTP routes."""
import json
import os
import re
import shutil
import sys
from math import isclose
from playwright.sync_api import sync_playwright, expect


def events(sim, kind, key):
    return [e for e in sim["run"]["timeline"] if e["type"] == kind and e["abilityKey"] == key]


def trace(sim):
    """Compare every event including execution links, normalizing generated IDs by first use."""
    ids = {}
    timeline = json.dumps(sim["run"]["timeline"], sort_keys=True)
    return re.sub(r"\b[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}\b",
                  lambda m: ids.setdefault(m[0], str(len(ids))), timeline)


def check_replay(page, base, manual):
    with page.expect_response("**/character/simulate-level60") as result:
        page.click("#run")
    response = result.value
    assert response.ok, response.text()[:500]
    payload = response.request.post_data_json
    mage = payload["mage"]
    sim = response.json()["sim"]
    expect(page.locator("#mageInsights")).to_contain_text("Mana & procs")
    assert sim["run"]["customMetrics"]["mage-input-delay-ms"] == 125
    timeline = sim["run"]["timeline"]
    assert all(a["timeSeconds"] <= b["timeSeconds"] for a,b in zip(timeline, timeline[1:]))
    assert not any(e["type"] == 16 for e in timeline)
    assert timeline[-1]["timeSeconds"] == 210
    if not manual:
        assert events(sim, 3, "mage-armor")[0]["timeSeconds"] == 0
    power = [e["timeSeconds"] for e in events(sim, 3, "arcane-power")]
    assert len(power) == 2 and power[0] == (6.25 if manual else 1.625), power
    assert all(b-a >= 180 for a,b in zip(power,power[1:]))
    if manual:
        starts = [e["timeSeconds"] for e in events(sim, 3, "fireball")]
        assert starts[:3] == [0, 3.125, 6.375], starts
        assert mage["talents"]["ranks"]["accelerant"] == 5
        assert mage["customPriority"] == ["arcane-power", "fireball"]
        for cast in events(sim, 4, "fireball"):
            if cast["timeSeconds"] + .75 <= 210:
                hit = next(e for e in events(sim, 6, "fireball")
                           if e["abilityExecutionId"] == cast["abilityExecutionId"])
                assert isclose(hit["timeSeconds"] - cast["timeSeconds"], .75)
    gains = events(sim, 8, "major-mana-potion")
    # The scheduled 35s use waits for the first eligible full potion deficit.
    # Clearcasting pays for the 45.625s Fireball, delaying eligibility by one cast.
    assert len(gains) == 1 and gains[0]["timeSeconds"] == (51.875 if manual else 11.375)
    if manual:
        debits = [e for e in events(sim, 8, "fireball") if e["amount"] < 0 and
                  e["timeSeconds"] >= 35 and sim["maximumMana"]-e["resourceTotalAfter"] >= 2250]
        assert debits[0]["timeSeconds"] == gains[0]["timeSeconds"]
    assert all(sim["maximumMana"] - (e["resourceTotalAfter"]-e["amount"]) >= 2250 for e in gains)
    assert mage["combatItems"]["majorManaPotionBelowManaPercent"] == 45
    if not manual:
        assert all(e["resourceTotalAfter"]-e["amount"] <= sim["maximumMana"]*.45 for e in gains)
    for path, request in [("/api/forever/character/simulate-level60",payload), ("/api/sim/mage/run",mage)]:
        replay = page.request.post(base+path,data=request)
        assert replay.ok, replay.text()[:500]
        data = replay.json()
        other = data.get("sim",data)
        assert trace(sim) == trace(other) and sim["damageDone"] == other["damageDone"]
    print("manual" if manual else "automatic",len(timeline),"events, Arcane Power",power,
          "potions",[e["timeSeconds"] for e in gains],"damage",sim["damageDone"])


def run(page, base):
    errors = []
    page.on("pageerror",lambda err: errors.append(str(err)))
    page.set_default_timeout(12000)
    page.goto(base+"/solo-dps.html")
    page.click("#enableMageEstimate")
    expect(page.locator("#statStatus")).to_have_text("Up to date")
    page.click("#tab-talents")
    page.click("#applyMagePreset")
    expect(page.locator("#status")).to_contain_text("applied with adaptive priorities")
    page.click("#tab-encounter")
    page.check("#timeline")
    page.fill("#duration","210")
    page.fill("#mageRange","18")
    expect(page.locator("#mageFlight")).to_have_value("distance")
    page.fill("#mageLatency","125")
    page.click("#mageSettings summary")
    page.select_option("#magePrePullSpell","")
    page.click("#tab-effects")
    page.click('[data-combat-item="majorManaPotionCharges"]')
    timing = page.get_by_label("Major Mana Potion times (s)",exact=True)
    timing.fill("35")
    page.click("#tab-rotation")
    threshold = page.get_by_label("Mana potion below mana (%)",exact=True)
    threshold.fill("45")
    threshold.blur()
    expect(page.locator("#priorityStatus")).to_contain_text("updated")
    page.click("#priorityEditor details:has(#priorityText) summary")
    page.fill("#priorityText","arcane-power\nfireball")
    page.click("#applyPriority")
    expect(page.locator("#priorityStatus")).to_contain_text("validated")
    row = page.locator("#priorityList .priority-conditions").first
    row.locator("summary").click()
    row.get_by_text("Add condition").click()
    row.locator("summary").click()
    page.get_by_label("Condition type for arcane-power").select_option("current-time-seconds")
    row.locator("summary").click()
    page.get_by_label("Comparison for arcane-power").select_option("greater-than-or-equal")
    page.get_by_label("Threshold for arcane-power").fill("5")
    with page.expect_response("**/rotation/preview") as preview:
        page.click("#applyPriority")
    assert preview.value.ok
    check_replay(page,base,True)
    page.click("#tab-effects")
    timing.fill("")
    page.click("#tab-rotation")
    page.click("#resetPriority")
    check_replay(page,base,False)
    assert not errors, errors


if __name__ == "__main__":
    with sync_playwright() as playwright:
        browser = playwright.chromium.launch(executable_path=os.getenv("CHROMIUM") or shutil.which("chromium"))
        run(browser.new_page(),sys.argv[1].rstrip("/"))
        browser.close()
