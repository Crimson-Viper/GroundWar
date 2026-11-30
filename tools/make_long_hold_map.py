# Makes data/maps/long_hold.json. Run: python3 tools/make_long_hold_map.py
# A 3 x 1.2 km stretch of farmland for the long-hold drill (scenarios/long_hold.json, docs/systems/long-hold.md).
# Blue's battalion HQ sits in a walled yard at the west edge. Blue's company holds a low ridge 1.25 km east of it,
# behind a hedge, with an outpost squad pushed out on a knoll 500 m in front. A small copse lies just behind the
# outpost, beside the track back to the HQ, and a long wood runs from it south-east towards Red's side: the covered
# way Red's raiders take to get behind the outpost. Red holds the reverse slope of a ridge 1.1 km east of Blue's line,
# with its own HQ in a farm at the east edge. No man's land is open pasture and wheat.
import json, math, random
r = random.Random(7)
walls = []; areas = []; trees = []

def W(a, b, high=False, t=None, hedge=False):
    w = {"a": [round(a[0], 1), round(a[1], 1)], "b": [round(b[0], 1), round(b[1], 1)],
         "thickness": t or (0.7 if high else 0.6), "high": high and not hedge}
    if hedge: w["hedge"] = True
    walls.append(w)

def line(a, b, high=False, gaps=()):
    cuts = [0.0] + [x for g in gaps for x in g] + [1.0]
    for i in range(0, len(cuts), 2):
        f0, f1 = cuts[i], cuts[i + 1]
        W((a[0] + (b[0] - a[0]) * f0, a[1] + (b[1] - a[1]) * f0), (a[0] + (b[0] - a[0]) * f1, a[1] + (b[1] - a[1]) * f1), high)

def hedge(a, b, high, gaps=()):
    n = max(1, int((abs(b[0] - a[0]) + abs(b[1] - a[1])) / 12))
    pts = [(a[0] + (b[0] - a[0]) * i / n + (r.uniform(-1.2, 1.2) if 0 < i < n else 0),
            a[1] + (b[1] - a[1]) * i / n + (r.uniform(-1.2, 1.2) if 0 < i < n else 0)) for i in range(n + 1)]
    for i in range(n):
        f0, f1 = i / n, (i + 1) / n
        if any(g0 < (f0 + f1) / 2 < g1 for g0, g1 in gaps): continue
        W(pts[i], pts[i + 1], high, 1.6 if high else 0.9, hedge=high)

def yard(x, y, w, h):
    line((x, y), (x + w, y), gaps=[(0.45, 0.6)])
    line((x + w, y), (x + w, y + h), gaps=[(0.42, 0.58)])
    line((x + w, y + h), (x, y + h))
    line((x, y + h), (x, y))

def poly(kind, pts): areas.append({"kind": kind, "points": [[round(px, 1), round(py, 1)] for px, py in pts]})

def wood(cx, cy, rx, ry):
    pts = []
    for i in range(18):
        ang = 2 * math.pi * i / 18; k = r.uniform(0.88, 1.12)
        pts.append((cx + math.cos(ang) * rx * k, cy + math.sin(ang) * ry * k))
    poly("woods", pts)

# Blue's rear: the battalion HQ yard, and a farm road east to the front.
yard(120, 575, 50, 50)
# Blue's line: a hedge along the forward edge of the ridge, with gateways.
hedge((1285, 380), (1285, 820), False, gaps=[(0.30, 0.34), (0.62, 0.66)])
# The outpost knoll has a broken field wall round its forward side.
line((1772, 560), (1772, 640), gaps=[(0.45, 0.55)])
# The copse behind the outpost (raiders' hide), joined by a strip of trees to the long south wood.
wood(1585, 652, 46, 36)
poly("woods", [(1572, 668), (1612, 668), (1660, 800), (1600, 812)])
poly("woods", [(1600, 790), (1900, 820), (2200, 860), (2480, 900), (2500, 1080), (1580, 1060)])
# Red's ridge has a low wall on its crest; Red's HQ is a walled farm at the east edge.
line((2400, 420), (2400, 780), gaps=[(0.25, 0.3), (0.7, 0.75)])
yard(2830, 575, 50, 50)
wood(2600, 300, 80, 60)
wood(800, 300, 90, 70)
wood(700, 900, 110, 80)
# Wheat in no man's land.
poly("crops", [(1350, 350), (1700, 350), (1700, 540), (1350, 540)])
poly("crops", [(1850, 650), (2300, 650), (2300, 780), (1850, 780)])
for _ in range(40):
    trees.append([round(r.uniform(200, 2800), 1), round(r.uniform(60, 1140), 1)])

data = {
    "name": "Long hold",
    "width": 3000, "height": 1200,
    "ridges": [
        {"a": [1250, 300], "b": [1250, 900], "width": 120, "height": 4},
        {"a": [2400, 300], "b": [2400, 900], "width": 140, "height": 5},
    ],
    "hills": [{"center": [1750, 600], "radius": 90, "height": 4}, {"center": [400, 600], "radius": 200, "height": 3}],
    "roads": [{"kind": "track", "points": [[170, 600], [700, 600], [1240, 600], [1750, 600]]},
              {"kind": "track", "points": [[2830, 600], [2420, 600]]}],
    "walls": walls, "areas": areas, "trees": trees,
}
header = ("// Long hold: made by tools/make_long_hold_map.py (edit that, not this). 3 x 1.2 km of farmland for the\n"
          "// long-hold drill: Blue's HQ in the west, Blue's line on a ridge, an outpost on a knoll in front with a copse\n"
          "// behind it, a long wood running from the copse towards Red's ridge, Red's HQ in a farm in the east.\n")
open("data/maps/long_hold.json", "w").write(header + json.dumps(data, indent=1) + "\n")
