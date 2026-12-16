#!/usr/bin/env python3
"""Author the Scaled America 3D models as real OBJ+MTL assets.

Max asked for models instead of building everything from code
primitives. This script generates proper modeled geometry (lofted
car bodies, lathed wheels, setback towers with window grids, shaped
landmarks) into Assets/Resources/Models/. Run it any time:

    python3 Tools/make_models.py

Conventions (Unity): Y up, +Z forward (car nose +Z), units = game
units. Every part is its own OBJ object named  partname_materialkey
(e.g. body_paint, cabin_glass). GameBootstrap loads the model with
Resources.Load<GameObject>("Models/<name>"), instantiates it, and
assigns palette materials by the materialkey suffix, so "paint"
parts can be recolored per car/building. The MTL carries matching
colors so the models also look right in external viewers.
"""
import hashlib
import math
import os

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
OUT = os.path.join(ROOT, "Assets", "Resources", "Models")

# materialkey -> (r, g, b) for the MTL (code palette mirrors this)
PALETTE = {
    "paint": (1.00, 0.78, 0.05), "glass": (0.08, 0.16, 0.26),
    "tire": (0.05, 0.05, 0.06), "hub": (0.75, 0.76, 0.78),
    "chrome": (0.72, 0.74, 0.78), "black": (0.07, 0.07, 0.08),
    "white": (0.96, 0.96, 0.94), "checker": (0.05, 0.05, 0.05),
    "sign": (1.00, 0.98, 0.90), "headlight": (1.00, 0.95, 0.70),
    "taillight": (0.90, 0.12, 0.12), "grille": (0.16, 0.17, 0.20),
    "wall": (0.72, 0.68, 0.62), "brick": (0.62, 0.34, 0.26),
    "roof": (0.30, 0.30, 0.34), "trim": (0.88, 0.86, 0.80),
    "window": (0.14, 0.24, 0.38), "door": (0.36, 0.22, 0.14),
    "concrete": (0.62, 0.62, 0.64), "steel": (0.55, 0.58, 0.62),
    "copper": (0.30, 0.75, 0.65), "gold": (1.00, 0.75, 0.20),
    "orange": (0.85, 0.30, 0.12), "red": (0.78, 0.16, 0.14),
    "blue": (0.16, 0.34, 0.72), "cream": (0.94, 0.88, 0.74),
    "teal": (0.10, 0.55, 0.55), "green": (0.20, 0.55, 0.28),
    "leaves": (0.22, 0.52, 0.26), "trunk": (0.40, 0.28, 0.18),
    "rock": (0.50, 0.48, 0.50), "snow": (0.97, 0.97, 0.99),
    "skin": (0.96, 0.76, 0.60), "shirt": (0.20, 0.45, 0.95),
    "pants": (0.18, 0.20, 0.32), "hair": (0.16, 0.10, 0.06),
    "suitcase": (0.60, 0.35, 0.15), "beacon": (0.10, 0.95, 0.30),
    "lamp": (1.00, 0.90, 0.55), "signboard": (0.08, 0.42, 0.24),
    "pink": (0.90, 0.20, 0.45), "sand": (0.82, 0.72, 0.50),
}


def vsub(a, b): return (a[0]-b[0], a[1]-b[1], a[2]-b[2])
def vcross(a, b): return (a[1]*b[2]-a[2]*b[1], a[2]*b[0]-a[0]*b[2],
                          a[0]*b[1]-a[1]*b[0])
def vnorm(a):
    l = math.sqrt(sum(c*c for c in a)) or 1.0
    return (a[0]/l, a[1]/l, a[2]/l)


class Part:
    """One named, single-material chunk of a model."""
    def __init__(self, name, mat):
        self.name, self.mat = name, mat
        self.tris = []          # list of (p1, p2, p3), CCW from outside

    def tri(self, a, b, c):
        self.tris.append((a, b, c))

    def quad(self, a, b, c, d):
        self.tri(a, b, c); self.tri(a, c, d)

    def box(self, cx, cy, cz, sx, sy, sz, rot_y=0.0):
        hx, hy, hz = sx/2, sy/2, sz/2
        cs, sn = math.cos(rot_y), math.sin(rot_y)
        def p(x, y, z):
            return (cx + x*cs + z*sn, cy + y, cz - x*sn + z*cs)
        # corners: x right, y up, z forward
        c = [p(-hx,-hy,-hz), p(hx,-hy,-hz), p(hx,hy,-hz), p(-hx,hy,-hz),
             p(-hx,-hy, hz), p(hx,-hy, hz), p(hx,hy, hz), p(-hx,hy, hz)]
        for a, b, cc, d in [(4,5,6,7), (1,0,3,2), (5,1,2,6),
                            (0,4,7,3), (7,6,2,3), (0,1,5,4)]:
            self.quad(c[a], c[b], c[cc], c[d])

    def bevel_box(self, cx, cy, cz, sx, sy, sz, bev=0.12):
        """Box with chamfered vertical edges + top edge (modeled, not raw cube)."""
        hx, hz = sx/2, sz/2
        b = min(bev, hx*0.45, hz*0.45)
        ring = [(-hx+b,-hz),(hx-b,-hz),(hx,-hz+b),(hx,hz-b),
                (hx-b,hz),(-hx+b,hz),(-hx,hz-b),(-hx,-hz+b)]
        y0, y1 = cy-sy/2, cy+sy/2
        bot = [(cx+x, y0, cz+z) for x, z in ring]
        mid = [(cx+x, y1-b, cz+z) for x, z in ring]
        top = [(cx+x*0.94, y1, cz+z*0.94) for x, z in ring]
        n = len(ring)
        for i in range(n):
            j = (i+1) % n
            self.quad(bot[i], bot[j], mid[j], mid[i])
            self.quad(mid[i], mid[j], top[j], top[i])
        ctr_b, ctr_t = (cx, y0, cz), (cx, y1, cz)
        for i in range(n):
            j = (i+1) % n
            self.tri(ctr_b, bot[j], bot[i])
            self.tri(ctr_t, top[i], top[j])

    def prism_roof(self, cx, cy, cz, sx, sy, sz, ridge_along_z=True):
        """Pitched roof prism; cy is eave height, sy rise."""
        hx, hz = sx/2, sz/2
        if ridge_along_z:
            a=(-hx,0,-hz); b=(hx,0,-hz); c=(hx,0,hz); d=(-hx,0,hz)
            e=(0,sy,-hz); f=(0,sy,hz)
            pts=[a,b,c,d,e,f]
            faces=[(0,1,4),(3,5,2),(1,2,5,4),(3,0,4,5),(0,3,2,1)]
        else:
            a=(-hx,0,-hz); b=(hx,0,-hz); c=(hx,0,hz); d=(-hx,0,hz)
            e=(-hx,sy,0); f=(hx,sy,0)
            pts=[a,b,c,d,e,f]
            faces=[(1,2,5),(0,4,3),(2,3,4,5),(0,1,5,4),(0,3,2,1)]
        w=[(cx+x,cy+y,cz+z) for x,y,z in pts]
        for f in faces:
            if len(f)==3: self.tri(w[f[0]],w[f[1]],w[f[2]])
            else: self.quad(w[f[0]],w[f[1]],w[f[2]],w[f[3]])

    def cylinder(self, cx, cy, cz, r0, r1, h, seg=14, axis="y"):
        """Tapered cylinder/frustum, capped. axis y (up) or x or z."""
        def ring(r, t):
            pts=[]
            for i in range(seg):
                a=2*math.pi*i/seg; ca,sa=math.cos(a),math.sin(a)
                if axis=="y": pts.append((cx+r*ca, cy+t, cz+r*sa))
                elif axis=="x": pts.append((cx+t, cy+r*ca, cz+r*sa))
                else: pts.append((cx+r*ca, cy+r*sa, cz+t))
            return pts
        lo, hi = ring(r0,-h/2), ring(r1,h/2)
        clo = (cx,cy-h/2,cz) if axis=="y" else ((cx-h/2,cy,cz) if axis=="x" else (cx,cy,cz-h/2))
        chi = (cx,cy+h/2,cz) if axis=="y" else ((cx+h/2,cy,cz) if axis=="x" else (cx,cy,cz+h/2))
        for i in range(seg):
            j=(i+1)%seg
            if axis=="y":
                self.quad(lo[i],lo[j],hi[j],hi[i])
                self.tri(clo,lo[j],lo[i]); self.tri(chi,hi[i],hi[j])
            elif axis=="x":
                self.quad(lo[j],lo[i],hi[i],hi[j])
                self.tri(clo,lo[i],lo[j]); self.tri(chi,hi[j],hi[i])
            else:
                self.quad(lo[j],lo[i],hi[i],hi[j])
                self.tri(clo,lo[i],lo[j]); self.tri(chi,hi[j],hi[i])

    def tube(self, p1, p2, r, seg=10, r2=None):
        """Cylinder between two points (limbs, cables, arch segments)."""
        axis = vnorm(vsub(p2,p1))
        ref = (0,1,0) if abs(axis[1])<0.9 else (1,0,0)
        u = vnorm(vcross(ref,axis)); v = vcross(axis,u)
        r2 = r if r2 is None else r2
        def ring(p, rr):
            return [(p[0]+rr*(math.cos(2*math.pi*i/seg)*u[0]+math.sin(2*math.pi*i/seg)*v[0]),
                     p[1]+rr*(math.cos(2*math.pi*i/seg)*u[1]+math.sin(2*math.pi*i/seg)*v[1]),
                     p[2]+rr*(math.cos(2*math.pi*i/seg)*u[2]+math.sin(2*math.pi*i/seg)*v[2]))
                    for i in range(seg)]
        a,b = ring(p1,r), ring(p2,r2)
        for i in range(seg):
            j=(i+1)%seg
            self.quad(a[i],a[j],b[j],b[i])
            self.tri(p1,a[j],a[i]); self.tri(p2,b[i],b[j])

    def sphere(self, cx, cy, cz, r, seg=14, rings=10, sy=1.0):
        def pt(i,j):
            th=math.pi*j/rings; ph=2*math.pi*i/seg
            return (cx+r*math.sin(th)*math.cos(ph), cy+r*sy*math.cos(th),
                    cz+r*math.sin(th)*math.sin(ph))
        for j in range(rings):
            for i in range(seg):
                self.quad(pt(i,j+1),pt(i+1,j+1),pt(i+1,j),pt(i,j))

    def loft(self, sections):
        """sections: list of (z, [(x,y),...]) same point count, CCW in XY.
        Connects consecutive rings and caps both ends."""
        rings=[[(x,y,z) for x,y in pts] for z,pts in sections]
        n=len(sections[0][1])
        for s in range(len(rings)-1):
            for i in range(n):
                j=(i+1)%n
                self.quad(rings[s][i],rings[s][j],rings[s+1][j],rings[s+1][i])
        for ring, flip in [(rings[0],True),(rings[-1],False)]:
            cx=sum(p[0] for p in ring)/n; cy=sum(p[1] for p in ring)/n
            ctr=(cx,cy,ring[0][2])
            for i in range(n):
                j=(i+1)%n
                if flip: self.tri(ctr,ring[j],ring[i])
                else: self.tri(ctr,ring[i],ring[j])

    def lathe_x(self, profile, seg=18):
        """Revolve (x, radius) profile around the X axis (wheels)."""
        rings=[]
        for x,r in profile:
            rings.append([(x, r*math.cos(2*math.pi*i/seg),
                           r*math.sin(2*math.pi*i/seg)) for i in range(seg)])
        for s in range(len(rings)-1):
            for i in range(seg):
                j=(i+1)%seg
                self.quad(rings[s][j],rings[s][i],rings[s+1][i],rings[s+1][j])


class Model:
    def __init__(self, name):
        self.name=name; self.parts=[]
    def part(self, name, mat):
        p=Part(name,mat); self.parts.append(p); return p
    def write(self):
        os.makedirs(OUT, exist_ok=True)
        obj=[f"# Scaled America model: {self.name} (Tools/make_models.py)",
             f"mtllib {self.name}.mtl"]
        vi=1
        for p in self.parts:
            if not p.tris: continue
            obj.append(f"o {p.name}_{p.mat}")
            obj.append(f"usemtl {p.mat}")
            for a,b,c in p.tris:
                n=vnorm(vcross(vsub(b,a),vsub(c,a)))
                for vtx in (a,b,c):
                    obj.append(f"v {vtx[0]:.4f} {vtx[1]:.4f} {vtx[2]:.4f}")
                    obj.append(f"vn {n[0]:.4f} {n[1]:.4f} {n[2]:.4f}")
                    obj.append("vt 0 0")
                obj.append(f"f {vi}/{vi}/{vi} {vi+1}/{vi+1}/{vi+1} {vi+2}/{vi+2}/{vi+2}")
                vi+=3
        mats=sorted({p.mat for p in self.parts if p.tris})
        mtl=[f"# materials for {self.name}"]
        for m in mats:
            r,g,b=PALETTE.get(m,(0.7,0.7,0.7))
            mtl += [f"newmtl {m}", f"Kd {r:.3f} {g:.3f} {b:.3f}",
                    "Ka 0.200 0.200 0.200", "Ks 0.100 0.100 0.100",
                    "Ns 24", "d 1.0", ""]
        for ext,lines in [("obj",obj),("mtl",mtl)]:
            path=os.path.join(OUT,f"{self.name}.{ext}")
            with open(path,"w") as f: f.write("\n".join(lines)+"\n")
            write_meta(path, model=(ext=="obj"))
        tris=sum(len(p.tris) for p in self.parts)
        print(f"{self.name}: {len(self.parts)} parts, {tris} tris")
        return tris


def write_meta(path, model=False):
    guid=hashlib.md5(("scaled-america:"+os.path.basename(path)).encode()).hexdigest()
    if model:
        body=f"""fileFormatVersion: 2
guid: {guid}
ModelImporter:
  serializedVersion: 22200
  internalIDToNameTable: []
  externalObjects: {{}}
  materials:
    materialImportMode: 0
    materialName: 0
    materialSearch: 1
    materialLocation: 1
  meshes:
    lODScreenPercentages: []
    globalScale: 1
    meshCompression: 0
    addColliders: 0
    useSRGBMaterialColor: 1
    sortHierarchyByName: 0
    importVisibility: 1
    importBlendShapes: 1
    importCameras: 0
    importLights: 0
    nodeNameCollisionStrategy: 1
    fileIdsGeneration: 2
    swapUVChannels: 0
    generateSecondaryUV: 0
    useFileUnits: 1
    keepQuads: 0
    weldVertices: 1
    bakeAxisConversion: 0
    preserveHierarchy: 1
    skinWeightsMode: 0
    maxBonesPerVertex: 4
    minBoneWeight: 0.001
    optimizeBones: 1
    meshOptimizationFlags: -1
    indexFormat: 0
    secondaryUVAngleDistortion: 8
    secondaryUVAreaDistortion: 15
    secondaryUVHardAngle: 88
    secondaryUVPackMargin: 4
    useFileScale: 1
  tangentSpace:
    normalSmoothAngle: 60
    normalImportMode: 0
    tangentImportMode: 3
    legacyComputeAllNormalsFromSmoothingGroupsWhenMeshHasBlendShapes: 0
    blendShapeNormalImportMode: 0
    normalCalculationMode: 4
  referencedClips: []
  importAnimation: 0
  animationType: 2
  humanoidOversampling: 1
  avatarSetup: 0
  addHumanoidExtraRootOnlyWhenUsingAvatar: 1
  importAnimatedCustomProperties: 0
  importConstraints: 0
  animationCompression: 1
  animationRotationError: 0.5
  animationPositionError: 0.5
  animationScaleError: 0.5
  animationWrapMode: 0
  extraExposedTransformPaths: []
  extraUserProperties: []
  clipAnimations: []
  isReadable: 0
  assetBundleName:
  assetBundleVariant:
"""
    else:
        body=f"""fileFormatVersion: 2
guid: {guid}
DefaultImporter:
  externalObjects: {{}}
  userData:
  assetBundleName:
  assetBundleVariant:
"""
    with open(path+".meta","w") as f: f.write(body)


def folder_meta():
    guid=hashlib.md5(b"scaled-america:Models").hexdigest()
    with open(OUT+".meta","w") as f:
        f.write(f"""fileFormatVersion: 2
guid: {guid}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData:
  assetBundleName:
  assetBundleVariant:
""")


# ---------------------------------------------------------------- cars
def car_section(z, hw, yb, yt, shoulder=0.80):
    """Rounded car cross-section ring (x,y), CCW seen from +Z."""
    return (z, [(-hw*0.82,yb),(-hw,yb+0.16),(-hw,yt-0.20),
                (-hw*shoulder,yt),(hw*shoulder,yt),(hw,yt-0.20),
                (hw,yb+0.16),(hw*0.82,yb)])

def add_wheel_arches(m, zf, zr, hw):
    arch=m.part("arches","black")
    for sx in (-1,1):
        for z in (zf,zr):
            arch.cylinder(sx*(hw-0.02),0.38,z,0.46,0.46,0.10,seg=16,axis="x")

def add_car_details(m, hw, zf, zr, front_y=0.72, taxi=False):
    bump=m.part("bumpers","chrome")
    bump.bevel_box(0,0.40,zf+0.86,1.96,0.30,0.24,0.08)
    bump.bevel_box(0,0.40,zr-0.86,1.96,0.30,0.24,0.08)
    hl=m.part("headlights","headlight")
    tl=m.part("taillights","taillight")
    for sx in (-1,1):
        hl.cylinder(sx*0.62,front_y,zf+0.80,0.15,0.15,0.08,seg=12,axis="z")
        tl.box(sx*0.66,0.74,zr-0.80,0.44,0.20,0.07)
    gr=m.part("grille","grille")
    gr.box(0,0.62,zf+0.82,0.78,0.30,0.06)
    for i in range(5):
        gr.box(0,0.52+i*0.055,zf+0.86,0.70,0.022,0.02)
    mir=m.part("mirrors","black")
    for sx in (-1,1):
        mir.tube((sx*hw,1.18,0.72),(sx*(hw+0.16),1.26,0.72),0.035,seg=8)
        mir.bevel_box(sx*(hw+0.20),1.28,0.72,0.10,0.20,0.30,0.04)
    if taxi:
        chk=m.part("checker","checker")
        wht=m.part("checkerw","white")
        for sx in (-1,1):
            for i in range(9):
                z=-1.80+i*0.45
                (chk if i%2==0 else wht).box(sx*(hw+0.012),0.62,z,0.03,0.30,0.44)
                (wht if i%2==0 else chk).box(sx*(hw+0.012),0.92,z,0.03,0.28,0.44)
        sign=m.part("roofsign","sign")
        sign.bevel_box(0,1.86,-0.20,1.15,0.42,0.55,0.08)
        base=m.part("signbase","black")
        base.box(0,1.62,-0.20,0.70,0.10,0.40)

def make_taxi():
    m=Model("taxi_body")
    body=m.part("body","paint")
    body.loft([car_section(-2.20,0.86,0.30,0.92),
               car_section(-1.95,0.95,0.24,1.00),
               car_section(-0.90,0.97,0.22,1.02),
               car_section( 0.55,0.97,0.22,1.00),
               car_section( 1.45,0.95,0.24,0.94),
               car_section( 2.05,0.90,0.28,0.86),
               car_section( 2.28,0.80,0.34,0.78)])
    cab=m.part("cabin","glass")
    cab.loft([car_section(-1.28,0.72,0.98,1.28,0.62),
              car_section(-0.95,0.82,0.98,1.56,0.72),
              car_section( 0.35,0.84,0.98,1.60,0.74),
              car_section( 0.85,0.78,0.98,1.34,0.66),
              car_section( 1.05,0.66,0.98,1.12,0.58)])
    roof=m.part("roof","paint")
    roof.loft([car_section(-0.98,0.76,1.52,1.64,0.80),
               car_section( 0.38,0.78,1.54,1.66,0.80),
               car_section( 0.72,0.70,1.42,1.52,0.78)])
    add_wheel_arches(m,1.45,-1.45,0.97)
    add_car_details(m,0.97,1.45,-1.45,taxi=True)
    return m

def make_wheel():
    m=Model("wheel")
    tire=m.part("tire","tire")
    tire.lathe_x([(-0.13,0.20),(-0.15,0.30),(-0.13,0.365),(-0.06,0.39),
                  (0.06,0.39),(0.13,0.365),(0.15,0.30),(0.13,0.20)],seg=20)
    hub=m.part("hub","hub")
    hub.lathe_x([(-0.16,0.02),(-0.16,0.20),(-0.10,0.23),(0.10,0.23),
                 (0.16,0.20),(0.16,0.02)],seg=16)
    for sx in (-1,1):
        for i in range(5):
            a=2*math.pi*i/5
            hub.box(sx*0.155,0.11*math.cos(a),0.11*math.sin(a),
                    0.03,0.20,0.07)
    cap=m.part("cap","chrome")
    cap.cylinder(0,0,0,0.07,0.07,0.34,seg=10,axis="x")
    return m

def make_sedan():
    m=Model("car_sedan")
    body=m.part("body","paint")
    body.loft([car_section(-2.15,0.84,0.30,0.88),
               car_section(-1.80,0.93,0.24,0.96),
               car_section(-0.60,0.95,0.22,0.98),
               car_section( 0.70,0.95,0.22,0.96),
               car_section( 1.60,0.92,0.25,0.88),
               car_section( 2.22,0.78,0.34,0.76)])
    cab=m.part("cabin","glass")
    cab.loft([car_section(-1.15,0.68,0.94,1.20,0.60),
              car_section(-0.80,0.80,0.94,1.48,0.70),
              car_section( 0.30,0.82,0.94,1.52,0.72),
              car_section( 0.90,0.72,0.94,1.22,0.62)])
    roof=m.part("roof","paint")
    roof.loft([car_section(-0.82,0.74,1.44,1.56,0.80),
               car_section( 0.32,0.76,1.46,1.58,0.80)])
    add_wheel_arches(m,1.42,-1.42,0.95)
    add_car_details(m,0.95,1.42,-1.42)
    return m

def make_suv():
    m=Model("car_suv")
    body=m.part("body","paint")
    body.loft([car_section(-2.25,0.90,0.34,1.06),
               car_section(-1.95,0.98,0.28,1.12),
               car_section( 0.40,0.99,0.26,1.12),
               car_section( 1.50,0.97,0.28,1.04),
               car_section( 2.20,0.86,0.36,0.94)])
    cab=m.part("cabin","glass")
    cab.loft([car_section(-2.05,0.84,1.08,1.72,0.78),
              car_section(-1.70,0.90,1.08,1.82,0.82),
              car_section( 0.55,0.90,1.08,1.84,0.82),
              car_section( 1.10,0.84,1.08,1.44,0.74),
              car_section( 1.35,0.74,1.08,1.18,0.66)])
    roof=m.part("roof","paint")
    roof.loft([car_section(-1.85,0.86,1.78,1.90,0.86),
               car_section( 0.60,0.86,1.80,1.92,0.86),
               car_section( 0.95,0.80,1.60,1.70,0.84)])
    rack=m.part("rack","black")
    for sx in (-1,1):
        rack.box(sx*0.55,1.96,-0.60,0.08,0.07,2.20)
    add_wheel_arches(m,1.48,-1.48,0.99)
    add_car_details(m,0.99,1.48,-1.48,front_y=0.84)
    return m

def make_pickup():
    m=Model("car_pickup")
    body=m.part("body","paint")
    body.loft([car_section(-2.30,0.88,0.32,0.98),
               car_section(-2.00,0.96,0.26,1.04),
               car_section( 0.20,0.97,0.24,1.04),
               car_section( 1.55,0.95,0.26,0.98),
               car_section( 2.25,0.84,0.34,0.88)])
    bed=m.part("bed","black")
    bed.box(0,0.92,-1.55,1.55,0.10,1.55)
    for sx in (-1,1):
        bed.box(sx*0.83,1.06,-1.55,0.12,0.34,1.60)
    bed.box(0,1.06,-2.32,1.78,0.34,0.10)
    cab=m.part("cabin","glass")
    cab.loft([car_section(-0.55,0.80,1.00,1.62,0.76),
              car_section(-0.30,0.86,1.00,1.72,0.80),
              car_section( 0.75,0.86,1.00,1.74,0.80),
              car_section( 1.20,0.78,1.00,1.32,0.70)])
    roof=m.part("roof","paint")
    roof.loft([car_section(-0.45,0.82,1.68,1.80,0.84),
               car_section( 0.80,0.82,1.70,1.82,0.84)])
    add_wheel_arches(m,1.50,-1.50,0.97)
    add_car_details(m,0.97,1.50,-1.50,front_y=0.80)
    return m

def make_van():
    m=Model("car_van")
    body=m.part("body","paint")
    body.loft([car_section(-2.35,0.90,0.32,1.78,0.88),
               car_section(-2.05,0.97,0.26,1.90,0.90),
               car_section( 0.90,0.98,0.24,1.92,0.90),
               car_section( 1.70,0.94,0.28,1.55,0.84),
               car_section( 2.25,0.84,0.36,1.05,0.78)])
    cab=m.part("cabin","glass")
    cab.loft([car_section( 0.95,0.88,1.18,1.86,0.86),
              car_section( 1.55,0.86,1.10,1.62,0.82),
              car_section( 1.95,0.80,1.02,1.28,0.76)])
    stripe=m.part("stripe","white")
    for sx in (-1,1):
        stripe.box(sx*0.985,0.86,-0.60,0.03,0.34,3.10)
    add_wheel_arches(m,1.52,-1.55,0.98)
    add_car_details(m,0.98,1.52,-1.55,front_y=0.92)
    return m


# ------------------------------------------------------------ buildings
def window_grid(part, hw, hd, y0, y1, cols, rows, inset=0.03):
    """Window quads slightly proud of all four walls (one part)."""
    if rows < 1 or cols < 1: return
    wh = (y1-y0)/rows
    for side in range(4):
        w = hw if side in (0,1) else hd
        for c in range(cols):
            u0 = -w + (c+0.22)*(2*w/cols); u1 = -w + (c+0.78)*(2*w/cols)
            for r in range(rows):
                v0 = y0 + r*wh + wh*0.24; v1 = y0 + r*wh + wh*0.76
                if side==0:   # +Z front
                    part.quad((u0,v0,hd+inset),(u1,v0,hd+inset),
                              (u1,v1,hd+inset),(u0,v1,hd+inset))
                elif side==1: # -Z back
                    part.quad((u1,v0,-hd-inset),(u0,v0,-hd-inset),
                              (u0,v1,-hd-inset),(u1,v1,-hd-inset))
                elif side==2: # +X
                    part.quad((hw+inset,v0,u1),(hw+inset,v0,u0),
                              (hw+inset,v1,u0),(hw+inset,v1,u1))
                else:         # -X
                    part.quad((-hw-inset,v0,u0),(-hw-inset,v0,u1),
                              (-hw-inset,v1,u1),(-hw-inset,v1,u0))

def make_tower():
    m=Model("building_tower")   # 10x10 footprint, 60 tall, setbacks
    wall=m.part("walls","paint"); win=m.part("windows","window")
    trim=m.part("trim","trim"); roof=m.part("roof","roof")
    tiers=[(5.0,0,26),(4.2,26,44),(3.3,44,56)]
    for hw,y0,y1 in tiers:
        wall.bevel_box(0,(y0+y1)/2,0,hw*2,y1-y0,hw*2,0.35)
        window_grid(win,hw,hw,y0+1.2,y1-1.0,max(3,int(hw*1.4)),
                    max(3,int((y1-y0)/3.2)))
        trim.box(0,y1+0.25,0,hw*2+0.5,0.5,hw*2+0.5)
    roof.bevel_box(0,57.6,0,5.4,3.2,5.4,0.3)
    trim.cylinder(0,62.5,0,0.10,0.03,7,seg=8)
    door=m.part("entrance","door")
    door.box(0,2.2,5.06,3.2,4.4,0.18)
    trim.box(0,4.9,5.7,4.6,0.35,1.6)
    return m

def make_brick():
    m=Model("building_brick")   # 10x10, 24 tall walk-up
    wall=m.part("walls","brick"); win=m.part("windows","window")
    trim=m.part("trim","trim"); roof=m.part("roof","roof")
    wall.bevel_box(0,12,0,10,24,10,0.3)
    window_grid(win,5,5,3.4,22.6,4,6)
    for y in (6.2,12.2,18.2):
        trim.box(0,y,0,10.45,0.45,10.45)
    trim.box(0,24.35,0,10.7,0.7,10.7)
    roof.box(0,24.9,0,9.4,0.5,9.4)
    door=m.part("entrance","door")
    door.box(0,2.0,5.08,2.0,4.0,0.2)
    trim.box(0,0.5,6.1,3.4,1.0,2.2)          # stoop
    trim.box(0,4.6,5.35,3.0,0.4,0.9)
    fire=m.part("fireescape","black")
    for lvl in range(3):
        y=7.5+lvl*6
        fire.box(-2.4,y,5.55,4.4,0.14,1.0)
        for i in range(6):
            fire.box(-4.4+i*0.8,y+0.55,6.0,0.07,1.1,0.07)
    return m

def make_glass():
    m=Model("building_glass")   # 10x10, 48 tall glass office
    wall=m.part("walls","paint"); win=m.part("windows","window")
    trim=m.part("trim","steel"); roof=m.part("roof","roof")
    wall.bevel_box(0,24,0,10,48,10,0.5)
    window_grid(win,5,5,2.0,46.5,6,14,inset=0.05)
    for sx in (-1,1):
        for sz in (-1,1):
            trim.box(sx*4.9,24,sz*4.9,0.55,48,0.55)
    trim.box(0,48.4,0,10.6,0.8,10.6)
    roof.bevel_box(0,50.2,0,6.4,3.0,6.4,0.3)
    door=m.part("entrance","door")
    door.box(0,2.4,5.1,4.2,4.8,0.2)
    return m

def make_house():
    m=Model("building_house")   # 10 wide, ~9 tall
    wall=m.part("walls","paint"); win=m.part("windows","window")
    roof=m.part("roof","roof"); trim=m.part("trim","trim")
    wall.bevel_box(0,3,0,10,6,8.6,0.25)
    roof.prism_roof(0,6,0,11.2,3.2,9.8,ridge_along_z=False)
    window_grid(win,5,4.3,1.6,5.2,3,1)
    door=m.part("entrance","door")
    door.box(0,2.1,4.38,1.8,4.2,0.18)
    trim.box(0,0.35,5.3,4.6,0.7,2.0)         # porch deck
    for sx in (-1,1):
        trim.cylinder(sx*2.0,2.2,6.1,0.14,0.14,4.4,seg=8)
    roof.box(0,4.7,5.35,5.2,0.28,2.6)
    chim=m.part("chimney","brick")
    chim.box(3.2,8.6,-1.5,1.1,3.4,1.1)
    return m

def make_gas():
    m=Model("building_gas")     # canopy + shop, ~11 tall
    wall=m.part("walls","cream"); win=m.part("windows","window")
    trim=m.part("trim","red"); steel=m.part("columns","steel")
    wall.bevel_box(0,2.6,-3.4,11,5.2,5.6,0.3)
    window_grid(win,5.5,2.8,1.2,4.4,5,1)
    trim.box(0,5.7,-3.4,11.7,0.9,6.3)
    canopy=m.part("canopy","white")
    canopy.bevel_box(0,6.6,2.6,13,0.8,8.6,0.35)
    trim.box(0,6.15,2.6,13.3,0.35,8.9)
    for sx in (-1,1):
        for sz in (-1,1):
            steel.cylinder(sx*5.4,3.15,2.6+sz*3.4,0.28,0.28,6.3,seg=10)
    pumps=m.part("pumps","red")
    for x in (-3.2,0,3.2):
        pumps.bevel_box(x,1.05,2.6,0.95,2.1,0.7,0.12)
        win.box(x,1.55,2.98,0.6,0.55,0.06)
    pole=m.part("signpole","steel")
    pole.cylinder(7.6,5.5,5.6,0.22,0.22,11,seg=10)
    sign=m.part("sign","sign")
    sign.bevel_box(7.6,10.6,5.6,3.6,2.2,0.35,0.2)
    return m

def make_diner():
    m=Model("building_diner")   # rounded retro diner
    wall=m.part("walls","cream"); win=m.part("windows","window")
    trim=m.part("trim","teal"); roof=m.part("roof","steel")
    wall.loft([car_section(-7.5,2.6,0.4,3.4,0.86),
               car_section(-6.8,3.1,0.25,3.8,0.88),
               car_section( 6.8,3.1,0.25,3.8,0.88),
               car_section( 7.5,2.6,0.4,3.4,0.86)])
    win.box(3.14,2.3,0,0.08,1.5,12.6)
    win.box(-3.14,2.3,0,0.08,1.5,12.6)
    trim.box(3.16,1.25,0,0.08,0.5,13.2)
    trim.box(-3.16,1.25,0,0.08,0.5,13.2)
    roof.bevel_box(0,4.15,0,5.6,0.7,14.6,0.3)
    sign=m.part("sign","sign")
    sign.bevel_box(0,6.1,0,0.5,3.0,7.5,0.25)
    trim.box(0,4.75,0,0.35,0.6,5.5)
    door=m.part("entrance","door")
    door.box(0,1.9,7.35,1.9,3.8,0.2)
    return m

# ---------------------------------------------------------------- props
def make_passenger():
    m=Model("passenger")        # ~1.95 tall, one arm waving
    skin=m.part("head","skin"); hair=m.part("hair","hair")
    shirt=m.part("torso","shirt"); pants=m.part("legs","pants")
    skin.sphere(0,1.68,0,0.21,seg=14,rings=10)
    hair.sphere(0,1.76,-0.03,0.215,seg=14,rings=6,sy=0.72)
    shirt.loft([car_section(-0.20,0.30,0.82,1.46,0.78),
                car_section( 0.20,0.30,0.82,1.46,0.78)])
    shirt.tube((-0.34,1.38,0),(-0.52,0.92,0.05),0.10,seg=10)   # left arm down
    shirt.tube((0.34,1.38,0),(0.58,1.78,0),0.10,seg=10)        # right arm up
    skin.sphere(-0.54,0.86,0.05,0.10,seg=10,rings=8)
    skin.sphere(0.60,1.86,0,0.10,seg=10,rings=8)
    for sx in (-1,1):
        pants.tube((sx*0.15,0.86,0),(sx*0.17,0.10,0),0.13,seg=10)
        shoe=m.part("shoe","black") if sx<0 else m.parts[-1]
        shoe.box(sx*0.17,0.06,0.08,0.22,0.12,0.42)
    case=m.part("suitcase","suitcase")
    case.bevel_box(-0.72,0.42,0.05,0.55,0.84,0.34,0.08)
    handle=m.part("handle","black")
    handle.box(-0.72,0.92,0.05,0.34,0.07,0.08)
    return m

def make_beacon():
    m=Model("beacon")
    pil=m.part("pillar","beacon")
    pil.cylinder(0,70,0,3.4,2.2,140,seg=18)
    ring=m.part("ring","beacon")
    ring.cylinder(0,0.35,0,22,22,0.7,seg=36)
    ring.cylinder(0,0.8,0,13,13,0.5,seg=28)
    orb=m.part("orb","beacon")
    orb.sphere(0,143,0,5.5,seg=16,rings=12)
    return m

def make_tree():
    m=Model("tree")
    trunk=m.part("trunk","trunk")
    trunk.cylinder(0,1.6,0,0.34,0.20,3.2,seg=10)
    trunk.tube((0,2.6,0),(1.1,4.0,0.3),0.13,seg=8)
    trunk.tube((0,2.9,0),(-1.0,4.3,-0.3),0.12,seg=8)
    leaf=m.part("canopy","leaves")
    leaf.sphere(0,5.4,0,2.3,seg=14,rings=10,sy=1.12)
    leaf.sphere(1.5,4.5,0.4,1.5,seg=12,rings=9)
    leaf.sphere(-1.4,4.8,-0.4,1.6,seg=12,rings=9)
    return m

def make_streetlight():
    m=Model("streetlight")
    pole=m.part("pole","steel")
    pole.cylinder(0,4.5,0,0.16,0.11,9,seg=10)
    pole.tube((0,8.9,0),(0,9.5,2.6),0.10,seg=8)
    head=m.part("head","black")
    head.bevel_box(0,9.45,2.9,0.55,0.28,1.15,0.10)
    lamp=m.part("lamp","lamp")
    lamp.box(0,9.28,2.95,0.42,0.08,0.95)
    base=m.part("base","concrete")
    base.cylinder(0,0.35,0,0.5,0.42,0.7,seg=12)
    return m

def make_roadsign():
    m=Model("roadsign")
    post=m.part("posts","steel")
    for sx in (-1,1):
        post.cylinder(sx*1.5,2.2,0,0.11,0.11,4.4,seg=8)
    board=m.part("board","signboard")
    board.bevel_box(0,5.3,0,4.6,2.0,0.16,0.12)
    stripe=m.part("stripe","white")
    stripe.box(0,5.85,0.11,4.1,0.34,0.04)
    stripe.box(0,5.15,0.11,3.2,0.30,0.04)
    stripe.box(0,4.55,0.11,2.2,0.26,0.04)
    return m

def make_mountain():
    m=Model("mountain")         # 300 wide, 100 tall unit peak
    rock=m.part("peak","rock"); snow=m.part("snowcap","snow")
    seg=18
    def ring(r,y,jit,seed):
        return [(r*(1+jit*math.sin(seed+i*2.7))*math.cos(2*math.pi*i/seg), y,
                 r*(1+jit*math.cos(seed+i*1.9))*math.sin(2*math.pi*i/seg))
                for i in range(seg)]
    rings=[ring(150,-4,0.16,1.0),ring(104,30,0.20,2.0),
           ring(62,58,0.22,3.0),ring(30,80,0.18,4.0)]
    for s in range(len(rings)-1):
        for i in range(seg):
            j=(i+1)%seg
            rock.quad(rings[s][i],rings[s][j],rings[s+1][j],rings[s+1][i])
    top=ring(30,80,0.18,4.0); peak=(6,104,-4)
    for i in range(seg):
        j=(i+1)%seg
        snow.tri(top[i],top[j],peak)
    foot=m.part("foothill","leaves")
    foot.cylinder(95,6,60,70,26,26,seg=14)
    foot.cylinder(-100,4,-55,62,22,20,seg=14)
    return m


# ------------------------------------------------------------ landmarks
def make_liberty():
    m=Model("landmark_liberty")
    isle=m.part("island","green")
    isle.cylinder(0,1.2,0,27,24,2.4,seg=22)
    stone=m.part("pedestal","concrete")
    stone.bevel_box(0,7,0,20,9,20,0.8)
    stone.bevel_box(0,16,0,14,10,14,0.7)
    stone.bevel_box(0,23.5,0,10,5.5,10,0.6)
    cop=m.part("statue","copper")
    cop.loft([car_section(-3.4,3.6,26,44,0.72),
              car_section( 3.4,3.6,26,44,0.72)])          # robe
    cop.loft([car_section(-2.6,2.7,42,54,0.70),
              car_section( 2.6,2.7,42,54,0.70)])          # torso
    cop.sphere(0,57.5,0,2.5,seg=14,rings=10)              # head
    for i in range(7):                                    # crown spikes
        a=math.pi*(i/6-0.5)
        cop.tube((2.0*math.sin(a),59.2,0),(3.6*math.sin(a),63.4,0),0.28,seg=6,r2=0.05)
    cop.tube((2.4,52,0),(8.5,60,0),1.05,seg=10,r2=0.8)   # raised arm
    cop.tube((-2.4,51,0),(-5.2,44.5,1.2),0.95,seg=10,r2=0.75)
    tablet=m.part("tablet","copper")
    tablet.bevel_box(-5.6,43.5,1.6,3.4,4.6,0.9,0.25)
    torch=m.part("torch","gold")
    torch.cylinder(9.2,62.5,0,0.55,0.9,3.2,seg=10)
    torch.sphere(9.2,65.6,0,1.9,seg=12,rings=9,sy=1.25)
    return m

def make_goldengate():
    m=Model("landmark_goldengate")
    orng=m.part("towers","orange"); deck=m.part("deck","steel")
    deck.bevel_box(0,22,0,238,3.4,15,0.6)
    for tx in (-62,62):
        for sz in (-1,1):
            orng.bevel_box(tx,42,sz*5.6,6.5,84,4.2,0.5)
        for y in (26,48,70,83):
            orng.box(tx,y,0,6.8,4.6,15.4)
    cable=m.part("cables","orange")
    def cable_run(x0,y0,x1,y1,sag,sz):
        prev=None
        for i in range(17):
            t=i/16
            x=x0+(x1-x0)*t
            y=y0+(y1-y0)*t-sag*4*t*(1-t)
            p=(x,y,sz*6.4)
            if prev: cable.tube(prev,p,0.42,seg=7)
            prev=p
            if 0<i<16 and i%2==0:
                cable.tube(p,(x,23.8,sz*6.4),0.16,seg=6)
    for sz in (-1,1):
        cable_run(-119,26,-62,84,2,sz)
        cable_run(-62,84,62,84,52,sz)
        cable_run(62,84,119,26,2,sz)
    return m

def make_arch():
    m=Model("landmark_arch")
    steel=m.part("arch","steel")
    prev=None
    for i in range(25):
        a=math.pi*i/24
        p=(math.cos(a)*44,math.sin(a)*60,0)
        if prev:
            r=3.6-1.5*math.sin(a)
            steel.tube(prev,p,r,seg=4,r2=3.6-1.5*math.sin(math.pi*(i)/24))
        prev=p
    base=m.part("base","concrete")
    for sx in (-1,1):
        base.bevel_box(sx*44,1.5,0,13,3,13,0.6)
    return m

def make_needle():
    m=Model("landmark_needle")
    steel=m.part("legs","steel")
    for sx in (-1,1):
        for sz in (-1,1):
            steel.tube((sx*7,0,sz*7),(sx*1.6,62,sz*1.6),1.15,seg=8,r2=0.8)
    steel.cylinder(0,34,0,2.6,2.0,68,seg=12)
    saucer=m.part("saucer","orange")
    saucer.cylinder(0,66,0,7,17.5,6,seg=24)
    saucer.cylinder(0,71.5,0,17.5,12,5,seg=24)
    win=m.part("windows","window")
    win.cylinder(0,69.5,0,16.2,15.4,2.6,seg=24)
    spire=m.part("spire","white")
    spire.cylinder(0,84,0,0.9,0.12,22,seg=8)
    return m

def make_whitehouse():
    m=Model("landmark_whitehouse")
    wall=m.part("walls","white"); win=m.part("windows","window")
    roof=m.part("roof","roof"); trim=m.part("trim","trim")
    wall.bevel_box(0,10,0,54,20,24,0.7)
    window_grid(win,27,12,3,17.5,11,3)
    roof.prism_roof(0,20,0,57,5.5,27,ridge_along_z=False)
    for sx in (-1,1):
        wall.bevel_box(sx*36,7,0,17,14,20,0.6)
        roof.prism_roof(sx*36,14,0,18.5,4,21.5,ridge_along_z=False)
        window_grid(win,8.5,10,3,12,1,1)  # placeholder density
    for i in range(6):                    # north portico columns
        x=-12.5+i*5
        trim.cylinder(x,8.5,15.5,0.85,0.85,17,seg=10)
    trim.box(0,17.8,14.6,31,1.8,5.4)
    roof.prism_roof(0,18.7,14.6,32,3.4,6.4,ridge_along_z=True)
    lawn=m.part("lawn","green")
    lawn.cylinder(0,0.4,34,20,20,0.8,seg=24)
    return m

def make_hollywood():
    m=Model("landmark_hollywood")
    hill=m.part("hill","sand")
    seg=20
    def ring(rx,rz,y,seed):
        return [(rx*(1+0.10*math.sin(seed+i*2.3))*math.cos(2*math.pi*i/seg),y,
                 rz*(1+0.10*math.cos(seed+i*1.7))*math.sin(2*math.pi*i/seg))
                for i in range(seg)]
    rings=[ring(78,30,-2,1),ring(62,24,10,2),ring(40,16,20,3)]
    for s in range(len(rings)-1):
        for i in range(seg):
            j=(i+1)%seg
            hill.quad(rings[s][i],rings[s][j],rings[s+1][j],rings[s+1][i])
    top=rings[-1]
    for i in range(seg):
        j=(i+1)%seg
        hill.tri((0,24,0),top[j],top[i])
    scrub=m.part("scrub","leaves")
    for i in range(14):
        x=-62+i*9.5; y=13+7*math.sin(i*1.3)
        scrub.sphere(x,y,15+4*math.cos(i*2.1),2.6,seg=10,rings=7,sy=0.7)
    return m

def make_vegas():
    m=Model("landmark_vegas")
    pole=m.part("poles","steel")
    for sx in (-1,1):
        pole.cylinder(sx*9,17,0,1.1,1.1,34,seg=10)
    board=m.part("board","pink")
    board.bevel_box(0,40,0,44,17,2.6,1.2)
    trim=m.part("trim","gold")
    trim.box(0,48.9,0,45,1.2,3.0)
    trim.box(0,31.1,0,45,1.2,3.0)
    star=m.part("star","gold")
    star.sphere(0,54,0,4.2,seg=10,rings=8,sy=1.3)
    bulb=m.part("bulbs","lamp")
    for i in range(11):
        x=-20+i*4
        bulb.sphere(x,47.6,1.55,0.75,seg=8,rings=6)
        bulb.sphere(x,32.4,1.55,0.75,seg=8,rings=6)
    return m


def main():
    folder_meta()
    models=[make_taxi(),make_wheel(),make_sedan(),make_suv(),
            make_pickup(),make_van(),make_tower(),make_brick(),
            make_glass(),make_house(),make_gas(),make_diner(),
            make_passenger(),make_beacon(),make_tree(),
            make_streetlight(),make_roadsign(),make_mountain(),
            make_liberty(),make_goldengate(),make_arch(),
            make_needle(),make_whitehouse(),make_hollywood(),
            make_vegas()]
    total=sum(m.write() for m in models)
    print(f"TOTAL {len(models)} models, {total} tris -> {OUT}")

if __name__=="__main__":
    main()
