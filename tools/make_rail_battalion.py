"""Make scenarios/rail_battalion.json: a full battalion a side (about 1,000 men each) on the mirrored rail-hub map
maps/rail_battalion.json (docs/systems/rail-battalion.md).

Both sides get exactly the same battalion, Red's placed as the mirror image of Blue's (x -> width - x), so any
difference in the results comes from the dice and the AI, not the set-up:

- battalion HQ (12 staff, radio) inside the main base, the rail hub; off-map artillery; a mortar section and two MG
  sections (battalion assets) by the base;
- six rifle companies (A to F), each a company HQ, 14 squads of 10 (8 rifles, a light MG, a sub-machine gun) and an
  anti-tank team (3 riflemen, 2 bazookas); A to D each have a section of two tanks. F Company is the battalion reserve;
- the companies start in an assembly area 400 to 1,100 m in front of the base;
- a train at 30 minutes brings a platoon of four more tanks and three squads, which then join the reserve company.

Both battalion commanders attack (a meeting battle): each takes the towns nearest his own HQ first, so where the
two meet, and so where the front forms, is decided by the fighting. Supply comes from each side's railhead by
carrying party and truck. Four hours, run to the end.

    python3 tools/make_rail_battalion.py [map.json] [out.json]
"""
import json
import sys

MAP = sys.argv[1] if len(sys.argv) > 1 else "data/maps/rail_battalion.json"
OUT = sys.argv[2] if len(sys.argv) > 2 else "data/scenarios/rail_battalion.json"

m = json.load(open(MAP))
W = m["width"]
base = [b for b in m["bases"] if b["side"] == "Blue"][0]["position"]
bx, by = base

COMPANIES = "ABCDEF"
# Blue's company assembly points, as (metres east of the base, metres south of it).
ASSEMBLY = {"A": (900, -600), "B": (1000, 0), "C": (900, 600), "D": (550, -350), "E": (550, 350), "F": (400, 0)}
CAPTAINS = {"Blue": ["Hale", "Moore", "Price", "Lacey", "Grant", "Reid"],
            "Red": ["Brandt", "Vogel", "Keller", "Lorenz", "Sauer", "Falk"]}
SQUADS = 14
TANKS_WITH = "ABCD"


def r1(v):
    return round(v, 1)


def side_def(side):
    east = side == "Red"

    def P(dx, dy):
        x = bx + dx
        return [r1(W - x if east else x), r1(by + dy)]

    face = [-1, 0] if east else [1, 0]
    groups = []
    companies = []
    for ci, c in enumerate(COMPANIES):
        ax, ay = ASSEMBLY[c]
        pre = f"{c} " if side == "Blue" else f"Red {c} "
        hq = f"{pre}Coy HQ"
        groups.append({"name": hq, "order": "Hold", "objective": P(ax - 30, ay), "objectiveRadius": 6, "facing": face,
                       "spawnCenter": P(ax - 30, ay), "spawnSize": [4, 4], "weapons": {"rifle": 4}, "radio": True,
                       "moraleBonus": 15})
        squads = []
        for s in range(SQUADS):
            col, row = s // 4, s % 4
            name = f"{pre}{s + 1}{['st', 'nd', 'rd'][s] if s < 3 else 'th'} Squad"
            pos = P(ax + col * 45, ay + (row - 1.5) * 50)
            groups.append({"name": name, "order": "Hold", "objective": pos, "objectiveRadius": 12, "facing": face,
                           "spawnCenter": pos, "spawnSize": [12, 14], "weapons": {"rifle": 8, "lmg": 1, "smg": 1}})
            squads.append(name)
        at = f"{pre}AT Team"
        pos = P(ax - 10, ay + 110)
        groups.append({"name": at, "order": "Hold", "objective": pos, "objectiveRadius": 10, "facing": face,
                       "spawnCenter": pos, "spawnSize": [6, 6], "weapons": {"rifle": 3, "bazooka": 2}})
        squads.append(at)
        if c in TANKS_WITH:
            tk = f"{pre}Tank Section"
            pos = P(ax - 60, ay - 110)
            groups.append({"name": tk, "order": "Hold", "objective": pos, "objectiveRadius": 15, "facing": face,
                           "radio": True, "spawnCenter": pos, "spawnSize": [6, 20], "vehicles": {"tank": 2}})
            squads.append(tk)
        companies.append({"name": f"{pre}Company".replace("  ", " "), "commander": f"Capt. {CAPTAINS[side][ci]}",
                          "hq": hq, "squads": squads,
                          "traits": {"aggression": 3, "caution": 3, "initiative": 3, "competence": 3, "composure": 3}})

    pre = "" if side == "Blue" else "Red "
    groups.append({"name": f"{pre}Mortar Section", "order": "Hold", "objective": P(200, 60), "objectiveRadius": 8,
                   "facing": face, "spawnCenter": P(200, 60), "spawnSize": [8, 8], "weapons": {"rifle": 8},
                   "mortars": 4, "mortarHe": 80, "mortarSmoke": 24})
    for k, dy in ((1, -150), (2, 150)):
        pos = P(250, dy)
        groups.append({"name": f"{pre}MG Section {k}", "order": "Hold", "objective": pos, "objectiveRadius": 8,
                       "facing": face, "spawnCenter": pos, "spawnSize": [6, 8], "weapons": {"rifle": 4, "hmg": 2},
                       "asset": True})
    # Off the train at 30 minutes; they go to the reserve's assembly area, then join it.
    fx, fy = ASSEMBLY["F"]
    train = []
    tk = f"{pre}2nd Tank Platoon"
    groups.append({"name": tk, "order": "Advance", "objective": P(fx - 80, fy - 120), "objectiveRadius": 20,
                   "facing": face, "radio": True, "spawnCenter": P(0, 0), "spawnSize": [6, 20],
                   "vehicles": {"tank": 4}})
    train.append(tk)
    for k in range(3):
        name = f"{pre}Reinforcement Squad {k + 1}"
        pos = P(fx - 60, fy + 120 + k * 40)
        groups.append({"name": name, "order": "Advance", "objective": pos, "objectiveRadius": 12, "facing": face,
                       "spawnCenter": P(0, 0), "spawnSize": [12, 12], "weapons": {"rifle": 8, "lmg": 1, "smg": 1}})
        train.append(name)

    sd = {"side": side, "name": side, "rear": [1, 0] if east else [-1, 0],
          "hq": {"name": f"{side} Battalion HQ", "position": P(-10, 0), "radio": True, "staff": {"rifle": 12}},
          "artillery": {"name": f"{side} artillery", "guns": 4, "he": 60, "smoke": 12},
          "groups": groups,
          "trains": [{"time": 1800, "groups": train}]}
    return sd, companies, train


blue, blue_cos, blue_train = side_def("Blue")
red, red_cos, red_train = side_def("Red")
orders = []
for side_train, reserve in ((blue_train, "F Company"), (red_train, "Red F Company")):
    for g in side_train:
        orders.append({"time": 2400, "group": g, "order": "Attach", "attachTo": reserve})


def men(sd):
    n = sd["hq"]["staff"]["rifle"]
    for g in sd["groups"]:
        n += sum(g.get("weapons", {}).values()) + 5 * g.get("vehicles", {}).get("tank", 0)
    return n


scen = {
    "name": "Rail battalion battle",
    "description": "A full battalion a side meets across a mirrored rail-hub map: towns, roads, trains, trucks, tanks.",
    "map": "maps/rail_battalion.json",
    "timeLimit": 14400,
    "endWhenQuiet": False,
    "victory": "Hq",
    "sides": [blue, red],
    "companies": blue_cos + red_cos,
    "battalions": [
        {"side": "Blue", "commander": "Maj. Ashford", "posture": "Attack", "reserve": ["F Company"],
         "traits": {"aggression": 4, "caution": 3, "initiative": 3, "competence": 3, "composure": 3}},
        {"side": "Red", "commander": "Maj. Kessler", "posture": "Attack", "reserve": ["Red F Company"],
         "traits": {"aggression": 4, "caution": 3, "initiative": 3, "competence": 3, "composure": 3}},
    ],
    "orders": orders,
}
header = ("// The rail battalion battle (docs/systems/rail-battalion.md): a full battalion a side, about 1,000 men each,\n"
          "// on the mirrored 8 km rail-hub map. Made by tools/make_rail_battalion.py: edit that, not this file.\n")
with open(OUT, "w") as f:
    f.write(header)
    json.dump(scen, f, indent=1)
print(f"{OUT}: Blue {men(blue)} men, Red {men(red)} men, {len(blue['groups'])} groups a side")
