"""Exercise the offline report. Pass --render to refresh illustrations."""
import csv
from pathlib import Path
import shutil
import sys
from playwright.sync_api import sync_playwright

ROOT = Path(__file__).resolve().parents[2]


def capture(page, name):
    if "--render" not in sys.argv:
        return
    panel = page.locator("#view .panel")
    panel.evaluate("""p => {
        const footer=document.createElement('div');
        footer.style='font: bold 14px system-ui;color:#6de1ce;padding:14px 20px';
        footer.textContent='WarcraftSim   /   Warcraft Logs · Selected 95+ kills · Dec 9–16, 2026 UTC · Best per character and spec · Minimum 3 characters';
        p.append(footer);
    }""")
    panel.screenshot(path=ROOT / f"docs/audits/raid-graphs/{name}.png")


with sync_playwright() as playwright:
    browser = playwright.chromium.launch(executable_path=shutil.which("chromium"))
    page = browser.new_page(viewport={"width": 1350, "height": 1200}, device_scale_factor=1.25)
    errors = []
    page.on("pageerror", lambda e: errors.append(str(e)))
    page.set_content((ROOT / "WarcraftSim.Api/wwwroot/raid-logs.html").read_text())
    page.set_default_timeout(3000)
    assert page.evaluate("raw.length===1459 && raw.every(r=>r[4]>=95 && r[4]<=100 && r[10]+r[6]<1797465600)")
    for zone, boss, slug, detail in [('3003',3491,'barrow','chillhowl'),('3002',3338,'hyjal','gloomlurker')]:
        page.select_option('#zone', zone)
        page.click('[data-page=focus]')
        print(zone, page.inner_text('#stats'))
        capture(page, slug+'-mages')
        page.click(f'[data-boss="{boss}"]')
        assert page.locator('#view tbody tr').count() == (14 if zone=='3003' else 16)
        capture(page, detail)
        page.click('[data-page=grid]')
        assert page.locator('#view tbody tr').count() == 20
        page.click('[data-page=raw]')
        assert page.locator('#view a').first.get_attribute('href').startswith('https://forever.warcraftlogs.com/reports/')
    page.select_option('#floor','99')
    page.select_option('#sample','fresh')
    page.select_option('#duration','short')
    with page.expect_download() as event:
        page.click('#download')
    with event.value.path().open() as stream:
        results = list(csv.DictReader(stream))
        assert results and all(float(r['parse'])>=99 and int(r['mage_archive'])==0 and float(r['seconds'])<120 for r in results)
    page.select_option('#minimum','10')
    page.click('[data-page=boss]')
    assert not page.locator('#view tbody tr').count()
    assert not errors, errors
    browser.close()
