"""Make a fair battle map: take a generated map's west half and mirror it onto the east half.

The map generator (runner --write-map, docs/systems/rail-hubs-and-towns.md) makes made-up country with towns, roads
and both main bases, but nothing on it is fair: one side may get the towns, the woods or the shorter road. For
balance testing a battalion battle we want each side to face exactly what the other faces. This keeps everything
west of the middle line (x = width / 2) and adds its mirror image (x -> width - x) for the east, so:

- Blue's main base, railway and nearest towns are kept, and Red gets the mirror image of them;
- a road that crossed the middle line is cut there, and its mirror meets it at the same point (roads join where
  their points are within 2 m), so the road net stays joined;
- walls, hedges and barriers are cut at the line; woods and fields are clipped to it; a hill sitting on the line is
  moved onto it and kept once; a ridge crossing it is cut there;
- a town within 200 m of the line is moved onto it and kept once (a town in the middle belongs to nobody);
- mirrored towns get new made-up names (same name halves as the generator).

    python3 tools/make_mirror_map.py generated.json out.json [--name rail_battalion]

Map coordinates are metres, x east, y south.
"""
import json
import sys

NAME_STARTS = ["Ash", "Bel", "Cor", "Dun", "El", "Fen", "Gar", "Hal", "Kel", "Lan", "Mar", "Nor", "Os", "Pel", "Ros",
               "Sal", "Tor", "Val", "Wen", "Ys"]
NAME_ENDS = ["brook", "by", "dale", "ford", "ham", "holt", "mere", "mont", "stead", "ton", "vale", "wick", "ville",
             "berg", "court"]


def r1(v):
    return round(v, 1)


def main():
    args = sys.argv[1:]
    if len(args) < 2:
        print(__doc__)
        sys.exit(1)
    src, dst = args[0], args[1]
    name = args[args.index("--name") + 1] if "--name" in args else None
    m = json.load(open(src))
    w = m["width"]
    mid = w / 2.0

    def mx(p):
        return [r1(w - p[0]), p[1]]

    out = {k: v for k, v in m.items() if not isinstance(v, list)}
    if name:
        out["name"] = name

    # Walls and hedges: cut at the middle line, keep the west piece, add its mirror.
    walls = []
    for wl in m.get("walls", []):
        a, b = wl["a"], wl["b"]
        if a[0] > mid and b[0] > mid:
            continue
        if (a[0] - mid) * (b[0] - mid) < 0:
            t = (mid - a[0]) / (b[0] - a[0])
            cut = [r1(mid), r1(a[1] + (b[1] - a[1]) * t)]
            a, b = (a, cut) if a[0] < mid else (cut, b)
        if abs(a[0] - b[0]) < 0.05 and abs(a[1] - b[1]) < 0.05:
            continue
        walls.append(dict(wl, a=a, b=b))
        walls.append(dict(wl, a=mx(b), b=mx(a)))
    out["walls"] = walls

    # Woods and fields: clip each outline to the west half (Sutherland-Hodgman against x <= mid).
    areas = []
    for ar in m.get("areas", []):
        pts = ar["points"]
        clipped = []
        for i in range(len(pts)):
            p, q = pts[i], pts[(i + 1) % len(pts)]
            pin, qin = p[0] <= mid, q[0] <= mid
            if pin:
                clipped.append(p)
            if pin != qin:
                t = (mid - p[0]) / (q[0] - p[0])
                clipped.append([r1(mid), r1(p[1] + (q[1] - p[1]) * t)])
        if len(clipped) < 3:
            continue
        areas.append(dict(ar, points=clipped))
        areas.append(dict(ar, points=[mx(p) for p in reversed(clipped)]))
    out["areas"] = areas

    hills = []
    for h in m.get("hills", []):
        c = h["center"]
        if abs(c[0] - mid) < h["radius"] * 0.5:
            hills.append(dict(h, center=[r1(mid), c[1]]))
        elif c[0] < mid:
            hills.append(h)
            hills.append(dict(h, center=mx(c)))
    out["hills"] = hills

    ridges = []
    for rg in m.get("ridges", []):
        a, b = rg["a"], rg["b"]
        if a[0] > mid and b[0] > mid:
            continue
        if (a[0] - mid) * (b[0] - mid) < 0:
            t = (mid - a[0]) / (b[0] - a[0])
            cut = [r1(mid), r1(a[1] + (b[1] - a[1]) * t)]
            a, b = (a, cut) if a[0] < mid else (cut, b)
        ridges.append(dict(rg, a=a, b=b))
        ridges.append(dict(rg, a=mx(a), b=mx(b)))
    out["ridges"] = ridges

    # Roads: the west part of each, cut at the middle line, and its mirror.
    roads = []
    for rd in m.get("roads", []):
        pieces, cur = [], []
        pts = rd["points"]
        for i, p in enumerate(pts):
            if p[0] <= mid:
                if i > 0 and pts[i - 1][0] > mid:
                    q = pts[i - 1]
                    t = (mid - q[0]) / (p[0] - q[0])
                    cur.append([r1(mid), r1(q[1] + (p[1] - q[1]) * t)])
                cur.append(p)
            else:
                if cur:
                    q = pts[i - 1]
                    t = (mid - q[0]) / (p[0] - q[0])
                    cur.append([r1(mid), r1(q[1] + (p[1] - q[1]) * t)])
                    pieces.append(cur)
                    cur = []
        if cur:
            pieces.append(cur)
        for pc in pieces:
            if len(pc) < 2:
                continue
            roads.append(dict(rd, points=pc))
            roads.append(dict(rd, points=[mx(p) for p in pc]))
    out["roads"] = roads

    # Towns: west ones and their mirrors (new names); one on the line is kept once, on the line.
    used = set(t["name"] for t in m.get("towns", []) if t["position"][0] < mid + 200)
    towns = []
    k = 0
    for t in m.get("towns", []):
        p = t["position"]
        if abs(p[0] - mid) < 200:
            towns.append(dict(t, position=[r1(mid), p[1]]))
        elif p[0] < mid:
            towns.append(t)
            while True:
                nm = NAME_STARTS[(k * 7 + 3) % len(NAME_STARTS)] + NAME_ENDS[(k * 5 + 1) % len(NAME_ENDS)]
                k += 1
                if nm not in used:
                    break
            used.add(nm)
            towns.append(dict(t, name=nm, position=mx(p)))
    out["towns"] = towns

    # Blue's base and railway, and their mirror for Red.
    blue = [b for b in m.get("bases", []) if b["side"] == "Blue"][0]
    out["bases"] = [blue, dict(blue, side="Red", name="Red main base", position=mx(blue["position"]))]
    rails = [r for r in m.get("railways", []) if all(p[0] <= mid for p in r["points"])]
    out["railways"] = rails + [dict(r, points=[mx(p) for p in r["points"]]) for r in rails]
    for key in ("craters", "trees"):
        if key in m:
            out[key] = m[key] and [c for c in m[key] if (c.get("center") or c.get("position") or [0])[0] <= mid] or []
    json.dump(out, open(dst, "w"), separators=(",", ":"))
    print(f"{dst}: {len(towns)} towns, {len(roads)} roads, {len(walls)} walls, {len(areas)} areas")


if __name__ == "__main__":
    main()
