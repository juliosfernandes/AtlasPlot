"""Opens the published Blazor demo in a headless Chromium (Playwright), waits for the figure to be drawn, checks that
the canvas is not blank and that a mouse wheel step redraws it, and saves a screenshot.
Usage: python smoke.py http://localhost:8000/ screenshot.png. Exit code 1 on failure."""
import io
import sys

from PIL import Image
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
    # what the browser shows inside the canvas: a screenshot of it, not the canvas's own pixels
    shown = Image.open(io.BytesIO(page.query_selector('canvas').screenshot())).convert('RGB')
    pixels = list(shown.getdata())
    ink = sum(1 for r, g, b in pixels if r < 240 or g < 240 or b < 240) / len(pixels)
    mean = [round(sum(p[k] for p in pixels) / len(pixels)) for k in range(3)]
    print('canvas %dx%d on screen: %.1f%% ink, mean color %s' % (shown.width, shown.height, 100 * ink, mean))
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
