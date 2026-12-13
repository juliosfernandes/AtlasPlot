"""Opens the published Blazor demo in a headless Chromium (Playwright), waits for the figure to be drawn, checks that
the canvas is not blank and that a mouse wheel step redraws it, and saves a screenshot.
Usage: python smoke.py http://localhost:8000/ screenshot.png. Exit code 1 on failure."""
import sys

from playwright.sync_api import sync_playwright

url, shot = sys.argv[1], sys.argv[2]
failed = False
with sync_playwright() as p:
    browser = p.chromium.launch()
    page = browser.new_page(viewport={'width': 1300, 'height': 850})
    page.on('console', lambda m: print('console:', m.text) if m.type in ('error', 'warning') else None)
    page.goto(url)
    page.wait_for_function("document.querySelector('#frames') && +document.querySelector('#frames').textContent > 0",
                           timeout=180000)
    page.wait_for_timeout(1500)
    frames = int(page.text_content('#frames'))
    error = page.text_content('#error')
    stats = page.evaluate("""() => {
        const c = document.querySelector('canvas'), g = c.getContext('2d');
        const d = g.getImageData(0, 0, c.width, c.height).data;
        let ink = 0, clear = 0, r = 0, gr = 0, b = 0;
        for (let i = 0; i < d.length; i += 4) {
            if (d[i + 3] < 128) { clear++; continue; }
            if (d[i] < 240 || d[i + 1] < 240 || d[i + 2] < 240) ink++;
            r += d[i]; gr += d[i + 1]; b += d[i + 2];
        }
        const n = c.width * c.height, opaque = Math.max(1, n - clear);
        return { ink: ink / n, clear: clear / n, mean: [r / opaque, gr / opaque, b / opaque], size: [c.width, c.height] };
    }""")
    ink = stats['ink']
    print('canvas %dx%d: %.1f%% transparent, %.1f%% ink, mean color %s' % (stats['size'][0], stats['size'][1],
          100 * stats['clear'], 100 * ink, [round(v) for v in stats['mean']]))
    box = page.query_selector('canvas').bounding_box()
    page.mouse.move(box['x'] + box['width'] * 0.25, box['y'] + box['height'] * 0.25)
    page.mouse.wheel(0, -120)
    page.wait_for_timeout(1500)
    after = int(page.text_content('#frames'))
    page.screenshot(path=shot)
    print('frames: %d, then %d after a wheel step; canvas ink: %.1f%%; error: %s' % (frames, after, 100 * ink, error or 'none'))
    failed = frames < 1 or after <= frames or ink < 0.05 or bool(error)
    browser.close()
sys.exit(1 if failed else 0)
