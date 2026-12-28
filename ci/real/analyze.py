# the natural drags read from the captures of drive.exe
import sys, csv, math, statistics as st, json, glob, re
def pct(v, p):
    v = sorted(v); return v[min(len(v) - 1, max(0, math.ceil(len(v) * p) - 1))] if v else float('nan')
def natural(prefix):
    rows = list(csv.reader(open(prefix + '-moves.csv')))
    head = rows[0]; start = float(head[3]); end = float(head[5]); rx = int(head[7]); ry = int(head[9])
    moves = [(float(r[0]), int(r[1]) - rx, int(r[2]) - ry) for r in rows[1:]]
    caps = [(float(r[0]), int(r[1]), float(r[2]), float(r[3]), float(r[4])) for r in csv.reader(open(prefix + '-caps.csv'))]
    def pointer(t):
        p = moves[0]
        for m in moves:
            if m[0] <= t: p = m
            else: break
        return p[1], p[2]
    before = [c for c in caps if c[0] < start and c[4] > 20]
    if not before: return {'run': prefix, 'error': 'the control not found before the drag'}
    c0 = before[-1]; px0, py0 = pointer(start - 1) if False else (moves[0][1], moves[0][2])
    ox, oy = px0 - c0[2], py0 - c0[3]
    during = [c for c in caps if start <= c[0] <= end]
    changes = [c[0] for c in during if c[1]]
    gaps = [b - a for a, b in zip(changes, changes[1:])]
    dist = []
    for c in during:
        if c[4] > 20:
            px, py = pointer(c[0]); dist.append(math.hypot(px - ox - c[2], py - oy - c[3]))
    after = [c for c in caps if c[0] > end]
    last_change = max([c[0] for c in after if c[1]], default=end)
    final = [c for c in after if c[4] > 20]
    fx = final[-1][2] if final else float('nan')
    reach = next((c[0] for c in after if c[4] > 20 and abs(c[2] - fx) < 2 and abs(c[3] - final[-1][3]) < 2), float('nan')) if final else float('nan')
    caprate = len(caps) / ((caps[-1][0] - caps[0][0]) / 1000) if len(caps) > 1 else 0
    return {'run': prefix.split('/')[-1].split('\\')[-1], 'fps': round(len(changes) / ((end - start) / 1000), 1), 'max_gap_ms': round(max(gaps, default=float('nan')), 1),
            'dist_mean_px': round(st.mean(dist), 1) if dist else None, 'dist_p95_px': round(pct(dist, .95), 1) if dist else None, 'dist_max_px': round(max(dist), 1) if dist else None,
            'final_reached_ms': round(reach - end, 1), 'last_change_ms': round(last_change - end, 1), 'changes_after_stop': sum(1 for c in after if c[1]), 'captures_per_s': round(caprate)}
if __name__ == '__main__':
    out = [natural(p[:-10]) for p in sorted(glob.glob(sys.argv[1] + '*-moves.csv'))]
    for o in out: print('NATURAL ' + json.dumps(o))
    ok = [o for o in out if 'fps' in o]
    if ok:
        def col(k): return [o[k] for o in ok if o.get(k) is not None and not (isinstance(o[k], float) and math.isnan(o[k]))]
        print('NATURAL ALL ' + json.dumps({k: {'median': round(st.median(col(k)), 1), 'p95': round(pct(col(k), .95), 1)} for k in ['fps', 'max_gap_ms', 'dist_mean_px', 'dist_max_px', 'final_reached_ms', 'last_change_ms', 'changes_after_stop'] if col(k)}))
