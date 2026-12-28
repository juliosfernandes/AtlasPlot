# the time of each stage of a move, from the extension's log and the captures of drive.exe
import sys, csv, json, glob, math, statistics as st
def pct(v, p):
    v = sorted(v); return v[min(len(v) - 1, max(0, math.ceil(len(v) * p) - 1))] if v else float('nan')
log, prefix = sys.argv[1], sys.argv[2]
timing = [json.loads(l.split('TIMING ', 1)[1]) for l in open(log, encoding='utf-8', errors='replace') if 'TIMING ' in l]
sends, changes, drags = [], [], []
for p in sorted(glob.glob(prefix + '*-moves.csv')):
    rows = list(csv.reader(open(p))); t0 = float(rows[0][1])
    sends += [t0 + float(r[0]) for r in rows[1:]]
    drags.append([(t0 + float(r[0]), int(r[1])) for r in rows[1:]])
    changes += [t0 + float(r[0]) for r in csv.reader(open(p.replace('-moves', '-caps'))) if r[1] == '1']
sends.sort(); changes.sort()
stages = {k: [] for k in ['input->webview event', 'event->posted (one a frame)', 'posted->designer', 'waiting for the designer to draw', 'drawing and packing',
                          'designer->webview', 'unpacking and drawing on the canvas', 'canvas->next paint', 'paint->screen', 'total input->screen']}
lo, hi = (sends[0], sends[-1] + 1500) if sends else (0, 0)
for t in timing:
    if not all(isinstance(t.get(k), (int, float)) for k in ['evt', 'post', 'arrive', 'start', 'ready', 'recv', 'drawn', 'paint']) or not (lo <= t['evt'] <= hi): continue
    before = [s for s in sends if s <= t['evt'] + 1]
    screen = next((c for c in changes if c >= t['paint'] - 1), None)
    if before: stages['input->webview event'].append(t['evt'] - before[-1])
    stages['event->posted (one a frame)'].append(t['post'] - t['evt'])
    stages['posted->designer'].append(t['arrive'] - t['post'])
    stages['waiting for the designer to draw'].append(t['start'] - t['arrive'])
    stages['drawing and packing'].append(t['ready'] - t['start'])
    stages['designer->webview'].append(t['recv'] - t['ready'])
    stages['unpacking and drawing on the canvas'].append(t['drawn'] - t['recv'])
    stages['canvas->next paint'].append(t['paint'] - t['drawn'])
    if screen is not None and screen - t['paint'] < 200: stages['paint->screen'].append(screen - t['paint'])
    if before and screen is not None and screen - t['paint'] < 200: stages['total input->screen'].append(screen - before[-1])
print('STAGES frames: %d of %d timings in the drags' % (len(stages['drawing and packing']), len(timing)))
for k, v in stages.items():
    if v: print('STAGE %-38s median %6.1f ms  p95 %6.1f ms  (%d)' % (k, st.median(v), pct(v, .95), len(v)))
by = [t.get('bytes', 0) for t in timing]
if by: print('STAGE frame size: median %d bytes, %d x %d pixels' % (st.median(by), st.median([t.get('w', 0) for t in timing]), st.median([t.get('h', 0) for t in timing])))

# the frames on the screen during each drag (a paint, then the next refresh): how many a second, the longest wait, how far
# the pointer was from where the frame shows it (the move the frame drew, against the pointer when it reached the screen),
# and how long after the last move the last frame came
def at(drag, t):
    x = drag[0][1]
    for m in drag:
        if m[0] <= t: x = m[1]
        else: break
    return x
full = [t for t in timing if all(isinstance(t.get(k), (int, float)) for k in ['evt', 'paint'])]
for i, drag in enumerate(drags):
    a, b = drag[0][0], drag[-1][0]
    paints = sorted(t['paint'] for t in full if a <= t['paint'] <= b)
    gaps = [y - x for x, y in zip(paints, paints[1:])]
    dist = [abs(at(drag, t['paint'] + 17) - at(drag, t['evt'])) for t in full if a <= t['paint'] <= b]
    after = [t['paint'] for t in full if b < t['paint'] < b + 1000]
    print('SCREEN drag %d: %.1f frames a second, longest wait %.0f ms, pointer ahead of the frame by %.1f px on average (p95 %.0f, max %.0f), last frame %.0f ms after the last move (%d frames after it)' % (
        i + 1, len(paints) / ((b - a) / 1000), max(gaps) if gaps else float('nan'), st.mean(dist) if dist else float('nan'), pct(dist, .95), max(dist) if dist else float('nan'), (max(after) - b) if after else 0, len(after)))
