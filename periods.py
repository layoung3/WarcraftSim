"""Refresh the self-contained raid comparison from anonymized study rows.

Usage from the repository root
    python3 periods.py ../private/combined.json --check

With no input file, --check exercises the existing snapshot offline. Checking
the interactive controls and CSV requires Chromium and Python Playwright.
"""
import argparse
import csv
import json
import math
from pathlib import Path
import re
from statistics import median, mean

ROOT = Path(__file__).resolve().parent
REPORT = ROOT / "index.html"
PRE_START = 1796860800000   # Dec 10, 00:00 UTC
PRE_END = 1797465600000     # Dec 17, 00:00 UTC
POST_START = 1797480000000  # Dec 17, 04:00 UTC
POST_END = int(re.search(r'const snapshotEnd=(\d+);', REPORT.read_text())[1])
TAG = '<script type="application/json" id="snapshot">'
BOSSES = set(range(3337, 3350)) | set(range(3483, 3492))


BASE = '<script type="application/json" id="previous">'


def baseline():
    html = REPORT.read_text()
    return json.loads(html.split(BASE)[1].split("</script>")[0]) if BASE in html else []


def validate(rows):
    """Reject mixed windows, duplicate parses and unsafe or identifying fields."""
    seen = set()
    specs = {}
    for i, row in enumerate(rows):
        boss, spec, cls, dps, rank, char, seconds, code, fight, level, start, deaths, region, archive = row
        if not (boss in BOSSES and all(isinstance(v, (float, int)) and math.isfinite(v)
                                       for v in (dps, rank, char, seconds, fight, start, archive))
                and all(v is None or isinstance(v, (int, float)) and math.isfinite(v)
                        for v in (level, deaths))
                and 95 <= rank <= 100 and dps > 0 and seconds > 0 and archive in (0, 1)
                and re.fullmatch('[A-Za-z0-9]{16}', code)
                and all(re.fullmatch('[A-Za-z]+', v) for v in (spec, cls, region))
                and specs.setdefault(spec, cls) == cls
                and (PRE_START <= start < start + seconds * 1000 < PRE_END
                     or POST_START <= start < start + seconds * 1000 < POST_END)):
            raise ValueError(f"Invalid snapshot row {i}")
        key = code, fight, char
        if key in seen:
            raise ValueError(f"Repeated performance at row {i}")
        seen.add(key)
    if len(specs) != 20 or len(set(specs.values())) != 9:
        raise ValueError("Expected all 20 specs across nine classes")


def check_export(rows, exported, group):
    grouped = {}
    for r in rows:
        key = r[0], r[group], "before" if r[10] < PRE_END else "after"
        grouped.setdefault(key, []).append(r)
    assert len(exported) == len(BOSSES) * (20 if group == 1 else 9) * 2
    names = json.loads(re.search(r'const bosses=(.*?);', REPORT.read_text())[1])
    ids = {name: int(i) for i, name in names.items()}
    bests = {}
    for key, sample in grouped.items():
        values = bests[key] = {}
        for r in sample:
            values[r[5]] = max(values.get(r[5], 0), r[3])
    for result in exported:
        unit = result['spec'] if group == 1 else result['class']
        selected = grouped.pop((ids[result['boss']], unit, result['period']), [])
        assert None not in result and None not in result.values()
        assert int(result["parses"]) == len(selected)
        assert int(result['reports']) == len({r[7] for r in selected})
        before, after = [bests.get((ids[result['boss']], unit, phase), {}) for phase in ('before', 'after')]
        best = before if result['period'] == 'before' else after
        common = before.keys() & after.keys()
        assert int(result['paired_characters']) == len(common)
        if len(common) >= 3:
            change = median(100*(after[i]/before[i]-1) for i in common)
            assert abs(float(result['paired_median_change_pct'])-change) < .006
        else:
            assert not result['paired_median_change_pct']
        assert int(result["characters"]) == len(best)
        if not best:
            assert not result['median_dps'] and not result['peak_report']
            continue
        assert abs(float(result["median_dps"]) - median(best.values())) < .006
        assert abs(float(result["mean_dps"]) - mean(best.values())) < .006
        assert abs(float(result["highest_dps"]) - max(best.values())) < .006
        assert any(result["peak_report"].endswith(f'/{r[7]}#fight={r[8]}') for r in selected
                   if r[3] == max(best.values()))
    assert not grouped


def check(page_html, rows):
    import shutil
    from playwright.sync_api import sync_playwright

    with sync_playwright() as runner:
        browser = runner.chromium.launch(executable_path=shutil.which("chromium"))
        page = browser.new_page()
        errors = []
        page.on('pageerror', lambda error: errors.append(str(error)))
        page.set_content(page_html)
        page.set_default_timeout(4000)
        page.select_option('#target', '3337')
        assert page.locator('.sortArrow').count() == 0
        page.click('[data-period="0"]')
        for phase in (0, 1, 0):
            button = page.locator('.sort[data-col="2"]')

            for direction in ('descending', 'ascending'):
                button.click()
                assert page.locator('th[aria-sort]').get_attribute('aria-sort') == direction
                assert page.locator('.sortArrow').count() == 1
                assert button.locator('.sortArrow.' + ('post' if phase else 'pre')).inner_text() == ('↓' if direction == 'descending' else '↑')
                color = page.locator('.sortArrow').evaluate('e=>getComputedStyle(e).color')
                assert color == ('rgb(125, 226, 207)' if phase else 'rgb(167, 186, 255)')
                assert page.locator(f'[data-period="{phase}"]').get_attribute('aria-pressed') == 'true'
                cells = page.locator(f'tbody td:nth-child(3) div:nth-child({phase+1})').all_text_contents()
                values = [int(v.replace(',', '')) for v in cells if v != '—']
                assert values == sorted(values, reverse=direction == 'descending')
        for mode in ['unit', 'overview', 'matrix', 'all', 'boss']:
            page.click(f'[data-view={mode}]')
            assert page.locator('th:not(:has(.sort))').count() == 0
            page.locator('th:last-child .sort').last.click()
            assert page.locator('.sortArrow').count() == 1
            assert page.locator('th:last-child').get_attribute('aria-sort') == 'descending'
        page.click('#daily summary')
        page.select_option('#cohort', 'Arcane')
        assert page.inner_text('#scope') == 'Bandalar'
        observed = page.locator('#days b').all_text_contents()
        for day, value in enumerate(observed):
            start = PRE_START + day * 86400000
            count = sum(r[0] == 3337 and r[1] == 'Arcane' and start <= r[10] < start+86400000 for r in rows)
            assert int(value.replace(',', '')) == count
        assert len(observed) == math.ceil((POST_END-PRE_START)/86400000)
        for metric, fields in [('characters', (5,)), ('reports', (7,)), ('kills', (7, 8))]:
            page.select_option('#dailyMetric', metric)
            for day, value in enumerate(page.locator('#days b').all_text_contents()):
                start = PRE_START + day * 86400000
                keys = {tuple(r[i] for i in fields) for r in rows
                        if r[0] == 3337 and r[1] == 'Arcane' and start <= r[10] < start+86400000}
                assert int(value.replace(',', '')) == len(keys)
        for group, index in [('spec', 1), ('class', 2)]:
            page.select_option('#group', group)
            with page.expect_download() as event:
                page.click('#export')
            with event.value.path().open() as stream:
                check_export(rows, list(csv.DictReader(stream)), index)
        page.select_option('#duration', '2')
        page.select_option('#coverage', '3')
        timed = [r for r in rows if 120 <= r[6] < 180]
        counts = {}
        for r in timed:
            counts.setdefault((r[0], r[2], r[10]<PRE_END), set()).add(r[5])
        matched = [r for r in timed if all(len(counts.get((r[0],r[2],p),set()))>=3 for p in (True,False))]
        with page.expect_download() as event:
            page.click('#export')
        with event.value.path().open() as stream:
            check_export(matched, list(csv.DictReader(stream)), 2)
        page.select_option('#duration', '0')
        page.select_option('#coverage', '0')
        page.click('[data-view=overview]')
        assert page.locator('tbody tr').count() == 9
        page.click('[data-view=matrix]')
        assert page.locator('tbody tr').count() == 22
        assert page.locator('thead th').count() == 10
        page.select_option('#cut', '1797501600000')
        page.click('[data-view=all]')
        assert page.locator('tbody tr').count() == 22
        page.click('[data-boss="3349"]')
        assert page.inner_text('#heading') == 'The Wild King'
        page.click('[data-unit="Mage"]')
        assert page.locator('tbody tr').count() == 22
        page.select_option('#sample', 'noarchive')
        page.select_option('#floor', '99')
        page.select_option('#raid', 'Hyjal Summit')
        page.select_option('#measure', 'peak')
        assert page.locator('tbody tr').count() == 13
        page.set_viewport_size({'width': 390, 'height': 815})
        assert page.evaluate("document.documentElement.scrollWidth <= window.innerWidth")
        assert not errors, errors
        browser.close()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('input', type=Path, nargs='?')
    parser.add_argument('--check', action='store_true')
    args = parser.parse_args()
    head, embedded = REPORT.read_text().split(TAG, 1)
    payload, tail = embedded.split('</script>', 1)
    global POST_END
    if args.input:
        batch = json.loads(args.input.read_text())
        POST_END = int(batch["end"])
        rows = batch["rows"]
        pending = int(batch.get("pending", 0))
        previous = baseline()
        if BASE in head:
            head = head.split(BASE)[0]
        if pending:
            previous = previous or json.loads(payload)
            validate(previous)
            head += BASE + json.dumps(previous, separators=(',', ':')) + '</script>\n'
        status = f'{int(batch["full"]):,} full reports downloaded. ' if "full" in batch else ""
        if pending:
            status += (f'Interim refresh with {pending:,} earlier fights still pending. '
                       'Only rechecked data is shown. Counts may fall during recovery.')
        head = re.sub(r'<p id="progress">.*?</p>', '<p id="progress">'+status+'</p>', head)
        tail = re.sub(r"const snapshotEnd=\d+;", f"const snapshotEnd={POST_END};", tail)
    else:
        rows = json.loads(payload)
    validate(rows)
    records = ',\n'.join(json.dumps(r, separators=(',', ':')) for r in rows)
    output = head + TAG + '[\n' + records + '\n]</script>' + tail
    if args.check:
        check(output, rows)
    if args.input:
        REPORT.write_text(output)
    for phase, subset in [('Before', [r for r in rows if r[10] < PRE_END]),
                          ('After', [r for r in rows if r[10] >= POST_START])]:
        print(phase, len(subset), 'parses,', len({r[5] for r in subset}), 'characters,',
              len({r[7] for r in subset}), 'reports,', len({r[0] for r in subset}), 'bosses')


if __name__ == '__main__':
    main()
