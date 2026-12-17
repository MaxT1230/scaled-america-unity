#!/usr/bin/env python3
"""Import REAL existing CC0 models into Assets/Resources/Models/.

Sources (all CC0 1.0, verified on source pages 2026-12-16):
  * 3DAssets.dev "Car Park and Road Vehicle Fleet" + "Road Car
    Showroom Lineup" realistic GLB cars (cdn.3dassets.dev) --
    hero taxi + traffic fleet, vertex-cluster decimated for phone
    WebGL (hero ~12k tris, traffic ~4k tris each).
  * Kenney.nl Car/City/Nature/Roads kits (CC0) -- buildings,
    houses, trees, streetlights, traffic lights, props. Colors
    baked from each kit's colormap.png into flat materials.
  * Poly Haven PBR diffuse textures (CC0) are fetched separately
    into Assets/Resources/Textures/ (asphalt/brick/concrete/grass).

Converted OBJs follow the project convention: Y up, +Z forward,
pre-mirrored X + reversed winding (Unity OBJ importer negates X),
materials named k_<rrggbb> (or paint/glass/etc.) which
GameBootstrap.PaletteMat resolves. Run with the downloaded packs:
    python3 Tools/import_real_models.py /tmp/real /tmp/kenney
"""
import hashlib, json, math, os, struct, sys
from collections import defaultdict
from PIL import Image

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
OUT = os.path.join(ROOT, "Assets", "Resources", "Models")
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from make_models import write_meta  # noqa: E402

def srgb(c):  # linear -> sRGB 0..255
    c = max(0.0, min(1.0, c))
    v = 12.92 * c if c <= 0.0031308 else 1.055 * c ** (1 / 2.4) - 0.055
    return round(v * 255)

def kmat(rgb_lin):
    return "k_%02x%02x%02x" % tuple(srgb(c) for c in rgb_lin[:3])

class Mesh:
    """tris grouped by material name; verts are (x,y,z) tuples."""
    def __init__(self):
        self.groups = defaultdict(list)  # mat -> [(a,b,c),...]
    def add(self, mat, a, b, c):
        self.groups[mat].append((a, b, c))
    def tris(self):
        return sum(len(v) for v in self.groups.values())
    def bounds(self):
        vs = [v for g in self.groups.values() for t in g for v in t]
        return tuple((min(v[i] for v in vs), max(v[i] for v in vs))
                     for i in range(3))
    def transform(self, scale=1.0, dx=0.0, dy=0.0, dz=0.0):
        m = Mesh()
        for mat, g in self.groups.items():
            for a, b, c in g:
                m.add(mat, *[(v[0]*scale+dx, v[1]*scale+dy, v[2]*scale+dz)
                             for v in (a, b, c)])
        return m
    def box(self, mat, cx, cy, cz, sx, sy, sz):
        hx, hy, hz = sx/2, sy/2, sz/2
        c = [(cx+x, cy+y, cz+z) for x, y, z in
             [(-hx,-hy,-hz),(hx,-hy,-hz),(hx,hy,-hz),(-hx,hy,-hz),
              (-hx,-hy,hz),(hx,-hy,hz),(hx,hy,hz),(-hx,hy,hz)]]
        for a, b, cc, d in [(4,5,6,7),(1,0,3,2),(5,1,2,6),
                            (0,4,7,3),(7,6,2,3),(0,1,5,4)]:
            self.add(mat, c[a], c[b], c[cc]); self.add(mat, c[a], c[cc], c[d])
    def write(self, name, note):
        os.makedirs(OUT, exist_ok=True)
        obj = [f"# {name}: {note}", f"mtllib {name}.mtl"]
        vi = 1
        for mat in sorted(self.groups):
            obj.append(f"o part_{mat}")
            obj.append(f"usemtl {mat}")
            for a, b, c in self.groups[mat]:
                ux, uy, uz = (b[0]-a[0], b[1]-a[1], b[2]-a[2])
                vx, vy, vz = (c[0]-a[0], c[1]-a[1], c[2]-a[2])
                nx, ny, nz = (uy*vz-uz*vy, uz*vx-ux*vz, ux*vy-uy*vx)
                ln = math.sqrt(nx*nx+ny*ny+nz*nz) or 1.0
                nx, ny, nz = nx/ln, ny/ln, nz/ln
                for vtx in (a, c, b):  # pre-mirror X, reverse winding
                    obj.append(f"v {-vtx[0]:.4f} {vtx[1]:.4f} {vtx[2]:.4f}")
                    obj.append(f"vn {-nx:.4f} {ny:.4f} {nz:.4f}")
                    obj.append("vt 0 0")
                obj.append(f"f {vi}/{vi}/{vi} {vi+1}/{vi+1}/{vi+1} "
                           f"{vi+2}/{vi+2}/{vi+2}")
                vi += 3
        mtl = [f"# materials for {name}"]
        for mat in sorted(self.groups):
            if mat.startswith("k_") and len(mat) == 8:
                r, g, b = (int(mat[2:4], 16)/255, int(mat[4:6], 16)/255,
                           int(mat[6:8], 16)/255)
            else:
                r, g, b = 0.7, 0.7, 0.7
            mtl += [f"newmtl {mat}", f"Kd {r:.3f} {g:.3f} {b:.3f}",
                    "Ka 0.200 0.200 0.200", "d 1.0", ""]
        for ext, lines in [("obj", obj), ("mtl", mtl)]:
            path = os.path.join(OUT, f"{name}.{ext}")
            with open(path, "w") as f:
                f.write("\n".join(lines) + "\n")
            write_meta(path, model=(ext == "obj"))
        print(f"{name}: {self.tris()} tris, bounds "
              f"{[(round(a,2), round(b,2)) for a, b in self.bounds()]}")
        return self.tris()

def decimate(mesh, target):
    """Vertex-clustering decimation to ~target tris (per material)."""
    if mesh.tris() <= target:
        return mesh
    lo, hi = 0.004, 0.6
    best = mesh
    for _ in range(14):
        cell = (lo + hi) / 2
        m = Mesh()
        for mat, g in mesh.groups.items():
            clusters = {}
            def cid(v):
                key = tuple(round(v[i] / cell) for i in range(3))
                if key not in clusters:
                    clusters[key] = [0.0, 0.0, 0.0, 0]
                c = clusters[key]
                c[0] += v[0]; c[1] += v[1]; c[2] += v[2]; c[3] += 1
                return key
            faces = []
            for a, b, c in g:
                faces.append((cid(a), cid(b), cid(c)))
            pts = {k: (v[0]/v[3], v[1]/v[3], v[2]/v[3])
                   for k, v in clusters.items()}
            seen = set()
            for ka, kb, kc in faces:
                if ka == kb or kb == kc or ka == kc:
                    continue
                key = tuple(sorted((ka, kb, kc)))
                if key in seen:
                    continue
                seen.add(key)
                m.add(mat, pts[ka], pts[kb], pts[kc])
        best = m
        if m.tris() > target:
            lo = cell
        else:
            hi = cell
        if abs(m.tris() - target) < target * 0.12:
            break
    return best

# ---------------- GLB (3DAssets.dev realistic cars) ----------------
def read_glb(path):
    d = open(path, "rb").read()
    ln = struct.unpack("<I", d[12:16])[0]
    g = json.loads(d[20:20+ln])
    off = 20 + ln
    bln = struct.unpack("<I", d[off:off+4])[0]
    blob = d[off+8:off+8+bln]
    def accessor(i):
        acc = g["accessors"][i]
        bv = g["bufferViews"][acc["bufferView"]]
        start = bv.get("byteOffset", 0) + acc.get("byteOffset", 0)
        ncomp = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}[acc["type"]]
        fmt = {5126: "f", 5123: "H", 5125: "I", 5121: "B", 5122: "h", 5120: "b"}[acc["componentType"]]
        size = struct.calcsize(fmt)
        stride = bv.get("byteStride", size * ncomp)
        out = []
        for j in range(acc["count"]):
            vals = struct.unpack_from("<" + fmt * ncomp, blob,
                                      start + j * stride)
            if acc.get("normalized"):
                mx = {"B": 255, "H": 65535, "b": 127, "h": 32767}[fmt]
                vals = tuple(max(-1.0, v / mx) for v in vals)
            out.append(vals[0] if ncomp == 1 else vals)
        return out
    return g, accessor

def node_matrix(n):
    if "matrix" in n:
        m = n["matrix"]  # column-major
        return [[m[0], m[4], m[8], m[12]], [m[1], m[5], m[9], m[13]],
                [m[2], m[6], m[10], m[14]], [0, 0, 0, 1]]
    t = n.get("translation", [0, 0, 0])
    s = n.get("scale", [1, 1, 1])
    x, y, z, w = n.get("rotation", [0, 0, 0, 1])
    r = [[1-2*(y*y+z*z), 2*(x*y-z*w), 2*(x*z+y*w)],
         [2*(x*y+z*w), 1-2*(x*x+z*z), 2*(y*z-x*w)],
         [2*(x*z-y*w), 2*(y*z+x*w), 1-2*(x*x+y*y)]]
    return [[r[i][j] * s[j] for j in range(3)] + [t[i]] for i in range(3)] + \
           [[0, 0, 0, 1]]

def mat_mul(A, B):
    return [[sum(A[i][k] * B[k][j] for k in range(4)) for j in range(4)]
            for i in range(4)]

def apply(M, v):
    return tuple(M[i][0]*v[0] + M[i][1]*v[1] + M[i][2]*v[2] + M[i][3]
                 for i in range(3))

IDENT = [[1,0,0,0],[0,1,0,0],[0,0,1,0],[0,0,0,1]]

def glb_mesh(path, want_wheels=False):
    """Returns (body Mesh, wheel Mesh or None, wheel centers)."""
    g, accessor = read_glb(path)
    mats = []
    for m in g.get("materials", []):
        pbr = m.get("pbrMetallicRoughness", {})
        col = pbr.get("baseColorFactor", [0.7, 0.7, 0.7, 1])
        name = (m.get("name") or "").lower()
        if name.startswith("paint"):
            mats.append("paint")
        elif name == "glass":
            mats.append("glass")
        elif name in ("lightwhite",):
            mats.append("headlight")
        elif name in ("lightred",):
            mats.append("taillight")
        elif name in ("lightamber",):
            mats.append("k_e67e00")
        elif name == "interior":
            mats.append(None)  # drop interior: invisible weight
        else:
            mats.append(kmat(col))
    body, wheel = Mesh(), Mesh()
    centers = []
    def walk(idx, parent_m, in_wheel):
        n = g["nodes"][idx]
        M = mat_mul(parent_m, node_matrix(n))
        name = (n.get("name") or "").lower()
        is_wheel = in_wheel or name.startswith("wheel-")
        if name.startswith("wheel-") and "/" not in name:
            centers.append(apply(M, (0, 0, 0)))
        if "mesh" in n:
            for prim in g["meshes"][n["mesh"]]["primitives"]:
                mat = mats[prim["material"]] if "material" in prim else "k_b3b3b3"
                if mat is None:
                    continue
                pos = accessor(prim["attributes"]["POSITION"])
                idxs = accessor(prim["indices"]) if "indices" in prim \
                    else list(range(len(pos)))
                tgt = wheel if is_wheel else body
                for i in range(0, len(idxs) - 2, 3):
                    a, b, c = (apply(M, pos[idxs[i+j]]) for j in range(3))
                    tgt.add(mat, a, b, c)
        for ch in n.get("children", []):
            walk(ch, M, is_wheel)
    scene = g["scenes"][g.get("scene", 0)]
    for idx in scene["nodes"]:
        walk(idx, IDENT, False)
    return body, (wheel if want_wheels else None), centers

def import_car(glb, out_name, target_len, target_tris, note,
               taxi=False):
    body, wheel, centers = glb_mesh(glb, want_wheels=taxi)
    (x0, x1), (y0, y1), (z0, z1) = body.bounds()
    scale = target_len / (z1 - z0)
    body = body.transform(scale, -(x0+x1)/2*scale, -y0*scale,
                          -(z0+z1)/2*scale)
    body = decimate(body, target_tris)
    if taxi:
        # NYC checker band sides+rear + TAXI letters on the roof sign
        (bx0, bx1), (by0, by1), (bz0, bz1) = body.bounds()
        hw = max(abs(bx0), abs(bx1))
        for sx in (-1, 1):
            for i in range(12):
                z = bz0 + 0.35 + i * ((bz1-bz0-0.7) / 12)
                body.box("checker" if i % 2 == 0 else "white",
                         sx * (hw + 0.012), 0.92, z + 0.19,
                         0.05, 0.30, 0.38)
        for i in range(7):
            x = -0.84 + i * 0.28
            body.box("checker" if i % 2 == 0 else "white",
                     x, 0.92, bz0 - 0.012, 0.27, 0.30, 0.05)
        # roof sign: find top band, put letters on rear+front faces
        top = [v for g in body.groups.values() for t in g for v in t
               if v[1] > by1 - 0.34]
        if top:
            sy = (min(v[1] for v in top) + by1) / 2
            szr = min(v[2] for v in top) - 0.03
            szf = max(v[2] for v in top) + 0.03
            letters = Mesh()
            def glyph(kind, cx, cz):
                t, d, y = 0.045, 0.04, sy
                if kind == "T":
                    letters.box("black", cx, y+0.10, cz, 0.17, t, d)
                    letters.box("black", cx, y-0.02, cz, t, 0.28, d)
                elif kind == "A":
                    letters.box("black", cx-0.07, y, cz, t, 0.30, d)
                    letters.box("black", cx+0.07, y, cz, t, 0.30, d)
                    letters.box("black", cx, y+0.12, cz, 0.17, t, d)
                    letters.box("black", cx, y-0.02, cz, 0.13, t, d)
                elif kind == "X":
                    for sgn in (-1, 1):
                        for i in range(5):
                            letters.box("black", cx + sgn*(i-2)*0.035,
                                        y + (i-2)*0.065, cz, 0.055, 0.075, d)
                else:
                    letters.box("black", cx, y+0.11, cz, 0.14, t, d)
                    letters.box("black", cx, y, cz, t, 0.26, d)
                    letters.box("black", cx, y-0.11, cz, 0.14, t, d)
            for i, kind in enumerate("TAXI"):
                glyph(kind, -0.36 + i * 0.24, szr)
                glyph(kind, 0.36 - i * 0.24, szf)
            for mat, g in letters.groups.items():
                body.groups[mat].extend(g)
    body.write(out_name, note)
    wc = [(round((c[0]-(x0+x1)/2)*scale, 3),
           round((c[1]-y0)*scale, 3),
           round((c[2]-(z0+z1)/2)*scale, 3)) for c in centers]
    print(f"  wheel centers {out_name}: {wc}")
    if taxi and wheel is not None and centers:
        # one hero wheel from the taxi's own front wheel, centered
        cx, cy, cz = centers[0]
        wm = Mesh()
        for mat, g in wheel.groups.items():
            for a, b, c in g:
                if abs((a[2]+b[2]+c[2])/3 - cz) < 0.45 and \
                   abs((a[0]+b[0]+c[0])/3 - cx) < 0.45:
                    wm.add(mat, a, b, c)
        wm = wm.transform(scale, -cx*scale, -cy*scale, -cz*scale)
        wm = decimate(wm, 1400)
        wm.write("wheel", "3DAssets.dev taxi wheel (CC0), decimated")
        print(f"  wheel bounds {[(round(a,3),round(b,3)) for a,b in wm.bounds()]}")
    return wc

# ---------------- Kenney OBJ (buildings/trees/props) ----------------
def kenney_mesh(obj_path, groups=None):
    tex_path = os.path.join(os.path.dirname(obj_path),
                            "Textures", "colormap.png")
    tex = Image.open(tex_path).convert("RGB") if os.path.exists(tex_path) else None
    tw, th = tex.size if tex else (0, 0)
    mtl_cols = {}
    mtl_path = obj_path[:-4] + ".mtl"
    if os.path.exists(mtl_path):
        cur = None
        for line in open(mtl_path, errors="ignore"):
            q = line.split()
            if len(q) > 1 and q[0] == "newmtl":
                cur = q[1]
            elif cur and len(q) > 3 and q[0] == "Kd":
                mtl_cols[cur] = "k_%02x%02x%02x" % tuple(
                    round(float(x) * 255) for x in q[1:4])
    verts, uvs, faces = [], [], []
    group = ""; cur_mat = None
    for line in open(obj_path, errors="ignore"):
        p = line.split()
        if not p:
            continue
        if p[0] == "usemtl":
            cur_mat = p[1] if len(p) > 1 else None
        elif p[0] in ("g", "o"):
            group = p[1] if len(p) > 1 else ""
        elif p[0] == "v":
            verts.append(tuple(map(float, p[1:4])))
        elif p[0] == "vt":
            uvs.append(tuple(map(float, p[1:3])))
        elif p[0] == "f":
            if groups is not None and group not in groups:
                continue
            idx = []
            for tok in p[1:]:
                bits = tok.split("/")
                vi = int(bits[0]) - 1
                ti = int(bits[1]) - 1 if len(bits) > 1 and bits[1] else None
                idx.append((vi, ti))
            for i in range(1, len(idx) - 1):
                faces.append((idx[0], idx[i], idx[i+1], cur_mat))
    m = Mesh()
    for tri in faces:
        pts = [verts[vi] for vi, _ in tri[:3]]
        us = [uvs[ti] for _, ti in tri[:3] if ti is not None and ti < len(uvs)]
        if tex and us:
            u = sum(q[0] for q in us) / len(us) % 1.0
            v = sum(q[1] for q in us) / len(us) % 1.0
            px = tex.getpixel((min(tw-1, int(u*tw)),
                               min(th-1, int((1-v)*th))))
            mat = "k_%02x%02x%02x" % px
        else:
            mat = mtl_cols.get(tri[3], "k_b3b3b3")
        m.add(mat, *pts)
    return m

def import_kenney(pack_dir, src, out_name, scale, note, groups=None,
                  target_h=None, ground=True, max_tris=0):
    path = os.path.join(pack_dir, "Models", "OBJ format", src + ".obj")
    if not os.path.exists(path):
        print(f"  MISSING {path}")
        return
    m = kenney_mesh(path, groups)
    (x0, x1), (y0, y1), (z0, z1) = m.bounds()
    if target_h:
        scale = target_h / max(0.01, y1 - y0)
    if max_tris:
        m = decimate(m, max_tris)
    m = m.transform(scale, -(x0+x1)/2*scale,
                    (-y0*scale if ground else -(y0+y1)/2*scale),
                    -(z0+z1)/2*scale)
    m.write(out_name, note)

def main():
    real = sys.argv[1] if len(sys.argv) > 1 else "/tmp/real"
    ken = sys.argv[2] if len(sys.argv) > 2 else "/tmp/kenney"
    note = "3DAssets.dev CC0 realistic car, decimated for phone WebGL"
    import_car(f"{real}/32522.glb", "taxi_body", 5.6, 12000, note, taxi=True)
    import_car(f"{real}/32490.glb", "car_sedan", 5.4, 4200, note)
    import_car(f"{real}/32500.glb", "car_suv", 5.5, 4200, note)
    import_car(f"{real}/32508.glb", "car_pickup", 5.8, 4200, note)
    import_car(f"{real}/32511.glb", "car_van", 5.9, 4200, note)
    import_car(f"{real}/32486.glb", "car_hatch", 4.9, 4200, note)
    import_car(f"{real}/32533.glb", "car_truck", 7.6, 4600, note)
    import_car(f"{real}/32521.glb", "car_bus", 7.2, 4600, note)

    kn = "Kenney CC0 kit model, colormap baked to flat materials"
    comm = os.path.join(ken, "city-kit-commercial")
    for ch in "abcdefghijklmn":
        import_kenney(comm, f"building-{ch}", f"kb_{ch}", 11.0, kn, max_tris=1900)
    for ch in "abcde":
        import_kenney(comm, f"building-skyscraper-{ch}", f"ks_{ch}", 11.0, kn, max_tris=2300)
    sub = os.path.join(ken, "city-kit-suburban")
    for ch in "abcdefghijkl":
        import_kenney(sub, f"building-type-{ch}", f"kh_{ch}", 11.0, kn, max_tris=1500)
    nat = os.path.join(ken, "nature-kit")
    import_kenney(nat, "tree_oak", "tree", 1.0, kn, target_h=9.0)
    import_kenney(nat, "tree_default", "tree2", 1.0, kn, target_h=8.0)
    import_kenney(nat, "tree_palm", "palm", 1.0, kn, target_h=10.0)
    import_kenney(nat, "tree_pineTallA_detailed", "pine", 1.0, kn,
                  target_h=11.0)
    import_kenney(nat, "cactus_tall", "cactus", 1.0, kn, target_h=6.0)
    roads = os.path.join(ken, "city-kit-roads")
    import_kenney(roads, "light-curved", "streetlight", 1.0, kn,
                  target_h=9.0)
    import_kenney(roads, "traffic-light", "traffic_light", 1.0, kn,
                  target_h=7.5)
    import_kenney(roads, "construction-cone", "cone", 1.0, kn,
                  target_h=1.1)
    import_kenney(roads, "dumpster", "dumpster", 1.0, kn, target_h=2.2)
    import_kenney(roads, "road-sign-stop", "stop_sign", 1.0, kn,
                  target_h=3.4)

if __name__ == "__main__":
    main()

# NOTE (2026-12-16): after import, tree/tree2/pine/palm/cactus
# materials were recolored from Kenney mint/orange (k_29c9ab /
# k_e28357 etc.) to realistic palette keys (leaves/leaves2/pine/
# palm/cactus/trunk) in the shipped OBJ+MTL files. Re-apply that
# rename if these models are ever re-imported.
