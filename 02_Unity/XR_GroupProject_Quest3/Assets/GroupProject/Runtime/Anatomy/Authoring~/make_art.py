"""Builds the anatomy figures' line art (AnatomyArtData.cs) from the authored silhouette, muscle separation lines and
skeleton drawing below.

The muscle figure is drawn like a colouring book: the body's silhouette is cut by separation lines, every enclosed
region that holds a seed point becomes one muscle of the named group (or, for the group "body", a part drawn in the
body colour, such as the shin bone and the lower back's fascia), and its outline is traced and smoothed into a
polygon. The regions then grow over the separation lines until they meet, so neighbouring muscles share an edge and
the figure's outline stroke alone draws the line between them. Each muscle also gets a belly: the inner part of its
region (by distance from its edge), drawn lighter with an edge that fades over most of the way to the outline, so the
muscles read as rounded. Everything is in a 200 by 520 box with y downwards; only the figure's left half (x < 100) is
authored, the right half is its mirror image. Run with any Python that has numpy and OpenCV:

    python make_art.py <output .cs file> [preview.png]
"""
import sys, re, math
import numpy as np, cv2

R = 10            # raster pixels per box unit
GAP = 1.1         # width of a separation line, box units
W, H = 200, 520

# ------------------------------------------------------------------ geometry helpers
def tokens(d):
    return re.findall(r'[MmLlHhVvCcSsQqZz]|-?(?:\d+\.?\d*|\.\d+)', d)

def flatten(d, seg=16):
    toks = tokens(d); i = 0; subs = []; cur = []; p = np.zeros(2); start = np.zeros(2); cmd = None
    def num():
        nonlocal i; v = float(toks[i]); i += 1; return v
    while i < len(toks):
        if re.match(r'[A-Za-z]', toks[i]): cmd = toks[i]; i += 1
        c = cmd.upper(); rel = cmd.islower()
        if c == 'Z':
            if cur: subs.append(np.array(cur))
            cur = []; p = start.copy(); continue
        if c == 'M':
            if cur: subs.append(np.array(cur))
            q = np.array([num(), num()]); p = p + q if rel else q; start = p.copy(); cur = [p.copy()]; cmd = 'l' if rel else 'L'; continue
        if c == 'L':
            q = np.array([num(), num()]); p = p + q if rel else q; cur.append(p.copy())
        elif c == 'C':
            c1 = np.array([num(), num()]); c2 = np.array([num(), num()]); e = np.array([num(), num()])
            if rel: c1, c2, e = p + c1, p + c2, p + e
            for k in range(1, seg + 1):
                t = k / seg; cur.append((1-t)**3*p + 3*(1-t)**2*t*c1 + 3*(1-t)*t*t*c2 + t**3*e)
            p = e
    if cur: subs.append(np.array(cur))
    return subs

def px(pts): return np.round(pts * R * 16).astype(np.int32)

def fill(mask, d, v=255):
    for s in flatten(d): cv2.fillPoly(mask, [px(s)], v, cv2.LINE_8, shift=4)

def line(mask, d, width=GAP, v=0):
    t = max(1, int(round(width * R)))
    for s in flatten(d):
        cv2.polylines(mask, [px(s)], False, v, t, cv2.LINE_8, shift=4)

# ------------------------------------------------------------------ the body (left half)
# Head, ears and neck are drawn on the centre line; torso with leg, arm, hand and foot are halves.
HEAD = "M100,10 C113,10 121,21 121,35 C121,47 117,56 110,62 C106,66 94,66 90,62 C83,56 79,47 79,35 C79,21 87,10 100,10 Z"
EARS = ["79 38 3 6", "121 38 3 6"]
NECK = "M100,56 L90,56 C90,64 89,72 88,80 L100,84 Z"
TORSO = ("M100,80 L88,79 C81,87 69,91 57,95 C47,99 42,110 42,124 C42,135 45,144 50,151 L58,146 "
         "C62,160 65,172 66,184 C68,196 69,206 68,215 C66,226 63,237 61,249 "
         "C59,262 58,272 58,284 C57,300 56,318 58,334 C60,350 65,362 68,372 C69,380 68,388 67,394 "
         "C64,404 62,416 63,428 C64,440 69,450 72,458 L76,467 L91,467 "
         "C90,456 89,448 90,440 C93,430 97,420 96,408 C95,398 92,392 91,388 "
         "C92,382 95,372 95,362 C95,352 93,344 93,336 C94,320 97,304 99,294 L100,290 Z")
ARM = ("M50,100 C43,104 38,113 37,124 C36,135 39,145 41,152 C39,162 38,172 38.5,182 C39,191 40,197 40,203 "
       "C37,212 34,224 33.5,236 C33,252 31,268 31,282 L43,284 "
       "C43.5,270 45,256 47.5,244 C49.5,232 50.5,218 50,208 C51.5,200 53.5,192 55,182 C57,170 58.5,158 59,148 L61,146 Z")
KNEECAP = "M74,370 C74,365.6 76.9,362 80.5,362 C84.1,362 87,365.6 87,370 C87,374.4 84.1,378 80.5,378 C76.9,378 74,374.4 74,370"
HAND = "M30.5,281 C28.5,288 27.5,296 28,304 C28.5,309 31,312 34,312 L42,312 C44.5,311 45.5,306 45.5,300 C45.5,293 44.5,287 43.5,282 Z"
FINGERS = ["M29.5,306 C29,312 28.5,318 28.5,322", "M33.3,309 C33,316 32.8,322 33,328", "M37.6,309.5 C37.6,316 37.8,323 38.2,329",
           "M41.6,308.5 C41.8,314 42.2,319 42.6,323"]
THUMB = "M31,289 C27.5,294 25.5,300 25,306"
FOOT_F = "M76,464 C73,474 70,484 69,491 C70,497 84,498 93,496 C94.5,488 94,476 92.5,464 Z"
FOOT_B = "M76.5,464 C75.5,474 75,483 75.5,491 C77,496 88,497 92.5,494 C93.5,486 93.5,474 92.5,464 Z"

# ------------------------------------------------------------------ muscle separation lines and seeds
FRONT_LINES = [
    # neck: sternocleidomastoid strap between two lines, the throat medial to it
    "M83,50 C88,68 92,84 95.5,99", "M90,50 C94,66 97,80 99.8,93",
    # collarbone line
    "M100,95 C89,93.5 74,95.5 55,99 C48,100.5 43,104 37,111",
    # deltopectoral groove down to the deltoid's insertion, the deltoid's lower edge, and its front and side heads
    "M72,92 C65,106 59,122 54,146 L52,161", "M40,152 C44,155 48,158 52,161", "M51,97 C45,115 43,132 43.5,157",
    # lower border of the chest into the armpit, and the line between its upper and lower heads
    "M100,149 C91,154 79,153 71,148 C65,144 60,137 55,128", "M101,110 C89,111 76,114 57,124",
    # the arm's inner border against the chest wall
    "M62,124 C61.5,142 60,158 58,172 C56.5,184 55,196 53.5,208",
    # serratus and the top of the oblique
    "M57,172 C66,166 74,165 86,166",
    # rectus abdominis: outer border and the tendinous lines
    "M85.5,144 C82,168 81,198 83,228 C85,252 89,270 98,292",
    "M79,170 C87,172 94,172 101,170", "M79,192 C87,194 94,194 101,192", "M80,214 C88,216 95,216 101,214",
    # iliac crest and the groin line
    "M55,234 C62,238 67,244 70,251 C78,264 88,277 101,290",
    # upper arm: biceps between the triceps (outer) and the inner border, elbow crease
    "M45,155 C43.5,168 43,184 44.5,203", "M35,199 C43,204 50,205 57,200",
    # forearm: outer (brachioradialis, extensors) and inner (flexors)
    "M46.3,200 C43,226 39,252 36.3,287", "M27,281 L47,283",
    # thigh: tensor fasciae latae at the hip, then three masses: vastus lateralis (the outer 40 percent), rectus femoris
    # (the centre) and the vastus medialis (a teardrop above the inner knee). The sartorius is the line from the outer
    # hip to the inner knee that parts the quadriceps from the adductors' wedge.
    "M68.5,249 C66,265 62,282 55.5,296",
    "M66.6,256.5 C71.5,278 74.5,302 74.5,328 C74.5,343 74.8,355 76,364.5",
    "M70,250.5 C77,266 84,286 88.5,312 C90.5,324 92.5,334 94.6,348",
    "M89.8,317 C85,330 83,342 83.2,352 C83.4,358 84.2,362 85.3,365.3",
    # knee: the kneecap, with the thigh muscles ending on it
    KNEECAP, "M74.5,368 C71,371 69,374 66,377", "M86.5,372 C89,373 91,373 95,372",
    # lower leg: peroneus strip, tibialis anterior, the shin bone's narrow edge, and the inner head of the calf
    "M69.6,373.4 C67.5,398 67,428 70.8,457", "M79.8,376.4 C80.4,400 81,428 81.8,457", "M83.4,376.4 C83.8,400 84.2,428 84.6,457",
    "M68,456 L97,456",
]
FRONT_SEEDS = {
    'neck': [(91, 74)], 'trapezius': [(82, 90)], 'deltoids': [(53, 116), (40.5, 130)], 'pectorals': [(82, 102), (82, 128)],
    'triceps': [(41, 176)], 'biceps': [(50, 178)], 'forearms': [(37, 235), (46, 240)],
    'obliques': [(67, 162), (73, 205)], 'abdominals': [(92, 160), (92, 181), (92, 203), (92, 240)],
    'gluteals': [(61.5, 270)], 'quadriceps': [(63, 318), (79.5, 300), (89, 354)], 'adductors': [(91, 300)],
    'calves': [(90, 415)], 'shins': [(64.8, 410), (74, 410)],
    'body': [(82.6, 420), (80, 461)],
}
# regions left unseeded show the darker tissue under the muscles: the throat and the flank's slivers
BACK_LINES = [
    # trapezius: shoulder blade's spine, then the lower edge down to the twelfth thoracic vertebra
    "M54,96 C64,103 77,110 88.5,116 C92,140 96,170 101,203",
    # neck: splenius between the trapezius and the skull
    "M88,62 C92,68 96,74 101,80",
    # deltoid: medial-lower edge, outer-lower edge, and the line between its rear and side heads
    "M59,97 C63,112 62,126 58,138 C56,146 53,152 50,161", "M40,152 C44,155 47,158 50,161", "M51,97 C45,115 43,132 43.5,157",
    # the arm's inner border against the back
    "M63,118 C61.5,142 60,158 58,172 C56.5,184 55,196 53.5,208",
    # infraspinatus and teres above the latissimus
    "M55,138 C66,148 78,152 94,151",
    # latissimus: its lower edge against the erector spinae, which fill the lower back from the spine to it, and its
    # edge on the flank
    "M93.5,147 C88,180 84,204 79,220 C75,230 71,237 67,243", "M67.5,208 C69.5,222 69.5,234 68,246",
    # the thoracolumbar fascia: a diamond on the spine below the trapezius, between the two erector columns
    "M101,202.5 L90.5,221 L101,242",
    # iliac crest
    "M55,241 C68,237 82,239 101,248",
    # gluteus medius and maximus, gluteal fold
    "M101,246 C87,251 73,260 55,283", "M54,298 C72,308 88,308 101,301",
    # upper arm: triceps heads and the elbow's point
    "M35,199 C43,203 50,204 57,199", "M35,209 C43,213 49,213 57,208", "M50.5,150 C48,166 48,182 48.5,201",
    # forearm extensors and flexors
    "M45.3,208 C42,234 39,258 36.3,287", "M27,281 L47,283",
    # thigh: iliotibial band, biceps femoris against the semitendinosus, adductor magnus
    "M60,305 C61,325 64,348 68,372", "M79,305 C79,326 80,346 81,362", "M91,304 C88,314 88,324 97,336",
    # back of the knee: a narrow diamond between the hamstrings' tendons and the heads of the calf
    "M81,362 L75.5,378 L81,394 L86.5,378 Z", "M66,374 L75.5,378", "M86.5,378 L95,380",
    # calf: the two heads of the gastrocnemius in a diamond over the soleus, and the Achilles tendon tapering down
    "M81,394 C81,410 81.5,425 82,438", "M62,420 C69,430 74,436 82,438", "M82,438 C87,444 92,440 98,426",
    "M80.5,439 C80.5,450 81,460 81.5,468", "M83.8,440 C83.8,450 83.6,460 83.3,468", "M68,458 L97,458",
]
BACK_SEEDS = {
    'neck': [(95, 68)], 'trapezius': [(86, 100)], 'deltoids': [(50, 120), (40.5, 130)], 'latissimus': [(72, 132), (74, 185)],
    'erectors': [(86, 222)], 'obliques': [(65, 234)], 'gluteals': [(68, 255), (84, 280)], 'triceps': [(43.5, 176), (52.5, 176)],
    'forearms': [(37, 240), (46, 240)], 'hamstrings': [(71, 332), (86, 340)], 'adductors': [(93, 313)],
    'calves': [(71, 402), (88, 405), (72, 446), (87, 449)],
    'body': [(96.5, 221)],
}

# ------------------------------------------------------------------ region tracing
def regions(lines, seeds, tag):
    body = np.zeros((H * R, W * R), np.uint8)
    fill(body, TORSO); fill(body, ARM); fill(body, NECK)
    body[:, int(100 * R):] = 0                                  # the left half up to the centre line
    mask = body.copy()
    for d in lines: line(mask, d)
    mask[:, int((100 - GAP / 2) * R):] = 0                     # the centre line between the halves
    n, lab = cv2.connectedComponents((mask > 0).astype(np.uint8), connectivity=4)
    found = []
    used = set()
    for group, pts in seeds.items():
        for (x, y) in pts:
            l = lab[int(y * R), int(x * R)]
            if l == 0: raise SystemExit(f"{tag}: seed {group} {x},{y} lies on a line or outside the body")
            if l in used: raise SystemExit(f"{tag}: seed {group} {x},{y} shares a region with another seed")
            used.add(l)
            found.append((group, l))
    # Grow the seeded regions over the separation lines and up to the centre line, a pixel ring at a time, so that
    # neighbours meet in the middle of the line between them and share that edge.
    own = np.zeros(lab.shape, np.uint16)
    for i, (_, l) in enumerate(found): own[lab == l] = i + 1
    free = (body > 0) & (lab == 0)
    ring = np.ones((3, 3), np.uint8)
    for _ in range(int(GAP * R) + 2):
        grown = cv2.dilate(own, ring)
        take = free & (own == 0) & (grown > 0)
        if not take.any(): break
        own[take] = grown[take]
    out = []
    for i, (group, _) in enumerate(found):
        reg = (own == i + 1).astype(np.uint8) * 255
        reg = cv2.morphologyEx(reg, cv2.MORPH_OPEN, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (5, 5)))   # drop slivers
        cs, _ = cv2.findContours(reg, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)
        c = max(cs, key=cv2.contourArea)[:, 0, :].astype(np.float64)
        # smooth along the outline, then drop points that add nothing
        k = 9
        pad = np.concatenate([c[-k:], c, c[:k]])
        ker = np.ones(2 * k + 1) / (2 * k + 1)
        sm = np.stack([np.convolve(pad[:, 0], ker, 'valid'), np.convolve(pad[:, 1], ker, 'valid')], 1)
        ap = cv2.approxPolyDP(sm.astype(np.float32).reshape(-1, 1, 2), 0.16 * R, True)[:, 0, :] / R + 0.5 / R
        area = cv2.contourArea(ap.astype(np.float32))
        if area < 4: continue
        d = "M" + " L".join(f"{x:.1f},{y:.1f}" for x, y in ap) + " Z"
        out.append((group, d, len(ap), None if group == 'body' else belly(reg)))
    return out

def belly(reg):
    """The lighter belly of a muscle region: the part at least half its greatest depth from the edge, with an edge
    that fades over 0.6 of that depth (box units), or None for a region too thin to show one."""
    dist = cv2.distanceTransform((reg > 0).astype(np.uint8), cv2.DIST_L2, 5) / R
    depth = float(dist.max())
    if depth < 2.2: return None
    core = (dist >= 0.5 * depth).astype(np.uint8) * 255
    cs, _ = cv2.findContours(core, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)
    if not cs: return None
    c = max(cs, key=cv2.contourArea)[:, 0, :].astype(np.float64)
    if len(c) < 12: return None
    k = 7
    pad = np.concatenate([c[-k:], c, c[:k]])
    ker = np.ones(2 * k + 1) / (2 * k + 1)
    sm = np.stack([np.convolve(pad[:, 0], ker, 'valid'), np.convolve(pad[:, 1], ker, 'valid')], 1)
    ap = cv2.approxPolyDP(sm.astype(np.float32).reshape(-1, 1, 2), 0.2 * R, True)[:, 0, :] / R + 0.5 / R
    if len(ap) < 4 or cv2.contourArea(ap.astype(np.float32)) < 1.5: return None
    edge = min(5.0, 0.6 * depth)
    return f"{edge:.2f} M" + " L".join(f"{x:.1f},{y:.1f}" for x, y in ap) + " Z"

# ------------------------------------------------------------------ skeleton (front and back), our own drawing
SKELETON = r"""
# ---- skeleton, front: glows behind the joints that carry load
F glow g.shoulder H glow 60 107 13 13
F glow g.elbow H glow 46 204 12 12
F glow g.hip H glow 84 262 13 13
F glow g.knee H glow 80 374 16 16
F glow g.neck C glow 100 80 12 12
F glow g.lumbar C glow 100 206 14 40
# ribs, breastbone and collarbone
F bone bone H stroke 3.2 M97,106 C86,104 72,108 67,118 C66,121 66,124 68,126
F bone bone H stroke 3.2 M97,114 C86,112 71,116 66,127 C65,130 65,133 67,135
F bone bone H stroke 3.2 M97,122 C86,120 71,124 66,135 C65,138 65,141 67,143
F bone bone H stroke 3.2 M97,130 C86,129 71,133 66,144 C65,147 66,150 68,152
F bone bone H stroke 3.2 M97,138 C87,138 73,142 68,153 C67,156 68,159 70,161
F bone bone H stroke 3.2 M96,146 C88,147 76,151 71,161 C70,164 71,167 73,168
F bone bone H stroke 3.2 M90,156 C84,158 78,162 75,168
F bone boneshade H stroke 2.4 M97,150 C92,158 84,164 76,169
F bone bone H fill M97,99 C88,96 76,96 63,100 L63,104 C76,100 88,100 97,103 Z
# pelvis
F bone bone H fill M95,240 C86,232 72,230 65,238 C62,250 66,262 76,268 C82,270 86,276 90,282 L98,282 L97,270 C96,262 96,250 95,240 Z
F bone dark H ellipse 86 274 4.5 5.5
# thigh bone with its head in the hip socket
F bone bone H stroke 6 M83,263 L74,268
F bone bone H circle 72 268 4.5
F bone b.hip H circle 84 262 6.5
F bone bone H stroke 8 M75,272 C77,300 79,330 80,360
# knee: thigh bone end, kneecap, shin bone top
F bone b.knee H ellipse 80 366 9.5 5.5
F bone b.knee H ellipse 80 377 5 6.5
F bone b.knee H ellipse 81 387 8.5 3.5
# shin bone and fibula, ankle, foot
F bone bone H stroke 7 M81,390 C82,414 83,440 84,462
F bone bone H stroke 3 M72,392 C73,416 74,440 76,462
F bone bone H ellipse 82 468 6 4
F bone bone H fill M76,471 L90,471 C92,478 93,488 92,494 L71,494 C71,486 73,478 76,471 Z
F bone dark H stroke 1.2 M76,486 L74,494 M81,486 L80,494 M86,486 L86,494
# upper arm bone, shoulder, elbow, forearm bones, wrist and hand
F bone bone H stroke 7 M58,112 C55,140 51,170 47,198
F bone b.shoulder H circle 60 107 7
F bone b.elbow H ellipse 46 203 8 4.5
F bone bone H stroke 3.6 M41,208 C37,232 34,256 33,280 M50,208 C47,232 44,256 42,280
F bone bone H ellipse 37 286 7 5
F bone bone H stroke 2.4 M32,291 L29,322 M35,292 L33,329 M39,292 L38,330 M42,291 L42,322 M31,288 L26,303
# skull, neck vertebrae, breastbone, lumbar vertebrae and sacrum
F bone bone C fill M100,12 C114,12 121,23 121,36 C121,46 118,52 115,56 L113,63 C109,68 91,68 87,63 L85,56 C82,52 79,46 79,36 C79,23 86,12 100,12 Z
F bone dark C ellipse 92 37 5.5 5
F bone dark C ellipse 108 37 5.5 5
F bone dark C fill M98,45 L102,45 L100,51 Z
F bone dark C stroke 1.4 M91,58 L109,58 M95,55.5 L95,60.5 M100,55.5 L100,60.5 M105,55.5 L105,60.5
F bone b.neck C rect 95.5 68 9 4.2 1.5
F bone b.neck C rect 95.5 73.5 9 4.2 1.5
F bone b.neck C rect 95.5 79 9 4.2 1.5
F bone b.neck C rect 95.5 84.5 9 4.2 1.5
F bone bone C fill M96,102 L104,102 L103,150 L100,158 L97,150 Z
F bone b.lumbar C rect 93 168 14 10 2.5
F bone b.lumbar C rect 93 181 14 10 2.5
F bone b.lumbar C rect 93 194 14 10 2.5
F bone b.lumbar C rect 93 207 14 10 2.5
F bone b.lumbar C rect 93 220 14 10 2.5
F bone b.lumbar C fill M94,236 L106,236 L104,262 L100,268 L96,262 Z
# ---- skeleton, back
B glow g.shoulder H glow 60 107 13 13
B glow g.elbow H glow 46 204 12 12
B glow g.hip H glow 84 262 13 13
B glow g.knee H glow 80 374 16 16
B glow g.neck C glow 100 80 12 12
B glow g.lumbar C glow 100 216 14 34
B bone bone H stroke 3 M98,102 C88,103 74,107 68,117
B bone bone H stroke 3 M98,109 C88,110 73,114 67,125
B bone bone H stroke 3 M98,116 C88,117 73,121 66,133
B bone bone H stroke 3 M98,123 C88,124 73,128 66,141
B bone bone H stroke 3 M98,130 C88,131 73,135 66,149
B bone bone H stroke 3 M98,137 C88,138 74,142 67,156
B bone bone H stroke 3 M98,144 C89,145 76,149 69,162
B bone bone H stroke 3 M98,151 C90,152 79,156 73,166
B bone bone H stroke 3 M98,158 C92,159 84,162 79,168
# shoulder blade with its spine, collarbone
B bone bone H fill M92,108 L66,110 C63,120 65,136 74,158 C82,146 88,128 92,108 Z
B bone boneshade H stroke 3 M90,116 L63,110
B bone bone H stroke 3 M97,98 C88,96 76,96 64,100
# pelvis from behind
B bone bone H fill M96,236 C86,230 72,230 65,238 C62,250 66,262 76,268 L86,276 L94,266 Z
B bone bone H ellipse 88 282 6 5
B bone bone H stroke 6 M83,263 L74,268
B bone bone H circle 72 268 4.5
B bone b.hip H circle 84 262 6.5
B bone bone H stroke 8 M75,272 C77,300 79,330 80,360
B bone b.knee H ellipse 80 366 9.5 5.5
B bone b.knee H ellipse 81 384 8.5 3.5
B bone bone H stroke 7 M81,388 C82,414 83,440 84,462
B bone bone H stroke 3 M72,390 C73,416 74,440 76,462
B bone bone H ellipse 84 472 6.5 5
B bone bone H fill M77,474 L91,474 L92,488 L76,488 Z
B bone bone H stroke 7 M58,112 C55,140 51,170 47,198
B bone b.shoulder H circle 60 107 7
B bone b.elbow H ellipse 46 203 8 4.5
B bone bone H stroke 3.6 M41,208 C37,232 34,256 33,280 M50,208 C47,232 44,256 42,280
B bone bone H ellipse 37 286 7 5
B bone bone H stroke 2.4 M32,291 L29,322 M35,292 L33,329 M39,292 L38,330 M42,291 L42,322 M31,288 L26,303
# skull from behind and the whole spine
B bone bone C fill M100,12 C114,12 121,23 121,36 C121,46 118,53 114,58 C110,63 90,63 86,58 C82,53 79,46 79,36 C79,23 86,12 100,12 Z
B bone boneshade C stroke 1.6 M86,52 C94,56 106,56 114,52
B bone b.neck C rect 96 65 8 4 1.5
B bone b.neck C rect 96 70.4 8 4 1.5
B bone b.neck C rect 96 75.8 8 4 1.5
B bone b.neck C rect 96 81.2 8 4 1.5
B bone b.neck C rect 96 86.6 8 4 1.5
B bone bone C rect 96.5 94 7 6 1.5
B bone bone C rect 96.5 102.3 7 6 1.5
B bone bone C rect 96.5 110.6 7 6 1.5
B bone bone C rect 96.5 118.9 7 6 1.5
B bone bone C rect 96.5 127.2 7 6 1.5
B bone bone C rect 96.5 135.5 7 6 1.5
B bone bone C rect 96.5 143.8 7 6 1.5
B bone bone C rect 96.5 152.1 7 6 1.5
B bone bone C rect 96.5 160.4 7 6 1.5
B bone bone C rect 96.5 168.7 7 6 1.5
B bone bone C rect 96.5 177 7 6 1.5
B bone bone C rect 96.5 185.3 7 6 1.5
B bone b.lumbar C rect 94.5 196 11 7 2
B bone b.lumbar C rect 94.5 204.5 11 7 2
B bone b.lumbar C rect 94.5 213 11 7 2
B bone b.lumbar C rect 94.5 221.5 11 7 2
B bone b.lumbar C rect 94.5 230 11 7 2
B bone b.lumbar C fill M93,240 L107,240 L103,268 L100,272 L97,268 Z
"""

def build():
    lines = ["# ---- body: head, hands, feet and the kneecaps in the body colour, the tissue under the muscles darker",
             f"FB base body C fill {HEAD}"]
    for e in EARS: lines.append(f"FB base body C ellipse {e}")
    lines += [f"FB base tissue H fill {NECK}", f"FB base tissue H fill {TORSO}", f"FB base tissue H fill {ARM}",
              f"F base body H fill {KNEECAP} Z", f"FB base body H fill {HAND}", f"FB base body H stroke 3.4 {THUMB}"]
    lines += [f"FB base body H stroke 3.2 {f}" for f in FINGERS]
    lines += [f"F base body H fill {FOOT_F}", f"B base body H fill {FOOT_B}"]
    total = 0
    for fig, L, seeds in (("F", FRONT_LINES, FRONT_SEEDS), ("B", BACK_LINES, BACK_SEEDS)):
        lines.append(f"# ---- muscles, {'front' if fig == 'F' else 'back'}; the parts in the body colour first")
        found = regions(L, seeds, fig)
        for group, d, n, hi in sorted(found, key=lambda r: r[0] != 'body'):
            if group == 'body':
                lines.append(f"{fig} base body H fill {d}")
            else:
                lines.append(f"{fig} musc {group} H fill {d}")
                if hi: lines.append(f"{fig} hi {group} H soft {hi}")
            total += n
    lines += [l for l in SKELETON.strip().splitlines()]
    print("muscle outline points:", total)
    return "\n".join(lines)

CS_HEAD = '''namespace XRE.GroupProject.Anatomy
{
    // The anatomy figures' drawing, one shape per line, made by Authoring~/make_art.py (see AnatomyArt for the format).
    public static partial class AnatomyArt
    {
        public const string Source = @"
'''
CS_TAIL = '''";
    }
}
'''

if __name__ == '__main__':
    art = build()
    open(sys.argv[1], 'w', encoding='utf-8', newline='\r\n').write(CS_HEAD + art + "\n" + CS_TAIL)
    print("wrote", sys.argv[1])
