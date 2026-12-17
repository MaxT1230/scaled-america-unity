#!/usr/bin/env python3
"""Bake REAL city layouts from OpenStreetMap into model assets.

Max (2026-12-16): "Make it look like the actual cities and make the
roads connect and make everything realistic" + "Make the road and
highway layouts how it is in real life" + "the buildings shouldn't
go on the road".

For 12 major cities this fetches real OSM data (Overpass, cached):
  * street geometry by class (primary/secondary/tertiary/trunk/
    motorway + links = real interchange ramp shapes), lanes and
    oneway tags, bridge/tunnel tags
  * building footprints with height / building:levels tags
  * parks + water polygons, motorway_junction exit nodes
and bakes each downtown into ONE model asset
(Assets/Resources/Models/city_<slug>.obj) plus
Assets/Scripts/RealCities.cs (building solids for collision,
street segments for on-road checks + placement validation,
traffic routes along real named streets, beacon/spawn points,
exit-sign positions).

Scale honesty: the game world is 34 units = 1 mile and the taxi is
5.6 units long, so a true-scale street would be thinner than the
car. Each downtown is therefore locally exaggerated by factor F
(~4.0-4.6x) around its real center, keeping real orientation,
grid angles, block topology, avenue order, park/water shapes and
relative building heights. Street widths come from real lane
counts with a playable minimum. Buildings are inflated to a
playable minimum footprint, then SHRUNK or SKIPPED if any part
would touch a street ribbon (+setback) -- validated in code here,
counts printed. No runtime network use; data is baked in.
(c) OpenStreetMap contributors, ODbL.
"""
import hashlib, json, math, os, re, sys, time
import urllib.parse, urllib.request

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
OUT = os.path.join(ROOT, "Assets", "Resources", "Models")
TEX = os.path.join(ROOT, "Assets", "Resources", "Textures")
_hid = os.path.join(ROOT, "..", "..", "hidden_files", "osm_cities")
CACHE = _hid if os.path.isdir(os.path.join(ROOT, "..", "..", "hidden_files")) \
    else os.path.join(os.path.dirname(os.path.abspath(__file__)), "osm_cache")
U_PER_M = 34.0 / 1609.34  # game units per real meter at map scale

# slug, CityData name, center (lat,lon), bbox (s,w,n,e), exaggeration F,
# building cap, landmark exclusions [(lat,lon,radius_units)], beacon (lat,lon)
CITIES = [
 ("nyc", "New York City", (40.7580, -73.9855),
  (40.698, -74.025, 40.805, -73.945), 5.4, 1250,
  [(40.7484, -73.9857, 30), (40.7516, -73.9755, 26), (40.7127, -74.0134, 34)],
  (40.7577, -73.9787)),
 ("chicago", "Chicago", (41.8781, -87.6298),
  (41.845, -87.675, 41.915, -87.585), 5.2, 760,
  [(41.8789, -87.6359, 32)], (41.8796, -87.6240)),
 ("losangeles", "Los Angeles", (34.0522, -118.2437),
  (34.015, -118.295, 34.085, -118.195), 5.2, 760,
  [(34.0537, -118.2423, 26), (34.0517, -118.2550, 26)], (34.0544, -118.2439)),
 ("sanfrancisco", "San Francisco", (37.7749, -122.4194),
  (37.735, -122.465, 37.815, -122.385), 5.2, 760,
  [(37.7952, -122.4028, 26)], (37.7849, -122.4094)),
 ("seattle", "Seattle", (47.6062, -122.3321),
  (47.575, -122.375, 47.640, -122.290), 5.2, 760,
  [(47.6205, -122.3493, 30)], (47.6097, -122.3331)),
 ("miami", "Miami", (25.7617, -80.1918),
  (25.725, -80.235, 25.800, -80.145), 5.2, 760,
  [(25.7753, -80.1860, 26)], (25.7743, -80.1937)),
 ("lasvegas", "Las Vegas", (36.1400, -115.1600),
  (36.085, -115.195, 36.190, -115.115), 4.0, 700,
  [(36.1475, -115.1565, 30)], (36.1147, -115.1728)),
 ("washington", "Washington", (38.8977, -77.0365),
  (38.860, -77.085, 38.935, -76.990), 5.2, 760,
  [(38.8895, -77.0353, 30), (38.8899, -77.0091, 40),
   (38.8977, -77.0365, 34)], (38.8977, -77.0365)),
 ("boston", "Boston", (42.3601, -71.0589),
  (42.325, -71.105, 42.390, -71.015), 5.2, 760,
  [(42.3467, -71.0972, 26)], (42.3601, -71.0589)),
 ("atlanta", "Atlanta", (33.7490, -84.3880),
  (33.715, -84.435, 33.790, -84.345), 5.2, 760,
  [(33.7589, -84.3878, 28)], (33.7490, -84.3880)),
 ("dallas", "Dallas", (32.7767, -96.7970),
  (32.740, -96.845, 32.815, -96.750), 5.2, 760,
  [(32.7763, -96.8088, 30)], (32.7767, -96.7970)),
 ("denver", "Denver", (39.7392, -104.9903),
  (39.705, -105.035, 39.780, -104.945), 5.2, 760,
  [], (39.7392, -104.9903)),
]

# widths playable but narrow enough that real blocks (Manhattan
# cross-streets ~7.8u apart at F=4.6) still contain buildings
STREET_W = {"motorway": 20, "trunk": 14, "primary": 9, "secondary": 7.5,
            "tertiary": 6, "motorway_link": 7.5, "trunk_link": 7.5,
            "primary_link": 7, "secondary_link": 7, "tertiary_link": 6}

def _overpass(slug, label, q, attempts=8):
    endpoints = ["https://overpass-api.de/api/interpreter",
                 "https://overpass.private.coffee/api/interpreter",
                 "https://overpass.kumi.systems/api/interpreter"]
    last = None
    for attempt in range(attempts):
        ep = endpoints[attempt % len(endpoints)]
        try:
            req = urllib.request.Request(
                ep, data=urllib.parse.urlencode({"data": q}).encode(),
                headers={"User-Agent":
                         "ScaledAmericaCities/1.0 (personal game; polite sequential, cached)"})
            t = time.time()
            raw = urllib.request.urlopen(req, timeout=100).read()
            d = json.loads(raw)
            print(f"{slug} {label}: {len(d['elements'])} elements via "
                  f"{ep.split('/')[2]} in {time.time()-t:.0f}s", flush=True)
            return d["elements"]
        except Exception as ex:
            last = ex
            print(f"{slug} {label} attempt {attempt+1} "
                  f"({ep.split('/')[2]}): {ex}", flush=True)
            time.sleep(min(45, 8 * (attempt + 1)))
    print(f"{slug} {label}: FAILED after {attempts} attempts: {last}",
          flush=True)
    return None

CACHED_ONLY = "--cached-only" in sys.argv
def fetch(spec):
    slug, name, ctr, bbox, F, cap, excl, beacon = spec
    os.makedirs(CACHE, exist_ok=True)
    path = os.path.join(CACHE, slug + ".json")
    s, w, n, e = bbox
    queries = [
      ("streets", True, f"""[out:json][timeout:90];
way["highway"~"^(motorway|trunk|primary|secondary|tertiary|motorway_link|trunk_link|primary_link|secondary_link|tertiary_link)$"]({s},{w},{n},{e});
out geom;"""),
      ("parks_water", False, f"""[out:json][timeout:90];
(way["leisure"="park"]({s},{w},{n},{e});
 way["natural"="water"]({s},{w},{n},{e});
 way["landuse"~"^(grass|forest|recreation_ground)$"]({s},{w},{n},{e});
 relation["leisure"="park"]({s},{w},{n},{e});
 relation["natural"="water"]({s},{w},{n},{e});
 node["highway"="motorway_junction"]({s},{w},{n},{e}););
out geom;"""),
      ("buildings_h", False, f"""[out:json][timeout:90];
way["building"]["height"]({s},{w},{n},{e});
out geom;"""),
      ("buildings_l", False, f"""[out:json][timeout:90];
way["building"]["building:levels"~"^([6-9]|[1-9][0-9]+)$"]({s},{w},{n},{e});
out geom;"""),
    ]
    elements, incomplete = [], []
    had_cache = False
    if os.path.exists(path) and os.path.getsize(path) > 10000:
        had_cache = True
        cached = json.load(open(path))
        elements = cached.get("elements", [])
        incomplete = cached.get("_incomplete", [])
        # caches from before relation support: refetch parks/water once
        if not any(el.get("type") == "relation" for el in elements) \
           and "parks_water" not in incomplete:
            incomplete = incomplete + ["parks_water"]
        if not incomplete or CACHED_ONLY:
            print(f"{slug}: cache hit" +
                  (f" (incomplete {incomplete}, deferred)" if incomplete else ""))
            return cached
        print(f"{slug}: cache hit, retrying incomplete {incomplete}")
    if CACHED_ONLY and not elements:
        raise RuntimeError(f"no cache for {slug} (deferred)")
    seen = {(el.get("type"), el.get("id")) for el in elements}
    still = []
    for label, required, q in queries:
        if had_cache and label not in incomplete:
            continue
        got = _overpass(slug, label, q, attempts=8 if required else 4)
        if got is None:
            if required and not elements:
                raise RuntimeError(f"Overpass streets failed for {slug}")
            still.append(label)
            continue
        for el in got:
            key = (el.get("type"), el.get("id"))
            if key not in seen:
                seen.add(key)
                elements.append(el)
        time.sleep(3)
    d = {"elements": elements, "_incomplete": still}
    open(path, "w").write(json.dumps(d))
    if still:
        print(f"{slug}: cached with incomplete {still} "
              f"({len(elements)} elements)", flush=True)
    return d

# ------------------------------------------------------------ geometry
def proj_factory(spec):
    slug, name, (clat, clon), bbox, F, cap, excl, beacon = spec
    kx = 111320.0 * math.cos(math.radians(clat)) * U_PER_M * F
    kz = 110540.0 * U_PER_M * F
    return lambda lat, lon: ((lon - clon) * kx, (lat - clat) * kz)

def simplify(pts, min_step):
    if len(pts) < 3:
        return pts
    out = [pts[0]]
    for p in pts[1:-1]:
        if math.hypot(p[0] - out[-1][0], p[1] - out[-1][1]) >= min_step:
            out.append(p)
    out.append(pts[-1])
    return out

def seg_dist(px, pz, ax, az, bx, bz):
    dx, dz = bx - ax, bz - az
    L = dx * dx + dz * dz
    t = 0 if L == 0 else max(0.0, min(1.0, ((px - ax) * dx + (pz - az) * dz) / L))
    return math.hypot(px - (ax + dx * t), pz - (az + dz * t))

def poly_seg_dist(poly, a, b):
    """min distance between polygon boundary and segment a-b"""
    best = 1e9
    n = len(poly)
    for i in range(n):
        p, q = poly[i], poly[(i + 1) % n]
        # segment-segment distance via endpoint sampling (exact enough
        # with both directions of point-seg)
        for px, pz in (p, q):
            best = min(best, seg_dist(px, pz, a[0], a[1], b[0], b[1]))
        for px, pz in (a, b):
            best = min(best, seg_dist(px, pz, p[0], p[1], q[0], q[1]))
        if best == 0:
            break
    return best

def in_poly(x, z, poly):
    inside = False
    n = len(poly)
    for i in range(n):
        x1, z1 = poly[i]; x2, z2 = poly[(i + 1) % n]
        if (z1 > z) != (z2 > z):
            if x < (x2 - x1) * (z - z1) / (z2 - z1) + x1:
                inside = not inside
    return inside

def triangulate(poly):
    """Ear-clipping triangulation for concave polygons (Hudson /
    East River / Central Park). The old centroid fan spilled
    triangles over land and left water missing (Max: add water
    where it is in real life). Returns list of index triples."""
    pts = list(poly)
    if len(pts) > 1 and pts[0] == pts[-1]:
        pts = pts[:-1]
    n = len(pts)
    if n < 3:
        return []
    area = sum(pts[i][0]*pts[(i+1)%n][1] - pts[(i+1)%n][0]*pts[i][1]
               for i in range(n))
    idx = list(range(n))
    if area < 0:
        idx.reverse()
    def cross(a, b, c):
        return ((b[0]-a[0])*(c[1]-a[1]) - (b[1]-a[1])*(c[0]-a[0]))
    def in_tri(p, a, b, c):
        return (cross(a,b,p) >= -1e-9 and cross(b,c,p) >= -1e-9
                and cross(c,a,p) >= -1e-9)
    out = []
    guard = 0
    while len(idx) > 3 and guard < n*n*4:
        guard += 1
        ear = False
        for k in range(len(idx)):
            i0, i1, i2 = idx[k-1], idx[k], idx[(k+1) % len(idx)]
            a, b, c = pts[i0], pts[i1], pts[i2]
            if cross(a, b, c) <= 1e-9:
                continue
            if any(in_tri(pts[j], a, b, c) for j in idx
                   if j not in (i0, i1, i2)):
                continue
            out.append((a, b, c))
            del idx[k]
            ear = True
            break
        if not ear:
            break
    if len(idx) == 3:
        out.append(tuple(pts[j] for j in idx))
    return out

def stitch_rings(segs):
    """Join OSM relation member ways into closed rings by matching
    endpoints (river multipolygons arrive as open segments)."""
    segs = [list(sg) for sg in segs if len(sg) >= 2]
    rings = []
    while segs:
        ring = segs.pop(0)
        changed = True
        while changed and ring[0] != ring[-1]:
            changed = False
            for i, sg in enumerate(segs):
                if sg[0] == ring[-1]:
                    ring += sg[1:]
                elif sg[-1] == ring[-1]:
                    ring += list(reversed(sg))[1:]
                elif sg[-1] == ring[0]:
                    ring = sg[:-1] + ring
                elif sg[0] == ring[0]:
                    ring = list(reversed(sg))[:-1] + ring
                else:
                    continue
                segs.pop(i)
                changed = True
                break
        if len(ring) >= 4:
            rings.append(ring)
    return rings

class Mesh:
    def __init__(self):
        self.groups = {}  # mat -> [(a,b,c,ua,ub,uc)]
    def tri(self, mat, a, b, c, uvs=None):
        # Flat ground/water/park tris MUST face up. OSM ring order
        # made water+parks+urbanground wind downward, so Unity
        # backface-culled them: Max saw NO water (2026-12-16).
        if abs(a[1]-b[1]) < 1e-6 and abs(b[1]-c[1]) < 1e-6:
            cross_y = (b[2]-a[2])*(c[0]-a[0]) - (b[0]-a[0])*(c[2]-a[2])
            if cross_y < 0:
                b, c = c, b
                if uvs: uvs = (uvs[0], uvs[2], uvs[1])
        if uvs is None:
            uvs = ((a[0] / 14, a[2] / 14), (b[0] / 14, b[2] / 14),
                   (c[0] / 14, c[2] / 14))
        self.groups.setdefault(mat, []).append((a, b, c) + tuple(uvs))
    def quad(self, mat, a, b, c, d, uvs=None):
        if uvs:
            self.tri(mat, a, b, c, uvs[:3])
            self.tri(mat, a, c, d, (uvs[0], uvs[2], uvs[3]))
        else:
            self.tri(mat, a, b, c); self.tri(mat, a, c, d)
    def tris(self):
        return sum(len(v) for v in self.groups.values())
    def write(self, name, note):
        os.makedirs(OUT, exist_ok=True)
        obj = [f"# {name}: {note}", f"mtllib {name}.mtl"]
        order = sorted(self.groups, key=lambda m: (m != "asphalt", m))
        vmap = {}
        vlines = []
        def vid(vtx, n, uv):
            key = (round(-vtx[0], 1), round(vtx[1], 1), round(vtx[2], 1),
                   round(n[0], 2), round(n[1], 2), round(n[2], 2),
                   round(uv[0], 2), round(uv[1], 2))
            i = vmap.get(key)
            if i is None:
                i = len(vmap) + 1
                vmap[key] = i
                vlines.append(f"v {key[0]:.1f} {key[1]:.1f} {key[2]:.1f}")
                vlines.append(f"vn {key[3]:.2f} {key[4]:.2f} {key[5]:.2f}")
                vlines.append(f"vt {key[6]:.2f} {key[7]:.2f}")
            return i
        face_lines = []
        for mat in order:
            face_lines.append(f"o part_{mat}")
            face_lines.append(f"usemtl {mat}")
            for a, b, c, ua, ub, uc in self.groups[mat]:
                ux, uy, uz = b[0]-a[0], b[1]-a[1], b[2]-a[2]
                vx, vy, vz = c[0]-a[0], c[1]-a[1], c[2]-a[2]
                nx, ny, nz = uy*vz-uz*vy, uz*vx-ux*vz, ux*vy-uy*vx
                ln = math.sqrt(nx*nx+ny*ny+nz*nz) or 1.0
                n = (-nx/ln, ny/ln, nz/ln)  # pre-mirrored X
                ia = vid(a, n, ua); ic = vid(c, n, uc); ib = vid(b, n, ub)
                face_lines.append(f"f {ia}/{ia}/{ia} {ic}/{ic}/{ic} {ib}/{ib}/{ib}")
        obj += vlines + face_lines
        cols = {"asphalt": (.13,.13,.15), "asphalt2": (.20,.20,.22),
                "sidewalk": (.66,.66,.68), "lane": (.96,.96,.94),
                "lance": (.98,.80,.18), "median": (.30,.52,.28),
                "concrete": (.62,.62,.64), "water": (.06,.42,.82),
                "forest": (.20,.48,.26), "farm1": (.46,.64,.30),
                "glass": (.08,.16,.26), "storeglass": (.38,.56,.68),
                "roof": (.30,.30,.34),
                "brick": (.62,.34,.26), "trim": (.88,.86,.80),
                "steel": (.55,.58,.62), "guardrail": (.68,.70,.74),
                "trunk": (.40,.28,.18), "leaves": (.16,.42,.20),
                "leaves2": (.28,.55,.24), "lamp": (1,.90,.55),
                "black": (.07,.07,.08), "taillight": (.90,.12,.12),
                "gold": (1,.75,.20), "beacon": (.35,.85,.45),
                "facade_a": (.85,.80,.72), "facade_b": (.72,.66,.60),
                "facade_c": (.62,.68,.78), "facade_d": (.80,.70,.62),
                "facade_e": (.66,.58,.50), "facade_f": (.76,.74,.70),
                "teal": (.10,.55,.55), "red": (.78,.16,.14),
                "urbanground": (.23,.24,.27), "plaza": (.40,.40,.42),
                "bikelane": (.10,.48,.30), "orange": (.85,.42,.12)}
        mtl = [f"# materials for {name}"]
        for mat in order:
            r, g, b = cols.get(mat, (.7, .7, .7))
            mtl += [f"newmtl {mat}", f"Kd {r:.3f} {g:.3f} {b:.3f}",
                    "Ka 0.200 0.200 0.200", "d 1.0", ""]
        for ext, lines in (("obj", obj), ("mtl", mtl)):
            path = os.path.join(OUT, f"{name}.{ext}")
            open(path, "w").write("\n".join(lines) + "\n")
            guid = hashlib.md5(("scaled-america:" + os.path.basename(path))
                               .encode()).hexdigest()
            meta = open(os.path.join(OUT, "city_grid.obj.meta")).read() \
                if ext == "obj" else None
            if meta:
                meta = re.sub(r"guid: [0-9a-f]+", "guid: " + guid, meta, count=1)
                open(path + ".meta", "w").write(meta)
            else:
                open(path + ".meta", "w").write(
                    f"fileFormatVersion: 2\nguid: {guid}\nDefaultImporter:\n"
                    "  externalObjects: {}\n  userData:\n"
                    "  assetBundleName:\n  assetBundleVariant:\n")
        return self.tris()

def ribbon(mesh, pts, width, y, mat, uv_scale=14.0, offset=0.0):
    hw = width / 2
    for i in range(len(pts) - 1):
        ax, az = pts[i]; bx, bz = pts[i + 1]
        dx, dz = bx - ax, bz - az
        L = math.hypot(dx, dz) or 1
        ux, uz = -dz / L, dx / L
        nx, nz = ux * hw, uz * hw
        ox, oz = ux * offset, uz * offset
        mesh.quad(mat, (ax+ox-nx, y, az+oz-nz), (ax+ox+nx, y, az+oz+nz),
                  (bx+ox+nx, y, bz+oz+nz), (bx+ox-nx, y, bz+oz-nz))

def dash_line(mesh, pts, offset, y, mat="lane", dash=5.5, gap=7.0, w=0.30):
    acc = 0.0
    for i in range(len(pts) - 1):
        a, b = pts[i], pts[i + 1]
        dx, dz = b[0]-a[0], b[1]-a[1]
        L = math.hypot(dx, dz) or 1
        ux, uz = dx / L, dz / L
        nx, nz = -uz, ux
        d = dash - (acc % (dash + gap))
        while d + dash < L - 3:
            cx, cz = a[0] + ux*d + nx*offset, a[1] + uz*d + nz*offset
            ex, ez = cx + ux*dash, cz + uz*dash
            hw = w / 2
            mesh.quad(mat, (cx-nx*hw, y, cz-nz*hw), (cx+nx*hw, y, cz+nz*hw),
                      (ex+nx*hw, y, ez+nz*hw), (ex-nx*hw, y, ez-nz*hw))
            d += dash + gap
        acc += L

def parse_height(tags):
    for k in ("height", "building:height"):
        if k in tags:
            m = re.search(r"[\d.]+", str(tags[k]))
            if m:
                return float(m.group())
    for k in ("building:levels", "levels"):
        if k in tags:
            m = re.search(r"[\d.]+", str(tags[k]))
            if m:
                return float(m.group()) * 3.3
    return None

def build_city(spec, data):
    slug, name, ctr, bbox, F, cap, excl, beacon_ll = spec
    proj = proj_factory(spec)
    mesh = Mesh()
    streets, buildings, parks, waters, junctions = [], [], [], [], []
    for el in data["elements"]:
        tags = el.get("tags", {})
        if el["type"] == "node":
            if tags.get("highway") == "motorway_junction":
                junctions.append((proj(el["lat"], el["lon"]),
                                  tags.get("ref", ""), tags.get("name", "")))
            continue
        if el["type"] == "relation":
            outer = []
            for mem in el.get("members", []):
                geom = mem.get("geometry") or []
                if len(geom) < 2 or mem.get("role") == "inner":
                    continue
                outer.append([proj(g["lat"], g["lon"]) for g in geom])
            for ring in stitch_rings(outer):
                if tags.get("natural") == "water":
                    waters.append(simplify(ring, 10))
                elif tags.get("leisure") == "park":
                    parks.append(simplify(ring, 12))
            continue
        geom = el.get("geometry") or []
        if len(geom) < 2:
            continue
        pts = [proj(g["lat"], g["lon"]) for g in geom]
        if "highway" in tags:
            if tags.get("tunnel") in ("yes", "building_passage"):
                continue
            cls = tags["highway"]
            if cls not in STREET_W:
                continue
            lanes = None
            m = re.search(r"\d+", str(tags.get("lanes", "")))
            if m:
                lanes = int(m.group())
            width = STREET_W[cls]
            if lanes:
                width = max(6.0, min(20.0, lanes * 2.6 + 1.8))
            cx_ = sum(p[0] for p in pts) / len(pts)
            cz_ = sum(p[1] for p in pts) / len(pts)
            r_ = math.hypot(cx_, cz_)
            if cls == "primary" and r_ > 700: continue
            if cls == "secondary" and r_ > 560: continue
            if cls == "tertiary" and (r_ > 440 or not tags.get("name")): continue
            if "link" in cls and r_ > 650: continue
            mnum = re.match(r"^(?:East|West) (\d+)(?:st|nd|rd|th) Street$",
                            tags.get("name", ""))
            if mnum and cls in ("secondary", "tertiary"):
                num = int(mnum.group(1))
                if num % 5 != 2 and num not in (14, 23, 34, 59, 72, 86, 96, 110, 125):
                    continue
            step = {"primary": 20, "secondary": 26, "tertiary": 34}.get(cls, 14)
            streets.append({"pts": simplify(pts, step), "cls": cls,
                            "name": tags.get("name", ""),
                            "ref": tags.get("ref", ""), "width": width,
                            "oneway": tags.get("oneway") in ("yes", "1", "-1"),
                            "bridge": tags.get("bridge") in ("yes", "viaduct"),
                            "lanes": lanes})
        elif "building" in tags:
            h = parse_height(tags)
            if h is None or len(pts) < 4:
                continue
            if pts[0] == pts[-1]:
                pts = pts[:-1]
            buildings.append({"poly": pts, "h_m": h, "tags": tags})
        elif tags.get("leisure") == "park" or "landuse" in tags:
            if len(pts) >= 4:
                parks.append(simplify(pts, 12))
        elif tags.get("natural") == "water":
            # real water only: rivers/lakes/reservoirs/ponds, not
            # wastewater basins / fountains / reflecting pools
            if tags.get("water") in ("wastewater", "basin",
                    "reflecting_pool", "lock"):
                continue
            if len(pts) >= 4:
                waters.append(simplify(pts, 10))

    def _area(poly):
        a = 0
        for i in range(len(poly)):
            x1, z1 = poly[i]; x2, z2 = poly[(i + 1) % len(poly)]
            a += x1 * z2 - x2 * z1
        return abs(a) / 2
    parks = sorted([p for p in parks if _area(p) > 1100],
                   key=lambda p: -_area(p))[:90]
    waters = sorted([p for p in waters if _area(p) > 2400],
                    key=lambda p: -_area(p))[:60]
    # extent / ground pad
    s, w, n, e = bbox
    corners = [proj(s, w), proj(s, e), proj(n, e), proj(n, w)]
    xs = [c[0] for c in corners]; zs = [c[1] for c in corners]
    x0, x1, z0, z1 = min(xs)-70, max(xs)+70, min(zs)-70, max(zs)+70
    # dark urban ground (city blocks/pavement) under the REAL street
    # network: streets/blocks/parks/water keep exact OSM positions;
    # without this the pale terrain showed through as beige mosaic.
    gx0, gx1 = max(x0, -760), min(x1, 760)
    gz0, gz1 = max(z0, -760), min(z1, 760)
    # height stack (anti z-fight, Max: roads glitching):
    # urbanground .02 < water .16 < park .22 < sidewalk ~.24
    # < asphalt .34-.38 by class < dashes +.09 above asphalt
    mesh.quad("urbanground", (gx0, .02, gz0), (gx1, .02, gz0),
              (gx1, .02, gz1), (gx0, .02, gz1))
    for poly, mat, y in [(p, "forest", .22) for p in parks] + \
                        [(p, "water", .16) for p in waters]:
        for a, b, c in triangulate(poly):
            mesh.tri(mat, (a[0], y, a[1]), (b[0], y, b[1]),
                     (c[0], y, c[1]))
    # proper banks: stone rim + raised seawall around every real
    # water polygon (barrier visual: roads must not dead-end into
    # water; code pushback enforces it). Wall segments are skipped
    # where a street/bridge crosses so crossings stay open. The
    # street index is built below, so walls are emitted after it;
    # see seawall block after seg_index.

    # street segment index (for building validation + export)
    seg_index = {}
    all_segs = []
    for st in streets:
        for i in range(len(st["pts"]) - 1):
            a, b = st["pts"][i], st["pts"][i + 1]
            if math.hypot(b[0]-a[0], b[1]-a[1]) < 4:
                continue
            seg = (a, b, st["width"] / 2)
            all_segs.append(seg)
            gx0 = int(min(a[0], b[0]) // 90); gx1 = int(max(a[0], b[0]) // 90)
            gz0 = int(min(a[1], b[1]) // 90); gz1 = int(max(a[1], b[1]) // 90)
            for gx in range(gx0, gx1 + 1):
                for gz in range(gz0, gz1 + 1):
                    seg_index.setdefault((gx, gz), []).append(seg)
    def near_segs(x, z, r=90):
        out = []
        for gx in range(int((x-r)//90), int((x+r)//90) + 1):
            for gz in range(int((z-r)//90), int((z+r)//90) + 1):
                out += seg_index.get((gx, gz), [])
        return out
    def clear_of_streets(poly, setback=1.6):
        cx = sum(p[0] for p in poly) / len(poly)
        cz = sum(p[1] for p in poly) / len(poly)
        for a, b, hw in near_segs(cx, cz, 110):
            if seg_dist(cx, cz, a[0], a[1], b[0], b[1]) > hw + 46:
                continue
            if poly_seg_dist(poly, a, b) < hw + setback:
                return False
        return True

    # seawall barrier along water edges (skipped at street crossings)
    seawall_segs = 0
    for poly in waters:
        ring = simplify(poly, 30)
        if len(ring) >= 3:
            ribbon(mesh, ring + [ring[0]], 3.6, .20, "concrete")
        for i in range(len(ring)):
            a = ring[i]; b = ring[(i+1) % len(ring)]
            if math.hypot(b[0]-a[0], b[1]-a[1]) < 10 or seawall_segs >= 650:
                continue
            mx, mz = (a[0]+b[0])/2, (a[1]+b[1])/2
            if any(seg_dist(mx, mz, sa[0], sa[1], sb[0], sb[1]) < hw + 4.5
                   for sa, sb, hw in near_segs(mx, mz, 90)):
                continue  # bridge/street crossing: keep open
            mesh.quad("concrete", (a[0], .10, a[1]), (b[0], .10, b[1]),
                      (b[0], .95, b[1]), (a[0], .95, a[1]))
            mesh.quad("concrete", (b[0], .10, b[1]), (a[0], .10, a[1]),
                      (a[0], .95, a[1]), (b[0], .95, b[1]))
            seawall_segs += 1

    # draw streets like real US roads (Max: "MAKE THE ROADS LIKE
    # REAL LIFE"): sidewalk + curb, asphalt, solid white edge lines,
    # parking-lane lines, lane dashes by REAL lane count, double-
    # yellow center on two-way streets (none on one-ways), planted
    # median + yellow edges on motorway/trunk, green bike lane on
    # wide one-way avenues. Per-class heights stop z-fighting;
    # bridge-tagged streets draw at ground level in downtowns.
    _y_by_cls = {"motorway": .40, "trunk": .39, "primary": .37,
                 "secondary": .355, "tertiary": .34,
                 "motorway_link": .385, "trunk_link": .385,
                 "primary_link": .36, "secondary_link": .35,
                 "tertiary_link": .335}
    for st in streets:
        y = _y_by_cls.get(st["cls"], .34)
        _mx = sum(q[0] for q in st["pts"])/len(st["pts"])
        _mz = sum(q[1] for q in st["pts"])/len(st["pts"])
        _near = math.hypot(_mx, _mz) < 620
        wdt = st["width"]; hw = wdt / 2
        divided = st["cls"] in ("motorway", "trunk")
        if st["cls"] in ("primary", "secondary", "trunk"):
            ribbon(mesh, st["pts"], wdt + 3.4, y - 0.13, "sidewalk")
            if _near and st["cls"] in ("primary", "secondary"):
                for sgn in (1, -1):
                    ribbon(mesh, st["pts"], 0.55, y - 0.045, "concrete",
                           offset=sgn * (hw + 0.28))
        ribbon(mesh, st["pts"], wdt, y,
               "asphalt" if st["cls"] in ("motorway", "trunk", "primary")
               else "asphalt2")
        if _near and st["cls"] != "tertiary":
            for sgn in (1, -1):
                ribbon(mesh, st["pts"], 0.30, y + 0.055, "lane",
                       offset=sgn * (hw - 0.45))
        if divided:
            ribbon(mesh, st["pts"], 3.4, y + 0.04, "median")
            ribbon(mesh, st["pts"], 0.9, y + 0.10, "concrete")
            for sgn in (1, -1):
                ribbon(mesh, st["pts"], 0.30, y + 0.06, "lance",
                       offset=sgn * 2.05)
        lanes = st["lanes"] or max(2, round(wdt / 2.7))
        lanes = max(1, min(8, lanes))
        if st["oneway"] or divided:
            for k in range(1, lanes):
                off = -hw + wdt * k / lanes
                if divided and abs(off) < 2.4:
                    continue
                dash_line(mesh, st["pts"], off, y + 0.07)
            if st["cls"] in ("primary", "secondary", "trunk"):
                acc = 0.0
                for i in range(len(st["pts"]) - 1):
                    a, b = st["pts"][i], st["pts"][i + 1]
                    dx, dz = b[0]-a[0], b[1]-a[1]
                    L = math.hypot(dx, dz) or 1
                    ux, uz = dx / L, dz / L
                    if L > 42 and (acc // 130) != ((acc + L) // 130):
                        cx, cz = (a[0]+b[0])/2, (a[1]+b[1])/2
                        nx, nz = -uz * 1.7, ux * 1.7
                        mesh.tri("lane", (cx+ux*4.6, y+0.09, cz+uz*4.6),
                                 (cx-ux*3.4-nx, y+0.09, cz-uz*3.4-nz),
                                 (cx-ux*3.4+nx, y+0.09, cz-uz*3.4+nz))
                        mesh.quad("lane",
                                  (cx-ux*7.2-uz*0.42, y+0.09, cz-uz*7.2+ux*0.42),
                                  (cx-ux*7.2+uz*0.42, y+0.09, cz-uz*7.2-ux*0.42),
                                  (cx-ux*3.2+uz*0.42, y+0.09, cz-uz*3.2-ux*0.42),
                                  (cx-ux*3.2-uz*0.42, y+0.09, cz-uz*3.2+ux*0.42))
                    acc += L
        else:
            for sgn in (1, -1):
                ribbon(mesh, st["pts"], 0.30, y + 0.065, "lance",
                       offset=sgn * 0.38)
            per = max(1, lanes // 2)
            for sgn in (1, -1):
                for k in range(1, per):
                    dash_line(mesh, st["pts"],
                              sgn * (0.75 + (hw - 1.1) * k / per),
                              y + 0.07)
        if _near and not divided and st["cls"] in ("primary","secondary") and wdt >= 8.6:
            for sgn in (1, -1):
                ribbon(mesh, st["pts"], 0.26, y + 0.05, "lane",
                       offset=sgn * (hw - 2.35))
                dash_line(mesh, st["pts"], sgn * (hw - 1.15),
                          y + 0.045, dash=0.35, gap=6.4, w=2.2)
        if st["oneway"] and st["cls"] in ("primary", "secondary") \
                and wdt >= 9.5 and slug in ("nyc", "chicago"):
            ribbon(mesh, st["pts"], 1.7, y + 0.035, "bikelane",
                   offset=-(hw - 1.25))
            ribbon(mesh, st["pts"], 0.26, y + 0.06, "lane",
                   offset=-(hw - 2.25))

    # ---- intersections: crosswalks, stop lines, turn arrows ----
    approaches = []
    for st in streets:
        if st["cls"] not in ("primary", "secondary", "tertiary"):
            continue
        pts = st["pts"]
        for end in (0, 1):
            p = pts[0] if end == 0 else pts[-1]
            q = pts[1] if end == 0 else pts[-2]
            dx, dz = p[0]-q[0], p[1]-q[1]
            L = math.hypot(dx, dz) or 1
            approaches.append({"p": p, "dir": (dx/L, dz/L),
                               "w": st["width"], "cls": st["cls"],
                               "name": st["name"], "oneway": st["oneway"],
                               "y": _y_by_cls.get(st["cls"], .34)})
    clusters = {}
    for ap in approaches:
        key = (round(ap["p"][0] / 9), round(ap["p"][1] / 9))
        clusters.setdefault(key, []).append(ap)
    signals = []
    signal_names = []
    xwalk_count = 0
    for key, aps in clusters.items():
        uniq = []
        for ap in aps:
            if any(ap["name"] == u["name"] and
                   ap["dir"][0]*u["dir"][0] + ap["dir"][1]*u["dir"][1] > 0.92
                   for u in uniq):
                continue
            uniq.append(ap)
        if len(uniq) < 3:
            if len(uniq) < 2:
                continue
            dot = abs(uniq[0]["dir"][0]*uniq[1]["dir"][0] +
                      uniq[0]["dir"][1]*uniq[1]["dir"][1])
            if dot > 0.85 or uniq[0]["name"] == uniq[1]["name"]:
                continue
        cx = sum(a["p"][0] for a in uniq) / len(uniq)
        cz = sum(a["p"][1] for a in uniq) / len(uniq)
        if math.hypot(cx, cz) > 400:
            continue
        names = []
        for a in uniq:
            if a["name"] and a["name"] not in names:
                names.append(a["name"])
        big = any(a["cls"] in ("primary", "secondary") for a in uniq)
        for ap in uniq:
            ux, uz = ap["dir"]
            nx, nz = -uz, ux
            cross_hw = min(9.5, max(
                (o["w"] / 2 for o in uniq if o is not ap), default=5))
            back = cross_hw + 1.6
            bx, bz = cx - ux * back, cz - uz * back
            hw2 = ap["w"] / 2 - 0.7
            y = ap["y"] + 0.10
            nbar = max(3, int((hw2 * 2) / 1.7))
            for k in range(nbar):
                off = -hw2 + (k + 0.5) * (hw2 * 2 / nbar)
                px, pz = bx + nx * off, bz + nz * off
                mesh.quad("lane",
                          (px - ux*0.85 - nx*0.26, y, pz - uz*0.85 - nz*0.26),
                          (px - ux*0.85 + nx*0.26, y, pz - uz*0.85 + nz*0.26),
                          (px + ux*0.85 + nx*0.26, y, pz + uz*0.85 + nz*0.26),
                          (px + ux*0.85 - nx*0.26, y, pz + uz*0.85 - nz*0.26))
            xwalk_count += 1
            sx, sz = cx - ux * (back + 2.6), cz - uz * (back + 2.6)
            lo, hi = (-hw2, hw2) if ap["oneway"] else (-hw2, -0.6)
            mesh.quad("lane",
                      (sx + nx*lo - ux*0.3, y, sz + nz*lo - uz*0.3),
                      (sx + nx*hi - ux*0.3, y, sz + nz*hi - uz*0.3),
                      (sx + nx*hi + ux*0.3, y, sz + nz*hi + uz*0.3),
                      (sx + nx*lo + ux*0.3, y, sz + nz*lo + uz*0.3))
            if ap["cls"] in ("primary", "secondary"):
                ax_, az_ = (cx - ux * (back + 10.5) - nx * ap["w"] * 0.22,
                            cz - uz * (back + 10.5) - nz * ap["w"] * 0.22)
                mesh.tri("lane",
                         (ax_ + ux*3.6, y, az_ + uz*3.6),
                         (ax_ - ux*1.6 - nx*1.35, y, az_ - uz*1.6 - nz*1.35),
                         (ax_ - ux*1.6 + nx*1.35, y, az_ - uz*1.6 + nz*1.35))
                mesh.quad("lane",
                          (ax_ - ux*5.2 - nx*0.42, y, az_ - uz*5.2 - nz*0.42),
                          (ax_ - ux*5.2 + nx*0.42, y, az_ - uz*5.2 + nz*0.42),
                          (ax_ - ux*1.4 + nx*0.42, y, az_ - uz*1.4 + nz*0.42),
                          (ax_ - ux*1.4 - nx*0.42, y, az_ - uz*1.4 - nz*0.42))
        if len(signals) < 260:
            ap0 = max(uniq, key=lambda a: a["w"])
            ux, uz = ap0["dir"]; nx, nz = -uz, ux
            px = cx + ux * (ap0["w"]/2 + 2.6) - nx * (ap0["w"]/2 + 2.8)
            pz = cz + uz * (ap0["w"]/2 + 2.6) - nz * (ap0["w"]/2 + 2.8)
            yaw = math.degrees(math.atan2(-ux, -uz))
            signals.append([round(px, 1), round(pz, 1), round(yaw, 1),
                            0 if big else 1])
            signal_names.append("|".join(names[:2]) if names else "")
    print(f"{slug}: crosswalks {xwalk_count}, signals/stops "
          f"{len(signals)}")

    # buildings: tall/large first, inflate to playable min, validate
    def poly_area(poly):
        a = 0
        for i in range(len(poly)):
            x1, z1 = poly[i]; x2, z2 = poly[(i + 1) % len(poly)]
            a += x1 * z2 - x2 * z1
        return abs(a) / 2
    for b in buildings:
        b["area"] = poly_area(b["poly"])
        b["score"] = b["h_m"] * math.sqrt(max(b["area"], 1))
    buildings = [b for b in buildings
                 if b["h_m"] >= 8 or b["area"] > 420]
    # densest near the center/spawn first (street walls where the
    # player actually drives), tall/large first within each band
    def _bdist(b):
        return math.hypot(sum(q[0] for q in b["poly"])/len(b["poly"]),
                          sum(q[1] for q in b["poly"])/len(b["poly"]))
    buildings.sort(key=lambda b: (0 if _bdist(b) < 430 else 1,
                                  -b["score"]))
    buildings = buildings[:4200]
    excl_pts = [(proj(la, lo), r) for la, lo, r in excl]
    # guaranteed clear spawn lane: find spawn street segment first
    # (same rule as export below), keep buildings out of the lane
    # corridor ahead of spawn so the taxi never wedges between slabs
    _cand = []
    for st in streets:
        if st["cls"] not in ("primary", "secondary") or st["bridge"]:
            continue
        if slug == "nyc" and "42" not in st["name"]:
            continue
        for i in range(len(st["pts"]) - 1):
            a, b = st["pts"][i], st["pts"][i + 1]
            if math.hypot(b[0]-a[0], b[1]-a[1]) < 24:
                continue
            _cand.append((math.hypot((a[0]+b[0])/2, (a[1]+b[1])/2), a, b))
    spawn_corr = None
    if _cand:
        _cand.sort(key=lambda c: c[0])
        _, _a, _b = _cand[0]
        if slug == "nyc" and _b[0] < _a[0]:
            _a, _b = _b, _a
        _L = math.hypot(_b[0]-_a[0], _b[1]-_a[1]) or 1
        _ux, _uz = (_b[0]-_a[0])/_L, (_b[1]-_a[1])/_L
        _sx = (_a[0]+_b[0])/2 + _uz*4.2
        _sz = (_a[1]+_b[1])/2 - _ux*4.2
        spawn_corr = ((_sx-_ux*25, _sz-_uz*25),
                      (_sx+_ux*230, _sz+_uz*230))
    solids, accepted = [], []
    stats = {"fetched_buildings": len(buildings), "placed": 0,
             "skipped_on_road": 0, "shrunk": 0, "skipped_overlap": 0,
             "skipped_landmark_park_water": 0}
    facades = ["facade_a", "facade_b", "facade_c", "facade_d",
               "facade_e", "facade_f"]
    def prune_poly(poly, max_pts=10):
        # remove near-duplicate + shortest-edge points (order kept,
        # no self-intersecting 8-point sampling of complex footprints)
        poly = [q for i, q in enumerate(poly)
                if i == 0 or math.hypot(q[0]-poly[i-1][0],
                                        q[1]-poly[i-1][1]) > 1.2]
        while len(poly) > max_pts:
            n = len(poly)
            k = min(range(n), key=lambda i: math.hypot(
                poly[(i+1) % n][0]-poly[i][0],
                poly[(i+1) % n][1]-poly[i][1]))
            poly.pop((k+1) % n)
        return poly
    def emit_building(poly, h, hsh):
        """One upright building: outward walls (winding normalized),
        sunk base, light storefront + awning/sign on the front edge,
        facade above, closed parapet + roof at one height (no float).
        ROOT CAUSE of leaning/black-base towers (2026-12-16): OSM
        rings are CCW in (x,z), which made wall quads face INWARD;
        Unity backface-culled the facades, leaving the dark glass
        storefront band + interior back walls + floating roof fan
        (roof was h+0.8 with parapet only above h=25)."""
        # normalize winding: signed area must be < 0 for outward walls
        area2 = sum(poly[i][0]*poly[(i+1) % len(poly)][1] -
                    poly[(i+1) % len(poly)][0]*poly[i][1]
                    for i in range(len(poly)))
        if area2 > 0:
            poly = list(reversed(poly))
        cx = sum(q[0] for q in poly)/len(poly)
        cz = sum(q[1] for q in poly)/len(poly)
        mat = "glass" if h > 78 and hsh % 4 == 0 else facades[hsh % 6]
        if h < 16 and hsh % 4 == 0:
            mat = "brick"
        base_y, store_h = -0.35, min(3.4, h*0.35)
        n = len(poly)
        front = max(range(n), key=lambda i: math.hypot(
            poly[(i+1) % n][0]-poly[i][0], poly[(i+1) % n][1]-poly[i][1]))
        for i in range(n):
            a = poly[i]; c = poly[(i+1) % n]
            edge = math.hypot(c[0]-a[0], c[1]-a[1])
            if edge < 0.4:
                continue
            # kick plate + light storefront glass (never black base)
            mesh.quad("concrete", (a[0], base_y, a[1]), (c[0], base_y, c[1]),
                      (c[0], base_y+0.95, c[1]), (a[0], base_y+0.95, a[1]))
            mesh.quad(mat, (a[0], base_y+0.95, a[1]),
                      (c[0], base_y+0.95, c[1]),
                      (c[0], base_y+store_h, c[1]),
                      (a[0], base_y+store_h, a[1]),
                      ((0, 0), (edge/7, 0), (edge/7, store_h/7),
                       (0, store_h/7)))
            mesh.quad("storeglass",
                      (a[0], base_y+store_h*0.45, a[1]),
                      (c[0], base_y+store_h*0.45, c[1]),
                      (c[0], base_y+store_h*0.92, c[1]),
                      (a[0], base_y+store_h*0.92, a[1]),
                      ((0, 0), (edge/7, 0), (edge/7, store_h/7),
                       (0, store_h/7)))
            if i == front and h < 52:
                _awn = ("orange", "teal", "red", "trim")[hsh % 4]
                mx, mz = (a[0]+c[0])/2, (a[1]+c[1])/2
                ox, oz = mx-cx, mz-cz
                ol = math.hypot(ox, oz) or 1
                ox, oz = ox/ol*0.8, oz/ol*0.8
                mesh.quad(_awn, (c[0], base_y+store_h+0.55, c[1]),
                          (a[0], base_y+store_h+0.55, a[1]),
                          (a[0]+ox, base_y+store_h-0.25, a[1]+oz),
                          (c[0]+ox, base_y+store_h-0.25, c[1]+oz))
                mesh.quad("trim", (a[0], base_y+store_h+0.55, a[1]),
                          (c[0], base_y+store_h+0.55, c[1]),
                          (c[0], base_y+store_h+1.3, c[1]),
                          (a[0], base_y+store_h+1.3, a[1]))
            mesh.quad(mat, (a[0], base_y+store_h, a[1]),
                      (c[0], base_y+store_h, c[1]),
                      (c[0], base_y+h, c[1]), (a[0], base_y+h, a[1]),
                      ((0, store_h/7), (edge/7, store_h/7),
                       (edge/7, h/7), (0, h/7)))
            # closed parapet band on EVERY building, roof meets it
            mesh.quad("trim", (a[0], base_y+h, a[1]), (c[0], base_y+h, c[1]),
                      (c[0], base_y+h+0.7, c[1]),
                      (a[0], base_y+h+0.7, a[1]))
        for i in range(n):  # roof fan at parapet top, centroid center
            a = poly[i]; c = poly[(i+1) % n]
            mesh.tri("roof", (cx, base_y+h+0.7, cz),
                     (a[0], base_y+h+0.7, a[1]),
                     (c[0], base_y+h+0.7, c[1]))
        if h > 45:  # rooftop plant box, seated on the roof
            xs = [q[0] for q in poly]; zs = [q[1] for q in poly]
            rw = min(6.0, min(max(xs)-min(xs), max(zs)-min(zs))*0.30)
            if rw > 1.2:
                mesh.quad("roof", (cx-rw, base_y+h+2.4, cz-rw),
                          (cx+rw, base_y+h+2.4, cz-rw),
                          (cx+rw, base_y+h+2.4, cz+rw),
                          (cx-rw, base_y+h+2.4, cz+rw))
                for sx, sz, ex, ez in ((-rw,-rw,rw,-rw),(rw,-rw,rw,rw),
                                       (rw,rw,-rw,rw),(-rw,rw,-rw,-rw)):
                    mesh.quad("concrete", (cx+sx, base_y+h+0.7, cz+sz),
                              (cx+ex, base_y+h+0.7, cz+ez),
                              (cx+ex, base_y+h+2.4, cz+ez),
                              (cx+sx, base_y+h+2.4, cz+sz))
    def try_place(poly, h, hsh, overlap_f=0.68):
        """Validate (streets/overlap/OBB) then emit + register solid."""
        cx = sum(q[0] for q in poly)/len(poly)
        cz = sum(q[1] for q in poly)/len(poly)
        xs = [q[0] for q in poly]; zs = [q[1] for q in poly]
        if any(abs(cx-ax) < (max(xs)-min(xs)+aw)/2*overlap_f and
               abs(cz-az) < (max(zs)-min(zs)+ad)/2*overlap_f
               for ax, az, aw, ad in accepted):
            return False
        _be, _bl = (1.0, 0.0), -1
        for i in range(len(poly)):
            a2 = poly[i]; c2 = poly[(i+1) % len(poly)]
            el = math.hypot(c2[0]-a2[0], c2[1]-a2[1])
            if el > _bl:
                _bl = el
                _be = ((c2[0]-a2[0])/(el or 1), (c2[1]-a2[1])/(el or 1))
        _us = [((x-cx)*_be[0] + (z-cz)*_be[1]) for x, z in poly]
        _vs = [(-(x-cx)*_be[1] + (z-cz)*_be[0]) for x, z in poly]
        _hx = max(abs(min(_us)), abs(max(_us)))*0.94
        _hz = max(abs(min(_vs)), abs(max(_vs)))*0.94
        _obb = [(cx + _be[0]*sx*_hx - _be[1]*sz*_hz,
                 cz + _be[1]*sx*_hx + _be[0]*sz*_hz)
                for sx, sz in ((1,1),(1,-1),(-1,-1),(-1,1))]
        if not clear_of_streets(_obb, 0.6):
            return False
        accepted.append((cx, cz, max(xs)-min(xs), max(zs)-min(zs)))
        emit_building(poly, h, hsh)
        solids.append((cx, cz, _hx, _hz,
                       math.degrees(math.atan2(-_be[1], _be[0]))))
        return True
    for b in buildings:
        if stats["placed"] >= cap:
            break
        poly = prune_poly(simplify(b["poly"], 3.0))
        if len(poly) < 3:
            continue
        cx = sum(p[0] for p in poly) / len(poly)
        cz = sum(p[1] for p in poly) / len(poly)
        if math.hypot(cx, cz) > 680:
            continue
        if any(math.hypot(cx-p[0], cz-p[1]) < r for p, r in excl_pts):
            stats["skipped_landmark_park_water"] += 1
            continue
        if any(in_poly(cx, cz, p) for p in parks + waters):
            stats["skipped_landmark_park_water"] += 1
            continue
        if spawn_corr and seg_dist(cx, cz, spawn_corr[0][0],
                spawn_corr[0][1], spawn_corr[1][0],
                spawn_corr[1][1]) < 11.5:
            stats["skipped_on_road"] += 1
            continue
        xs = [p[0] for p in poly]; zs = [p[1] for p in poly]
        wdt, dep = max(xs)-min(xs), max(zs)-min(zs)
        target = 4.6
        scale = 1.0
        if min(wdt, dep) < target:
            scale = min(3.2, target / max(1.5, min(wdt, dep)))
        if max(wdt, dep) * scale > 34:
            scale = 34 / max(wdt, dep)
        poly = [(cx + (x-cx)*scale, cz + (z-cz)*scale) for x, z in poly]
        tries = 0
        while not clear_of_streets(poly, 1.1) and tries < 14:
            poly = [(cx + (x-cx)*0.85, cz + (z-cz)*0.85) for x, z in poly]
            tries += 1
        if tries:
            stats["shrunk"] += 1
        xs = [p[0] for p in poly]; zs = [p[1] for p in poly]
        min_dim = min(max(xs)-min(xs), max(zs)-min(zs))
        max_dim = max(max(xs)-min(xs), max(zs)-min(zs))
        if min_dim < 3.2 or max_dim > min_dim*5.0 or \
           poly_area(poly) < 0.34 * max_dim * min_dim or \
           not clear_of_streets(poly, 1.0):
            stats["skipped_on_road"] += 1
            continue
        h = max(6.0, min(150.0, b["h_m"] * 0.34))
        if b["h_m"] <= 250:
            h = min(h, max(15.0, min_dim * 3.6))
        if b["h_m"] > 300:
            h = min(160.0, b["h_m"] * 0.34)
        hsh = int(hashlib.md5(f"{slug}{cx:.0f}{cz:.0f}".encode())
                  .hexdigest()[:6], 16)
        if try_place(poly, h, hsh):
            stats["placed"] += 1
        else:
            stats["skipped_overlap"] += 1
    # ---- street-wall infill: flush buildings both sides of real
    # primary/secondary streets near the center/spawn, filling the
    # gaps OSM height-tag coverage left (spawn plaza defect). Every
    # infill footprint is validated clear of every street ribbon,
    # park, water and accepted building, same as real footprints.
    infill_cap = 300 if slug == "nyc" else 170
    infill_r = 460 if slug == "nyc" else 380
    infill = 0
    cands = []
    for st in streets:
        if st["cls"] not in ("primary", "secondary") or st["bridge"]:
            continue
        for i in range(len(st["pts"]) - 1):
            a, b = st["pts"][i], st["pts"][i+1]
            L = math.hypot(b[0]-a[0], b[1]-a[1])
            if L < 26:
                continue
            ux, uz = (b[0]-a[0])/L, (b[1]-a[1])/L
            d = 13.0
            while d < L - 8:
                for sgn in (1, -1):
                    px = a[0] + ux*d
                    pz = a[1] + uz*d
                    if math.hypot(px, pz) < infill_r:
                        cands.append((math.hypot(px, pz), px, pz,
                                      ux, uz, sgn, st["width"]))
                d += 15.0
    cands.sort(key=lambda c: c[0])
    for dist_c, px, pz, ux, uz, sgn, stw in cands:
        if infill >= infill_cap:
            break
        hsh = int(hashlib.md5(f"infill{slug}{px:.0f}{pz:.0f}".encode())
                  .hexdigest()[:6], 16)
        wid = 10.0 + (hsh % 5)          # frontage along street
        dep = 8.5 + (hsh % 5)           # depth into the block
        # center set back so the front face is 1.7u off the ribbon
        off = stw/2 + dep/2 + 1.7
        cx = px - uz*sgn*off
        cz = pz + ux*sgn*off
        corners = []
        for su, sv in ((1,1),(1,-1),(-1,-1),(-1,1)):
            corners.append((cx + ux*su*wid/2 - uz*sv*dep/2,
                            cz + uz*su*wid/2 + ux*sv*dep/2))
        if any(in_poly(q[0], q[1], p) for q in corners
               for p in parks + waters):
            continue
        if any(math.hypot(cx-p[0], cz-p[1]) < r for p, r in excl_pts):
            continue
        if spawn_corr and seg_dist(cx, cz, spawn_corr[0][0],
                spawn_corr[0][1], spawn_corr[1][0],
                spawn_corr[1][1]) < 13.5:
            continue
        if not clear_of_streets(corners, 0.85):
            continue
        # height: dense tall core tapering out (Manhattan street wall)
        core = max(0.0, 1.0 - dist_c / infill_r)
        h = 17.0 + core*68.0 + (hsh % 22)
        if slug != "nyc":
            h *= 0.72
        if try_place(corners, h, hsh, overlap_f=0.56):
            infill += 1
    stats["infill"] = infill
    stats["seawall_segs"] = seawall_segs
    # street trees + lights along primary/secondary (validated offset)
    tree_count = light_count = 0
    for st in streets:
        if st["cls"] not in ("primary", "secondary") or st["bridge"]:
            continue
        acc = 0.0
        for i in range(len(st["pts"]) - 1):
            a, b = st["pts"][i], st["pts"][i + 1]
            dx, dz = b[0]-a[0], b[1]-a[1]
            L = math.hypot(dx, dz) or 1
            ux, uz = dx/L, dz/L
            d = 24.0 - (acc % 46.0)
            while d < L:
                sgn = 1 if (int(acc + d) // 46) % 2 == 0 else -1
                off = st["width"]/2 + 4.2
                px = a[0] + ux*d - uz*sgn*off
                pz = a[1] + uz*d + ux*sgn*off
                if tree_count < 230 and math.hypot(px, pz) < 560 and clear_of_streets(
                        [(px-1.4, pz-1.4), (px+1.4, pz-1.4),
                         (px+1.4, pz+1.4), (px-1.4, pz+1.4)], 0.5):
                    # trunk + two offset canopy spheres (real tree
                    # silhouette, not cones/lollipops/pillars)
                    seg = 6
                    for k in range(seg):
                        a1 = 2*math.pi*k/seg; a2 = 2*math.pi*(k+1)/seg
                        mesh.quad("trunk",
                            (px+0.34*math.cos(a1), .15, pz+0.34*math.sin(a1)),
                            (px+0.34*math.cos(a2), .15, pz+0.34*math.sin(a2)),
                            (px+0.20*math.cos(a2), 3.6, pz+0.20*math.sin(a2)),
                            (px+0.20*math.cos(a1), 3.6, pz+0.20*math.sin(a1)))
                    for (ox, oy, oz, rr, mat) in (
                            (0, 6.1, 0, 2.9, "leaves"),
                            (1.3, 7.6, 0.7, 2.0, "leaves2")):
                        rings = 3
                        for ri in range(rings):
                            p1 = math.pi * ri / rings
                            p2 = math.pi * (ri + 1) / rings
                            for k in range(seg):
                                a1 = 2*math.pi*k/seg
                                a2 = 2*math.pi*(k+1)/seg
                                def _sp(p_, a_):
                                    return (px+ox+rr*math.sin(p_)*math.cos(a_),
                                            oy+rr*0.82*math.cos(p_),
                                            pz+oz+rr*math.sin(p_)*math.sin(a_))
                                mesh.quad(mat, _sp(p1, a1), _sp(p1, a2),
                                          _sp(p2, a2), _sp(p2, a1))
                    tree_count += 1
                if light_count < 130 and int(acc + d) % 92 < 46:
                    lx = a[0] + ux*d + uz*sgn*(st["width"]/2 + 2.6)
                    lz = a[1] + uz*d - ux*sgn*(st["width"]/2 + 2.6)
                    if not clear_of_streets(
                            [(lx-1, lz-1), (lx+1, lz-1),
                             (lx+1, lz+1), (lx-1, lz+1)], 0.5):
                        d += 46.0
                        continue
                    mesh.quad("steel", (lx-.14, .2, lz), (lx+.14, .2, lz),
                              (lx+.14, 8.8, lz), (lx-.14, 8.8, lz))
                    mesh.quad("steel", (lx+.14, .2, lz), (lx-.14, .2, lz),
                              (lx-.14, 8.8, lz), (lx+.14, 8.8, lz))
                    mesh.quad("steel", (lx, .2, lz-.14), (lx, .2, lz+.14),
                              (lx, 8.8, lz+.14), (lx, 8.8, lz-.14))
                    mesh.quad("steel", (lx, .2, lz+.14), (lx, .2, lz-.14),
                              (lx, 8.8, lz-.14), (lx, 8.8, lz+.14))
                    mesh.quad("steel", (lx, 8.8, lz-.14), (lx, 8.8, lz+.14),
                              (lx - uz*sgn*3.4, 9.3, lz + ux*sgn*3.4),
                              (lx - uz*sgn*3.4, 9.0, lz + ux*sgn*3.4))
                    hx, hz = lx - uz*sgn*3.4, lz + ux*sgn*3.4
                    mesh.quad("lamp", (hx-.55, 9.05, hz-.3), (hx+.55, 9.05, hz-.3),
                              (hx+.55, 9.05, hz+.3), (hx-.55, 9.05, hz+.3))
                    light_count += 1
                d += 46.0
            acc += L

    tris = mesh.write("city_" + slug,
                      f"REAL {name} downtown from OpenStreetMap (ODbL), "
                      f"locally exaggerated x{F}, Tools/make_real_cities.py")

    # traffic routes: longest named primary/secondary streets, chained
    by_name = {}
    for st in streets:
        if st["name"] and st["cls"] in ("primary", "secondary") \
           and not st["bridge"]:
            by_name.setdefault(st["name"], []).append(st)
    routes = []
    for nm, ways in by_name.items():
        # build segment graph, take the longest shortest-path
        # (diameter) so traffic drives the real street end to end
        nodes = {}
        def nid(pt):
            key = (round(pt[0] / 7), round(pt[1] / 7))
            if key not in nodes:
                nodes[key] = (pt, [])
            return key
        for st in ways:
            for i in range(len(st["pts"]) - 1):
                a, b = st["pts"][i], st["pts"][i + 1]
                ka, kb = nid(a), nid(b)
                wgt = math.hypot(b[0]-a[0], b[1]-a[1])
                nodes[ka][1].append((kb, wgt))
                nodes[kb][1].append((ka, wgt))
        if len(nodes) < 4:
            continue
        import heapq
        def dijkstra(src):
            dist = {src: 0.0}; prev = {}
            pq = [(0.0, src)]
            while pq:
                d, u = heapq.heappop(pq)
                if d > dist.get(u, 1e18):
                    continue
                for v, wgt in nodes[u][1]:
                    nd = d + wgt
                    if nd < dist.get(v, 1e18):
                        dist[v] = nd; prev[v] = u
                        heapq.heappush(pq, (nd, v))
            far = max(dist, key=lambda k: dist[k])
            return far, dist, prev
        # streets often split into components (bridges, one-way
        # pairs): take the longest diameter over all components
        best = None
        unseen = set(nodes)
        while unseen:
            src = next(iter(unseen))
            far1, dist1, _ = dijkstra(src)
            unseen -= set(dist1)
            far2, dist, prev = dijkstra(far1)
            if best is None or dist[far2] > best[0]:
                best = (dist[far2], far1, far2, prev)
        length, far1, far2, prev = best
        if length < 220:
            continue
        path = [far2]
        while path[-1] != far1:
            path.append(prev[path[-1]])
        pts = [nodes[k][0] for k in reversed(path)]
        routes.append((length, nm, simplify(pts, 30)))
    routes.sort(key=lambda r: -r[0])
    routes = routes[:4]

    # beacon: snap to nearest street point
    bx, bz = proj(*beacon_ll)
    best, bd = (bx, bz), 1e18
    for a, b, hw in all_segs:
        dx, dz = b[0]-a[0], b[1]-a[1]
        L2 = dx*dx + dz*dz
        t = 0 if L2 == 0 else max(0, min(1, ((bx-a[0])*dx+(bz-a[1])*dz)/L2))
        px, pz = a[0]+dx*t, a[1]+dz*t
        d = math.hypot(bx-px, bz-pz)
        if d < bd:
            bd, best = d, (px, pz)
    radius = max(abs(x0), abs(x1), abs(z0), abs(z1))
    export_segs = [(a[0], a[1], b[0], b[1], hw) for a, b, hw in all_segs
                   if math.hypot(b[0]-a[0], b[1]-a[1]) >= 14]
    # spawn: NYC = West 42nd St eastbound (Times Square); other real
    # cities = nearest primary street to center, along-street yaw.
    spawn_pt, spawn_yaw = best, 90.0
    cand = []
    for st in streets:
        if st["cls"] not in ("primary", "secondary") or st["bridge"]:
            continue
        if slug == "nyc" and "42" not in st["name"]:
            continue
        for i in range(len(st["pts"]) - 1):
            a, b = st["pts"][i], st["pts"][i + 1]
            if math.hypot(b[0]-a[0], b[1]-a[1]) < 24:
                continue
            mx, mz = (a[0]+b[0])/2, (a[1]+b[1])/2
            cand.append((math.hypot(mx, mz), a, b))
    if cand:
        cand.sort(key=lambda c: c[0])
        _, a, b = cand[0]
        dx, dz = b[0]-a[0], b[1]-a[1]
        if slug == "nyc" and dx < 0:
            a, b = b, a; dx, dz = -dx, -dz
        L = math.hypot(dx, dz) or 1
        ux, uz = dx/L, dz/L
        # right-hand lane: right of heading (ux,uz) is (uz,-ux)
        spawn_pt = ((a[0]+b[0])/2 + uz*4.2, (a[1]+b[1])/2 - ux*4.2)
        spawn_yaw = math.degrees(math.atan2(ux, uz))
        if slug == "nyc":
            # beacon 95u ahead, SNAPPED onto the street ribbon
            # (unsnapped point sat off-road on the plaza)
            tx, tz = spawn_pt[0] + ux*95, spawn_pt[1] + uz*95
            bd2 = 1e18
            for a2, b2, hw2 in all_segs:
                dx2, dz2 = b2[0]-a2[0], b2[1]-a2[1]
                L2 = dx2*dx2 + dz2*dz2
                t2 = 0 if L2 == 0 else max(0, min(1,
                    ((tx-a2[0])*dx2 + (tz-a2[1])*dz2)/L2))
                px2, pz2 = a2[0]+dx2*t2, a2[1]+dz2*t2
                d2 = (tx-px2)**2 + (tz-pz2)**2
                if d2 < bd2:
                    bd2, best = d2, (px2, pz2)
    info = {"slug": slug, "name": name, "F": F, "tris": tris,
            "center": list(ctr),
            "spawn": [round(spawn_pt[0], 1), round(spawn_pt[1], 1)],
            "spawn_yaw": round(spawn_yaw, 1),
            "streets": len(streets), "parks": len(parks),
            "waters": len(waters), "trees": tree_count,
            "lights": light_count, "radius": round(radius),
            "radius_x": round(max(abs(x0), abs(x1))),
            "radius_z": round(max(abs(z0), abs(z1))),
            "beacon": [round(best[0], 1), round(best[1], 1)],
            "routes": [(nm, [[round(x, 1), round(z, 1)] for x, z in pts])
                       for _, nm, pts in routes],
            "junctions": [(round(p[0], 1), round(p[1], 1), ref, nm)
                          for p, ref, nm in junctions[:14]],
            "solids": [[round(v, 1) for v in s] for s in solids],
            "signals": signals, "signal_names": signal_names,
            "water_polys": [[[round(x, 1), round(z, 1)]
                              for x, z in simplify(poly, 22)[:240]]
                             for poly in waters[:14]
                             if len(simplify(poly, 22)) >= 3],
            "segs": [[round(v, 1) for v in s] for s in export_segs],
            "stats": stats}
    print(f"{slug}: {tris} tris, streets={len(streets)} "
          f"buildings placed={stats['placed']}/{stats['fetched_buildings']} "
          f"skipped_on_road={stats['skipped_on_road']} shrunk={stats['shrunk']} "
          f"overlap={stats['skipped_overlap']} infill={stats.get('infill',0)} "
          f"seawall={stats.get('seawall_segs',0)} parks={len(parks)} "
          f"water={len(waters)} trees={tree_count} routes="
          f"{[r[0] for r in info['routes']]} junctions={len(junctions)}")
    return info

def make_facade_texture():
    from PIL import Image, ImageDraw
    import random
    random.seed(111403)
    img = Image.new("RGB", (256, 256), (232, 228, 220))
    d = ImageDraw.Draw(img)
    # subtle wall noise + floor bands
    for _ in range(2600):
        x, y = random.randrange(256), random.randrange(256)
        v = random.randint(-14, 10)
        img.putpixel((x, y), (232+v, 228+v, 220+v))
    for row in range(4):
        y0 = row * 64
        d.rectangle([0, y0+58, 255, y0+63], fill=(196, 190, 180))
        for col in range(4):
            x0 = col * 64
            # window: frame, glass gradient, mullion, sill, AC unit sometimes
            d.rectangle([x0+13, y0+10, x0+51, y0+52], fill=(120, 116, 110))
            for yy in range(y0+13, y0+50):
                t = (yy - y0 - 13) / 37
                d.line([x0+16, yy, x0+48, yy],
                       fill=(int(58+70*t), int(86+72*t), int(118+66*t)))
            d.line([x0+32, y0+13, x0+32, y0+49], fill=(140, 140, 140), width=2)
            d.line([x0+16, y0+31, x0+48, y0+31], fill=(140, 140, 140), width=2)
            if random.random() < 0.3:
                d.rectangle([x0+20, y0+42, x0+38, y0+50], fill=(168, 168, 166))
            d.rectangle([x0+11, y0+52, x0+53, y0+56], fill=(205, 200, 190))
    os.makedirs(TEX, exist_ok=True)
    path = os.path.join(TEX, "tex_facade.png")
    img.save(path)
    guid = hashlib.md5(b"scaled-america:tex_facade.png").hexdigest()
    meta_src = os.path.join(TEX, "tex_brick.jpg.meta")
    if os.path.exists(meta_src):
        meta = re.sub(r"guid: [0-9a-f]+", "guid: " + guid,
                      open(meta_src).read(), count=1)
        open(path + ".meta", "w").write(meta)
    print("tex_facade.png written")

def write_csharp(infos):
    def arr2(rows, fmt="{0}f"):
        return "{" + ",".join("{" + ",".join(fmt.format(v) for v in r) + "}"
                              for r in rows) + "}"
    lines = [
      "// REAL downtown layouts baked from OpenStreetMap (ODbL).",
      "// (c) OpenStreetMap contributors, https://www.openstreetmap.org/copyright",
      "// Generated by Tools/make_real_cities.py -- do not hand-edit.",
      "// Each downtown model (Models/city_<slug>) is locally exaggerated",
      "// ~4.0-4.6x around the real city center (true-scale streets would",
      "// be thinner than the taxi); orientation/grid/heights are real.",
      "// Solids = building footprints (collision); Segs = street",
      "// centerlines+halfwidth (on-road + placement validation);",
      "// Routes = real named streets for city traffic.",
      "using System.Collections.Generic;",
      "using UnityEngine;",
      "public static class RealCities {",
      "  public class Info {",
      "    public string slug, model;",
      "    public float radius; public float radiusX, radiusZ;",
      "    public Vector2 beacon; // local (x,z) on a real street",
      "    public Vector2 spawn; public float spawnYaw;",
      "    public float centerLat, centerLon, exaggeration;",
      "    public float[,] solids; // cx,cz,halfX,halfZ,rotDeg (local)",
      "    public float[,] segs;   // x1,z1,x2,z2,halfWidth (local)",
      "    public float[][,] routes; // polylines (local x,z)",
      "    public string[] routeNames;",
      "    public float[,] junctions; // x,z (local)",
      "    public float[][,] waters; // water rings (local): not drivable",
      "    public string[] junctionLabels;",
      "    public float[,] signals; // x,z,yawDeg,kind 0=signal 1=stop",
      "    public string[] signalNames;",
      "  }",
      "  public static readonly Dictionary<string, Info> ByCity =",
      "    new Dictionary<string, Info> {"]
    for inf in infos:
        routes_cs = ",".join(
            "new float[,]{" + ",".join("{%sf,%sf}" % (x, z) for x, z in pts) + "}"
            for _, pts in inf["routes"]) or ""
        junc = [[j[0], j[1]] for j in inf["junctions"]]
        jlabels = [((j[2] + " " if j[2] else "") + (j[3] or "EXIT")).strip()
                   for j in inf["junctions"]]
        lines.append(
          '    { "%s", new Info { slug="%s", model="city_%s", radius=%sf, radiusX=%sf, radiusZ=%sf,'
          ' beacon=new Vector2(%sf,%sf), spawn=new Vector2(%sf,%sf),'
          ' spawnYaw=%sf, centerLat=%sf, centerLon=%sf, exaggeration=%sf,'
          ' solids=new float[,]%s,'
          ' segs=new float[,]%s, routes=new float[][,]%s,'
          ' routeNames=new string[]%s, junctions=new float[,]%s,'
          ' junctionLabels=new string[]%s, waters=new float[][,]%s,'
          ' signals=new float[,]%s, signalNames=new string[]%s } },' % (
            inf["name"], inf["slug"], inf["slug"], inf["radius"],
            inf["radius_x"], inf["radius_z"],
            inf["beacon"][0], inf["beacon"][1],
            inf["spawn"][0], inf["spawn"][1], inf["spawn_yaw"],
            inf["center"][0], inf["center"][1], inf["F"],
            arr2(inf["solids"]) if inf["solids"] else "{{0f,0f,0f,0f,0f}}",
            arr2(inf["segs"]) if inf["segs"] else "{{0f,0f,0f,0f,0f}}",
            "{" + routes_cs + "}",
            "{" + ",".join(json.dumps(nm) for nm, _ in inf["routes"]) + "}",
            arr2(junc) if junc else "{{0f,0f}}",
            # placeholder junction needs a placeholder label or
            # lengths mismatch (Atlanta hang 2026-12-16)
            "{" + ",".join(json.dumps(s) for s in (jlabels or ["EXIT"])) + "}",
            "{" + ",".join("new float[,]{" + ",".join(
                "{%sf,%sf}" % (x, z) for x, z in ring) + "}"
                for ring in inf.get("water_polys", [])) + "}",
            arr2(inf.get("signals") or [[0,0,0,1]]),
            "{" + ",".join(json.dumps(x) for x in
                           (inf.get("signal_names") or [""])) + "}"))
    lines += ["  };", "}"]
    path = os.path.join(ROOT, "Assets", "Scripts", "RealCities.cs")
    open(path, "w").write("\n".join(lines) + "\n")
    print(f"RealCities.cs written ({os.path.getsize(path)//1024} KB)")

def main():
    fetch_only = "--fetch-only" in sys.argv
    only = [a for a in sys.argv[1:] if not a.startswith("-")]
    infos = []
    failed = []
    for spec in CITIES:
        if only and spec[0] not in only:
            continue
        try:
            data = fetch(spec)
        except Exception as ex:
            print(f"{spec[0]}: SKIPPED ({ex})", flush=True)
            failed.append(spec[0])
            continue
        if fetch_only:
            continue
        infos.append(build_city(spec, data))
    if failed:
        print(f"cities skipped (generic fallback in game): {failed}")
    if fetch_only:
        print("fetch done")
        return
    make_facade_texture()
    if not only:
        write_csharp(infos)
        stats_path = os.path.join(CACHE, "city_stats.json")
        json.dump([{k: v for k, v in i.items()
                    if k not in ("solids", "segs", "routes")}
                   for i in infos], open(stats_path, "w"), indent=1)
        print("stats ->", stats_path)

if __name__ == "__main__":
    main()
