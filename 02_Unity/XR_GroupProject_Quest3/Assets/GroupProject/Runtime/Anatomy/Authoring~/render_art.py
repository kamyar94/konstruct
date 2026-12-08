"""Preview renderer for the anatomy line art (same format as AnatomyArt.Source in the C# file).

usage: python render_art.py <art file (.txt or .cs)> <out.png> [moment] [scale]
"""
import re, sys, math
import numpy as np, cv2

S = 4  # supersampling

def hexc(h):
    h = h.lstrip('#'); return np.array([int(h[i:i+2], 16) for i in (0, 2, 4)], np.float32) / 255.0

T = dict(resting=hexc('3B4A63'), safe=hexc('3FCF8E'), caution=hexc('F5B942'), high=hexc('FF6B6B'),
         body=hexc('4A5462'), tissue=hexc('1A222C'), sep=hexc('121921'), dark=hexc('121921'), bone=hexc('D5DCE5'), boneshade=hexc('9AA6B4'),
         surface=hexc('121921'), skin=hexc('2E3947'))

# ------------------------------------------------------------------ path parsing
def tokens(d):
    return re.findall(r'[MmLlHhVvCcSsQqZz]|-?(?:\d+\.?\d*|\.\d+)(?:e-?\d+)?', d)

def flatten(d, seg=10):
    toks = tokens(d); i = 0; subs = []; cur = []; p = np.zeros(2); start = np.zeros(2); cmd = None; lastc = None
    def num():
        nonlocal i; v = float(toks[i]); i += 1; return v
    closed = []
    while i < len(toks):
        if re.match(r'[A-Za-z]', toks[i]): cmd = toks[i]; i += 1
        rel = cmd.islower(); c = cmd.upper()
        if c == 'Z':
            if cur: subs.append((cur, True))
            cur = []; p = start.copy(); lastc = None; continue
        if c == 'M':
            if cur: subs.append((cur, False))
            q = np.array([num(), num()]); p = p + q if rel else q; start = p.copy(); cur = [p.copy()]
            cmd = 'l' if rel else 'L'; lastc = None; continue
        if c == 'L':
            q = np.array([num(), num()]); p = p + q if rel else q; cur.append(p.copy()); lastc = None
        elif c == 'H':
            x = num(); p = np.array([p[0] + x if rel else x, p[1]]); cur.append(p.copy()); lastc = None
        elif c == 'V':
            y = num(); p = np.array([p[0], p[1] + y if rel else y]); cur.append(p.copy()); lastc = None
        elif c in 'CS':
            if c == 'C':
                c1 = np.array([num(), num()]); c1 = p + c1 if rel else c1
            else:
                c1 = 2 * p - lastc if lastc is not None else p.copy()
            c2 = np.array([num(), num()]); e = np.array([num(), num()])
            if rel: c2 = p + c2; e = p + e
            for k in range(1, seg + 1):
                t = k / seg
                cur.append((1-t)**3*p + 3*(1-t)**2*t*c1 + 3*(1-t)*t*t*c2 + t**3*e)
            lastc = c2; p = e
        elif c == 'Q':
            c1 = np.array([num(), num()]); e = np.array([num(), num()])
            if rel: c1 = p + c1; e = p + e
            for k in range(1, seg + 1):
                t = k / seg; cur.append((1-t)**2*p + 2*(1-t)*t*c1 + t*t*e)
            p = e; lastc = None
    if cur: subs.append((cur, False))
    return [(np.array(s), cl) for s, cl in subs if len(s) >= 2]

def ellipse_poly(cx, cy, rx, ry, n=40):
    a = np.linspace(0, 2*np.pi, n, endpoint=False)
    return np.stack([cx + rx*np.cos(a), cy + ry*np.sin(a)], 1)

def rrect_poly(x, y, w, h, r, n=6):
    r = min(r, w/2, h/2); pts = []
    for cx, cy, a0 in [(x+w-r, y+r, -90), (x+w-r, y+h-r, 0), (x+r, y+h-r, 90), (x+r, y+r, 180)]:
        for k in range(n+1):
            a = math.radians(a0 + 90*k/n); pts.append((cx + r*math.cos(a), cy + r*math.sin(a)))
    return np.array(pts)

# ------------------------------------------------------------------ art parsing
def load_art(path):
    txt = open(path, encoding='utf-8').read()
    if path.endswith('.cs'):
        m = re.search(r'Source\s*=\s*@"(.*?)";', txt, re.S); txt = m.group(1)
    shapes = []
    for line in txt.splitlines():
        line = line.strip()
        if not line or line.startswith('#'): continue
        parts = line.split(None, 5)
        fig, layer, paint, side, kind = parts[:5]; rest = parts[5] if len(parts) > 5 else ''
        shapes.append(dict(fig=fig, layer=layer, paint=paint, side=side, kind=kind, rest=rest))
    return shapes

def geometry(sh, mirror):
    """Returns list of (kind, polyline points, closed, width)."""
    k, r = sh['kind'], sh['rest']
    out = []
    if k == 'fill':
        for pts, cl in flatten(r): out.append(('fill', pts, True, 0))
    elif k == 'stroke':
        w, d = r.split(None, 1)
        for pts, cl in flatten(d): out.append(('stroke', pts, cl, float(w)))
    elif k == 'soft':
        w, d = r.split(None, 1)
        for pts, cl in flatten(d): out.append(('soft', pts, True, float(w)))
    elif k in ('ellipse', 'glow'):
        cx, cy, rx, ry = map(float, r.split()[:4]); out.append((k if k == 'glow' else 'fill', ellipse_poly(cx, cy, rx, ry), True, 0))
        if k == 'glow': out[-1] = ('glow', np.array([[cx, cy], [rx, ry]]), True, 0)
    elif k == 'circle':
        cx, cy, rr = map(float, r.split()[:3]); out.append(('fill', ellipse_poly(cx, cy, rr, rr), True, 0))
    elif k == 'rect':
        x, y, w, h, rr = map(float, r.split()[:5]); out.append(('fill', rrect_poly(x, y, w, h, rr), True, 0))
    if mirror:
        out = [(kk, (np.array([[200 - pts[0][0], pts[0][1]], pts[1]]) if kk == 'glow' else np.stack([200 - pts[:, 0], pts[:, 1]], 1)), cl, w) for kk, pts, cl, w in out]
    return out

# ------------------------------------------------------------------ colouring model (spec 8.5)
def c01(x): return max(0.0, min(1.0, x))
RANK = dict(resting=0, safe=1, caution=2, high=3)
def worst(a, b): return a if RANK[a] >= RANK[b] else b
def trunkFlexBand(v): return 'high' if v > 60 else 'caution' if (v > 20 or v < -20) else 'safe'
def sideTwistBand(v): return 'caution' if abs(v) > 10 else 'safe'
def neckBand(v): return 'caution' if (v > 20 or v < -5) else 'safe'
def armBand(v): return 'high' if v > 90 else 'caution' if v > 45 else 'safe'
def elbowBand(v): return 'safe' if 60 <= v <= 100 else 'caution'
def kneeReba(v): return 'high' if v > 60 else 'caution' if v > 30 else 'safe'
def matchBand(v, g): d = abs(v - g); return 'safe' if d <= 15 else 'caution' if d <= 30 else 'high'

MOMENTS = {
    'standing': dict(held=False, trunk=5, side=1, twist=2, neck=8, arm=[10, 12], elbow=[15, 18], hip=[6, 6], knee=[6, 8], guide=dict(knee=[5, 5])),
    'squat': dict(held=True, trunk=18, side=2, twist=3, neck=14, arm=[34, 30], elbow=[72, 70], hip=[88, 86], knee=[96, 92], guide=dict(knee=[90, 90])),
    'stoop': dict(held=True, trunk=72, side=4, twist=6, neck=34, arm=[62, 58], elbow=[32, 30], hip=[78, 76], knee=[10, 12], guide=dict(knee=[90, 90])),
    'none': None,
}

def groups(m, s):
    held, trunk, neck, arm, elbow, hip, knee = m['held'], m['trunk'], m['neck'], m['arm'][s], m['elbow'][s], m['hip'][s], m['knee'][s]
    kb = matchBand(knee, m['guide']['knee'][s]) if m.get('guide') else kneeReba(knee)
    st = max(abs(m['side']), abs(m['twist']))
    tb = worst(trunkFlexBand(trunk), worst(sideTwistBand(m['side']), sideTwistBand(m['twist'])))
    H = 1.0 if held else 0.0
    return dict(
        neck=(c01(abs(neck) / 45), neckBand(neck)),
        trapezius=(max(c01(neck / 45), c01(arm / 120), 0.4 * H), worst(neckBand(neck), armBand(arm))),
        deltoids=(c01(arm / 90), armBand(arm)),
        pectorals=(c01(c01(arm / 120) + 0.2 * H), armBand(arm)),
        biceps=(c01(elbow / 110) if held else 0.5 * c01(elbow / 110), elbowBand(elbow)),
        triceps=(0.25 * H, 'safe'),
        forearms=(0.6 if held else 0.5 * c01(elbow / 150), elbowBand(elbow)),
        abdominals=(c01(0.35 * c01(trunk / 60) + st / 30), sideTwistBand(st)),
        obliques=(c01(0.35 * c01(trunk / 60) + st / 30), sideTwistBand(st)),
        latissimus=(max(c01(arm / 120), 0.35 * H), armBand(arm)),
        erectors=(c01(trunk / 60), tb),
        gluteals=(c01(hip / 90), worst(trunkFlexBand(trunk), kb)),
        hamstrings=(c01(hip / 90), worst(trunkFlexBand(trunk), kb)),
        quadriceps=(c01(knee / 90), kb),
        adductors=(0.5 * c01(knee / 90), kb),
        calves=(c01(0.5 * c01(knee / 90) + 0.15 * H), 'safe'),
        shins=(0.4 * c01(knee / 90), 'safe'),
    )

def bones(m, s):
    kb = matchBand(m['knee'][s], m['guide']['knee'][s]) if m.get('guide') else kneeReba(m['knee'][s])
    st = max(abs(m['side']), abs(m['twist']))
    tb = worst(trunkFlexBand(m['trunk']), worst(sideTwistBand(m['side']), sideTwistBand(m['twist'])))
    return {'b.shoulder': armBand(m['arm'][s]) if m['arm'][s] > 20 else None,
            'b.elbow': elbowBand(m['elbow'][s]) if (m['elbow'][s] > 20 and m['held']) else None,
            'b.hip': worst(trunkFlexBand(m['trunk']), kb) if m['hip'][s] > 20 else None,
            'b.knee': kb if m['knee'][s] > 15 else None,
            'b.neck': neckBand(m['neck']) if abs(m['neck']) > 10 else None,
            'b.lumbar': tb if (m['trunk'] > 10 or st > 5) else None}

def lerp(a, b, t): return a + (b - a) * t
def muscle_colour(g):
    if g is None or g[0] < 0.25: return T['resting']
    t = c01((g[0] - 0.25) / 0.75) ** 1.3
    return lerp(T[g[1]] * 0.42, T[g[1]], t)

ALIAS = {'trap': 'trapezius', 'neckF': 'neck', 'pec': 'pectorals', 'delt': 'deltoids', 'tri': 'triceps', 'bic': 'biceps', 'fore': 'forearms',
         'abs': 'abdominals', 'add': 'adductors', 'quad': 'quadriceps', 'shin': 'shins', 'calf': 'calves', 'upb': 'latissimus', 'low': 'erectors',
         'glu': 'gluteals', 'ham': 'hamstrings', 'b-sh': 'b.shoulder', 'b-el': 'b.elbow', 'b-hip': 'b.hip', 'b-knee': 'b.knee', 'b-neck': 'b.neck',
         'b-lum': 'b.lumbar', 'g-sh': 'g.shoulder', 'g-el': 'g.elbow', 'g-hip': 'g.hip', 'g-knee': 'g.knee', 'g-neck': 'g.neck', 'g-lum': 'g.lumbar'}

def paint_of(name, side, m):
    """colour (rgb), alpha for a paint name on a side (0 left, 1 right, 2 centre)."""
    name = ALIAS.get(name, name)
    if name in T: return T[name], 1.0
    if name.startswith('b.') or name.startswith('g.'):
        reg = 'b.' + name[2:]
        if m is None: band = None
        else:
            bl = [bones(m, 0)[reg], bones(m, 1)[reg]] if side == 2 else [bones(m, side)[reg]]
            bl = [b for b in bl if b]; band = None
            for b in bl: band = b if band is None else worst(band, b)
        if name.startswith('b.'):
            return (lerp(T['bone'], T[band], 0.8) if band else T['bone']), 1.0
        return (T[band] if band else T['bone']), (0.35 if band else 0.0)
    if m is None: return T['resting'], 1.0
    if side == 2:
        a, b = groups(m, 0)[name], groups(m, 1)[name]; g = ((a[0] + b[0]) / 2, worst(a[1], b[1]))
    else: g = groups(m, side)[name]
    return muscle_colour(g), 1.0

# ------------------------------------------------------------------ rendering
# The line between limb muscles is narrower than on the trunk (AnatomyFigure.SeparationWidthOf).
LIMBS = {'biceps', 'triceps', 'forearms', 'quadriceps', 'hamstrings', 'adductors', 'calves', 'shins'}
LIMB_SEP = 1.6

def lit(col, k):
    """A colour made k times lighter with its hue kept: scaled, then divided by its largest channel above 1."""
    c = np.asarray(col, np.float32) * k
    return c / max(1.0, float(c.max()))

def render_figure(shapes, fig, mode, m, scale=2.0, bg=T['surface'], sep_w=2.4, feather=True):
    W, H = int(200 * scale), int(520 * scale)
    img = np.ones((H * S, W * S, 3), np.float32) * bg
    k = scale * S
    order = ['bone', 'glow'] if mode == 'skeleton' else (['base', 'musc', 'hi', 'line'] if mode == 'muscles' else ['bone', 'glow', 'musc', 'hi', 'line'])
    # glow first under bones
    layer_rank = {'glow': 0, 'bone': 1, 'base': 2, 'musc': 3, 'hi': 3, 'line': 3}
    seq = [sh for sh in shapes if fig in sh['fig'] and sh['layer'] in order]
    seq.sort(key=lambda sh: layer_rank[sh['layer']])  # stable
    for sh in seq:
        for mirror in ([False, True] if sh['side'] == 'H' else [False]):
            side = 2 if sh['side'] == 'C' else (1 if mirror else 0)
            col, alpha = paint_of(sh['paint'], side, m)
            if sh['layer'] == 'hi': col = lit(col, 1.32)
            if sh['layer'] in ('musc', 'hi', 'line') and mode == 'both':
                resting = (m is None) or np.allclose(col, T['resting'])
                alpha *= 0.30 if resting else 0.55
                if sh['layer'] == 'line': alpha *= 0.6
            if alpha <= 0: continue
            for kind, pts, closed, w in geometry(sh, mirror):
                if kind == 'glow':
                    (cx, cy), (rx, ry) = pts
                    rx, ry = rx * 1.7, ry * 1.7
                    x0, x1 = int((cx - rx) * k), int((cx + rx) * k) + 1; y0, y1 = int((cy - ry) * k), int((cy + ry) * k) + 1
                    yy, xx = np.mgrid[y0:y1, x0:x1]
                    d = np.sqrt(((xx / k - cx) / rx) ** 2 + ((yy / k - cy) / ry) ** 2)
                    a = np.clip(1 - d, 0, 1) ** 2 * alpha
                    reg = img[y0:y1, x0:x1]; reg[:] = reg * (1 - a[..., None]) + col * a[..., None]
                    continue
                P = np.round(pts * k * 16).astype(np.int32)
                x0 = max(0, int(pts[:, 0].min() * k) - 40); x1 = min(W * S, int(pts[:, 0].max() * k) + 40)
                y0 = max(0, int(pts[:, 1].min() * k) - 40); y1 = min(H * S, int(pts[:, 1].max() * k) + 40)
                mask = np.zeros((y1 - y0, x1 - x0), np.uint8)
                Q = P - np.array([x0 * 16, y0 * 16])
                if kind == 'soft':
                    # inside full, fading to nothing over w units centred on the outline
                    cv2.fillPoly(mask, [Q], 255, cv2.LINE_8, shift=4)
                    inside = cv2.distanceTransform(mask, cv2.DIST_L2, 5) / k
                    outside = cv2.distanceTransform(255 - mask, cv2.DIST_L2, 5) / k
                    sd = np.where(mask > 0, inside, -outside)
                    a = np.clip(0.5 + sd / max(w, 1e-3), 0, 1) * alpha
                    reg = img[y0:y1, x0:x1]; reg[:] = reg * (1 - a[..., None]) + col * a[..., None]
                    continue
                if kind == 'fill':
                    cv2.fillPoly(mask, [Q], 255, cv2.LINE_8, shift=4)
                else:
                    cv2.polylines(mask, [Q], closed, 255, max(1, int(round(w * k))), cv2.LINE_8, shift=4)
                    for e in ([Q[0], Q[-1]] if not closed else []):
                        cv2.circle(mask, tuple(int(v) for v in e), int(w * k * 16 / 2), 255, -1, cv2.LINE_8, shift=4)
                a = mask.astype(np.float32) / 255 * alpha
                # per-shape vertical light: top a bit lighter, bottom darker (muscles only)
                c = np.broadcast_to(col, a.shape + (3,))
                if sh['layer'] == 'musc' and kind == 'fill':
                    ys = np.linspace(y0, y1, y1 - y0)[:, None]
                    t = (ys / k - pts[:, 1].min()) / max(1e-3, pts[:, 1].max() - pts[:, 1].min())
                    shade = (1.10 - 0.18 * np.clip(t, 0, 1))[..., None]
                    c = col * shade
                    c = c / np.maximum(1.0, c.max(axis=-1, keepdims=True))
                    c = np.broadcast_to(c, a.shape + (3,))
                reg = img[y0:y1, x0:x1]; reg[:] = reg * (1 - a[..., None]) + c * a[..., None]
                if sh['layer'] == 'musc' and kind == 'fill' and sep_w > 0:
                    mask2 = np.zeros_like(mask)
                    w2 = LIMB_SEP if ALIAS.get(sh['paint'], sh['paint']) in LIMBS else sep_w
                    cv2.polylines(mask2, [Q], True, 255, max(1, int(round(w2 * k))), cv2.LINE_8, shift=4)
                    a2 = mask2.astype(np.float32) / 255 * alpha * (0.9 if mode != 'both' else 0.5)
                    reg[:] = reg * (1 - a2[..., None]) + T['sep'] * a2[..., None]
    return cv2.resize(img, (W, H), interpolation=cv2.INTER_AREA)

def main():
    art, out = sys.argv[1], sys.argv[2]
    moment = sys.argv[3] if len(sys.argv) > 3 else 'squat'
    scale = float(sys.argv[4]) if len(sys.argv) > 4 else 1.6
    modes = sys.argv[5].split(',') if len(sys.argv) > 5 else ['muscles', 'skeleton', 'both']
    shapes = load_art(art)
    m = MOMENTS[moment]
    tiles = []
    for mode in modes:
        for fig in 'FB':
            tiles.append(render_figure(shapes, fig, mode, m, scale))
    pad = np.ones((tiles[0].shape[0], 8, 3), np.float32) * hexc('0B1016')
    row = []
    for t in tiles: row += [t, pad]
    img = np.concatenate(row[:-1], 1)
    cv2.imwrite(out, (np.clip(img[..., ::-1], 0, 1) * 255).astype(np.uint8))
    print('wrote', out, img.shape)

if __name__ == '__main__':
    main()
