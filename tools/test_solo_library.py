"""Save named Solo DPS builds and reuse only the fight on a different character."""
import os
import shutil
import sys

from playwright.sync_api import expect, sync_playwright


def check(page, base):
    page.set_default_timeout(8000)
    errors = []
    page.on("pageerror", lambda e: errors.append(str(e)))
    page.goto(base + "/solo-dps.html")
    status = page.locator("#status")
    expect(status).to_have_attribute("data-build-state", "ready")
    page.click("#tab-encounter")
    page.fill("#duration", "237")
    page.select_option("#raidProfile", "Kathris the Haunted")
    page.click("#applyRaid")
    page.select_option("#mageFlight", "distance")
    page.fill("#mageRange", "14")
    page.click("#library")

    def save(name):
        page.fill("#libraryName", name)
        page.click("#libraryForm button")
        expect(page.locator("#libraryStatus")).to_contain_text("Saved " + name)

    save("Arcane")
    save("Second")
    page.select_option("#libraryType", "encounter")
    save("Three waves")
    page.reload()
    expect(status).to_have_attribute("data-build-state", "ready")
    page.click("#tab-encounter")
    page.select_option("#spec", "fire")
    expect(status).to_have_attribute("data-build-state", "ready")
    page.fill("#seed", "12345")
    page.fill("#mageLatency", "117")
    page.click("#library")
    page.select_option("#libraryType", "encounter")
    apply = page.get_by_role("button", name="Apply encounter")
    page.once("dialog", lambda d: d.dismiss())
    apply.click()
    expect(page.locator("#libraryDialog")).to_be_visible()
    page.once("dialog", lambda d: d.accept())
    apply.click()
    expect(status).to_contain_text("Loaded encounter")
    expect(page.locator("#spec")).to_have_value("fire")
    expect(page.locator("#duration")).to_have_value("237")
    expect(page.locator("#seed")).to_have_value("12345")
    expect(page.locator("#mageLatency")).to_have_value("117")
    expect(page.locator("#mageRange")).to_have_value("14")
    expect(page.locator("#activeRaid")).to_contain_text("Kathris")
    page.click("#library")
    page.select_option("#libraryType", "build")
    rows = page.locator(".library-row")
    expect(rows).to_have_count(2)
    page.once("dialog", lambda d: d.accept())
    rows.filter(has_text="Second").get_by_text("Delete").click()
    expect(rows).to_have_count(1)
    page.once("dialog", lambda d: d.accept())
    page.get_by_role("button", name="Load build").click()
    expect(status).to_contain_text("Loaded build")
    expect(page.locator("#seed")).not_to_have_value("12345")
    assert not errors, errors


if __name__ == "__main__":
    with sync_playwright() as playwright:
        browser = playwright.chromium.launch(executable_path=os.getenv("CHROMIUM") or shutil.which("chromium"))
        check(browser.new_page(), sys.argv[1].rstrip("/"))
        browser.close()
