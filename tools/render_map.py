"""Draw a map file top-down as a PNG: ground, woods, fields, hedges, buildings, roads, railways, towns and each
side's main base (rail hub). For looking at big maps without opening the game (docs/systems/rail-hubs-and-towns.md).

    python tools/render_map.py data/maps/rail_country.json out.png [--px 2000] [--crop x0,y0,x1,y1] [--units units.json]

--units draws the men, tanks and trucks of a battle on top, from a file the runner writes with
--watch n --snapshots t1,t2,... prefix (docs/systems/rail-battalion.md): fit men as small dots in their side's colour,
broken men pale, men down grey, tanks as squares, trucks as diamonds, carrying parties as small rings.

Needs Pillow (pip install pillow). Map coordinates are metres, x east, y south (as in the game's top-down view).
"""
import json
import sys

from PIL import Image, ImageDraw, ImageFont

GRASS = (205, 214, 170)
WOODS = (96, 140, 84)
CROPS = (226, 206, 132)
HEDGE = (70, 110, 60)
WALL = (90, 80, 72)
ROAD = (250, 250, 245)
ROAD_EDGE = (120, 110, 95)
TRACK = (196, 170, 120)
RAIL = (40, 40, 40)
TOWN = (150, 60, 50)
SIDES = {"Blue": (40, 90, 200), "Red": (200, 50, 40)}


def main():
    args = sys.argv[1:]
    if len(args) < 2:
        print(__doc__)
        sys.exit(1)
    src, out = args[0], args[1]
    px, crop = 2000, None
    if "--px" in args:
        px = int(args[args.index("--px") + 1])
    m = json.load(open(src, encoding="utf-8"))
    w, h = m.get("width", 300), m.get("height", 200)
    x0, y0, x1, y1 = 0, 0, w, h
    if "--crop" in args:
        x0, y0, x1, y1 = (float(v) for v in args[args.index("--crop") + 1].split(","))
    scale = px / max(x1 - x0, y1 - y0)
    W, H = int((x1 - x0) * scale), int((y1 - y0) * scale)
    img = Image.new("RGB", (W, H), GRASS)
    d = ImageDraw.Draw(img)

    def P(p):
        return ((p[0] - x0) * scale, (p[1] - y0) * scale)

    def width(metres, least=1):
        return max(least, int(round(metres * scale)))

    # Hills as soft shading: darker where higher (just the hill and ridge outlines, cheap and readable).
    for hl in m.get("hills", []):
        c, r, ht = hl["center"], hl["radius"] * scale, hl["height"]
        cx, cy = P(c)
        shade = tuple(max(0, min(255, int(v - ht * 1.5))) for v in GRASS)
        d.ellipse([cx - r * 0.6, cy - r * 0.6, cx + r * 0.6, cy + r * 0.6], fill=shade)
    for a in m.get("areas", []):
        pts = [P(p) for p in a["points"]]
        if len(pts) >= 3:
            d.polygon(pts, fill=WOODS if a.get("kind", "woods") == "woods" else CROPS)
    for wl in m.get("walls", []):
        colour = HEDGE if wl.get("hedge") else WALL
        d.line([P(wl["a"]), P(wl["b"])], fill=colour, width=width(wl.get("thickness", 0.6), 1))
    for r in m.get("roads", []):
        pts = [P(p) for p in r["points"]]
        if r.get("kind", "road") == "track":
            d.line(pts, fill=TRACK, width=width(4, 2))
        else:
            d.line(pts, fill=ROAD_EDGE, width=width(8, 4))
            d.line(pts, fill=ROAD, width=width(6, 2))
    for rl in m.get("railways", []):
        pts = [P(p) for p in rl["points"]]
        d.line(pts, fill=RAIL, width=width(5, 3))
        # sleepers: little ticks along the line
        for a, b in zip(pts, pts[1:]):
            dx, dy = b[0] - a[0], b[1] - a[1]
            n = max(1, int((dx * dx + dy * dy) ** 0.5 / 10))
            ln = max(1e-6, (dx * dx + dy * dy) ** 0.5)
            ox, oy = -dy / ln * 4, dx / ln * 4
            for k in range(n + 1):
                t = k / n
                cx, cy = a[0] + dx * t, a[1] + dy * t
                d.line([(cx - ox, cy - oy), (cx + ox, cy + oy)], fill=RAIL, width=1)

    try:
        font = ImageFont.truetype("DejaVuSans-Bold.ttf", max(12, px // 90))
        small = ImageFont.truetype("DejaVuSans.ttf", max(10, px // 120))
    except OSError:
        font = small = ImageFont.load_default()
    for t in m.get("towns", []):
        cx, cy = P(t["position"])
        r = t.get("radius", 150) * scale
        d.ellipse([cx - r, cy - r, cx + r, cy + r], outline=TOWN, width=2)
        d.text((cx, cy - r - 4), t["name"], fill=TOWN, font=small, anchor="ms")
    for b in m.get("bases", []):
        cx, cy = P(b["position"])
        r = max(8, b.get("radius", 120) * scale)
        colour = SIDES.get(b.get("side", "Blue"), (0, 0, 0))
        d.rectangle([cx - r, cy - r, cx + r, cy + r], outline=colour, width=4)
        # Label on the inland side, so a base by the map edge isn't cut off.
        west = cx < W / 2
        d.text((cx + (r + 6 if west else -r - 6), cy), b.get("name", "Main base") + " (rail hub)", fill=colour, font=font,
               anchor="lm" if west else "rm")

    if "--units" in args:
        units = json.load(open(args[args.index("--units") + 1], encoding="utf-8"))
        pale = {"Blue": (150, 175, 235), "Red": (235, 160, 150)}
        r0 = max(1.5, 1.6 * scale)
        order = {"down": 0, "broken": 1, "fit": 2}
        for side, kind, state, x, y in sorted(units["units"], key=lambda u: order.get(u[2], 2)):
            cx, cy = P((x, y))
            colour = (120, 120, 120) if state == "down" else pale[side] if state == "broken" else SIDES[side]
            if kind == "tank":
                r = max(4.0, 4 * scale)
                d.rectangle([cx - r, cy - r, cx + r, cy + r], fill=colour, outline=(0, 0, 0))
            elif kind == "truck":
                r = max(4.0, 4 * scale)
                d.polygon([(cx, cy - r), (cx + r, cy), (cx, cy + r), (cx - r, cy)], fill=colour, outline=(0, 0, 0))
            elif kind == "carrier":
                d.ellipse([cx - r0 - 1, cy - r0 - 1, cx + r0 + 1, cy + r0 + 1], outline=colour, width=1)
            else:
                d.ellipse([cx - r0, cy - r0, cx + r0, cy + r0], fill=colour)
        t = int(units.get("time", 0)) // 60
        d.rectangle([W - 150, 8, W - 8, 40], fill=(255, 255, 255))
        d.text((W - 16, 24), f"{t // 60}:{t % 60:02d} battle time", fill=(0, 0, 0), font=small, anchor="rm")

    # Scale bar: 1 km (or 100 m on a small crop).
    bar = 1000 if (x1 - x0) > 2500 else 100
    bx, by = 20, H - 24
    d.rectangle([bx - 6, by - 22, bx + bar * scale + 40, by + 10], fill=(255, 255, 255))
    d.line([(bx, by), (bx + bar * scale, by)], fill=(0, 0, 0), width=4)
    d.text((bx + bar * scale + 6, by), f"{bar // 1000} km" if bar >= 1000 else f"{bar} m", fill=(0, 0, 0), font=small, anchor="lm")
    img.save(out)
    print(f"wrote {out} ({W}x{H})")


if __name__ == "__main__":
    main()
