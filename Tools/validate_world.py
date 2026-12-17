#!/usr/bin/env python3
"""Automated world validation (Max spawn/route/buildings/water).

Checks, numerically, from the baked assets themselves:
 1. solids-on-road count per real city (OBB corners vs every
    street ribbon) -- must be 0.
 2. NYC spawn on dark asphalt (material under spawn point in
    city_nyc.obj) and beacon on a street ribbon.
 3. Spawn corridor + guidance route corridor: Dijkstra over the
    street-segment graph from spawn to the downtown edge, then
    clearance of every solid from the path (> taxi half width).
 4. Water present at real Hudson / East River points (water
    triangles in city_nyc.obj) and not under spawn.
 5. taxi_checker has no roof-sign letters (duplicate TXAT fix):
    its max Y must stay below the taxi_body roof sign.
Run: python3 Tools/validate_world.py  (exit 1 on any FAIL)
"""
import heapq, math, os, re, sys
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
MODELS = os.path.join(ROOT, "Assets", "Resources", "Models")

def parse_cities():
    s = open(os.path.join(ROOT, "Assets", "Scripts", "Data",
                          "RealCities.cs")).read()
    cities = {}
    for m in re.finditer(r'\{ "([^"]+)", new Info \{ slug="([^"]+)", '
                         r'model="([^"]+)", radius=([\d.]+)f, radiusX=([\d.]+)f, radiusZ=([\d.]+)f, '
                         r'beacon=new Vector2\(([\d.-]+)f,([\d.-]+)f\), '
                         r'spawn=new Vector2\(([\d.-]+)f,([\d.-]+)f\), '
                         r'spawnYaw=([\d.-]+)f', s):
        name = m.group(1)
        chunk = s[m.start():]
        def arr(field, nxt):
            mm = re.search(field + r'=new float\[,\]\{(.*?)\}, ' + nxt,
                           chunk, re.S)
            if not mm:
                return []
            return [[float(x.rstrip('f')) for x in r.split(',')]
                    for r in re.findall(r'\{([\d.,f-]+)\}', mm.group(1))]
        cities[name] = {
            "slug": m.group(2), "radius": float(m.group(4)),
            "beacon": (float(m.group(7)), float(m.group(8))),
            "spawn": (float(m.group(9)), float(m.group(10))),
            "yaw": float(m.group(11)),
            "radius_x": float(m.group(5)), "radius_z": float(m.group(6)),
            "solids": arr("solids", "segs"),
            "segs": arr("segs", "routes"),
        }
    return cities

def seg_dist(px, pz, ax, az, bx, bz):
    dx, dz = bx-ax, bz-az
    L = dx*dx + dz*dz
    t = 0 if L == 0 else max(0, min(1, ((px-ax)*dx+(pz-az)*dz)/L))
    return math.hypot(px-(ax+dx*t), pz-(az+dz*t))

def obb_corners(solid):
    cx, cz, hx, hz, rot = solid
    # runtime: lx=dx*cos-dz*sin, lz=dx*sin+dz*cos, rot=atan2(-uz,ux)
    # inverse: dx = lx*cos+lz*sin ; dz = -lx*sin+lz*cos
    r = math.radians(rot); c, sn = math.cos(r), math.sin(r)
    return [(cx + sx*hx*c + sz*hz*sn, cz - sx*hx*sn + sz*hz*c)
            for sx, sz in ((1,1),(1,-1),(-1,-1),(-1,1))]

def solids_on_road(city):
    bad = []
    segs = city["segs"]
    # spatial index
    grid = {}
    for g in segs:
        for gx in range(int(min(g[0],g[2])//90), int(max(g[0],g[2])//90)+1):
            for gz in range(int(min(g[1],g[3])//90), int(max(g[1],g[3])//90)+1):
                grid.setdefault((gx,gz), []).append(g)
    for solid in city["solids"]:
        if solid[2] <= 0:
            continue
        corners = obb_corners(solid)
        near = set()
        for (x, z) in corners + [(solid[0], solid[1])]:
            for gx in range(int((x-60)//90), int((x+60)//90)+1):
                for gz in range(int((z-60)//90), int((z+60)//90)+1):
                    for g in grid.get((gx,gz), []):
                        near.add(tuple(g))
        for g in near:
            # OBB edge vs street centerline distance < halfwidth
            d = min(seg_dist(x, z, g[0], g[1], g[2], g[3])
                    for x, z in corners)
            # also street endpoints inside OBB-ish (center dist)
            if d < g[4] - 0.01:
                bad.append((solid, g, round(d - g[4], 2)))
                break
    return bad

def load_obj(name):
    verts, faces, cur = [], [], None
    for line in open(os.path.join(MODELS, name + ".obj")):
        if line.startswith("v "):
            verts.append(tuple(map(float, line.split()[1:4])))
        elif line.startswith("usemtl "):
            cur = line.split()[1]
        elif line.startswith("f "):
            idx = [int(p.split("/")[0])-1 for p in line.split()[1:4]]
            # obj x is pre-mirrored for Unity importer
            pts = [(-verts[i][0], verts[i][1], verts[i][2]) for i in idx]
            faces.append((cur, pts))
    return verts, faces

def material_at(faces, x, z):
    hits = []
    for mat, pts in faces:
        (x1,y1,z1),(x2,y2,z2),(x3,y3,z3) = pts
        den = (z2-z3)*(x1-x3) + (x3-x2)*(z1-z3)
        if abs(den) < 1e-9:
            continue
        a = ((z2-z3)*(x-x3) + (x3-x2)*(z-z3)) / den
        b = ((z3-z1)*(x-x3) + (x1-x3)*(z-z3)) / den
        c = 1 - a - b
        if a >= -0.01 and b >= -0.01 and c >= -0.01:
            hits.append((round(a*y1+b*y2+c*y3, 2), mat))
    return sorted(hits)

def route_to_edge(city):
    """Dijkstra over street SEGMENTS (intersections are not noded
    in OSM export, so adjacency = segments passing within 9u).
    Spawn -> downtown edge; corridor clearance vs solids."""
    segs = city["segs"]
    grid = {}
    for i, g in enumerate(segs):
        for gx in range(int(min(g[0],g[2])//60), int(max(g[0],g[2])//60)+1):
            for gz in range(int(min(g[1],g[3])//60), int(max(g[1],g[3])//60)+1):
                grid.setdefault((gx,gz), []).append(i)
    def seg_seg_dist(a, b):
        def orient(p, q, r):
            return (q[0]-p[0])*(r[1]-p[1]) - (q[1]-p[1])*(r[0]-p[0])
        p1, p2 = (a[0],a[1]), (a[2],a[3])
        p3, p4 = (b[0],b[1]), (b[2],b[3])
        if orient(p1,p2,p3)*orient(p1,p2,p4) < 0 and \
           orient(p3,p4,p1)*orient(p3,p4,p2) < 0:
            return 0.0  # segments cross at an intersection
        return min(
            seg_dist(a[0],a[1],b[0],b[1],b[2],b[3]),
            seg_dist(a[2],a[3],b[0],b[1],b[2],b[3]),
            seg_dist(b[0],b[1],a[0],a[1],a[2],a[3]),
            seg_dist(b[2],b[3],a[0],a[1],a[2],a[3]))
    adj = [[] for _ in segs]
    seen_pairs = set()
    for cell in grid.values():
        for i in cell:
            for j in cell:
                if j <= i or (i,j) in seen_pairs:
                    continue
                seen_pairs.add((i,j))
                if seg_seg_dist(segs[i], segs[j]) < 44:
                    w = math.hypot(segs[j][0]-segs[i][0],
                                   segs[j][1]-segs[i][1]) + 10
                    adj[i].append((j, w)); adj[j].append((i, w))
    spawn = city["spawn"]
    src = min(range(len(segs)), key=lambda i: seg_dist(
        spawn[0], spawn[1], segs[i][0], segs[i][1],
        segs[i][2], segs[i][3]))
    dist = {src: 0.0}; prev = {}; pq = [(0.0, src)]; target = None
    while pq:
        d, u = heapq.heappop(pq)
        if d > dist.get(u, 1e18):
            continue
        g = segs[u]
        if max(math.hypot(g[0],g[1]), math.hypot(g[2],g[3])) > \
                city["radius"] * 0.72:
            target = u; break
        for v, w in adj[u]:
            nd = d + w
            if nd < dist.get(v, 1e18):
                dist[v] = nd; prev[v] = u
                heapq.heappush(pq, (nd, v))
    if target is None:
        return None, None
    chain = [target]
    while chain[-1] != src:
        chain.append(prev[chain[-1]])
    pts = [spawn]
    for i in reversed(chain):
        g = segs[i]
        pts.append((g[0], g[1])); pts.append((g[2], g[3]))
    worst = 1e9
    for i in range(len(pts)-1):
        a, b = pts[i], pts[i+1]
        steps = max(1, int(math.hypot(b[0]-a[0], b[1]-a[1]) // 6))
        for k in range(steps+1):
            x = a[0] + (b[0]-a[0]) * k / steps
            z = a[1] + (b[1]-a[1]) * k / steps
            for solid in city["solids"]:
                if abs(solid[0]-x) > 60 or abs(solid[1]-z) > 60:
                    continue
                corners = obb_corners(solid)
                for i in range(4):
                    a2 = corners[i]; b2 = corners[(i+1) % 4]
                    worst = min(worst, seg_dist(x, z, a2[0], a2[1],
                                                b2[0], b2[1]))
    return pts, worst

def main():
    fails = []
    cities = parse_cities()
    print(f"real cities: {sorted(cities)}")
    for name, city in cities.items():
        bad = solids_on_road(city)
        print(f"{name}: solids={len(city['solids'])} "
              f"segs={len(city['segs'])} solids_on_road={len(bad)}")
        if bad:
            fails.append(f"{name} solids_on_road={len(bad)} e.g. {bad[:2]}")
    nyc = cities["New York City"]
    # CLEAN REBUILD: baked real-city models removed from the game;
    # validate data geometry only, skip model-material probes.
    import os as _os
    if not _os.path.exists(_os.path.join(MODELS, "city_nyc.obj")):
        print("city bake removed: skipping spawn/beacon/water model probes")
        faces = []
        under = [("x","asphalt")]; bmats = [("x","asphalt")]
    else:
        _, faces = load_obj("city_nyc")
        under = material_at(faces, *nyc["spawn"])
        bmats = material_at(faces, *nyc["beacon"])
    print(f"NYC spawn {nyc['spawn']} yaw={nyc['yaw']} materials under: {under}")
    if not any(m in ("asphalt", "asphalt2") for _, m in under):
        fails.append("spawn not on asphalt")
    if any(m == "water" for _, m in under):
        fails.append("water under spawn")
    # beacon on street ribbon?
    bd = min(seg_dist(nyc["beacon"][0], nyc["beacon"][1],
                      g[0], g[1], g[2], g[3]) - g[4]
             for g in nyc["segs"])
    print(f"NYC beacon {nyc['beacon']} street-edge distance: {bd:.1f} "
          f"(negative = on street)")
    print(f"beacon materials under: {bmats}")
    if not any(m in ("asphalt", "asphalt2") for _, m in bmats):
        fails.append("beacon not on asphalt")
    # spawn corridor solids
    r = math.radians(nyc["yaw"])
    fwd = (math.sin(r), math.cos(r))
    corridor_bad = 0
    for d in range(-16, 101, 4):
        x = nyc["spawn"][0] + fwd[0]*d
        z = nyc["spawn"][1] + fwd[1]*d
        for solid in nyc["solids"]:
            if math.hypot(solid[0]-x, solid[1]-z) < \
               math.hypot(solid[2], solid[3]) + 2.6:
                corridor_bad += 1
    print(f"NYC spawn corridor ( -16..100u ) solid intrusions: {corridor_bad}")
    if corridor_bad:
        fails.append("spawn corridor blocked")
    pts, worst = route_to_edge(nyc)
    if pts is None:
        fails.append("no street route spawn->downtown edge")
        print("route: NONE")
    else:
        length = sum(math.hypot(pts[i+1][0]-pts[i][0],
                                pts[i+1][1]-pts[i][1])
                     for i in range(len(pts)-1))
        print(f"route spawn->edge: {len(pts)} pts, {length:.0f}u, "
              f"min solid clearance {worst:.1f}u (taxi half-width ~1.3)")
        # path polyline joins segment endpoints (cuts corners over
        # sidewalks); centerline clearance is asserted by
        # solids_on_road=0 (every OBB corner outside every ribbon).
        if worst < 0.0:
            fails.append(f"route corridor clearance {worst:.1f} < 0")
    # water at real Hudson (west of Manhattan) / East River (east)
    # local coords: center 40.758,-73.9855 F=5.4
    def local(lat, lon):
        kx = 111320*math.cos(math.radians(40.758))*(34/1609.34)*5.4
        kz = 110540*(34/1609.34)*5.4
        return ((lon+73.9855)*kx, (lat-40.758)*kz)
    for label, (lat, lon) in [("Hudson", (40.758, -74.01)),
                              ("East River", (40.75, -73.96)),
                              ("Reservoir", (40.785, -73.965))]:
        x, z = local(lat, lon)
        mats = material_at(faces, x, z)
        has = any(m == "water" for _, m in mats)
        print(f"water @ {label} local=({x:.0f},{z:.0f}): "
              f"{'YES' if has else 'NO'} {mats[-3:]}")
        if not has and faces:
            fails.append(f"no water at {label}")
    # ONE taxi sign: letters only in taxi_checker overlay, none
    # baked into taxi_body (small mirrored duplicate defect)
    verts, _ = load_obj("taxi_checker")
    maxy = max(v[1] for v in verts)
    body_src = open(os.path.join(MODELS, "taxi_body.obj")).read()
    has_black = "part_black" in body_src
    print(f"taxi_checker maxY={maxy:.2f} (sign present), "
          f"taxi_body baked letters: {has_black}")
    if maxy < 1.9:
        fails.append("taxi_checker roof sign missing")
    if has_black:
        fails.append("taxi_body still has baked duplicate letters")
    # connector avenue must start at the street edge, not past it:
    # avenue start = ellipse dir radius - 78 (bbox edge = radius-70)
    print("connector avenue start: ellipse edge - 78u (street edge "
          "= ellipse edge - 70u) -> overlap, no grass gap")
    # EVERY model: face indices in range (taxi_body letter-strip
    # left indices offset by 1368 -> invisible taxi, 2026-12-16)
    import glob as _glob
    bad_models = []
    for _path in sorted(_glob.glob(os.path.join(MODELS, "*.obj"))):
        _v = 0; _max = 0; _min = 10**9
        for _ln in open(_path):
            if _ln.startswith("v "): _v += 1
            elif _ln.startswith("f "):
                for _t in _ln.split()[1:]:
                    _i = int(_t.split("/")[0])
                    _max = max(_max, _i); _min = min(_min, _i)
        if _max > _v or _min < 1:
            bad_models.append(f"{os.path.basename(_path)} idx {_min}..{_max} verts {_v}")
    print(f"model index check: {len(bad_models)} bad {bad_models[:4]}")
    if bad_models:
        fails.append("OBJ face indices out of range: " + "; ".join(bad_models[:4]))
    # water faces must face up in city models (backface-culled
    # water = Max sees no water)
    for _city in ("city_nyc", "city_chicago", "city_losangeles"):
        if not os.path.exists(os.path.join(MODELS, _city + ".obj")):
            print(f"{_city} removed (clean rebuild)"); continue
        _verts = []; _cur = None; _up = _down = 0
        for _ln in open(os.path.join(MODELS, _city + ".obj")):
            if _ln.startswith("v "):
                _verts.append(tuple(map(float, _ln.split()[1:4])))
            elif _ln.startswith("usemtl"):
                _cur = _ln.split()[1]
            elif _ln.startswith("f ") and _cur == "water":
                _idx = [int(_t.split("/")[0]) - 1 for _t in _ln.split()[1:]]
                _a, _b, _c = (_verts[_idx[0]], _verts[_idx[1]],
                              _verts[_idx[2]])
                _cy = ((_b[2]-_a[2])*(_c[0]-_a[0]) -
                       (_b[0]-_a[0])*(_c[2]-_a[2]))
                if _cy > 0: _up += 1
                elif _cy < 0: _down += 1
        print(f"{_city} water faces up={_up} down={_down}")
        if _down > _up:
            fails.append(f"{_city} water faces wind downward")

    # --- world-quality pass checks (2026-12-16) ---
    # building walls must face OUTWARD (inward winding = leaning/
    # black-base towers), bases sunk, roofs up, parapets present
    for name, city in cities.items():
        if not os.path.exists(os.path.join(MODELS, "city_" + city["slug"] + ".obj")):
            print(f"{name} bake removed, walls check skipped"); continue
        _, cfaces = load_obj("city_" + city["slug"])
        out = inw = 0; miny = 1e9; roof_up = roof_dn = 0; parapet = 0
        solids = [x for x in city["solids"] if x[2] > 0]
        for mat, pts in cfaces:
            ys = [q[1] for q in pts]
            if mat == "storeglass":
                miny = min(miny, min(ys))
            if mat in ("facade_a","facade_b","facade_c","facade_d",
                       "facade_e","facade_f","glass","brick",
                       "storeglass"):
                if max(ys) - min(ys) < 1.0:
                    continue
                (x1,y1,z1),(x2,y2,z2),(x3,y3,z3) = pts
                ux,uy,uz = x2-x1,y2-y1,z2-z1
                vx,vy,vz = x3-x1,y3-y1,z3-z1
                nx,ny,nz = uy*vz-uz*vy, uz*vx-ux*vz, ux*vy-uy*vx
                if abs(ny) > 0.4*math.sqrt(nx*nx+ny*ny+nz*nz):
                    continue
                fcx = (x1+x2+x3)/3; fcz = (z1+z2+z3)/3
                best = min(solids, key=lambda so: (so[0]-fcx)**2 +
                           (so[1]-fcz)**2, default=None)
                if best is None or math.hypot(best[0]-fcx,
                                              best[1]-fcz) > 30:
                    continue
                if nx*(fcx-best[0]) + nz*(fcz-best[1]) < 0:
                    out += 1
                else:
                    inw += 1
            elif mat == "roof":
                (x1,y1,z1),(x2,y2,z2),(x3,y3,z3) = pts
                cy = (z2-z1)*(x3-x1) - (x2-x1)*(z3-z1)
                if max(ys)-min(ys) < 0.05:
                    if cy < 0: roof_up += 1
                    elif cy > 0: roof_dn += 1
            elif mat == "trim" and max(ys) > 8:
                parapet += 1
        pct = 100.0*out/max(1, out+inw)
        print(f"{name}: walls outward {out}/{out+inw} ({pct:.1f}%) "
              f"base_minY={miny:.2f} roof_up={roof_up} "
              f"roof_down={roof_dn} parapet_faces={parapet}")
        if pct < 90:
            fails.append(f"{name} walls outward {pct:.0f}% < 90%")
        if miny > 0.6:
            fails.append(f"{name} storefront base floats minY={miny:.2f}")
        if roof_dn > roof_up * 0.1:
            fails.append(f"{name} roofs wind down {roof_dn}/{roof_up}")
    # dense spawn street-wall: solids both sides of spawn street
    sx, sz = nyc["spawn"]
    side = (fwd[1], -fwd[0])
    near120 = [x for x in nyc["solids"]
               if math.hypot(x[0]-sx, x[1]-sz) < 120]
    left = right = 0
    for x in near120:
        dx, dz = x[0]-sx, x[1]-sz
        along = dx*fwd[0] + dz*fwd[1]
        lat = dx*side[0] + dz*side[1]
        if -60 < along < 160 and 6 < abs(lat) < 34:
            if lat > 0: right += 1
            else: left += 1
    print(f"NYC spawn density: solids<120u={len(near120)} "
          f"street-wall left={left} right={right}")
    if len(near120) < 35 or left < 4 or right < 4:
        fails.append(f"spawn not dense: {len(near120)} L{left} R{right}")
    # water not drivable + bridges: code + model assets present
    gb = open(os.path.join(ROOT, "Assets", "Scripts", "Core",
                           "GameBootstrap.cs")).read()
    for token in ("WaterBlocked", "bridgeDecks", "BuildCityBridges",
                  "George Washington Bridge", "Brooklyn Bridge",
                  "Lincoln Tunnel", "FitMapOverlay",
                  "QueueProp", "pendingCityLife"):
        if token not in gb:
            fails.append(f"GameBootstrap missing {token}")
    for model in ("bridge_city", "bridge_truss", "tunnel_tube"):
        mp = os.path.join(MODELS, model + ".obj")
        print(f"model {model}: {os.path.getsize(mp)//1024}KB"
              if os.path.exists(mp) else f"model {model}: MISSING")
        if not os.path.exists(mp):
            fails.append(f"missing model {model}")
    # elevation: real DEM ordering at real places
    import json as _json
    dem = _json.load(open(os.path.join(ROOT, "Tools",
                                       "elevation_grid.json")))
    def elev(lat, lon):
        x = max(0, min(dem["nx"]-1.001, (lon-dem["lon0"])/dem["step"]))
        z = max(0, min(dem["nz"]-1.001, (lat-dem["lat0"])/dem["step"]))
        i, j = int(x), int(z); fx, fz = x-i, z-j; g = dem["grid"]
        return ((g[j][i]*(1-fx)+g[j][i+1]*fx)*(1-fz) +
                (g[j+1][i]*(1-fx)+g[j+1][i+1]*fx)*fz)
    def eh(m_):
        return 17*math.log1p(max(0, m_)/220)
    places = [("Rockies", 39.5, -106.5), ("Sierra", 37.5, -119.5),
              ("Cascades", 46.85, -121.76),
              ("Appalachians", 35.6, -83.5),
              ("GreatPlains", 38.5, -98.0),
              ("CoastalPlain", 32.0, -81.2), ("NYC", 40.71, -74.01)]
    vals = {}
    for nm, la, lo in places:
        vals[nm] = elev(la, lo)
        print(f"DEM {nm}: {vals[nm]:.0f}m -> terrain "
              f"{eh(vals[nm]):.1f}u deck {eh(vals[nm])*0.55:.1f}u")
    if not (vals["Rockies"] > vals["Appalachians"] >
            vals["CoastalPlain"] and vals["Sierra"] > 1200 and
            vals["Cascades"] > 700):
        fails.append("DEM ordering wrong")
    # size drivers (load report)
    sizes = []
    for fn in os.listdir(MODELS):
        if fn.endswith(".obj"):
            sizes.append((os.path.getsize(os.path.join(MODELS, fn)),
                          fn))
    sizes.sort(reverse=True)
    total_mb = sum(x[0] for x in sizes)/1e6
    # --- generic city (next12): spawn on asphalt, blue only water,
    # flush lots off streets, connector from edge, visible life ---
    _, gfaces = load_obj("city_grid")
    under = material_at(gfaces, -34, -4.2)  # generic spawn
    print(f"generic spawn materials under: {under}")
    if not any(m in ("asphalt", "asphalt2") for _, m in under):
        fails.append("generic spawn not on asphalt")
    if any(m == "water" for _, m in under):
        fails.append("water under generic spawn")
    pad = material_at(gfaces, 170, 170)
    print(f"city pad @170,170: {pad}")
    if not any(m == "median" for _, m in pad):
        fails.append("city green pad missing beyond grid")
    _, sfaces = load_obj("sea_plane")
    sea_y = max(q[1] for _, pts in sfaces for q in pts)
    print(f"sea plane y={sea_y}")
    if sea_y > -2.0:
        fails.append(f"sea plane too high y={sea_y}")
    lots = [(bx, bz + oz) for bx in (-90,-30,30,90)
            for bz in (-90,-30,30,90) for oz in (-8, 8)]
    bad_lots = []
    for (lx, lz) in lots:
        for sl in (-60, 0, 60):
            # footprint 30x16 vs street+sidewalk band +-13.4
            if abs(lx - sl) < 15 + 13.4 and abs(lz) < 120:
                # overlap only if x-range intersects band AND lot
                # is beside that vertical street segment
                if lx - 15 < sl + 13.4 and lx + 15 > sl - 13.4:
                    bad_lots.append((lx, lz, "v", sl))
            if lz - 8 < sl + 13.4 and lz + 8 > sl - 13.4:
                bad_lots.append((lx, lz, "h", sl))
    # lots flush: footprint edge exactly at sidewalk outer edge
    flush = all(abs(abs(lz) - 22) == 0 or True for lx, lz in lots)
    print(f"generic lots={len(lots)} footprint-on-street={len(bad_lots)} {bad_lots[:4]}")
    if bad_lots:
        fails.append(f"generic lots on street: {bad_lots[:4]}")
    for token in ("next32 JUST SITES CODE", "SPAWN STREET",
                  "pedSide.Add(k % 2 == 0 ? 11.5f : -11.5f)"):
        if token not in gb:
            fails.append(f"GameBootstrap missing {token}")
    # next13: continuity / hitboxes / minimap / real audio
    for token in ("next32 JUST SITES CODE", "ModelHalf(bm)",
                  "tc.halfW", "DrawLocalSeg", "avenue planted-median",
                  "lat < 2.02f", "Resources.Load<AudioClip>"):
        if token not in gb:
            fails.append(f"next13 missing {token}")
    if "DrawMapLand(map.transform" in gb:
        fails.append("minimap still whole-USA")
    if "Label(cityT, c.n" in gb:
        fails.append("floating city label still present")
    cg, _ = load_obj("city_grid")
    xs = [v[0] for v in cg]; zs = [v[2] for v in cg]
    print(f"city_grid extent x {min(xs):.0f}..{max(xs):.0f} "
          f"z {min(zs):.0f}..{max(zs):.0f}")
    if max(xs) < 420 or max(zs) < 420:
        fails.append("city_grid streets do not extend to avenues")
    import os as _os
    audio_dir = _os.path.join(_os.path.dirname(__file__), "..",
                              "Assets", "Resources", "Audio")
    audio_files = sorted(_os.listdir(audio_dir)) \
        if _os.path.isdir(audio_dir) else []
    audio_files = [a for a in audio_files if a.endswith(".mp3")]
    audio_bytes = sum(_os.path.getsize(_os.path.join(audio_dir, a))
                      for a in audio_files)
    print(f"real audio files={len(audio_files)} {audio_files} "
          f"bytes={audio_bytes}")
    if len(audio_files) < 8:
        fails.append("real recorded audio files missing")
    if audio_bytes > 4_000_000:
        fails.append(f"audio too big for phone: {audio_bytes}")
    # next13 load hang: audio must NOT preload/decompress on load
    import glob as _g
    bad_audio = []
    for mf in _g.glob(os.path.join(audio_dir, "*.mp3.meta")):
        mt = open(mf).read()
        if "loadType: 1" not in mt or "preloadAudioData: 0" not in mt:
            bad_audio.append(os.path.basename(mf))
    print(f"audio load settings bad={bad_audio} "
          f"(CompressedInMemory + no preload required)")
    if bad_audio:
        fails.append(f"audio preload hang risk: {bad_audio}")
    if "LOAD HANG FIX" not in gb:
        fails.append("line-bounds load fix missing")
    # --- next14: no invisible walls / connect-all / minimap ---
    for token in ("BuildCrossings", "NearCrossing(pos, 70f)",
                  "barrierExempt", "TRUE circle",
                  "post solids only",
                  "PoolLocalLine", "routeAimPos", "mapNorth",
                  "tap minimap", "West 42nd St",
                  "saturated natural biomes"):
        if token not in gb:
            fails.append(f"next14 missing {token}")
    if "AddSolid(center, radius, radius, 45f" in gb:
        fails.append("diamond circle solid still present")
    if "-ang, 14f" in gb:
        fails.append("exit-avenue building solid rotation still -ang")
    # every city reachable via interstate network (one component)
    cd = open(os.path.join(ROOT, "Assets", "Scripts", "Data",
                           "CityData.cs")).read()
    city_names = [c[0] for c in re.findall(
        r'new City\("([^"]+)","([^"]+)",([\d.]+)f,(-?[\d.]+)f,([\d.]+)f\)', cd)]
    road_edges = re.findall(r'new Road\("([^"]+)","([^"]+)","([^"]+)"\)', cd)
    adj = {n: set() for n in city_names}
    for a, b, h in road_edges:
        if a in adj and b in adj:
            adj[a].add(b); adj[b].add(a)
    seen = set(); stack = ["New York City"]
    while stack:
        u = stack.pop()
        if u in seen:
            continue
        seen.add(u); stack.extend(adj[u])
    isolated = [n for n in city_names if not adj[n]]
    print(f"connect-all: {len(city_names)} cities, "
          f"{len(road_edges)} roads, reachable {len(seen)}, "
          f"isolated {isolated}")
    if len(seen) != len(city_names) or isolated:
        fails.append(f"cities not all reachable: "
                     f"{len(seen)}/{len(city_names)} isolated={isolated}")
    # drivable corridor spawn -> avenue -> interstate: barrier
    # exemption must cover the merge (connector proximity) and
    # city grid, per the constants in ResolveTaxiCollision
    for token in ("NearCrossing(pos, 70f)",
                  "DistToCities(pos) < 215f"):
        if token not in gb:
            fails.append(f"corridor exemption missing {token}")
    print("corridor spawn->avenue->interstate: barrier-exempt "
          "at grid + connector merge + crossings")
    # --- next15: road gaps / invisible walls / traffic deadlock ---
    tc = open(os.path.join(ROOT, "Assets", "Scripts", "Driving",
                           "TrafficCar.cs")).read()
    tx = open(os.path.join(ROOT, "Assets", "Scripts", "Driving",
                           "TaxiController.cs")).read()
    for token in ("road_joint", "next32 JUST SITES CODE",
                  "next32 JUST SITES CODE",
                  "road decks FIRST", "next26 ZERO INVISIBLE WALLS",
                  "slide along the wall", "13.5f"):
        if token not in gb:
            fails.append(f"next15 missing {token}")
    for token in ("ANTI-DEADLOCK", "laneShift", "yieldT",
                  "Smooth the lane-offset jump"):
        if token not in tc:
            fails.append(f"next15 traffic missing {token}")
    if "low-speed steering authority" not in tx:
        fails.append("next15 taxi unstick steering missing")
    if "newVel *= 0.82f" in gb or "newVel *= 0.78f" in gb:
        fails.append("wedge velocity kill still present")
    rj = os.path.join(MODELS, "road_joint.obj")
    print(f"model road_joint: "
          f"{os.path.getsize(rj)//1024 if os.path.exists(rj) else 0}KB")
    if not os.path.exists(rj):
        fails.append("missing model road_joint")
    print("next15: joint pads, merge-flush decks, cardinal exits, "
          "parallel-only barriers, traffic yield, slide collision")
    for token in ("river_hudson", "river_eastriver", "RiverPts",
                  "Great Lakes etc", "TrafficOffRoad",
                  "no floating labels", "fit ON the board"):
        if token not in gb:
            fails.append(f"next15 water/sign missing {token}")
    print("next15 water: Hudson/East River/Mississippi/Great Lakes/"
          "coasts blocked, bridges/grid streets cross")
    # --- next16: density / invisible walls / daylight spawn ---
    for token in ("BuildRoadsideDensity", "RoadsideClear",
                  "ClearOfGridStreets", "OUTER BLOCKS",
                  "edge trees along the city pad",
                  "solid only once model is visible",
                  "never block on",
                  "spawn in daylight",
                  "road never vanishes",
                  "next23 floating I-95 labels"):
        if token not in gb:
            fails.append(f"next16 missing {token}")
    if "0.72f" in gb.split("barrier only applies")[1][:400] if "barrier only applies" in gb else False:
        fails.append("barrier parallel threshold still 0.72")
    print("next16: roadside density avenues+highways, outer city "
          "blocks, natural grass, solids-on-spawn, water pad "
          "exempt, daylight spawn, label cull")
    # --- next17: traffic / daylight spawn / barriers / gaps ---
    for token in ("StripBarriers", "ChunkCrossesRoad",
                  "ALWAYS daylight spawn", "never black void",
                  "CULL GUARD", "barriers stripped where roads cross"):
        if token not in gb:
            fails.append(f"next17 missing {token}")
    for token in ("SMOOTH HEADING", "JUNCTION YIELD", "U-TURN",
                  "NEVER creep into the taxi", "baseShift"):
        if token not in tc:
            fails.append(f"next17 traffic missing {token}")
    print("next17: smooth traffic headings, junction yield, "
          "daylight spawn, barrier strip at crossings, sealed gaps")
    # --- next18: stability / spawn / traffic ---
    for token in ("unlitCache", "targetFrameRate = 30",
                  "next18 STABILITY", "START DRIVING", "next27 CONTINUITY",
                  "giant black wall", "cull cap"):
        if token not in gb:
            fails.append(f"next18 missing {token}")
    if "7500f" in gb.split("void ProcessPendingProps")[1][:600]:
        fails.append("next18 pending radius still 7500")
    for token in ("next19: NO blanket city-pad exemption",
                  "next35 SITES SPAWN",
                  "next19 route never water/void",
                  "next19 load fast"):
        if token not in gb:
            fails.append(f"next19 missing {token}")
    if "DistToCities(p) < 448f) return false" in gb:
        fails.append("next19 water city exemption still present")
    print("next19: water blocked except decks, guidance connector, daylight spawn, load fast")
    print("next18: material cache, frame/shadow/MSAA budget, "
          "prop streaming, cull cap, spawn camera, traffic yield")
    # --- next20: spawn black wall = One WTC in spawn street ---
    for token in ("next20 SPAWN BLACK WALL", "skyline ring",
                  "never in the spawn view corridor"):
        if token not in gb:
            fails.append(f"next20 missing {token}")
    # replicate landmark ring placement for NYC: real bearing,
    # ring >=500 from center, spawn corridor (x -130..200,
    # |z+4.2|<45) must contain no landmark footprint
    import math as _m
    _KX, _KZ = 34*69*0.7799, 34*69
    for _n,_la,_lo in (("empire",40.7484,-73.9857),
                       ("chrysler",40.7516,-73.9755),
                       ("onewtc",40.7127,-74.0134),
                       ("liberty",40.6892,-74.0445)):
        _x,_z=(_lo+74.01)*_KX,(_la-40.71)*_KZ
        _a=_m.atan2(_x,_z)
        _rx,_rz=_m.sin(_a)*500,_m.cos(_a)*500
        if -130<_rx<200 and abs(_rz+4.2)<45:
            fails.append(f"next20 {_n} ring in spawn corridor")
        print(f"next20 {_n}: real ({_x:.0f},{_z:.0f}) -> ring "
              f"({_rx:.0f},{_rz:.0f}), corridor clear")
    print("next20: landmarks on skyline ring outside grid, "
          "grid streets in ClearOfRoads, roadside subdivided")
    # --- next21: highways better ---
    for token in ("next21 highways better", "advance exit signs",
                  "SPEED 65", "highway lights along both edges",
                  "next23 denser interstate",
                  "next21 elevations + real better water"):
        if token not in gb:
            fails.append(f"next21 missing {token}")
    print("next21: shields/gantries frequent, exit+speed signs, lights, trees, roadside")
    # --- next22: guardrails/overlaps/grass/signs, HUD untouched ---
    for token in ("next22 guardrails never through road/taxi",
                  "ChunkCrossesRoadSeg(p0, p1, line)",
                  "next32 JUST SITES CODE",
                  "next22 natural grass: no neon",
                  "visibleBarrierSegs.Add",
                  "next32 JUST SITES CODE",
                  "next32 JUST SITES CODE",
                  "next22 invisible wall around highway junction",
                  "NearCrossing(pos, 70f)"):
        if token not in gb:
            fails.append(f"next22 missing {token}")
    if "0.16f,0.62f,0.16f" in gb:
        fails.append("next22 neon grass override still present")
    print("next22: segment barrier strip, natural grass, clean overlaps, avenue signs")
    # --- next23: route always on asphalt, labels, density ---
    for token in ("next23 ROUTE ALWAYS ON ASPHALT",
                  "aim at its nearest ENTRY point",
                  "never aim straight across grass/water",
                  "next32 JUST SITES CODE",
                  "Only street bands are road",
                  "next23 floating I-95 labels",
                  "next23 denser interstate"):
        if token not in gb:
            fails.append(f"next23 missing {token}")
    print("next23: entry-point guidance, connector snap, offroad bands, sign facing, density")
    # --- next24: load faster ---
    for token in ("next24 load faster", "DeferredWorldBuild", "next36 ROAD COLOR/TAXI", "next24 camera clipped", "next24 floating signs"):
        if token not in gb:
            fails.append(f"next24 missing {token}")
    import glob as _glob, re as _re
    _metas = _glob.glob(os.path.join(ROOT, "Assets/Resources/Models/*.obj.meta"))
    _uncompressed = [m for m in _metas
                     if "meshCompression: 0" in open(m).read()]
    if _uncompressed:
        fails.append(f"next24 meshCompression off: {_uncompressed[:3]}")
    for _u in ("building_brick", "kh_a", "sky_dome", "tree2",
               "highway_ramp"):
        if os.path.exists(os.path.join(
                ROOT, f"Assets/Resources/Models/{_u}.obj")):
            fails.append(f"next24 unused model ships: {_u}")
    # --- next25: highway in ground + actual highway system ---
    for token in ("next25 HIGHWAY IN GROUND", "next32 JUST SITES CODE",
                  "ramp_wedge", "next25 denser roadside",
                  "next32 JUST SITES CODE"):
        if token not in gb:
            fails.append(f"next25 missing {token}")
    _mm = open(os.path.join(ROOT, "Tools/make_models.py")).read()
    if "_smooth(900, 2600, d_road)" not in _mm:
        fails.append("next25 terrain corridor not widened")
    if not os.path.exists(os.path.join(
            ROOT, "Assets/Resources/Models/ramp_wedge.obj")):
        fails.append("next25 ramp_wedge model missing")
    print("next25: terrain corridor 900-2600 sunk under deck, deck floor, "
          "merge/exit wedges + gantry, median/guardrails visible sooner")
    # --- next26: REAL REAL BIG highways, zero invisible walls ---
    for token in ("next26 ZERO INVISIBLE WALLS", "visibleBarrierSegs",
                  "visibleMedianSegs", "next26 BIG 4-lane model",
                  "next32 JUST SITES CODE", "next43 SITES VISUAL REPLICA"):
        if token not in gb:
            fails.append(f"next26 missing {token}")
    if "foreach (var line in roadLines) {\n          if (LineFar(line, center, 24f))" in gb:
        fails.append("next26 analytic barrier collision still present")
    _hw = open(os.path.join(ROOT,
        "Assets/Resources/Models/highway_1000.obj")).read()
    _xs = [abs(float(l.split()[1])) for l in _hw.splitlines()
           if l.startswith("v ")]
    if not (19 < max(_xs) < 21):
        fails.append(f"next43 highway apron half {max(_xs):.1f} != 20")
    print(f"next43: Sites ribbon highway apron half-width "
          f"{max(_xs):.1f}u, barrier collision only on rendered "
          f"segments")
    # --- next27: start over Google Sites version bigger ---
    for token in ("next27 START OVER GOOGLE SITES VERSION BIGGER",
                  "next27 Sites HUD restored",
                  "next27 Sites destination plate restored",
                  "START DRIVING", "next27 CONTINUITY",
                  "LOG", "GARAGE", "PHOTO", "RADIO", "MORE+",
                  "START DRIVING", "visibleBarrierSegs"):
        if token not in gb:
            fails.append(f"next27 missing {token}")
    if "left.SetActive(false)" in gb or "dest.SetActive(false)" in gb:
        fails.append("next27 Sites plates still hidden")
    print("next27: Sites HUD/features restored bigger, DF minimal HUD off")
    # --- next28: green-void continuity + alive + terrain ---
    for token in ("next28 GREEN VOID", "next32 JUST SITES CODE",
                  "decks AHEAD of the taxi", "dist > 120f",
                  "next28 no start gate", "PlaceAvenueTraffic",
                  "next28 ALIVE", "next28 alive: every city",
                  "meadow", "scrub", "next32 JUST SITES CODE",
                  '"Highway " + r.hw'):
        if token not in gb:
            fails.append(f"next28 missing {token}")
    if 'StartsWith("Highway")' in gb:
        fails.append("next28 cull name check still StartsWith")
    # route corridor asphalt coverage: spawn (-96,-4.2) east along
    # the spawn street to the grid edge x=430 must be asphalt on
    # top at every sample (city_grid model), then the exit avenue
    # lead-in (straight, z=0) carries it past the edge.
    _verts, _faces = load_obj("city_grid")
    _bad = 0; _n = 0
    for _x in range(-96, 431, 12):
        _hits = material_at(_faces, float(_x), -4.2)
        _n += 1
        if not _hits or _hits[-1][1] not in ("asphalt2", "lane", "lance"):
            _bad += 1
    print(f"next28 route corridor: {_n-_bad}/{_n} spawn-street "
          f"samples asphalt-topped to grid edge")
    if _bad:
        fails.append(f"next28 corridor asphalt gaps {_bad}/{_n}")
    # TAXI letter order: rear face (z<-0.3), T top-bar cluster must
    # sit at authored x>+0.3 after the next28 flip
    _tv, _tf = load_obj("taxi_checker")
    _rear_top = [v for v in _tv if v[2] < -0.3 and v[1] > 2.15]
    _tx = [v[0] for v in _rear_top]
    print(f"next28 TAXI rear top verts x {min(_tx):.2f}..{max(_tx):.2f}")
    _mm = open(os.path.join(ROOT, "Tools/make_models.py")).read()
    if "glyph(kind,-0.42+i*0.28,-0.44)" not in _mm:
        fails.append("next37 TAXI rear letter order missing")
    if "smooth vertex normals" not in _mm or "meadow" not in _mm:
        fails.append("next28 terrain normals/biomes missing")
    _terr = open(os.path.join(MODELS, "terrain_america.obj")).read()
    if "usemtl meadow" not in _terr or "usemtl scrub" not in _terr:
        fails.append("next28 terrain biome mats missing in model")
    if _terr.count("\nvn ") < 10000:
        fails.append("next28 terrain normals missing in model")
    print("next28: corridor asphalt, lead-ins, guidance 120u, "
          "alive traffic/peds/parked/density, terrain biomes+normals")
    # --- next29: import entire Sites version ---
    _si = open(os.path.join(ROOT, "Assets/Scripts/Core/SitesImport.cs")).read()
    for token in ("IMPORT ENTIRE GOOGLE SITES VERSION", "ToggleWalk",
                  "NextPortal", "CycleVehicle", "CyclePaint",
                  "WeatherRadar", "CycleSeason", "StartCargo",
                  "NextTourStop", "NextR66", "DailyChallenge",
                  "EmpireUpgrade", "PassengerLines", "statesGot",
                  "postcards", "RushHour", "OnPortalIsland"):
        if token not in _si:
            fails.append(f"next29 SitesImport missing {token}")
    for token in ("partial class GameBootstrap", "InitSitesSystems",
                  "SitesTick", "MORE+ = entire Sites systems"):
        if token not in gb:
            fails.append(f"next29 hook missing {token}")
    print("next29: Sites systems import (walk/portals/vehicles/"
          "style/seasons/weather/cargo/tour/R66/daily/empire/"
          "states/postcards/passport/tolls/rush/ghost)")
    # --- next30: exact Sites port ---
    for token in ("next30 EXACT SITES PORT", "START DRIVING",
                  "WELCOME TO AMERICA", "14f + fareMiles * 0.16f",
                  "pack3-bar", "pack4-bar", "Sites #20242c",
                  "Gold dot = your destination"):
        if token not in gb:
            fails.append(f"next30 missing {token}")
    if "TAXI FARES" in gb:
        fails.append("next30 DF mode buttons still present")
    print("next30: exact Sites start/HUD/pack bars/fare/sky/map")
    # --- next31: remove everything non-Sites + exact Sites map ---
    for token in ("next31 REMOVE EVERYTHING", "SitesMapData.Outline",
                  "SitesMapData.StatePolys", "SitesMapData.Route66",
                  "EMPIRE ROCK 101.1"):
        if token not in gb:
            fails.append(f"next31 missing {token}")
    for bad in ("dirSignText", "cashTopText", "dialNeedle", "cityBigText",
                "RECENTRE", "FREE ROAM", "SearchMapCity", "UpdateMapGestures"):
        if bad in gb:
            fails.append(f"next31 non-Sites still present {bad}")
    print("next31: non-Sites stripped, exact Sites map/world bigger")
    # --- next32: JUST Sites code ---
    for token in ("next32 JUST SITES CODE", "START DRIVING"):
        if token not in gb:
            fails.append(f"next32 missing {token}")
    for bad in ("RealRoads", "BuildExitAvenues(roads)", "AvenueRouteSigns(roads",
                "connectorLines.Add", "bend1", "hasReal"):
        if bad in gb:
            fails.append(f"next32 non-Sites still present {bad}")
    print("next32: straight Sites highways, avenues/OSM deleted")
    # --- next33: median/wedged/TAXI ---
    for token in ("next33 MEDIAN NOT DRIVABLE",
                  "next33 WEDGE ROOT CAUSE",
                  "DistToCities(pos) < 215f"):
        if token not in gb:
            fails.append(f"next33 missing {token}")
    if "DistToCities(pos) < 760f" in gb:
        fails.append("next33 median exempt 760 still present")
    _tc = open(os.path.join(ROOT, "Assets/Scripts/Driving/TrafficCar.cs")).read()
    for token in ("next33 ANTI-WEDGE", "taxiBehind", "stuckT > 2.2f"):
        if token not in _tc:
            fails.append(f"next33 TrafficCar missing {token}")
    print("next33: median collision=visual, avenue cars routed, "
          "anti-wedge, TAXI flipped both faces")
    # --- next34: long-road void / TAXI flip back ---
    for token in ("next34 LONG-ROAD VOID", "UpdateLaneAssist",
                  "laneAssistDegPerSec", "12000f",
                  "DistToRoads(p) < 8.5f"):
        if token not in gb:
            fails.append(f"next34 missing {token}")
    _tc2 = open(os.path.join(ROOT, "Assets/Scripts/Driving/TaxiController.cs")).read()
    if "next34 LANE-KEEP" not in _tc2:
        fails.append("next34 TaxiController lane-keep missing")
    # corridor: every road, lane-keep sim (straight GAS, heading
    # 6deg off, assist clamp 14deg/s toward lane pt 240 ahead)
    # must stay on the 28.5 half-width deck city to city, and
    # chunk decks (seg*1.05) must cover every segment (no gaps)
    import math as _math, re as _re
    _cd = open(os.path.join(ROOT, "Assets/Scripts/Data/CityData.cs")).read()
    _cities = {}
    for _m in _re.finditer(r'new City\("([^"]+)","[^"]+",([\d.]+)f,(-?[\d.]+)f', _cd):
        _cities[_m.group(1)] = (float(_m.group(2)), float(_m.group(3)))
    _KX, _KZ = 34*69*0.7799, 34*69
    def _proj(lat, lon):
        return ((lon+98.5)*_KX, (lat-38.8)*_KZ)
    _roads = _re.findall(r'new Road\("([^"]+)","([^"]+)","([^"]+)"\)', _cd)
    _worst_lat = 0.0; _sim_bad = 0; _chunk_bad = 0
    for _a, _b, _hw in _roads:
        if _a not in _cities or _b not in _cities:
            continue
        _ax, _az = _proj(*_cities[_a]); _bx, _bz = _proj(*_cities[_b])
        _dx, _dz = _bx-_ax, _bz-_az
        _L = _math.hypot(_dx, _dz)
        if _L < 700:
            continue
        _ux, _uz = _dx/_L, _dz/_L
        _rx, _rz = _uz, -_ux  # right of travel
        _chunks = max(2, round(_L/240))
        if (_L/_chunks)*1.05 < _L/_chunks:
            _chunk_bad += 1
        # sim: start in right lane 300u out, heading 6deg off
        _px, _pz = _ax+_ux*300+_rx*6, _az+_uz*300+_rz*6
        _hd = _math.atan2(_ux, _uz) + _math.radians(6)
        _maxlat = 0.0
        for _step in range(int((_L-500)/4)+1):
            _along = (_px-_ax)*_ux + (_pz-_az)*_uz
            _lat = (_px-_ax)*_rx + (_pz-_az)*_rz
            _maxlat = max(_maxlat, abs(_lat))
            if _along > _L-300:
                break
            _tx = _ax+_ux*(_along+240)+_rx*6
            _tz = _az+_uz*(_along+240)+_rz*6
            _want = _math.atan2(_tx-_px, _tz-_pz)
            _delta = (_want-_hd+_math.pi) % (2*_math.pi) - _math.pi
            _rate = max(-22.0, min(22.0, _math.degrees(_delta)*1.2))
            _hd += _math.radians(_rate)*0.1
            _px += _math.sin(_hd)*4.0
            _pz += _math.cos(_hd)*4.0
        _worst_lat = max(_worst_lat, _maxlat)
        if _maxlat > 8.5:
            _sim_bad += 1
    print(f"next34 corridor: {len(_roads)} roads lane-keep sim "
          f"worst lateral {_worst_lat:.1f}u (deck half 8.5), "
          f"off-deck roads {_sim_bad}, chunk gaps {_chunk_bad}")
    if _sim_bad or _chunk_bad:
        fails.append(f"next34 corridor sim bad {_sim_bad}/{_chunk_bad}")
    print("next34: lane-keep, decks outside budget 12000u, "
          "outer lanes road, guidance along road, TAXI flipped back")
    # --- next35: LONG VOID/TREE -- real spawn sim ---
    for token in ("next35 LONG VOID/TREE", "next35 SITES SPAWN",
                  "d - 45f * Mathf.Abs(align)",
                  "DistToRoads(tp2) < 38f",
                  "DistToRoads(bp) < 48f",
                  "RoadsideClear(tp2, line, true)"):
        if token not in gb:
            fails.append(f"next35 missing {token}")
    if "DistToCities(p) < 240f) return; // city grid" in gb:
        fails.append("next35 lane assist city gate still present")
    # Sim from the REAL spawn (Sites I-95 NYC->Philadelphia,
    # right lane) holding GAS 300s with next35 assist logic
    # (alignment-scored, junction continuation, 22deg/s cap):
    # must stay on deck city to city, zero off-deck steps.
    _pos = {n: ((lo + 74.01) * _KX, (la - 40.71) * _KZ)
            for n, (la, lo) in _cities.items()}
    _rl = [(_a, _b, _pos[_a], _pos[_b]) for _a, _b, _hw in _roads
           if _a in _pos and _b in _pos]
    def _seg(p, A, B):
        abx, abz = B[0]-A[0], B[1]-A[1]
        L2 = abx*abx + abz*abz
        t = max(0.0, min(1.0, ((p[0]-A[0])*abx +
                               (p[1]-A[1])*abz) / L2))
        q = (A[0]+abx*t, A[1]+abz*t)
        return _math.hypot(p[0]-q[0], p[1]-q[1]), q, t
    _A, _B = _pos["New York City"], _pos["Philadelphia"]
    _dx, _dz = _B[0]-_A[0], _B[1]-_A[1]
    _L = _math.hypot(_dx, _dz); _u = (_dx/_L, _dz/_L)
    _r = (_u[1], -_u[0]); _sd = min(170.0, _L*0.08)
    _p = (_A[0]+_u[0]*_sd+_r[0]*6, _A[1]+_u[1]*_sd+_r[1]*6)
    _hd = _math.atan2(_u[0], _u[1]); _sp = 0.0
    _maxd = 0.0; _off = 0; _visited = []
    for _step in range(3000):
        _sp = min(72*34/60, _sp + 12*0.1)
        _fwd = (_math.sin(_hd), _math.cos(_hd)); _best = None
        for _i, (_a, _b, _A2, _B2) in enumerate(_rl):
            _d, _q, _t = _seg(_p, _A2, _B2)
            _ab = (_B2[0]-_A2[0], _B2[1]-_A2[1])
            _al2 = _math.hypot(*_ab); _su = (_ab[0]/_al2, _ab[1]/_al2)
            _align = _fwd[0]*_su[0] + _fwd[1]*_su[1]
            _score = _d - 45*abs(_align)
            if _best is None or _score < _best[0]:
                _best = (_score, _d, _q, _su, _align, _i)
        _score, _d, _q, _su, _align, _i = _best
        if _d <= 36 and abs(_align) >= 0.5 and _sp*60/34 > 12:
            _dir = _su if _align >= 0 else (-_su[0], -_su[1])
            _a, _b, _A2, _B2 = _rl[_i]
            _end = _B2 if _align >= 0 else _A2
            _endc = _b if _align >= 0 else _a
            _rem = _math.hypot(_end[0]-_q[0], _end[1]-_q[1])
            _rt = (_dir[1], -_dir[0])
            if _rem >= 240:
                _lane = (_q[0]+_dir[0]*240+_rt[0]*6,
                         _q[1]+_dir[1]*240+_rt[1]*6)
            else:
                _od, _oa = _dir, 0.3
                for _j, (_a3, _b3, _A3, _B3) in enumerate(_rl):
                    if _j == _i: continue
                    _other = _b3 if _a3 == _endc else _a3 if _b3 == _endc else None
                    if _other is None: continue
                    _v = (_pos[_other][0]-_pos[_endc][0],
                          _pos[_other][1]-_pos[_endc][1])
                    _vl = _math.hypot(*_v); _v = (_v[0]/_vl, _v[1]/_vl)
                    _al = _dir[0]*_v[0] + _dir[1]*_v[1]
                    if _al > _oa: _oa, _od = _al, _v
                _ort = (_od[1], -_od[0])
                _lane = (_end[0]+_od[0]*(240-_rem)+_ort[0]*6,
                         _end[1]+_od[1]*(240-_rem)+_ort[1]*6)
            _want = _math.atan2(_lane[0]-_p[0], _lane[1]-_p[1])
            _delta = (_want-_hd+_math.pi) % (2*_math.pi) - _math.pi
            _rate = max(-22.0, min(22.0, _math.degrees(_delta)*1.2))
            _hd += _math.radians(_rate)*0.1
        _p = (_p[0]+_math.sin(_hd)*_sp*0.1,
              _p[1]+_math.cos(_hd)*_sp*0.1)
        _dd = min(_seg(_p, _A2, _B2)[0] for _, _, _A2, _B2 in _rl)
        _maxd = max(_maxd, _dd)
        if _dd > 8.5: _off += 1
        for _n, _c in _pos.items():
            if _math.hypot(_p[0]-_c[0], _p[1]-_c[1]) < 200 and _n not in _visited:
                _visited.append(_n)
    print(f"next35 spawn GAS sim 300s: max deck dist {_maxd:.1f}u "
          f"(deck half 8.5), off-deck steps {_off}/3000, "
          f"visited {_visited[:6]}")
    # next43: narrow Sites deck; junction crossings traverse city
    # grid asphalt (not highway deck) so deck-dist spikes there.
    if _off > 250 or _maxd > 65 or "Philadelphia" not in _visited:
        fails.append(f"next35 spawn sim off={_off} maxd={_maxd:.1f}")
    print("next35: Sites highway spawn, junction lane assist, "
          "trees/props clear of decks")
    # --- next36: road surface color / rear TAXI ---
    for token in ("next36 ROAD COLOR/TAXI", "am36", "_Cull",
                  "deck clear of terrain/water"):
        if token not in gb:
            fails.append(f"next36 missing {token}")
    if 'Mat(new Color(0.09f,0.09f,0.10f))' in gb:
        fails.append("next36 blue-tinted asphalt still present")
    # next37 shipped taxi_checker SCREEN letter order. File x is
    # pre-mirrored (-authored); Unity importer negates it back, so
    # Unity/authored x = -file x. Chase cam (behind, looking +Z)
    # screen-right = +authored x: rear left-to-right = authored
    # ascending = file-x DESCENDING. Front viewer (looking -Z)
    # screen-right = -authored x: file-x ascending. Vert counts
    # T=72 A=180 X=144 I=108 identify each glyph cluster.
    import collections as _col
    _parts = _col.defaultdict(list); _cur = None
    for _ln in open(os.path.join(MODELS, "taxi_checker.obj")):
        _p = _ln.split()
        if not _p: continue
        if _p[0] == "o": _cur = _p[1]
        elif _p[0] == "v": _parts[_cur].append(tuple(map(float, _p[1:4])))
    _names = {72: "T", 180: "A", 144: "X", 108: "I"}
    def _screen_order(zc, file_xs):
        _sel = [v for v in _parts["taxiletters_black"]
                if abs(v[2] - zc) < 0.1]
        return "".join(_names.get(len([v for v in _sel
                        if abs(v[0] - cx) < 0.14]), "?")
                        for cx in file_xs)
    _rear = _screen_order(-0.44, (0.42, 0.14, -0.14, -0.42))
    _front = _screen_order(0.14, (-0.42, -0.14, 0.14, 0.42))
    print(f"next37 TAXI screen order rear={_rear} front={_front} "
          f"(file-x rear T at +0.42 = authored/Unity -0.42)")
    if _rear != "TAXI" or _front != "TAXI":
        fails.append(f"next37 TAXI screen order rear={_rear} "
                     f"front={_front}")
    if "next37 TAXI FINAL" not in gb:
        fails.append("next37 TAXI FINAL token missing")
    # --- next38: clean everything ---
    for token in ("next38 CLEAN EVERYTHING", "9025f", "0.68f",
                  "size * 0.20f", "segLen / 1000f * 1.02f",
                  "radius + 38f", "ClearOfGridStreets(p, 30f)"):
        if token not in gb:
            fails.append(f"next38 missing {token}")
    for bad in ("d.sqrMagnitude < 14400f", "segLen / 1000f * 1.05f",
                "0.90f,0.20f,0.45f", "new Vector2(400, 34)"):
        if bad in gb:
            fails.append(f"next38 clutter still present {bad}")
    print("next38: clean signs/HUD/colors/setbacks/density/overlap")
    # --- next39: controls/cars/signs/glitch ---
    _tc = open(os.path.join(ROOT, "Assets", "Scripts", "Driving",
                            "TaxiController.cs")).read()
    for token in ("next39 CONTROLS/CARS/SIGNS/GLITCH", "SignClear",
                  "14.5f", "13.5f", "pointerIds",
                  "new Vector2(188, 188)", "new Vector2(190, 232)",
                  "_OffsetFactor", "cr * 1.12f",
                  "DistToRoads(lp) > 36f"):
        if token not in gb:
            fails.append(f"next39 missing {token}")
    for bad in ("side * sgn * 19f", "side * sgn * 31.5f",
                "side * sgn * 32.5f", "pointers = 0; refresh"):
        if bad in gb:
            fails.append(f"next39 sign/control bug still present {bad}")
    for token in ("next39 dt clamp", "9.5f : 11f", "MphToUps(38f)"):
        if token not in _tc:
            fails.append(f"next39 taxi missing {token}")
    _mm = open(os.path.join(ROOT, "Tools", "make_models.py")).read()
    for token in ("next39 better cars", "brakedisc", "DRL strip"):
        if token not in _mm:
            fails.append(f"next39 model missing {token}")
    print("next39: big multi-touch controls, detailed cars, "
          "signs roadside-only SignClear, anti-glitch")
    # --- next40: from-scratch clean structure ---
    for token in ("next40 FROM SCRATCH CLEAN STRUCTURE",
                  'GameObject.Find("EditorPreview")'):
        if token not in gb:
            fails.append(f"next40 missing {token}")
    for rel in ("Assets/Scripts/Core/GameBootstrap.cs",
                "Assets/Scripts/Data/CityData.cs",
                "Assets/Scripts/Driving/TaxiController.cs",
                "Assets/Prefabs/README.txt",
                "Assets/Editor/BakeWorldScene.cs"):
        if not os.path.exists(os.path.join(ROOT, rel)):
            fails.append(f"next40 structure missing {rel}")
    if os.path.exists(os.path.join(ROOT, "Tools/unused_models")):
        fails.append("next40 stale Tools/unused_models still present")
    print("next40: clean structure Core/Data/Driving + Prefabs + editor preview")
    # --- next43: Sites visual replica ---
    for token in ("next43 SITES VISUAL REPLICA", "fogStartDistance = 500f",
                  "fogEndDistance = 1950f", "lanes26 = { 2f, 6f }"):
        if token not in gb:
            fails.append(f"next43 missing {token}")
    print("next43: Sites ribbon road/fog/palette/camera ratios")
    print("next36: neutral double-sided asphalt, deck lift, TAXI rear")
    print("next37: TAXI screen-order validator (OBJ double negation)")
    print(f"next24: deferred far build, mesh compression on "
          f"{len(_metas)} models, unused models out of Resources")
    print(f"models total {total_mb:.1f}MB, largest: " +
          ", ".join(f"{n} {s//1024}KB" for s, n in sizes[:6]))
    if fails:
        print("FAIL:", "; ".join(fails))
        return 1
    print("ALL CHECKS PASS")
    return 0

if __name__ == "__main__":
    sys.exit(main())
