"""Opens the published Blazor demo in a headless Chromium (Playwright), waits for the figure to be drawn, checks that
the canvas is not blank and that a mouse wheel step redraws it, and saves a screenshot. Then, as a phone (touch, 390 px
wide): opens a 3D recipe from the drawer, checks that a one-finger drag rotates the view and that a checkbox in the
property inspector redraws the figure. The C# button must show the code of the recipe, and that of the next one chosen.
Usage: python smoke.py http://localhost:8000/ screenshot.png. Exit code 1 on failure."""
import io
import os
import time
import sys

from PIL import Image
from playwright.sync_api import sync_playwright

url, shot = sys.argv[1], sys.argv[2]
failed = False
with sync_playwright() as p:
    # WebGL2 without a GPU: SwiftShader, Chromium's software implementation
    browser = p.chromium.launch(args=['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'])
    page = browser.new_page(viewport={'width': 1300, 'height': 850})
    page.on('console', lambda m: print('console:', m.text)
            if m.type in ('error', 'warning') or 'AtlasPlot: exported' in m.text else None)
    page.goto(url)
    page.wait_for_function("document.querySelector('#frames') && +document.querySelector('#frames').textContent > 0",
                           timeout=180000)
    # the icons the page names are published with it (they come from assets/icon)
    for link in page.query_selector_all('link[rel="icon"], link[rel="apple-touch-icon"]'):
        address = link.evaluate('e => e.href')
        reply = page.request.get(address)
        size = Image.open(io.BytesIO(reply.body())).size if reply.ok else None
        print('icon %s: %d, %s' % (address, reply.status, size))
        failed = failed or not reply.ok
    page.wait_for_timeout(1500)
    page.wait_for_timeout(1000)
    renderer = page.text_content('#renderer')
    print('renderer: ' + renderer)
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
    # what a screen reader is told of the figure
    told = page.evaluate('''() => {
        const f = document.querySelector('canvas').closest('[role=application]');
        if (!f) return ['', ''];
        f.focus();
        return [f.getAttribute('aria-label'), f.getAttribute('aria-describedby')];
    }''')
    page.wait_for_timeout(500)
    described = page.text_content('#' + told[1]) if told[1] else ''
    print('screen reader: "%s": %s' % (told[0], described[:200]))
    unread = not told[0] or 'chart' not in described
    print('frames: %d, then %d after a wheel step; canvas ink: %.1f%%; error: %s' % (frames, after, 100 * ink, error or 'none'))
    failed = failed or frames < 1 or after <= frames or ink < 0.05 or bool(error) or not renderer.startswith('WebGL2')

    # speed in the browser: frames per second while an animation plays and while a mouse drag turns a 3D view
    def fps(seconds, action=None):
        start, t0 = int(page.text_content('#frames')), page.evaluate('performance.now()')
        if action: action()
        else: page.wait_for_timeout(int(seconds * 1000))
        return (int(page.text_content('#frames')) - start) * 1000.0 / (page.evaluate('performance.now()') - t0)

    def open_recipe(text):
        page.fill('.search', text)
        page.wait_for_timeout(300)
        page.click('.drawer .item:not(:first-child)')
        page.wait_for_timeout(1500)

    play_fps = fps(4)   # the first page: insets and an animation, playing
    cbox = page.query_selector('canvas').bounding_box()

    def drag():
        cx, cy = cbox['x'] + cbox['width'] / 2, cbox['y'] + cbox['height'] * 0.6
        page.mouse.move(cx, cy)
        page.mouse.down(button='right')
        for k in range(120):
            page.mouse.move(cx + 2 * k, cy + 0.3 * k)
            page.wait_for_timeout(16)
        page.mouse.up(button='right')
    open_recipe('A trajectory')
    rotate_small = fps(0, drag)
    open_recipe('Interlagos')
    rotate_big = fps(0, drag)
    print('browser speed: the first page playing %.1f fps; turning a 3D view: trajectory %.1f fps, Interlagos %.1f fps'
          % (play_fps, rotate_small, rotate_big))

    # the code of the recipe, under its figure
    page.click('.code-button')
    page.wait_for_selector('.code pre')
    before_code = page.text_content('.code pre')
    open_recipe('A tree of panels')
    page.click('.copy-code')
    page.wait_for_timeout(500)
    code, told_copied = page.text_content('.code pre'), page.text_content('.copied')
    page.screenshot(path=shot.replace('.png', '-code.png'))
    small = page.query_selector('.figure canvas').bounding_box()['height']
    page.click('.close-code')
    page.wait_for_timeout(800)
    whole = page.query_selector('.figure canvas').bounding_box()['height']
    coded = 'figure.Content = root;' in code and code != before_code and bool(told_copied) and small > 100 and whole > small and page.query_selector('.code') is None
    print('code: %d lines, "%s"; the figure %.0f px high with it, %.0f without: %s' % (code.count('\n') + 1, told_copied, small, whole, 'ok' if coded else 'FAILED'))
    failed = failed or not coded

    # a GIF export, downloaded: the browser has one thread, so the export draws and encodes frame by frame
    open_recipe('Draw a part of the data')
    ebox = page.query_selector('canvas').bounding_box()
    ex, ey = ebox['x'] + ebox['width'] - 62, ebox['y'] + ebox['height'] - 18   # the player bar's export button
    page.mouse.move(ex, ey)
    page.wait_for_timeout(800)
    exported = False
    try:
        with page.expect_download(timeout=240000) as download:
            page.mouse.click(ex, ey)
        size = os.path.getsize(download.value.path())
        exported = size > 1000
        print('export: %s, %d bytes' % (download.value.suggested_filename, size))
    except Exception as e:
        print('export: no file was downloaded (%s)' % str(e).splitlines()[0])
    failed = failed or not exported

    # a phone
    phone = browser.new_context(viewport={'width': 390, 'height': 844}, is_mobile=True, has_touch=True,
                                device_scale_factor=2).new_page()
    phone.on('console', lambda m: print('phone console:', m.text)
             if m.type in ('error', 'warning') or 'AtlasPlot: exported' in m.text else None)
    phone.goto(url)
    phone.wait_for_function("document.querySelector('#frames') && +document.querySelector('#frames').textContent > 0",
                            timeout=180000)
    phone.wait_for_timeout(1000)

    def frame_count():
        return int(phone.text_content('#frames'))

    def canvas_png():
        return phone.query_selector('canvas').screenshot()

    # the first page's animation exported on the phone: the page must stay alive (the progress shows) and a file come
    pbox = phone.query_selector('canvas').bounding_box()
    px, py = pbox['x'] + pbox['width'] - 62, pbox['y'] + pbox['height'] - 18   # the player bar's export button
    phone.mouse.move(px, py)
    phone.wait_for_timeout(800)
    phone_export, progress_seen, t0 = False, False, time.time()
    try:
        with phone.expect_download(timeout=300000) as download:
            phone.tap('canvas', position={'x': pbox['width'] - 62, 'y': pbox['height'] - 18})
            try:
                phone.wait_for_selector('text=Exporting', timeout=20000)
                progress_seen = True
            except Exception:
                pass
        size = os.path.getsize(download.value.path())
        phone_export = size > 1000
        print('phone export of the first page: %s, %d bytes in %.0f s; progress %s' % (
            download.value.suggested_filename, size, time.time() - t0, 'shown' if progress_seen else 'NOT shown'))
    except Exception as e:
        print('phone export: no file was downloaded (%s)' % str(e).splitlines()[0])
    failed = failed or not phone_export or not progress_seen

    phone.tap('.menu-button')
    phone.wait_for_timeout(400)
    phone.fill('.search', 'trajectory')
    phone.wait_for_timeout(400)
    phone.tap('.drawer .item:not(:first-child)')
    phone.wait_for_timeout(1500)
    title = phone.text_content('.bar-title span')
    box = phone.query_selector('canvas').bounding_box()
    before_png, before = canvas_png(), frame_count()
    cdp = phone.context.new_cdp_session(phone)
    x0, y0 = box['x'] + box['width'] / 2, box['y'] + box['height'] / 2

    def touch(kind, x, y):
        points = [] if kind == 'touchEnd' else [{'x': x, 'y': y, 'id': 1}]
        cdp.send('Input.dispatchTouchEvent', {'type': kind, 'touchPoints': points})

    touch('touchStart', x0, y0)
    for k in range(1, 11):
        touch('touchMove', x0 + 8 * k, y0 + 2 * k)
        phone.wait_for_timeout(30)
    touch('touchEnd', 0, 0)
    phone.wait_for_timeout(1000)
    dragged = frame_count() > before and canvas_png() != before_png
    print('phone: recipe "%s", one-finger drag %s' % (title, 'rotated the view' if dragged else 'did NOT change the view'))

    phone.tap('.inspector-button')
    where = ''
    for _ in range(40):   # until the inspector has drawn itself, and stays where it is
        phone.wait_for_timeout(500)
        last, where = where, phone.text_content('#checkbox')
        if where and where == last:
            break
    edited = False
    if where:
        x, y = map(float, where.split())
        before = frame_count()
        phone.locator('.inspector-body canvas').tap(position={'x': x, 'y': y})
        phone.wait_for_timeout(1000)
        edited = frame_count() > before
    print('phone: inspector, a check box at %s; tapping it %s' % (where or 'nowhere', 'redrew the figure' if edited else 'did NOT redraw'))
    phone.screenshot(path=shot.replace('.png', '-phone.png'))
    print('phone renderer: ' + phone.text_content('#renderer'))
    phone_error = phone.text_content('#error')
    if phone_error:
        print('phone error:', phone_error)
    failed = failed or unread or not dragged or not edited or bool(phone_error)
    browser.close()
sys.exit(1 if failed else 0)
