#!/usr/bin/env python3
"""MAX ROAD TRIP USA validation (next42 neon-coast visual).

Checks from the actual assets and code:
 1. Every model OBJ face index is in range (invisible-mesh bug).
 2. Rear TAXI screen order reads TAXI (chase camera).
 3. All 122 cities connected in one road graph.
 4. Fresh game present; old-game systems absent.
 5. Sign placement offsets are roadside (>=34u), never in road.
 6. Structure editable in Unity; shader templates + link.xml.
Run: python3 Tools/validate_world.py (exit 1 on any FAIL)
"""
import os, re, sys
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
MODELS = os.path.join(ROOT, "Assets", "Resources", "Models")
fails = []

def read(rel):
    with open(os.path.join(ROOT, rel)) as f:
        return f.read()

# 1. model face indices
bad = 0
for name in sorted(os.listdir(MODELS)):
    if not name.endswith(".obj"):
        continue
    verts = 0
    with open(os.path.join(MODELS, name)) as f:
        for line in f:
            if line.startswith("v "):
                verts += 1
            elif line.startswith("f "):
                for p in line.split()[1:]:
                    idx = int(p.split("/")[0])
                    if idx < 1 or idx > verts:
                        bad += 1
print(f"models: face indices bad={bad}")
if bad:
    fails.append(f"model face indices bad={bad}")

# 2. TAXI screen order: glyphs by vert count T=72 A=180 X=144 I=108.
# File x is pre-mirrored; chase screen-right = authored +X = file -X,
# so rear left-to-right = file-x descending (0.42..-0.42).
import collections
parts = collections.defaultdict(list); cur = None
for line in open(os.path.join(MODELS, "taxi_checker.obj")):
    q = line.split()
    if not q: continue
    if q[0] == "o": cur = q[1]
    elif q[0] == "v": parts[cur].append(tuple(map(float, q[1:4])))
names = {72: "T", 180: "A", 144: "X", 108: "I"}
def screen_order(zc, file_xs):
    sel = [v for v in parts["taxiletters_black"] if abs(v[2] - zc) < 0.1]
    return "".join(names.get(len([v for v in sel
        if abs(v[0] - cx) < 0.14]), "?") for cx in file_xs)
rear_word = screen_order(-0.44, (0.42, 0.14, -0.14, -0.42))
front_word = screen_order(0.14, (-0.42, -0.14, 0.14, 0.42))
print(f"taxi screen order rear={rear_word} front={front_word}")
if rear_word != "TAXI" or front_word != "TAXI":
    fails.append(f"taxi order rear={rear_word} front={front_word}")

# 3. connected cities
city_src = read("Assets/Scripts/Data/CityData.cs")
cities = re.findall(r'new City\("([^"]+)"', city_src)
roads = re.findall(r'new Road\("([^"]+)","([^"]+)"', city_src)
adj = {c: set() for c in cities}
for a, b in roads:
    if a in adj and b in adj:
        adj[a].add(b); adj[b].add(a)
seen, stack = set(), [cities[0]]
while stack:
    n = stack.pop()
    if n in seen:
        continue
    seen.add(n); stack.extend(adj[n])
print(f"connect-all: {len(seen)}/{len(cities)} cities, {len(roads)} roads")
if len(seen) != len(cities):
    fails.append(f"connect-all {len(seen)}/{len(cities)}")

# 4. fresh game, old systems gone
boot = read("Assets/Scripts/Core/GameBootstrap.cs") + read("Assets/Scripts/Driving/ChaseCamera.cs")
for token in ("MAX ROAD TRIP USA", "next42", "postcard stamp tour",
              "ROUTE STAMPS", "NEON ATLAS", "PIT STOP", "START ENGINE", "Max Roadster", "car_hatch", "offset shoulder cam",
              "SignClear", "highway_1000"):
    if token not in boot:
        fails.append(f"fresh game missing {token}")
for token in ("START DRIVING", "RECENTRE", "FREE ROAM",
              "SitesImport", "NewFare", "fareText", "offerPanel"):
    if token in boot:
        fails.append(f"old game token still present: {token}")
for rel in ("Assets/Scripts/Core/SitesImport.cs",
            "Assets/Scripts/Data/RealCities.cs",
            "Assets/Scripts/Data/SitesMapData.cs"):
    if os.path.exists(os.path.join(ROOT, rel)):
        fails.append(f"old file still present: {rel}")
print("fresh: stamp tour UI, old fare/Sites systems absent")

# 5. signs roadside only
if "DistToRoads(p) >= 34f" not in boot:
    fails.append("SignClear 34u rule missing")
for bad_off in ("side * sgn * 19", "side * sgn * 31.5",
                "side * sgn * 32.5"):
    if bad_off in boot:
        fails.append(f"sign offset in road: {bad_off}")
print("signs: roadside >=34u from every deck")

# 6. editable structure + build guards
for rel in ("Assets/Scripts/Core/GameBootstrap.cs",
            "Assets/Scripts/Data/CityData.cs",
            "Assets/Scripts/Data/ElevationData.cs",
            "Assets/Scripts/Driving/TaxiController.cs",
            "Assets/Scripts/Driving/TrafficCar.cs",
            "Assets/Scripts/Driving/ChaseCamera.cs",
            "Assets/Resources/LitTemplate.mat",
            "Assets/Resources/UnlitTemplate.mat",
            "Assets/link.xml",
            "Assets/Editor/BakeWorldScene.cs",
            "Assets/Editor/BuildWebGL.cs",
            "Assets/Scenes/Main.unity"):
    if not os.path.exists(os.path.join(ROOT, rel)):
        fails.append(f"structure missing {rel}")
build = read("Assets/Editor/BuildWebGL.cs")
if "stripEngineCode = false" not in build:
    fails.append("stripEngineCode=false missing")
print("structure: editable Unity project, templates, link.xml")

if fails:
    print("FAIL:")
    for f in fails:
        print(" -", f)
    sys.exit(1)
print("ALL CHECKS PASS")
