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
    "leaves": (0.16, 0.42, 0.20), "leaves2": (0.28, 0.55, 0.24), "trunk": (0.40, 0.28, 0.18),
    "rock": (0.50, 0.48, 0.50), "snow": (0.97, 0.97, 0.99),
    "skin": (0.96, 0.76, 0.60), "shirt": (0.20, 0.45, 0.95),
    "pants": (0.18, 0.20, 0.32), "hair": (0.16, 0.10, 0.06),
    "suitcase": (0.60, 0.35, 0.15), "beacon": (0.10, 0.95, 0.30),
    "lamp": (1.00, 0.90, 0.55), "signboard": (0.08, 0.42, 0.24),
    "pink": (0.90, 0.20, 0.45), "sand": (0.82, 0.72, 0.50),
    "asphalt": (0.13,0.13,0.15), "asphalt2": (0.20,0.20,0.22),
    "median": (0.30,0.52,0.28), "guardrail": (0.68,0.70,0.74),
    "lane": (0.96,0.96,0.94), "lance": (0.98,0.80,0.18),
    "water": (0.05,0.42,0.85), "forest": (0.20,0.48,0.26),
    "forest2": (0.28,0.55,0.24), "meadow": (0.42,0.60,0.28),
    "scrub": (0.55,0.52,0.30),
    "plains": (0.62,0.66,0.34), "desert": (0.84,0.68,0.42),
    "farm1": (0.46,0.64,0.30), "farm2": (0.76,0.70,0.36),
    "canada": (0.52,0.64,0.50), "mexico": (0.78,0.64,0.40),
    "sidewalk": (0.66,0.66,0.68), "shieldblue": (0.10,0.22,0.58),
    "shieldred": (0.78,0.14,0.16), "cloud": (0.97,0.98,1.00), "cloudshade": (0.78,0.82,0.90),
    "cactus": (0.18,0.52,0.30), "pine": (0.14,0.42,0.24),
    "palm": (0.24,0.62,0.32), "barn": (0.66,0.22,0.18),
    "whitewall": (0.94,0.94,0.92), "dirt": (0.55,0.42,0.30),
    "sky_low": (0.75,0.88,1.00), "sky_mid": (0.35,0.65,0.98),
    "df_tan": (0.85,0.72,0.55), "df_cream": (0.93,0.88,0.78),
    "df_brick": (0.78,0.38,0.28), "df_grey": (0.72,0.72,0.74),
    "df_white": (0.94,0.93,0.90), "df_orange": (0.88,0.55,0.35),
    "df_win": (0.10,0.16,0.28), "df_roof": (0.45,0.45,0.48),
    "sky_high": (0.34,0.58,0.92), "sky_top": (0.16,0.36,0.78),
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
                # Unity's OBJ importer negates X (right-handed OBJ ->
                # left-handed Unity), which mirrored the whole world
                # (terrain shipped with west/east swapped, burying the
                # roads under misaligned terrain). Pre-mirror X and
                # reverse winding here so Unity restores the authored
                # coordinates exactly.
                n=vnorm(vcross(vsub(b,a),vsub(c,a)))
                for vtx in (a,c,b):
                    obj.append(f"v {-vtx[0]:.4f} {vtx[1]:.4f} {vtx[2]:.4f}")
                    obj.append(f"vn {-n[0]:.4f} {n[1]:.4f} {n[2]:.4f}")
                    # planar UV (world-scale) so Poly Haven PBR
                    # diffuse textures tile on roads/terrain/walls
                    ax,ay,az=abs(n[0]),abs(n[1]),abs(n[2])
                    if ay>=ax and ay>=az: u,v=vtx[0],vtx[2]
                    elif ax>=az: u,v=vtx[2],vtx[1]
                    else: u,v=vtx[0],vtx[1]
                    obj.append(f"vt {u/14.0:.4f} {v/14.0:.4f}")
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
    materialImportMode: 2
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
            arch.cylinder(sx*(hw-0.02),0.53,z,0.62,0.62,0.12,seg=18,axis="x")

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
    skirt=m.part("skirt","black")
    for sx in (-1,1):
        skirt.box(sx*(hw+0.01),0.30,0,0.06,0.22,3.1)      # side skirt
        for dz in (-0.55,0.55):                            # door seams
            skirt.box(sx*(hw+0.015),0.72,dz,0.03,0.62,0.035)
        for dz in (-0.85,0.25):                            # door handles
            bump.box(sx*(hw+0.03),0.92,dz,0.05,0.06,0.34)
    mir=m.part("mirrors","black")
    for sx in (-1,1):
        mir.tube((sx*hw,1.18,0.72),(sx*(hw+0.16),1.26,0.72),0.035,seg=8)
        mir.bevel_box(sx*(hw+0.20),1.28,0.72,0.10,0.20,0.30,0.04)
    if taxi:
        chk=m.part("checker","checker")
        wht=m.part("checkerw","white")
        for sx in (-1,1):
            for i in range(10):
                z=-1.85+i*0.41
                (chk if i%2==0 else wht).box(sx*(hw+0.05),0.66,z,0.10,0.44,0.40)
        for i in range(6):  # rear checker strip, clear from chase cam
            x=-0.75+i*0.30
            (chk if i%2==0 else wht).box(x,0.66,-2.34,0.29,0.42,0.08)
        sign=m.part("roofsign","sign")
        sign.bevel_box(0,2.04,-0.20,1.20,0.46,0.58,0.08)
        base=m.part("signbase","black")
        base.box(0,1.80,-0.20,0.70,0.10,0.40)
        # TAXI letters as model geometry on both sign faces (no
        # TextMesh: it rendered huge/mirrored/duplicated). Letters
        # are symmetric glyphs; only order matters. Rear face
        # (z=-0.52, chase-cam view, screen-right = local +X):
        # T at -X. Front face (z=+0.12): T at +X.
        letters=m.part("taxiletters","black")
        def glyph(kind,cx,cz):
            y=2.04; t=0.055; d=0.05
            if kind=="T":
                letters.box(cx,y+0.13,cz,0.20,t,d)
                letters.box(cx,y-0.02,cz,t,0.34,d)
            elif kind=="A":
                letters.tube((cx-0.09,y-0.16,cz),(cx,y+0.16,cz),0.032,seg=6)
                letters.tube((cx+0.09,y-0.16,cz),(cx,y+0.16,cz),0.032,seg=6)
                letters.box(cx,y-0.03,cz,0.13,t,d)
            elif kind=="X":
                letters.tube((cx-0.09,y-0.16,cz),(cx+0.09,y+0.16,cz),0.032,seg=6)
                letters.tube((cx-0.09,y+0.16,cz),(cx+0.09,y-0.16,cz),0.032,seg=6)
            else:  # I
                letters.box(cx,y+0.13,cz,0.16,t,d)
                letters.box(cx,y,cz,t,0.32,d)
                letters.box(cx,y-0.13,cz,0.16,t,d)
        for i,kind in enumerate("TAXI"):
            glyph(kind,-0.42+i*0.28,-0.52)   # rear, reads TAXI
            glyph(kind, 0.42-i*0.28, 0.12)   # front, reads TAXI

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
    cab.loft([car_section(-1.28,0.72,0.98,1.42,0.62),
              car_section(-0.95,0.82,0.98,1.74,0.72),
              car_section( 0.35,0.84,0.98,1.78,0.74),
              car_section( 0.85,0.78,0.98,1.48,0.66),
              car_section( 1.05,0.66,0.98,1.20,0.58)])
    roof=m.part("roof","paint")
    roof.loft([car_section(-0.98,0.76,1.70,1.82,0.80),
               car_section( 0.38,0.78,1.72,1.84,0.80),
               car_section( 0.72,0.70,1.58,1.68,0.78)])
    add_wheel_arches(m,1.45,-1.45,0.97)
    add_car_details(m,0.97,1.45,-1.45,taxi=True)
    return m

def make_wheel():
    m=Model("wheel")
    tire=m.part("tire","tire")
    # diameter 1.06, width 0.58: reads as a round tire from the
    # rear chase view, not a pillar. Code sets center height 0.53.
    # next39 better cars: finer tire, brake disc, twin-5 spokes
    tire.lathe_x([(-0.20,0.26),(-0.25,0.40),(-0.22,0.50),(-0.10,0.53),
                  (0.10,0.53),(0.22,0.50),(0.25,0.40),(0.20,0.26)],seg=36)
    disc=m.part("brakedisc","steel")
    disc.lathe_x([(-0.10,0.05),(-0.10,0.24),(0.10,0.24),(0.10,0.05)],seg=24)
    hub=m.part("hub","hub")
    hub.lathe_x([(-0.27,0.03),(-0.27,0.25),(-0.16,0.30),(0.16,0.30),
                 (0.27,0.25),(0.27,0.03)],seg=24)
    for sx in (-1,1):
        for i in range(5):
            a=2*math.pi*i/5
            for da in (-0.16,0.16):  # twin spokes
                hub.tube((sx*0.27,0.05*math.cos(a+da),0.05*math.sin(a+da)),
                         (sx*0.27,0.26*math.cos(a+da*0.4),
                          0.26*math.sin(a+da*0.4)),0.035,seg=6)
            hub.cylinder(sx*0.28,0.09*math.cos(a),0.09*math.sin(a),
                         0.028,0.028,0.05,seg=6,axis="x")  # lug nut
    wall=m.part("whitewall","whitewall")
    wall.lathe_x([(-0.265,0.32),(-0.265,0.42),(-0.24,0.455),
                  (0.24,0.455),(0.265,0.42),(0.265,0.32)],seg=28)
    cap=m.part("cap","chrome")
    cap.cylinder(0,0,0,0.09,0.09,0.58,seg=12,axis="x")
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
    awn=m.part("awning","teal")
    awn.box(0,5.6,5.55,9.2,0.28,1.7)          # storefront awning
    band=m.part("signband","gold")
    band.box(0,6.6,5.12,9.2,0.9,0.16)         # lit sign band
    ac=m.part("roofac","steel")
    ac.box(-1.6,59.6,-1.2,2.2,1.4,2.2); ac.box(1.8,59.4,1.4,1.7,1.1,1.7)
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
    awn=m.part("awning","red")
    awn.box(0,4.9,5.5,9.4,0.26,1.6)
    band=m.part("signband","cream")
    band.box(0,5.8,5.1,9.4,0.8,0.15)
    wt=m.part("watertower","trunk")
    wt.cylinder(2.6,27.6,-2.2,1.7,1.9,3.6,seg=12)   # NYC rooftop tank
    wt.cylinder(2.6,29.9,-2.2,0.2,1.9,1.2,seg=12)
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
    awn=m.part("awning","blue")
    awn.box(0,5.4,5.6,9.4,0.28,1.8)
    band=m.part("signband","sign")
    band.box(0,6.4,5.12,9.4,0.9,0.16)
    ac=m.part("roofac","steel")
    ac.box(0,52.6,0,3.4,1.6,3.4)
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
    # Slim, soft fare marker: ground ring + thin light pillar + orb.
    # (Was a 140-tall, r22 bright-green pillar that ate the skyline.)
    m=Model("beacon")
    ring=m.part("ring","beacon")
    ring.cylinder(0,0.22,0,4.4,4.4,0.44,seg=36)
    ring.cylinder(0,0.55,0,2.7,2.7,0.34,seg=28)
    pil=m.part("pillar","beacon")
    pil.cylinder(0,13,0,0.42,0.24,26,seg=14)
    orb=m.part("orb","beacon")
    orb.sphere(0,27.5,0,1.15,seg=14,rings=10)
    return m

def make_tree():
    m=Model("tree")
    trunk=m.part("trunk","trunk")
    trunk.cylinder(0,1.6,0,0.34,0.20,3.2,seg=10)
    trunk.tube((0,2.6,0),(1.1,4.0,0.3),0.13,seg=8)
    trunk.tube((0,2.9,0),(-1.0,4.3,-0.3),0.12,seg=8)
    leaf=m.part("canopy","leaves")
    leaf2=m.part("canopy2","leaves2")
    leaf.sphere(0,5.4,0,2.3,seg=14,rings=10,sy=1.12)
    leaf2.sphere(1.5,4.5,0.4,1.5,seg=12,rings=9)
    leaf2.sphere(-1.4,4.8,-0.4,1.6,seg=12,rings=9)
    leaf.sphere(0.4,6.6,-0.5,1.3,seg=12,rings=9)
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
    stripe.box(0,6.18,0.11,4.3,0.14,0.04); stripe.box(0,4.42,0.11,4.3,0.14,0.04)
    stripe.box(-2.16,5.3,0.11,0.14,1.8,0.04); stripe.box(2.16,5.3,0.11,0.14,1.8,0.04)
    stripe.box(0,6.18,-0.11,4.3,0.14,0.04); stripe.box(0,4.42,-0.11,4.3,0.14,0.04)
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


# ------------------------------------------------------------ real-city landmarks
# Recognizable silhouettes at real positions (placed by GameBootstrap
# from real lat/lon through each city's local transform).
def _tiers(m, tiers, wall_mat="cream", win=True):
    wall=m.part("walls",wall_mat); trim=m.part("trim","trim")
    winp=m.part("windows","window")
    for hw,y0,y1 in tiers:
        wall.bevel_box(0,(y0+y1)/2,0,hw*2,y1-y0,hw*2,0.3)
        if win:
            window_grid(winp,hw,hw,y0+1.4,y1-1.2,max(3,int(hw*1.5)),
                        max(2,int((y1-y0)/4.2)))
        trim.box(0,y1+0.2,0,hw*2+0.4,0.4,hw*2+0.4)
    return wall

def make_empire():
    m=Model("landmark_empire")   # setback tiers + mooring mast, ~104 tall
    _tiers(m,[(9,0,20),(7.6,20,52),(6.0,52,78),(4.4,78,90)])
    wall=m.part("mast","cream"); win=m.part("mastwin","window")
    wall.cylinder(0,95,0,3.0,1.7,10,seg=14)
    win.cylinder(0,96.5,0,2.35,1.95,3.4,seg=14)
    sp=m.part("spire","steel"); sp.cylinder(0,103,0,0.28,0.05,7,seg=8)
    return m

def make_chrysler():
    m=Model("landmark_chrysler") # terraced arched crown + needle, ~100
    _tiers(m,[(8,0,24),(6.8,24,54),(5.6,54,72)],wall_mat="whitewall")
    crown=m.part("crown","steel"); win=m.part("crownwin","window")
    for i,(r,y) in enumerate([(5.4,74),(4.7,78.5),(3.9,82.5),(3.0,86),(2.0,89.2)]):
        crown.cylinder(0,y,0,r,r*0.92,4.2,seg=16)
        win.cylinder(0,y+0.4,0,r+0.06,r*0.92+0.06,1.5,seg=16)
    sp=m.part("spire","steel"); sp.cylinder(0,96,0,0.34,0.04,11,seg=8)
    return m

def make_one_wtc():
    m=Model("landmark_onewtc")   # tapered glass prism + spire, ~112
    glass=m.part("walls","glass"); trim=m.part("trim","steel")
    # square base morphing to rotated square top (chamfered look)
    base=[(-8.5,-8.5),(8.5,-8.5),(8.5,8.5),(-8.5,8.5)]
    top=[(0,-7.6),(7.6,0),(0,7.6),(-7.6,0)]
    rings=[[(x,0,z) for x,z in base],
           [(x*0.94,34,z*0.94) for x,z in base],
           [((base[i][0]+top[i][0])/2*0.94,68,(base[i][1]+top[i][1])/2*0.94)
            for i in range(4)],
           [(x,96,z) for x,z in top]]
    for s_ in range(3):
        for i in range(4):
            j=(i+1)%4
            glass.quad(rings[s_][i],rings[s_][j],rings[s_+1][j],rings[s_+1][i])
    for i in range(4):
        glass.tri((0,96.4,0),rings[3][i],rings[3][(i+1)%4])
    win=m.part("windows","window")
    for y in range(8,94,8):
        t=y/96.0; hw=8.5-1.1*t
        win.box(0,y,hw+0.05,hw*1.7,1.1,0.08)
        win.box(0,y,-hw-0.05,hw*1.7,1.1,0.08)
        win.box(hw+0.05,y,0,0.08,1.1,hw*1.7)
        win.box(-hw-0.05,y,0,0.08,1.1,hw*1.7)
    trim.cylinder(0,104,0,0.5,0.06,16,seg=8)
    return m

def make_willis():
    m=Model("landmark_willis")   # bundled tubes, stepped, twin antennas
    wall=m.part("walls","black"); win=m.part("windows","window")
    for (cx,cz,h) in [(-4.6,-4.6,72),(4.6,-4.6,88),(-4.6,4.6,88),
                      (4.6,4.6,104),(0,0,104)]:
        wall.bevel_box(cx,h/2,cz,8.6,h,8.6,0.25)
        window_grid(win,4.3,4.3,3,h-3,4,max(4,int(h/7)))
    ant=m.part("antennas","steel")
    ant.cylinder(-3.4,112,-3.4,0.30,0.05,17,seg=8)
    ant.cylinder(3.4,112,3.4,0.30,0.05,17,seg=8)
    return m

def make_transamerica():
    m=Model("landmark_transamerica")  # white pyramid + wings
    wall=m.part("walls","whitewall"); win=m.part("windows","window")
    seg=4
    rings=[]
    for (hw,y) in [(8.6,0),(6.4,30),(3.8,58),(1.5,80)]:
        rings.append([(hw*math.cos(math.pi/4+i*math.pi/2),y,
                       hw*math.sin(math.pi/4+i*math.pi/2)) for i in range(seg)])
    for s_ in range(3):
        for i in range(seg):
            j=(i+1)%seg
            wall.quad(rings[s_][i],rings[s_][j],rings[s_+1][j],rings[s_+1][i])
    for sx in (-1,1):
        wall.bevel_box(sx*8.4,26,0,2.6,52,5.4,0.3)
    for y in range(10,76,9):
        hw=8.6-(y/80)*7.0
        win.box(0,y,hw*0.74,3.4,1.2,0.1)
    sp=m.part("spire","whitewall"); sp.cylinder(0,86,0,0.8,0.08,13,seg=8)
    return m

def make_washington_monument():
    m=Model("landmark_washmon")
    wall=m.part("walls","whitewall")
    wall.bevel_box(0,2.5,0,17,5,17,0.5)
    wall.cylinder(0,46,0,4.6,3.1,84,seg=4)   # obelisk shaft (square)
    wall.cylinder(0,92.5,0,3.1,0.05,9,seg=4) # pyramidion
    return m

def make_capitol():
    m=Model("landmark_capitol")
    wall=m.part("walls","whitewall"); win=m.part("windows","window")
    wall.bevel_box(0,8,0,86,16,34,0.6)
    wall.bevel_box(-52,6.5,0,26,13,28,0.6)
    wall.bevel_box(52,6.5,0,26,13,28,0.6)
    window_grid(win,43,17,2.5,14,16,3)
    roof=m.part("roof","roof")
    roof.prism_roof(0,16,0,88,4.5,36,ridge_along_z=False)
    drum=m.part("drum","whitewall")
    drum.cylinder(0,24,0,13.5,12.5,9,seg=20)
    win.cylinder(0,23,0,13.0,12.2,5.5,seg=20)
    dome=m.part("dome","whitewall")
    dome.sphere(0,28.5,0,12.6,seg=20,rings=8,sy=1.12)
    thol=m.part("tholos","whitewall")
    thol.cylinder(0,44.5,0,2.6,2.0,5,seg=12)
    stat=m.part("statue","copper")
    stat.cylinder(0,49.5,0,0.8,0.35,5,seg=8)
    return m

def make_la_tower():
    m=Model("landmark_latower")  # US Bank tower: stepped crown
    _tiers(m,[(8.4,0,34),(7.4,34,62),(6.2,62,80)],wall_mat="glass")
    crown=m.part("crown","glass")
    crown.cylinder(0,86,0,5.6,3.4,11,seg=16)
    lit=m.part("crownlit","lamp")
    lit.cylinder(0,90.5,0,3.9,3.0,2.6,seg=16)
    return m

def make_stratosphere():
    m=Model("landmark_strat")    # Vegas tower: tripod legs + pod
    steel=m.part("legs","concrete")
    for i in range(3):
        a=i*2*math.pi/3
        steel.tube((13*math.cos(a),0,13*math.sin(a)),(2.2*math.cos(a),86,2.2*math.sin(a)),1.9,seg=8,r2=1.2)
    steel.cylinder(0,48,0,2.4,1.9,96,seg=12)
    pod=m.part("pod","whitewall")
    pod.cylinder(0,99,0,5.5,11.5,7,seg=20)
    pod.cylinder(0,104.5,0,11.5,8.6,4.5,seg=20)
    win=m.part("windows","window")
    win.cylinder(0,101.5,0,10.4,9.4,3.0,seg=20)
    sp=m.part("spire","steel"); sp.cylinder(0,114,0,0.5,0.05,15,seg=8)
    return m

def make_boa_atlanta():
    m=Model("landmark_boa")      # Bank of America Plaza: lattice spire
    _tiers(m,[(8.2,0,30),(7.0,30,58),(5.6,58,78)],wall_mat="brick")
    sp=m.part("spire","gold")
    sp.cylinder(0,88,0,3.6,0.5,20,seg=8)
    sp.cylinder(0,102,0,0.34,0.04,10,seg=8)
    return m

def make_reunion():
    m=Model("landmark_reunion")  # Dallas Reunion Tower ball
    steel=m.part("legs","concrete")
    for i in range(4):
        a=math.pi/4+i*math.pi/2
        steel.tube((10*math.cos(a),0,10*math.sin(a)),
                   (3.4*math.cos(a),52,3.4*math.sin(a)),1.5,seg=8,r2=1.0)
    steel.cylinder(0,28,0,2.0,1.7,56,seg=12)
    ball=m.part("ball","steel")
    ball.sphere(0,62,0,10.5,seg=18,rings=12)
    lit=m.part("lights","lamp")
    for i in range(18):
        a=i*2*math.pi/18
        lit.sphere(10.4*math.cos(a),62+4.5*math.sin(a*3),10.4*math.sin(a),0.55,seg=6,rings=5)
    return m

def make_hancock():
    m=Model("landmark_hancock")  # Boston Hancock: slim glass slab
    wall=m.part("walls","glass"); win=m.part("windows","window")
    wall.bevel_box(0,44,0,15,88,8,0.4)
    window_grid(win,7.5,4.0,3,85,7,16)
    trim=m.part("trim","steel"); trim.box(0,88.6,0,15.6,1.2,8.6)
    return m

def make_miami_tower():
    m=Model("landmark_miami")
    _tiers(m,[(8.6,0,26),(7.4,26,52),(5.8,52,70)],wall_mat="glass")
    crown=m.part("crown","teal")
    crown.cylinder(0,75,0,5.2,2.6,9,seg=14)
    lit=m.part("crownlit","lamp")
    lit.cylinder(0,78.5,0,3.4,2.7,2.2,seg=14)
    return m

def make_denver_tower():
    m=Model("landmark_denver")   # Wells Fargo "cash register" curved top
    wall=m.part("walls","glass"); win=m.part("windows","window")
    wall.bevel_box(0,34,0,17,68,11,0.5)
    window_grid(win,8.5,5.5,3,65,8,13)
    top=m.part("curvedtop","glass")
    for i in range(7):
        t=i/6
        top.box(0,68+7*math.sin(t*math.pi/2),-5.5+11*t,17.2,2.6,2.2)
    return m

def make_avenue():
    """100u city avenue chunk (+Z forward): 2 lanes each way, median,
    sidewalks, streetlights. Top y=0.34 to match city streets.
    Connects city street grids to the divided interstates."""
    m=Model("avenue_100")
    asp=m.part("asphalt","asphalt"); walk=m.part("sidewalks","sidewalk")
    lane=m.part("dashes","lane"); yell=m.part("center","lance")
    med=m.part("median","median"); curb=m.part("curbs","concrete")
    apron=m.part("apron","median")
    L=100.0
    for sx in (-1,1):
        apron.quad((sx*13.6,0.26,-50),(sx*21,-1.8,-50),(sx*21,-1.8,50),(sx*13.6,0.26,50))
        apron.quad((sx*21,-1.8,-50),(sx*13.6,0.26,-50),(sx*13.6,0.26,50),(sx*21,-1.8,50))
        walk.box(sx*11.6,0.24,0,4.4,0.24,L)
        curb.box(sx*9.55,0.30,0,0.6,0.34,L)
        asp.box(sx*4.85,0.17,0,9.1,0.34,L)          # carriageway top 0.34
        lane.box(sx*8.9,0.36,0,0.32,0.04,L)         # edge line
        for z in range(-44,50,24):
            lane.box(sx*4.85,0.36,z,0.34,0.04,11)   # lane dashes
    park=m.part("parking","lane")
    for sx in (-1,1):
        park.box(sx*7.0,0.355,0,0.26,0.04,L)        # parking-lane line
        for z in range(-46,50,9):
            park.box(sx*8.05,0.355,z,2.0,0.04,0.30) # stall ticks
    bike=m.part("bikelane","bikelane")
    bike.box(8.0,0.345,0,1.6,0.03,L)                # green bike lane
    # no per-chunk crosswalks: repeated zebra stripes across
    # junctions read as messy overlaps (next14 screenshot);
    # city_grid carries real crosswalks at intersections
    med.box(0,0.30,0,1.7,0.42,L)                    # planted median
    yell.box(-1.15,0.36,0,0.3,0.04,L)
    yell.box(1.15,0.36,0,0.3,0.04,L)
    pole=m.part("lightpoles","steel"); lamp=m.part("lamps","lamp")
    for sx in (-1,1):
        for z in (-32,18):
            pole.cylinder(sx*11.6,4.4,z,0.15,0.11,8.8,seg=8)
            pole.tube((sx*11.6,8.7,z),(sx*8.6,9.2,z),0.09,seg=6)
            lamp.box(sx*8.4,9.15,z,1.5,0.16,0.5)
    return m

def make_taxi_checker():
    """Bold two-row NYC checker band (sides + rear + front) as its own
    model so it stays crisp/visible from the chase camera."""
    m=Model("taxi_checker")
    blk=m.part("checker","checker"); wht=m.part("squares","white")
    sq=0.165  # thin NYC band, not a blanket
    for sx in (-1,1):
        for i in range(28):
            z=-2.31+i*sq
            for row in range(2):
                part=blk if (i+row)%2==0 else wht
                part.box(sx*1.212,0.80+row*sq,z,0.035,sq,sq)
    for sz,zz in ((-1,-2.845),(1,2.815)):
        for i in range(13):
            x=-0.99+i*sq
            for row in range(2):
                part=blk if (i+row)%2==0 else wht
                part.box(x,0.80+row*sq,zz,sq,sq,0.035)
    # rear plate + bumper strip
    wht.box(0,0.52,-2.85,0.72,0.30,0.05)
    blk.box(0,0.34,-2.84,2.3,0.16,0.07)
    # ONE clean roof sign here. The imported taxi_body letters were
    # baked across the whole roof band (small mirrored duplicate
    # under the sign, live-test defect) and are stripped from
    # taxi_body.obj; this sign is the only TAXI text on the cab.
    sign=m.part("roofsign","sign")
    sign.bevel_box(0,2.06,-0.15,1.24,0.44,0.52,0.07)
    base=m.part("signbase","black")
    base.box(0,1.82,-0.15,0.72,0.10,0.36)
    letters=m.part("taxiletters","black")
    def glyph(kind,cx,cz):
        y=2.06; t=0.055; d=0.05
        if kind=="T":
            letters.box(cx,y+0.13,cz,0.20,t,d)
            letters.box(cx,y-0.02,cz,t,0.34,d)
        elif kind=="A":
            letters.tube((cx-0.09,y-0.16,cz),(cx,y+0.16,cz),0.032,seg=6)
            letters.tube((cx+0.09,y-0.16,cz),(cx,y+0.16,cz),0.032,seg=6)
            letters.box(cx,y-0.03,cz,0.13,t,d)
        elif kind=="X":
            letters.tube((cx-0.09,y-0.16,cz),(cx+0.09,y+0.16,cz),0.032,seg=6)
            letters.tube((cx-0.09,y+0.16,cz),(cx+0.09,y-0.16,cz),0.032,seg=6)
        else:
            letters.box(cx,y+0.13,cz,0.16,t,d)
            letters.box(cx,y,cz,t,0.32,d)
            letters.box(cx,y-0.13,cz,0.16,t,d)
    for i,kind in enumerate("TAXI"):
        # Glyphs T/A/X/I are symmetric; only order can mirror.
        # next37 TAXI FINAL: Model.write pre-mirrors file x=-authored
        # and Unity's OBJ importer negates file x again, so Unity x
        # = authored x. Front is +Z; chase cam behind (-Z) looking
        # +Z has screen-right = +X, so rear T must be authored
        # x=-0.42 (leftmost). next36 put rear T at +0.42 because
        # the validator wrongly demanded file-x ascending TAXI;
        # live chase cam read IXAT. Front viewer looks -Z, screen-
        # right = -X, so front T is authored x=+0.42.
        glyph(kind,-0.42+i*0.28,-0.44)  # rear reads TAXI (chase)
        glyph(kind, 0.42-i*0.28, 0.14)  # front reads TAXI
    return m

def make_car_detail():
    """Real-car details overlay (mirrors/handles/plates/grille/
    lights/exhaust/antenna) scaled per variant in code. Base size
    = sedan 2.2w x 1.7h x 5.5l, front +Z."""
    m=Model("car_detail")
    blk=m.part("trim","black"); chr_=m.part("chrome","chrome")
    wht=m.part("plate","white"); hl=m.part("headlights","headlight")
    tl=m.part("taillights","taillight"); gl=m.part("glassband","glass")
    for sx in (-1,1):
        blk.box(sx*1.16,1.14,0.78,0.20,0.16,0.10)      # mirror housing
        gl.box(sx*1.16,1.14,0.72,0.16,0.12,0.03)       # mirror glass
        blk.box(sx*1.08,1.08,0.78,0.10,0.06,0.06)      # mirror stalk
        for z in (0.35,-0.75):
            chr_.box(sx*1.11,0.98,z,0.04,0.05,0.34)    # door handles
        blk.box(sx*1.10,0.42,0,0.05,0.16,4.6)          # side skirt
        hl.box(sx*0.72,0.82,2.76,0.62,0.20,0.06)       # headlights
        tl.box(sx*0.72,0.88,-2.76,0.62,0.18,0.06)      # taillights
    blk.box(0,0.72,2.77,0.95,0.30,0.06)                # grille
    chr_.box(0,0.72,2.81,0.90,0.06,0.03)
    wht.box(0,0.48,2.78,0.66,0.30,0.04)                # front plate
    wht.box(0,0.58,-2.78,0.66,0.30,0.04)               # rear plate
    chr_.cylinder(0.72,0.28,-2.82,0.09,0.09,0.22,seg=8,axis="z")  # exhaust
    blk.cylinder(-0.55,1.78,-1.55,0.025,0.015,0.42,seg=6)         # antenna
    # next39 better cars: DRL strips, fog lights, chrome window
    # line, character crease, rear diffuser + spoiler lip, arch trim
    for sx in (-1,1):
        hl.box(sx*0.72,0.94,2.77,0.66,0.05,0.05)       # DRL strip
        hl.cylinder(sx*0.82,0.45,2.78,0.09,0.09,0.05,seg=10,axis="z")
        tl.box(sx*0.72,0.78,-2.77,0.66,0.05,0.05)      # tail light bar
        chr_.box(sx*1.11,1.22,0,0.03,0.04,3.4)         # window chrome
        chr_.box(sx*1.12,0.78,0,0.03,0.035,4.2)        # character line
        for z in (1.65,-1.65):                          # wheel arch trim
            for k in range(7):
                a=math.pi*k/6
                blk.box(sx*1.10,0.45+0.62*math.sin(a),
                        z+0.62*math.cos(a),0.07,0.09,0.16)
    blk.box(0,0.30,-2.78,1.7,0.22,0.08)                # rear diffuser
    for i in range(5):
        blk.box(-0.6+i*0.3,0.24,-2.84,0.06,0.18,0.10)  # diffuser fins
    blk.box(0,1.06,-2.72,1.85,0.07,0.34)               # spoiler lip
    chr_.box(0,0.98,2.80,0.5,0.05,0.04)                # grille badge bar
    return m

def make_sea():
    m=Model("sea_plane")
    w=m.part("sea","water")
    # Winding must face UP (was downward -> culled, no ocean).
    # Sized to cover the whole world extent (terrain Unity x
    # -95142..16488, z -56093..33642) plus horizon margin.
    w.quad((-118000,-2.8,-68000),(-118000,-2.8,46000),
           (48000,-2.8,46000),(48000,-2.8,-68000))
    return m

# ------------------------------------------------------------ world models
# EVERYTHING visual is a model asset (Max, 2026-12-16): terrain,
# highways, city grids, rivers, signs, props. Code only places
# instances. Generated here into Assets/Resources/Models/.
import re as _re

KX, KZ, CLON, CLAT = 1830.0, 2346.0, -98.5, 38.8
_OFF = ((-74.01-CLON)*KX, (40.71-CLAT)*KZ)
def proj(lat, lon):
    return ((lon-CLON)*KX-_OFF[0], (lat-CLAT)*KZ-_OFF[1])  # (x,z), NYC=origin

def _city_data():
    src = open(os.path.join(ROOT, "Assets", "Scripts", "CityData.cs")).read()
    cities = {m[0]: (float(m[2]), float(m[3])) for m in
              _re.findall(r'new City\("([^"]+)","([^"]+)",([\d.]+)f,(-[\d.]+)f', src)}
    roads = _re.findall(r'new Road\("([^"]+)","([^"]+)","([^"]+)"\)', src)
    return cities, roads

def write_indexed(name, verts, faces_by_mat):
    """Shared-vertex OBJ (terrain-scale meshes stay small)."""
    os.makedirs(OUT, exist_ok=True)
    obj = [f"# Scaled America model: {name} (Tools/make_models.py)",
           f"mtllib {name}.mtl", f"o {name}"]
    # next28 better terrain: smooth vertex normals (accumulated
    # face normals) so hills/mountains shade as continuous land,
    # not flat facets. Winding in file is (a,c,b) pre-mirrored.
    normals = [[0.0, 0.0, 0.0] for _ in verts]
    for faces in faces_by_mat.values():
        for a, b, c in faces:
            ax, ay, az = verts[a]; bx, by, bz = verts[b]
            cx, cy, cz = verts[c]
            ux, uy, uz = bx-ax, by-ay, bz-az
            vx, vy, vz = cx-ax, cy-ay, cz-az
            nx = uy*vz-uz*vy; ny = uz*vx-ux*vz; nz = ux*vy-uy*vx
            for idx in (a, b, c):
                normals[idx][0] += nx; normals[idx][1] += ny
                normals[idx][2] += nz
    for (x, y, z), (nx, ny, nz) in zip(verts, normals):
        ln = math.sqrt(nx*nx+ny*ny+nz*nz) or 1.0
        obj.append(f"v {-x:.2f} {y:.2f} {z:.2f}")  # pre-mirror X (see Model.write)
        obj.append(f"vt {x/85.0:.3f} {z/85.0:.3f}")  # biome texture tiling
        obj.append(f"vn {-nx/ln:.4f} {ny/ln:.4f} {nz/ln:.4f}")
    tris = 0
    for mat, faces in faces_by_mat.items():
        if not faces: continue
        obj.append(f"usemtl {mat}")
        for a, b, c in faces:
            obj.append(f"f {a+1}/{a+1}/{a+1} {c+1}/{c+1}/{c+1} {b+1}/{b+1}/{b+1}"); tris += 1
    mats = sorted(m for m, f in faces_by_mat.items() if f)
    mtl = [f"# materials for {name}"]
    for m in mats:
        r, g, b = PALETTE.get(m, (0.7, 0.7, 0.7))
        mtl += [f"newmtl {m}", f"Kd {r:.3f} {g:.3f} {b:.3f}",
                "Ka 0.200 0.200 0.200", "Ks 0.050 0.050 0.050",
                "Ns 8", "d 1.0", ""]
    for ext, lines in [("obj", obj), ("mtl", mtl)]:
        path = os.path.join(OUT, f"{name}.{ext}")
        with open(path, "w") as f: f.write("\n".join(lines) + "\n")
        write_meta(path, model=(ext == "obj"))
    print(f"{name}: {len(verts)} verts, {tris} tris, mats {mats}")
    return tris

US_POLY = [(-124.7,48.4),(-124.0,46.3),(-124.1,43.0),(-124.4,40.4),
 (-123.8,38.9),(-122.5,37.7),(-121.9,36.6),(-120.9,34.6),(-120.0,34.0),
 (-118.4,33.7),(-117.2,32.5),(-114.8,32.5),(-111.0,31.4),(-108.2,31.8),
 (-106.4,31.8),(-105.0,30.6),(-104.0,29.3),(-102.0,29.8),(-100.5,28.2),
 (-99.1,26.4),(-97.2,26.0),(-97.2,27.8),(-95.3,28.9),(-93.8,29.7),
 (-91.5,29.5),(-89.4,29.2),(-89.0,30.2),(-87.4,30.4),(-85.4,29.8),
 (-82.8,28.0),(-82.2,26.8),(-81.1,25.9),(-80.1,25.2),(-80.0,26.8),
 (-80.4,28.5),(-81.0,30.4),(-81.4,32.2),(-79.8,32.8),(-78.7,33.9),
 (-76.0,35.0),(-75.9,37.2),(-74.0,39.4),(-72.0,41.2),(-70.8,41.7),
 (-70.2,42.9),(-68.8,44.3),(-67.1,45.0),(-69.2,47.3),(-71.5,45.0),
 (-74.0,45.0),(-76.8,43.6),(-79.0,43.3),(-82.4,42.0),(-84.6,46.5),
 (-88.0,48.0),(-89.6,48.0),(-95.2,49.0),(-123.0,49.0)]
MX_POLY = [(-117.1,32.5),(-114.8,32.5),(-111.0,31.4),(-108.2,31.8),
 (-106.4,31.8),(-105.0,30.6),(-104.0,29.3),(-102.0,29.8),(-100.5,28.2),
 (-99.1,26.4),(-97.2,26.0),(-97.5,24.0),(-97.8,22.0),(-96.5,19.5),
 (-94.5,18.5),(-91.0,18.8),(-90.5,21.5),(-87.8,21.5),(-88.3,17.5),
 (-92.0,15.0),(-97.0,16.0),(-102.0,18.0),(-105.5,20.5),(-108.0,23.0),
 (-110.5,24.5),(-112.5,29.0),(-114.8,31.5),(-116.5,31.8)]
LAKES = [(47.0,-88.0,2.6,1.1),(44.0,-87.0,1.1,2.0),(44.5,-82.5,1.6,1.9),
         (42.2,-81.0,2.0,0.75),(43.6,-77.8,1.8,0.65),
         (41.2,-112.6,0.75,0.55),   # Great Salt Lake
         (26.9,-80.8,0.42,0.36),    # Lake Okeechobee
         (44.5,-73.35,0.28,1.0),    # Lake Champlain
         (39.1,-120.0,0.30,0.22),   # Lake Tahoe
         (33.3,-115.85,0.28,0.45),  # Salton Sea
         (37.0,-111.3,0.55,0.30),   # Lake Powell
         (36.1,-114.7,0.45,0.22),   # Lake Mead
         (35.9,-114.6,0.20,0.35),   # Lake Mohave/Havasu
         (48.0,-94.6,0.9,0.45),     # Lake of the Woods
         (43.9,-103.4,0.25,0.18),   # Pactola etc (Black Hills)
         (31.5,-93.8,0.35,0.25)]    # Toledo Bend
RANGES = [([(-114,33),(-112,38),(-110,42),(-109,45),(-112,48)],46,2.3),
          ([(-118.5,35),(-120,39),(-121.2,41.5)],38,1.2),
          ([(-122,42),(-122,45),(-121.8,48.5)],34,1.1),
          ([(-85,34),(-82,36),(-79,38.5),(-76,41),(-71,44),(-69,46)],20,1.7),
          ([(-93,35.5),(-92,36.5)],10,1.2),
          ([(-104,43.8)],16,1.0),([(-111,44.5)],30,1.4)]
RIVERS = {
 "river_mississippi": [(47.5,-95.2),(46.8,-92.1),(45.0,-93.3),(43.5,-91.2),
   (41.8,-90.6),(40.4,-91.4),(38.8,-90.2),(37.0,-89.2),(35.2,-90.1),
   (33.5,-91.0),(31.5,-91.4),(30.4,-91.2),(29.95,-90.1),(29.2,-89.4)],
 "river_missouri": [(45.9,-111.5),(47.5,-110.7),(48.0,-106.6),(47.0,-103.0),
   (46.8,-100.8),(45.5,-100.3),(43.5,-98.5),(42.5,-96.4),(41.3,-95.9),
   (39.8,-94.6),(39.1,-94.6),(38.8,-90.2)],
 "river_colorado": [(40.3,-105.8),(39.3,-108.6),(38.6,-109.6),(37.0,-111.5),
   (36.1,-112.1),(35.2,-114.6),(34.3,-114.2),(32.7,-114.6),(31.8,-114.8)],
 "river_riogrande": [(37.8,-107.5),(35.7,-105.9),(35.1,-106.7),(32.3,-106.8),
   (31.8,-106.5),(29.3,-104.0),(27.5,-99.5),(26.0,-97.2)],
 "river_hudson": [(43.9,-73.9),(42.7,-73.8),(41.7,-73.9),(40.9,-73.95),(40.7,-74.02),(40.55,-74.05)],
 "river_eastriver": [(40.87,-73.93),(40.78,-73.95),(40.72,-73.97),(40.65,-74.02)],
 "river_potomac": [(39.6,-78.6),(39.1,-77.8),(38.9,-77.05),(38.3,-76.9),(38.0,-76.3)],
 "river_delaware": [(42.0,-75.2),(41.0,-75.0),(40.2,-74.9),(39.9,-75.15),(39.5,-75.5)],
 "river_susquehanna": [(42.1,-75.9),(41.2,-76.0),(40.3,-76.9),(39.55,-76.1)],
 "river_tennessee": [(35.95,-83.9),(35.0,-85.3),(34.7,-87.6),(37.05,-88.4)],
 "river_arkansas": [(38.6,-106.3),(38.0,-102.8),(37.7,-97.3),(35.4,-94.4),(34.8,-92.3),(33.9,-91.1)],
 "river_red": [(34.6,-100.5),(33.9,-96.6),(33.6,-94.0),(32.5,-93.7),(31.3,-91.8)],
 "river_snake": [(43.8,-110.7),(42.6,-114.5),(43.6,-116.9),(45.9,-117.0),(46.2,-119.0)],
 "river_sacramento": [(41.3,-122.3),(40.6,-122.4),(39.5,-121.9),(38.6,-121.5)],
 "river_stlawrence": [(43.6,-76.2),(44.1,-76.5),(44.9,-75.0),(45.5,-73.6)],
 "river_detroit": [(42.9,-82.5),(42.3,-83.1),(41.9,-83.2)],
 "river_niagara": [(42.9,-78.9),(43.25,-79.05)],
 "river_savannah": [(34.4,-83.1),(33.5,-81.9),(32.1,-81.1)],
 "river_alabama": [(32.4,-86.3),(31.5,-87.1),(30.7,-87.9)],
 "river_columbia": [(49.0,-117.6),(46.2,-119.0),(45.7,-121.5),(46.2,-123.9)],
 "river_ohio": [(40.4,-80.0),(39.1,-84.5),(38.3,-85.8),(37.8,-87.9),(37.0,-89.2)],
}

def _in_poly(lon, lat, poly):
    inside = False; n = len(poly)
    for i in range(n):
        x1, y1 = poly[i]; x2, y2 = poly[(i+1) % n]
        if (y1 > lat) != (y2 > lat):
            if lon < (x2-x1)*(lat-y1)/(y2-y1)+x1: inside = not inside
    return inside

def _dist_seg(px, pz, ax, az, bx, bz):
    dx, dz = bx-ax, bz-az; L = dx*dx+dz*dz
    t = 0 if L == 0 else max(0.0, min(1.0, ((px-ax)*dx+(pz-az)*dz)/L))
    return math.hypot(px-(ax+dx*t), pz-(az+dz*t))

def _smooth(a, b, x):
    t = max(0.0, min(1.0, (x-a)/(b-a))); return t*t*(3-2*t)


# ---- REAL elevation: Terrarium DEM grid (Tools/elevation_grid.json,
# Mapzen/AWS Open Data; SRTM/GMTED/ETOPO1 composite), fetched
# 2026-12-16. Height mapping is log-compressed so the Rockies read
# ~40u, Appalachians ~26u, coastal plain ~3u at game scale, and
# damped to flat near roads/cities so decks never bury.
import json as _json
_ELEV=None
def _elev_grid():
    global _ELEV
    if _ELEV is None:
        path=os.path.join(os.path.dirname(os.path.abspath(__file__)),
                          "elevation_grid.json")
        _ELEV=_json.load(open(path)) if os.path.exists(path) else False
    return _ELEV
def elev_m(lat,lon):
    d=_elev_grid()
    if not d: return 0.0
    x=(lon-d["lon0"])/d["step"]; z=(lat-d["lat0"])/d["step"]
    x=max(0.0,min(d["nx"]-1.001,x)); z=max(0.0,min(d["nz"]-1.001,z))
    i,j=int(x),int(z); fx,fz=x-i,z-j
    g=d["grid"]
    return ((g[j][i]*(1-fx)+g[j][i+1]*fx)*(1-fz)+
            (g[j+1][i]*(1-fx)+g[j+1][i+1]*fx)*fz)
def elev_height(m):
    # log-compressed DEM -> game units (honest exaggeration: true
    # scale is 34u/mile, so a 3000m peak would be ~63u tall; this
    # gives ~46u. Rockies ~46u, Appalachians ~26u, plains ~20u,
    # coastal plain ~1u -- real relative order/locations, compressed
    # vertical so roads stay drivable. Mirrored in GameBootstrap.)
    return 20.0*math.log1p(max(0.0,m)/220.0)  # next21 elevations stronger
def deck_height(m):
    # graded road deck: follows the DEM at 55% of terrain height so
    # passes climb (I-70 Eisenhower, Sierra/Cascade crossings) with
    # capped grades in code, never a wall through the road.
    return elev_height(m)*0.60
def write_elevation_cs():
    """Downsampled DEM (0.5 deg) for runtime prop grounding."""
    d=_elev_grid()
    if not d: return
    rows=[]
    lat=16.8
    while lat<=55.2:
        row=[]; lon=-126.0
        while lon<=-64.8:
            row.append(str(int(round(elev_m(lat,lon)))))
            lon+=0.5
        rows.append("{"+",".join(row)+"}"); lat+=0.5
    body=("// REAL elevation (meters), Terrarium DEM tiles (Mapzen/AWS\n"
      "// Open Data; SRTM/GMTED/ETOPO1), downsampled to 0.5 deg.\n"
      "// Generated by Tools/make_models.py. Grid rows lat 16.8..55.2\n"
      "// step 0.5, cols lon -126..-64.8 step 0.5.\n"
      "public static class ElevationData {\n"
      "  public static readonly short[,] Grid = new short[,] {\n"
      +",\n".join(rows)+" };\n}\n")
    path=os.path.join(ROOT,"Assets","Scripts","ElevationData.cs")
    open(path,"w").write(body)
    print("ElevationData.cs",len(rows),"rows")

def make_terrain():
    cities, roads = _city_data()
    segs = []
    for a, b, h in roads:
        if a in cities and b in cities:
            segs.append((proj(*cities[a]), proj(*cities[b])))
    city_pts = [proj(*v) for v in cities.values()]
    river_segs = []
    for pts in RIVERS.values():
        pp = [proj(lat, lon) for lat, lon in pts]
        river_segs += list(zip(pp, pp[1:]))
    lon0, lon1, lat0, lat1, step = -126.0, -64.8, 16.8, 55.2, 0.25
    nx = int((lon1-lon0)/step)+1; nz = int((lat1-lat0)/step)+1
    verts = []; heights = []
    for j in range(nz):
        lat = lat0 + j*step
        for i in range(nx):
            lon = lon0 + i*step
            x, z = proj(lat, lon)
            in_us = _in_poly(lon, lat, US_POLY)
            in_mx = _in_poly(lon, lat, MX_POLY)
            in_ca = (lat >= 48.9 or (lon > -92 and lat >= 44.6 and lon < -66
                     and not (lon > -70.5 and lat < 47))) and lon < -64.8
            lake = any(((lon-lo)/rx)**2 + ((lat-la)/rz)**2 < 1
                       for la, lo, rx, rz in LAKES)
            land = (in_us or in_mx or in_ca) and not lake
            if not land:
                y = -4.5 if not lake else -2.2
            else:
                roll = 0.55 + 0.5*math.sin(lon*1.7+lat*0.6)*math.cos(lat*1.3-lon*0.4)
                # next28 better terrain: multi-octave detail so
                # plains/foothills roll instead of reading flat
                detail = (0.9*math.sin(lon*5.3+lat*2.1)*math.cos(lat*4.7-lon*1.9)
                          + 0.45*math.sin(lon*11.7-lat*6.3)
                          + 0.22*math.sin(lon*23.9+lat*17.1))
                # REAL DEM height (log-compressed, see elev_height)
                mtn = elev_height(elev_m(lat, lon))
                d_road = min(_dist_seg(x, z, a[0], a[1], b[0], b[1])
                             for a, b in segs)
                d_city = min(math.hypot(x-cx, z-cz) for cx, cz in city_pts)
                # Graded corridors: terrain blends to the ROAD DECK
                # height (55% DEM) near roads and to flat near city
                # pads, then rises to full DEM height away from them.
                # Old code damped to flat for 900-3400u (~100mi) around
                # every road = flat world. Now 200-1500u, to deck height.
                deck = deck_height(elev_m(lat, lon))
                full = roll + detail + mtn + min(9.0, mtn*0.22) * \
                    abs(math.sin(lon*3.1+lat*1.7))  # ridge detail next28
                # next25 HIGHWAY IN GROUND: d_road is to the STRAIGHT
                # city-city line; the real highway bends up to ~730u
                # off it and terrain triangles are 457x586u, so the
                # old 200-1500u corridor let full-height terrain
                # interpolate up through the deck. Corridor now
                # 900-2600u, sunk 0.65u under deck height.
                y_road = -0.65 + deck + (full-deck) * _smooth(900, 2600, d_road)
                y = y_road * _smooth(260, 1300, d_city)
                damp = _smooth(900, 2600, min(d_road, d_city))  # next25
                # Grand Canyon: carve the Colorado River gorge (DEM
                # grid is too coarse to show it) -- real location,
                # rock walls via biome below
                gc = [(36.22,-112.35),(36.10,-112.11),(36.06,-111.85),
                      (35.95,-111.55)]
                d_gc = min(_dist_seg(lon, lat, gc[k][1], gc[k][0],
                                     gc[k+1][1], gc[k+1][0])
                           for k in range(len(gc)-1))
                if d_gc < 0.16 and damp > 0.25:
                    y -= 17.0 * (1 - d_gc/0.16) * damp
                d_riv = min(_dist_seg(x, z, a[0], a[1], b[0], b[1])
                            for a, b in river_segs)
                if d_riv < 500: y = min(y, -0.08 + y*_smooth(120, 500, d_riv))
            verts.append((x, y, z)); heights.append(y)
    faces = {}
    def biome(lon, lat, y):
        if any(((lon-lo)/rx)**2 + ((lat-la)/rz)**2 < 1
               for la, lo, rx, rz in LAKES): return "water"
        if _in_poly(lon, lat, US_POLY):
            em = elev_m(lat, lon)
            # next28 better terrain: snowline drops with latitude,
            # rock on steep slopes, scrub/meadow transition biomes
            if em > 2600 - max(0.0, (lat-38.0))*90.0: return "snow"
            if em > 1500 or y > 24: return "rock"
            slope = abs(elev_m(lat+0.25, lon) - em) + abs(elev_m(lat, lon+0.25) - em)
            if slope > 480: return "rock"
            if -112.6 < lon < -111.3 and 35.7 < lat < 36.5 and em > 900:
                return "rock"  # Grand Canyon walls
            # beaches: low land next to below-sea-level DEM cells
            if em < 14 and (elev_m(lat+0.25, lon) < -2 or
                            elev_m(lat-0.25, lon) < -2 or
                            elev_m(lat, lon+0.25) < -2 or
                            elev_m(lat, lon-0.25) < -2):
                return "sand"
            if lon < -104 and lat < 42:
                # desert core, scrub fringe, pine high country
                if em > 1700: return "forest"
                if lon > -108 or lat > 39.5: return "scrub"
                return "desert"
            if -104 < lon < -94 and 34 < lat < 49:
                # farm patchwork, finer cells + meadow breaks
                h = (int(lon*3.1)+int(lat*2.7)*5) % 6
                return "farm1" if h < 2 else "farm2" if h < 4 else "meadow" if h == 4 else "plains"
            if lon < -116 and lat > 40: return "forest"  # NW forests
            if lon > -82:
                # patchwork east: forest / farmland / meadow cells
                h = (int(lon*2.3)+int(lat*1.9)*7) % 6
                return ("forest" if h < 2 else "forest2") if h < 3 else ("farm1" if h == 3 else "meadow" if h == 4 else "plains")
            if lat < 33 and lon > -100: return "forest"
            if em > 900: return "scrub"
            return "meadow" if (int(lon*2.9)+int(lat*2.3)) % 3 == 0 else "plains"
        if _in_poly(lon, lat, MX_POLY): return "mexico"
        if lat >= 44.6: return "canada"
        return "water"
    for j in range(nz-1):
        for i in range(nx-1):
            a = j*nx+i; b = a+1; c = a+nx; d = c+1
            lon = lon0+(i+0.5)*step; lat = lat0+(j+0.5)*step
            y = (heights[a]+heights[b]+heights[c]+heights[d])/4
            mat = biome(lon, lat, y)
            # sand only on real beaches/desert fringe, never as a
            # pale blanket around NYC or the East Coast interior
            if mat != "water" and y < 0.55 and (lon < -123.2 or
               lat < 27.5): mat = "sand"  # beaches only, no pale East void
            faces.setdefault(mat, []).append((a, c, b))
            faces.setdefault(mat, []).append((b, c, d))
    return write_indexed("terrain_america", verts, faces)

def make_rivers():
    total = 0
    for name, pts in RIVERS.items():
        pp = [proj(lat, lon) for lat, lon in pts]
        for suffix, wid, y, mat in [("bank", 130, 0.30, "sand"),
                                    ("water", 92, 0.42, "water")]:
            pass
        m = Model(name)
        # realistic widths (old 104u water = 3mi wide, flooded
        # roads/cities); single-sided quads (the reversed duplicate
        # z-fought/flickered); bank below water, both above terrain
        for wid, y, mat in [(70, 0.16, "sand"), (52, 0.32, "water")]:  # next21 water
            part = m.part(mat, mat)
            for k in range(len(pp)-1):
                ax, az = pp[k]; bx, bz = pp[k+1]
                dx, dz = bx-ax, bz-az; L = math.hypot(dx, dz) or 1
                nx_, nz_ = -dz/L*wid/2, dx/L*wid/2
                part.quad((ax-nx_, y, az-nz_), (ax+nx_, y, az+nz_),
                          (bx+nx_, y, bz+nz_), (bx-nx_, y, bz-nz_))
        total += m.write()
    return total

def make_highway():
    """1000u divided interstate chunk, +Z forward, top y~0.34.
    Two carriageways (2 lanes each), grass median + concrete barrier,
    shoulders, guardrails, lane dashes, edge lines, reflectors."""
    m = Model("highway_1000")
    # next26 REAL REAL BIG highway: 4 lanes each direction,
    # carriageway centers +-14.5, asphalt half-width 28.5,
    # guardrails +-29.5, wide grass median + concrete barrier.
    asp = m.part("asphalt", "asphalt"); asp2 = m.part("asphalt2", "asphalt2")
    med = m.part("median", "median"); conc = m.part("barrier", "concrete")
    lane = m.part("dashes", "lane"); yell = m.part("edgeyellow", "lance")
    rail = m.part("guardrail", "guardrail"); post = m.part("posts", "steel")
    refl = m.part("reflectors", "lamp")
    L = 1000.0
    apron = m.part("embankment", "dirt"); grass_ap = m.part("apron", "median")
    for sx in (-1, 1):
        grass_ap.quad((sx*29.8, 0.30, -500), (sx*42.0, -1.8, -500),
                      (sx*42.0, -1.8, 500), (sx*29.8, 0.30, 500))
        grass_ap.quad((sx*42.0, -1.8, -500), (sx*29.8, 0.30, -500),
                      (sx*29.8, 0.30, 500), (sx*42.0, -1.8, 500))
        apron.box(sx*30.8, 0.05, 0, 3.2, 0.30, L)
    for sx in (-1, 1):
        cx = sx*14.5
        for k in range(8):
            (asp if k % 2 == 0 else asp2).box(
                cx, 0.23, -437.5 + k*125, 23.0, 0.46, 125.5)
        asp2.box(sx*27.2, 0.16, 0, 2.6, 0.32, L)           # outer shoulder
        asp2.box(sx*2.2, 0.16, 0, 1.6, 0.32, L)            # inner shoulder
        for z in range(-492, 500, 24):
            lane.box(sx*25.9, 0.36, z, 0.55, 0.07, 9)       # rumble strip
        lane.box(sx*3.4, 0.50, 0, 0.46, 0.06, L)           # inner edge
        lane.box(sx*25.6, 0.50, 0, 0.46, 0.06, L)          # outer edge
        yell.box(sx*3.9, 0.49, 0, 0.30, 0.05, L)           # median yellow
        for off in (-5.5, 0.0, 5.5):                       # 3 dash rows = 4 lanes
            for z in range(-480, 500, 60):
                lane.box(cx+off, 0.50, z, 0.48, 0.06, 34)
            for z in range(-450, 500, 60):
                refl.box(cx+off, 0.52, z, 0.34, 0.10, 0.34)
        rail.box(sx*29.5, 0.82, 0, 0.16, 0.50, L)          # guardrail
        rail.box(sx*29.5, 0.52, 0, 0.10, 0.20, L)
        for z in range(-490, 500, 56):
            post.box(sx*29.65, 0.42, z, 0.22, 0.84, 0.22)
        for z in range(-450, 500, 180):
            refl.box(sx*29.38, 0.86, z, 0.10, 0.16, 0.5)
        post.box(sx*31.2, 0.8, -250, 0.16, 1.6, 0.16)
        med.box(sx*31.2, 1.75, -250, 0.75, 0.95, 0.08)
    for sx in (-1,1):
        for zz in (-320, 180):
            cx=sx*14.5
            lane.tri((cx,0.50,zz+13),(cx-2.2,0.50,zz+2),(cx+2.2,0.50,zz+2))
            lane.box(cx,0.50,zz-4,0.9,0.05,13)
    med.box(0, 0.26, 0, 6.4, 0.52, L)                      # wide grass median
    conc.box(0, 0.75, 0, 0.85, 0.85, L)                    # concrete barrier
    conc.box(0, 1.23, 0, 1.15, 0.14, L)
    for z in range(-400, 500, 200):
        refl.box(-0.62, 1.05, z, 0.08, 0.22, 0.5)
        refl.box(0.62, 1.05, z, 0.08, 0.22, 0.5)
    return m

def make_ramp():
    """Curved on/off ramp: 90-degree arc, elevated merge deck."""
    m = Model("highway_ramp")
    asp = m.part("deck", "asphalt"); lane = m.part("dashes", "lane")
    rail = m.part("guardrail", "guardrail"); conc = m.part("supports", "concrete")
    R, seg = 95.0, 14
    prev = None
    for i in range(seg+1):
        a = (i/seg)*(math.pi/2)
        cx, cz = R*math.sin(a), R*(1-math.cos(a))
        y = 0.34 + 7.5*(i/seg)
        dx, dz = math.cos(a), math.sin(a)      # radial (outward)
        p = (cx, y, cz, dx, dz)
        if prev:
            for sgn, part, wid, yy in [(0, asp, 9.0, 0), (1, rail, 0.3, 0.55),
                                       (-1, rail, 0.3, 0.55)]:
                o = sgn*4.6
                part.quad((prev[0]+prev[3]*(o-wid/2), prev[1]+yy, prev[2]+prev[4]*(o-wid/2)),
                          (prev[0]+prev[3]*(o+wid/2), prev[1]+yy, prev[2]+prev[4]*(o+wid/2)),
                          (p[0]+p[3]*(o+wid/2), p[1]+yy, p[2]+p[4]*(o+wid/2)),
                          (p[0]+p[3]*(o-wid/2), p[1]+yy, p[2]+p[4]*(o-wid/2)))
            lane.quad((prev[0]-prev[3]*0.18, prev[1]+0.04, prev[2]-prev[4]*0.18),
                      (prev[0]+prev[3]*0.18, prev[1]+0.04, prev[2]+prev[4]*0.18),
                      (p[0]+p[3]*0.18, p[1]+0.04, p[2]+p[4]*0.18),
                      (p[0]-p[3]*0.18, p[1]+0.04, p[2]-p[4]*0.18))
        if i % 3 == 0 and i > 0:
            conc.cylinder(cx, y/2, cz, 1.1, 1.3, y, seg=10)
        prev = p
    return m

def make_interchange():
    """Cloverleaf-ish interchange: crossing decks + 4 loop ramps."""
    m = Model("interchange")
    asp = m.part("decks", "asphalt"); lane = m.part("dashes", "lane")
    conc = m.part("supports", "concrete"); rail = m.part("guardrail", "guardrail")
    asp.box(0, 0.17, 0, 34, 0.34, 260)          # ground highway
    asp.box(0, 8.2, 0, 260, 0.7, 30)            # flyover
    lane.box(0, 0.38, 0, 0.4, 0.05, 260)
    lane.box(0, 8.6, 0, 260, 0.05, 0.4)
    for sx in (-1, 1):
        rail.box(sx*16.5, 0.8, 0, 0.16, 0.45, 260)
        rail.box(0, 9.1, sx*14.5, 260, 0.45, 0.16)
        for z in (-70, 0, 70):
            conc.cylinder(sx*10, 4, z, 1.6, 1.9, 8, seg=10)
    for qx in (-1, 1):
        for qz in (-1, 1):
            cx, cz, R, seg = qx*62, qz*62, 44.0, 12
            prev = None
            for i in range(seg+1):
                a = i/seg*math.pi*1.5
                px = cx + R*math.cos(a)*qx; pz = cz + R*math.sin(a)*qz
                y = 0.34 + 7.8*(i/seg)
                if prev:
                    dx, dz = px-prev[0], pz-prev[2]
                    L = math.hypot(dx, dz) or 1; nx_, nz_ = -dz/L*4.5, dx/L*4.5
                    asp.quad((prev[0]-nx_, prev[1], prev[2]-nz_),
                             (prev[0]+nx_, prev[1], prev[2]+nz_),
                             (px+nx_, y, pz+nz_), (px-nx_, y, pz-nz_))
                prev = (px, y, pz)
    return m

def make_bridge():
    """240u highway bridge: deck matching highway width, towers, cables."""
    m = Model("bridge")
    asp = m.part("deck", "asphalt"); lane = m.part("dashes", "lane")
    steel = m.part("towers", "steel"); cable = m.part("cables", "white")
    conc = m.part("piers", "concrete"); rail = m.part("guardrail", "guardrail")
    asp.box(0, 6.2, 0, 31, 1.1, 240)
    med = m.part("median", "concrete"); med.box(0, 7.2, 0, 1.0, 1.0, 240)
    for sx in (-1, 1):
        lane.box(sx*8.6, 6.8, 0, 0.36, 0.06, 240)
        lane.box(sx*14.2, 6.8, 0, 0.34, 0.06, 240)
        rail.box(sx*15.6, 7.5, 0, 0.18, 0.9, 240)
    for tz in (-72, 72):
        for sx in (-1, 1):
            steel.bevel_box(sx*14.8, 26, tz, 3.2, 52, 3.2, 0.4)
        steel.box(0, 50, tz, 32, 3.4, 3.4)
        steel.box(0, 30, tz, 32, 2.6, 2.6)
        conc.cylinder(0, 2.5, tz, 7, 9, 5, seg=12)
    for sx in (-1, 1):
        prev = None
        for i in range(21):
            t = i/20; z = -120 + 240*t
            y = 8 + 44*abs(math.sin(math.pi*t))**1.6 if t not in (0.5,) else 8
            y = 8 + 44*(abs(2*t-1)**1.7)
            p = (sx*14.8, y, z)
            if prev: cable.tube(prev, p, 0.30, seg=7)
            if i % 2 == 0: cable.tube(p, (sx*14.8, 6.9, z), 0.12, seg=6)
            prev = p
    return m

def _city_deck(m, length=260.0, width=19.0):
    """Shared city-bridge deck: top y=0.45 flush with city streets,
    2 lanes each way, median, rails, sidewalk strips, piers."""
    asp = m.part("deck", "asphalt"); lane = m.part("dashes", "lane")
    conc = m.part("piers", "concrete"); rail = m.part("guardrail", "guardrail")
    walk = m.part("sidewalks", "sidewalk")
    asp.box(0, 0.0, 0, width, 0.9, length)          # top 0.45
    conc.box(0, 0.85, 0, 1.1, 0.8, length)          # median barrier
    for sx in (-1, 1):
        walk.box(sx*(width/2-1.1), 0.52, 0, 2.2, 0.16, length)
        lane.box(sx*4.6, 0.49, 0, 0.34, 0.05, length)
        lane.box(sx*(width/2-2.6), 0.49, 0, 0.32, 0.05, length)
        rail.box(sx*(width/2-0.25), 1.25, 0, 0.22, 0.85, length)
        rail.box(sx*(width/2-0.25), 1.95, 0, 0.16, 0.30, length)
        for z in range(int(-length/2)+14, int(length/2), 26):
            rail.box(sx*(width/2-0.25), 1.15, z, 0.30, 1.5, 0.30)
    for tz in (-length*0.30, length*0.30):
        conc.cylinder(0, -4.5, tz, 5.5, 7.0, 9.0, seg=12)
    return asp

def make_bridge_city():
    """Suspension city bridge (George Washington / Brooklyn style):
    260u deck flush at y=0.45, twin towers, main cables, suspenders.
    Placed/scaled by code at real crossings; deck is drivable."""
    m = Model("bridge_city")
    _city_deck(m)
    steel = m.part("towers", "steel"); cable = m.part("cables", "white")
    for tz in (-72, 72):
        for sx in (-1, 1):
            steel.bevel_box(sx*9.0, 24, tz, 2.6, 48, 2.6, 0.35)
        steel.box(0, 46, tz, 20.5, 2.8, 2.8)
        steel.box(0, 30, tz, 20.5, 2.2, 2.2)
        steel.box(0, 14, tz, 20.5, 2.0, 2.0)
    for sx in (-1, 1):
        prev = None
        for i in range(25):
            t = i/24; z = -130 + 260*t
            y = 3.0 + 45.0*(abs(2*t-1)**1.8)
            p = (sx*9.0, y, z)
            if prev: cable.tube(prev, p, 0.32, seg=7)
            if i % 2 == 0 and abs(z) < 118:
                cable.tube(p, (sx*9.0, 1.4, z), 0.11, seg=6)
            prev = p
    return m

def make_bridge_truss():
    """Cantilever/truss city bridge (Queensboro style): deck flush
    at y=0.45, riveted truss sides + portal frames, drivable."""
    m = Model("bridge_truss")
    _city_deck(m)
    steel = m.part("truss", "steel")
    for sx in (-1, 1):
        x = sx*9.2
        steel.box(x, 10.5, 0, 0.55, 0.55, 252)   # top chord
        steel.box(x, 2.2, 0, 0.55, 0.55, 252)    # bottom chord
        prev_top = None
        for i in range(15):
            z = -126 + i*18
            steel.box(x, 6.3, z, 0.45, 8.6, 0.45)  # verticals
            if prev_top is not None:
                steel.tube((x, 2.2, prev_top), (x, 10.5, z), 0.20, seg=6)
                steel.tube((x, 10.5, prev_top), (x, 2.2, z), 0.20, seg=6)
            prev_top = z
    for tz in (-90, -45, 0, 45, 90):
        steel.box(0, 11.2, tz, 19.5, 0.6, 0.6)   # portal beams
        steel.tube((-9.2, 10.5, tz), (0, 12.6, tz), 0.18, seg=6)
        steel.tube((9.2, 10.5, tz), (0, 12.6, tz), 0.18, seg=6)
    return m

def make_tunnel_tube():
    """Drivable tunnel bore (Lincoln/Holland style): deck flush at
    y=0.45 inside a lit concrete tube with portal faces both ends.
    Interior is open (no end caps) so the taxi drives through."""
    m = Model("tunnel_tube")
    asp = m.part("deck", "asphalt"); lane = m.part("dashes", "lane")
    conc = m.part("tube", "concrete"); dark = m.part("lining", "black")
    lamp = m.part("lamps", "lamp"); trim = m.part("trim", "trim")
    L = 260.0
    asp.box(0, 0.0, 0, 17, 0.9, L)
    conc.box(0, 0.85, 0, 1.0, 0.8, L)
    for sx in (-1, 1):
        lane.box(sx*4.4, 0.49, 0, 0.34, 0.05, L)
        lane.box(sx*7.4, 0.49, 0, 0.32, 0.05, L)
    # arched shell: half-cylinder segments, outside + inside lining
    seg = 12; R = 10.5
    for i in range(seg):
        a0 = math.pi*i/seg; a1 = math.pi*(i+1)/seg
        def pt(a, r, z):
            return (r*math.cos(a), 0.4 + r*math.sin(a)*0.82, z)
        conc.quad(pt(a0, R, -L/2), pt(a1, R, -L/2),
                  pt(a1, R, L/2), pt(a0, R, L/2))
        dark.quad(pt(a1, R-0.55, -L/2), pt(a0, R-0.55, -L/2),
                  pt(a0, R-0.55, L/2), pt(a1, R-0.55, L/2))
    for z in range(-110, 121, 22):  # ceiling light strips
        lamp.box(0, 8.55, z, 2.6, 0.18, 3.2)
    for sz in (-1, 1):  # portal faces: frame around the opening
        z = sz*L/2
        for sx in (-1, 1):
            conc.box(sx*10.6, 4.6, z, 3.4, 9.6, 1.6)
        conc.box(0, 10.6, z, 24.5, 3.2, 1.6)
        trim.box(0, 9.15, z + sz*0.85, 18.5, 0.5, 0.18)
    return m

def make_gantry():
    """Overhead interstate sign gantry: truss + green guide panels."""
    m = Model("sign_gantry")
    steel = m.part("truss", "steel"); board = m.part("panels", "signboard")
    trim = m.part("trim", "white")
    for sx in (-1, 1):
        steel.cylinder(sx*19, 6.5, 0, 0.45, 0.38, 13, seg=10)
        steel.box(sx*19, 0.5, 0, 2.2, 1.0, 2.2)
    steel.box(0, 13.2, 0, 40, 0.7, 0.7)
    steel.box(0, 11.4, 0, 40, 0.5, 0.5)
    for x in range(-18, 19, 4):
        steel.tube((x, 11.4, 0), (x+2, 13.2, 0), 0.14, seg=6)
    for cx in (-9.5, 9.5):
        board.bevel_box(cx, 9.2, 0.35, 16.5, 4.6, 0.35, 0.2)
        trim.box(cx, 11.35, 0.56, 16.1, 0.28, 0.06)
        trim.box(cx, 7.05, 0.56, 16.1, 0.28, 0.06)
    return m

def make_overpass():
    """Cross-road overpass: deck, parapets, piers, approach aprons."""
    m = Model("overpass")
    asp = m.part("deck", "asphalt"); lane = m.part("dashes", "lane")
    conc = m.part("piers", "concrete"); rail = m.part("parapet", "concrete")
    apron = m.part("apron", "median")
    asp.box(0, 8.6, 0, 150, 1.0, 17)
    lane.box(0, 9.14, 0, 150, 0.05, 0.4)
    for sz in (-1, 1):
        rail.box(0, 9.7, sz*8.2, 150, 1.2, 0.5)
        lane.box(0, 9.14, sz*6.8, 150, 0.05, 0.34)
    for x in (-52, -20, 20, 52):
        conc.cylinder(x, 4.0, 0, 1.7, 2.0, 8.2, seg=12)
        conc.box(x, 7.9, 0, 4.5, 0.8, 15)
    for sx in (-1, 1):  # grass approach embankments
        apron.quad((sx*75, 8.4, -11), (sx*118, -1.2, -17),
                   (sx*118, -1.2, 17), (sx*75, 8.4, 11))
        apron.quad((sx*118, -1.2, -17), (sx*75, 8.4, -11),
                   (sx*75, 8.4, 11), (sx*118, -1.2, 17))
    return m

def make_traffic_light():
    m = Model("traffic_light")
    pole = m.part("pole", "steel"); head = m.part("head", "black")
    pole.cylinder(0, 4.2, 0, 0.16, 0.12, 8.4, seg=10)
    pole.tube((0, 8.3, 0), (0, 8.7, 4.6), 0.11, seg=8)
    head.bevel_box(0, 7.5, 4.8, 0.85, 2.3, 0.7, 0.12)
    for i, mat in enumerate(["taillight", "gold", "beacon"]):
        lamp = m.part("lamp"+str(i), mat)
        lamp.cylinder(0, 8.25-i*0.72, 5.18, 0.26, 0.26, 0.12, seg=12, axis="z")
    ped = m.part("pedsignal", "black")
    ped.bevel_box(0.55, 3.6, 0.3, 0.7, 0.9, 0.5, 0.08)
    walk = m.part("walklamp", "lamp")
    walk.box(0.55, 3.75, 0.58, 0.4, 0.35, 0.05)
    blade = m.part("nameblade", "signboard")
    blade.bevel_box(0, 9.15, 2.3, 6.4, 0.95, 0.14, 0.07)
    base = m.part("base", "concrete")
    base.cylinder(0, 0.35, 0, 0.55, 0.45, 0.7, seg=10)
    return m

def _street_gaps():
    # intervals along a street between cross streets (offsets
    # -300..300, halfwidth 13.4 incl sidewalk) within +-430
    cuts = sorted([(-430.0, -313.4)] +
                  [(o+13.4, n-13.4) for o, n in
                   zip((-300,-180,-60,0,60,180,300),
                       (-180,-60,0,60,180,300,430))])
    return [(a, b) for a, b in cuts if b - a > 4]

def make_city_grid():
    """240x240 city ground: pad, street grid, sidewalks, crosswalks."""
    m = Model("city_grid")
    pad = m.part("pad", "median"); asp = m.part("streets", "asphalt2")
    walk = m.part("sidewalks", "sidewalk"); lane = m.part("dashes", "lane")
    yell = m.part("center", "lance"); grass = m.part("lawns", "median")
    pad.box(0, 0.09, 0, 860, 0.18, 860)  # green city apron: streets continue to avenues, no pale void
    lawn2 = m.part("lawns2", "farm1")
    for bx in (-90, -30, 30, 90):
        for bz in (-90, -30, 30, 90):
            grass.box(
                bx, 0.21, bz, 44, 0.10, 44)  # two-tone lawns
    for s in (-300, -180, 180, 300):  # outer streets, connected grid
        asp.box(s, 0.25, 0, 17, 0.16, 860)
        asp.box(0, 0.255, s, 860, 0.16, 17)
        for o in (-0.42, 0.42):
            yell.box(s+o, 0.36, 0, 0.30, 0.05, 860)
            yell.box(0, 0.365, s+o, 860, 0.05, 0.30)
        for o in (-6.9, 6.9):
            lane.box(s+o, 0.36, 0, 0.26, 0.05, 860)
            lane.box(0, 0.365, s+o, 860, 0.05, 0.26)
    for s in (-60, 0, 60):
        asp.box(s, 0.26, 0, 17, 0.16, 860)
        asp.box(0, 0.27, s, 860, 0.16, 17)
        # next28: sidewalks segmented at intersections -- full-
        # length strips crossed the perpendicular street as pale
        # bands over the asphalt (corridor validation caught it)
        for a0, b0 in _street_gaps():
            walk.box(s-11.0, 0.30, (a0+b0)/2, 4.8, 0.22, b0-a0)
            walk.box(s+11.0, 0.30, (a0+b0)/2, 4.8, 0.22, b0-a0)
            walk.box((a0+b0)/2, 0.31, s-11.0, b0-a0, 0.22, 4.8)
            walk.box((a0+b0)/2, 0.31, s+11.0, b0-a0, 0.22, 4.8)
        for o in (-0.42,0.42):  # double-yellow center
            yell.box(s+o, 0.37, 0, 0.30, 0.05, 860)
            yell.box(0, 0.38, s+o, 860, 0.05, 0.30)
        for o in (-6.9,6.9):    # parking-lane lines + stalls
            lane.box(s+o, 0.37, 0, 0.26, 0.05, 860)
            lane.box(0, 0.38, s+o, 860, 0.05, 0.26)
            for t in range(-114,116,11):
                if abs(abs(t)-60)<15 or abs(t)<15: continue
                lane.box(s+o+(1.0 if o>0 else -1.0),0.37,t,1.9,0.05,0.28)
                lane.box(t,0.38,s+o+(1.0 if o>0 else -1.0),0.28,0.05,1.9)
        for t in range(-112, 116, 28):
            if abs(t) < 14 or abs(abs(t)-60) < 14: continue
            lane.box(s-4.2, 0.37, t, 0.32, 0.05, 12)
            lane.box(s+4.2, 0.37, t, 0.32, 0.05, 12)
            lane.box(t, 0.38, s-4.2, 12, 0.05, 0.32)
            lane.box(t, 0.38, s+4.2, 12, 0.05, 0.32)
    curb = m.part("curbs", "concrete")
    for s in (-60, 0, 60):
        for sx in (-1, 1):
            for a0, b0 in _street_gaps():  # next28 segmented curbs
                curb.box(s+sx*8.9, 0.34, (a0+b0)/2, 0.7, 0.30, b0-a0)
                curb.box((a0+b0)/2, 0.34, s+sx*8.9, b0-a0, 0.30, 0.7)
    for ix in (-60, 0, 60):                     # stop lines + manholes
        for iz in (-60, 0, 60):
            lane.box(ix-4.2, 0.40, iz-13.5, 7.6, 0.05, 0.8)
            lane.box(ix+4.2, 0.40, iz+13.5, 7.6, 0.05, 0.8)
            curb.cylinder(ix+3, 0.36, iz+3, 0.9, 0.9, 0.06, seg=12)
    for ix in (-60, 0, 60):                     # crosswalks
        for iz in (-60, 0, 60):
            for k in range(-2, 3):
                lane.box(ix+k*3.0, 0.39, iz-11.5, 1.7, 0.05, 4.6)
                lane.box(ix+k*3.0, 0.39, iz+11.5, 1.7, 0.05, 4.6)
                lane.box(ix-11.5, 0.40, iz+k*3.0, 4.6, 0.05, 1.7)
                lane.box(ix+11.5, 0.40, iz+k*3.0, 4.6, 0.05, 1.7)
    return m

def make_shield():
    m = Model("shield")
    post = m.part("post", "steel"); post.cylinder(0, 2.6, -0.12, 0.11, 0.11, 5.2, seg=8)
    blue = m.part("shield", "shieldblue"); red = m.part("band", "shieldred")
    wht = m.part("border", "white")
    outline = [(-1.55,6.9),(1.55,6.9),(1.62,5.9),(1.25,4.7),(0,3.95),(-1.25,4.7),(-1.62,5.9)]
    for part, sc, z in [(wht, 1.10, 0.0), (blue, 1.0, 0.07),
                        (wht, 1.10, -0.14), (blue, 1.0, -0.07)]:
        pts = [(x*sc, 5.42+(y-5.42)*sc) for x, y in outline]
        for i in range(1, len(pts)-1):
            part.tri((pts[0][0], pts[0][1], z), (pts[i][0], pts[i][1], z),
                     (pts[i+1][0], pts[i+1][1], z))
    red.box(0, 6.62, 0.10, 3.0, 0.62, 0.05)
    red.box(0, 6.62, -0.10, 3.0, 0.62, 0.05)
    return m

def make_street_name_sign():
    """Green street-name blades on a pole (both faces, text in code)."""
    m=Model("street_name_sign")
    pole=m.part("pole","steel"); pole.cylinder(0,3.4,0,0.11,0.09,6.8,seg=8)
    board=m.part("blades","signboard"); trim=m.part("trim","white")
    board.bevel_box(0,6.35,0,7.6,1.05,0.16,0.08)
    board.bevel_box(0,5.15,0,7.6,1.05,0.16,0.08)
    for yy in (6.35,5.15):
        for zz in (0.10,-0.10):
            trim.box(0,yy+0.44,zz,7.3,0.12,0.04)
            trim.box(0,yy-0.44,zz,7.3,0.12,0.04)
    return m

def make_welcome_sign():
    m = Model("welcome_sign")
    post = m.part("posts", "steel")
    for sx in (-1, 1): post.cylinder(sx*3.4, 2.4, -0.15, 0.14, 0.14, 4.8, seg=8)
    board = m.part("board", "signboard")
    board.bevel_box(0, 5.6, 0, 9.6, 3.4, 0.28, 0.18)
    trim = m.part("trim", "white")
    trim.box(0, 7.22, 0.16, 9.2, 0.22, 0.05); trim.box(0, 3.98, 0.16, 9.2, 0.22, 0.05)
    trim.box(-4.62, 5.6, 0.16, 0.22, 3.3, 0.05); trim.box(4.62, 5.6, 0.16, 0.22, 3.3, 0.05)
    return m

def make_billboard():
    m = Model("billboard")
    post = m.part("posts", "steel")
    for sx in (-1, 1): post.cylinder(sx*4.5, 6, -0.4, 0.42, 0.42, 12, seg=10)
    panel = m.part("panel", "paint")
    panel.bevel_box(0, 15.5, 0, 17, 7.6, 0.5, 0.3)
    frame = m.part("frame", "white")
    frame.box(0, 19.15, 0.28, 16.6, 0.4, 0.06); frame.box(0, 11.85, 0.28, 16.6, 0.4, 0.06)
    lamp = m.part("lights", "lamp")
    for x in (-6, 0, 6): lamp.box(x, 19.7, 0.9, 1.1, 0.35, 0.7)
    return m

def make_flag():
    m = Model("flag")
    pole = m.part("pole", "steel"); pole.cylinder(0, 7.5, 0, 0.13, 0.09, 15, seg=10)
    gold = m.part("finial", "gold"); gold.sphere(0, 15.25, 0, 0.32, seg=10, rings=8)
    red = m.part("stripes", "red"); wht = m.part("field", "white")
    blue = m.part("canton", "shieldblue")
    seg = 10
    for i in range(seg):
        x0 = 0.15 + i*0.52; x1 = x0 + 0.52
        w0 = 0.35*math.sin(i*0.9); w1 = 0.35*math.sin((i+1)*0.9)
        for r in range(7):
            y0 = 14.7 - r*0.42; y1 = y0 - 0.42
            part = red if r % 2 == 0 else wht
            part.quad((x0, y0, w0), (x1, y0, w1), (x1, y1, w1), (x0, y1, w0))
            part.quad((x1, y0, w1), (x0, y0, w0), (x0, y1, w0), (x1, y1, w1))
        if i < 4:
            blue.quad((x0, 14.72, w0+0.02), (x1, 14.72, w1+0.02),
                      (x1, 12.62, w1+0.02), (x0, 12.62, w0+0.02))
    return m

def make_rest_stop():
    m = Model("rest_stop")
    pad = m.part("parking", "asphalt2"); pad.box(0, 0.10, 6, 34, 0.2, 20)
    lane = m.part("stripes", "lane")
    for x in range(-15, 17, 5): lane.box(x, 0.22, 8, 0.3, 0.05, 9)
    wall = m.part("walls", "cream"); wall.bevel_box(0, 3.0, -6, 20, 6, 9, 0.4)
    win = m.part("windows", "window"); win.box(0, 3.4, -1.42, 17, 2.6, 0.12)
    roof = m.part("roof", "teal"); roof.prism_roof(0, 6, -6, 21.5, 3.0, 10.5, ridge_along_z=False)
    trim = m.part("trim", "red"); trim.box(0, 6.1, -1.2, 20.6, 0.7, 0.5)
    return m

def make_cactus():
    m = Model("cactus")
    c = m.part("body", "cactus")
    c.cylinder(0, 2.6, 0, 0.55, 0.48, 5.2, seg=12)
    c.sphere(0, 5.25, 0, 0.5, seg=12, rings=8)
    for sx in (-1, 1):
        c.tube((sx*0.5, 3.1, 0), (sx*1.25, 3.1, 0), 0.34, seg=10)
        c.cylinder(sx*1.25, 3.9, 0, 0.34, 0.30, 1.9, seg=10)
        c.sphere(sx*1.25, 4.9, 0, 0.32, seg=10, rings=7)
    fl = m.part("flower", "pink"); fl.sphere(0, 5.8, 0, 0.24, seg=8, rings=6)
    return m

def make_pine():
    m = Model("pine")
    trunk = m.part("trunk", "trunk"); trunk.cylinder(0, 1.8, 0, 0.30, 0.18, 3.6, seg=9)
    leaf = m.part("needles", "pine")
    for y, r, h in [(3.4, 2.5, 3.6), (5.6, 1.9, 3.2), (7.6, 1.25, 2.8)]:
        leaf.cylinder(0, y+h/2, 0, r, 0.12, h, seg=12)
    return m

def make_palm():
    m = Model("palm")
    trunk = m.part("trunk", "trunk")
    prev = (0, 0, 0)
    for i in range(1, 6):
        p = (0.55*i*i/5, i*1.7, 0)
        trunk.tube(prev, p, 0.30-0.03*i, seg=9); prev = p
    leaf = m.part("fronds", "palm")
    for i in range(9):
        a = i/9*2*math.pi
        tip = (prev[0]+3.6*math.cos(a), prev[1]+0.4, 3.6*math.sin(a))
        mid = (prev[0]+1.9*math.cos(a), prev[1]+1.15, 1.9*math.sin(a))
        leaf.tube(prev, mid, 0.16, seg=6, r2=0.10)
        leaf.tube(mid, tip, 0.10, seg=6, r2=0.03)
    nut = m.part("coconuts", "dirt")
    for i in range(3): nut.sphere(prev[0]+0.4*math.cos(i*2.1), prev[1]-0.45,
                                  0.4*math.sin(i*2.1), 0.30, seg=8, rings=6)
    return m

def make_rock():
    m = Model("rock")
    r = m.part("rock", "rock")
    seg = 9
    rings = []
    for y, rad, seed in [(0, 2.6, 1), (1.3, 2.0, 2), (2.4, 1.1, 3)]:
        rings.append([(rad*(1+0.22*math.sin(seed+i*2.4))*math.cos(2*math.pi*i/seg), y,
                       rad*(1+0.22*math.cos(seed+i*1.8))*math.sin(2*math.pi*i/seg))
                      for i in range(seg)])
    for s in range(2):
        for i in range(seg):
            j = (i+1) % seg
            r.quad(rings[s][i], rings[s][j], rings[s+1][j], rings[s+1][i])
    for i in range(seg):
        j = (i+1) % seg
        r.tri(rings[2][i], rings[2][j], (0.3, 3.4, -0.2))
    return m

def make_cloud():
    m = Model("cloud")
    c = m.part("puffs", "cloud"); g = m.part("shade", "cloudshade")
    for x, y, z, r in [(0,0,0,7),(-7,-0.8,1,5),(7,-0.6,-1,5.5),
                       (-3.5,1.8,-1,4.5),(4,1.6,1.5,4.2),(11,-1.4,0,3.6),
                       (-11,-1.6,0,3.8)]:
        c.sphere(x, y, z, r, seg=12, rings=8, sy=0.38)
        g.sphere(x, y-r*0.22, z, r*0.92, seg=10, rings=6, sy=0.30)
    return m

def make_bird():
    m = Model("bird")
    body = m.part("body", "white")
    body.sphere(0, 0, 0, 0.42, seg=10, rings=8, sy=0.8)
    head = m.part("head", "black"); head.sphere(0, 0.22, 0.48, 0.24, seg=9, rings=7)
    beak = m.part("beak", "gold"); beak.cylinder(0, 0.18, 0.78, 0.02, 0.09, 0.34, seg=7, axis="z")
    wing = m.part("wings", "steel")
    for sx in (-1, 1):
        wing.quad((sx*0.25, 0.12, 0.28), (sx*2.3, 0.85, -0.15),
                  (sx*2.45, 0.80, -0.62), (sx*0.25, 0.05, -0.38))
        wing.quad((sx*2.3, 0.85, -0.15), (sx*0.25, 0.12, 0.28),
                  (sx*0.25, 0.05, -0.38), (sx*2.45, 0.80, -0.62))
    tail = m.part("tail", "steel"); tail.box(0, 0.05, -0.62, 0.55, 0.07, 0.5)
    return m

def make_turbine():
    m = Model("turbine_tower")
    t = m.part("tower", "white"); t.cylinder(0, 26, 0, 1.7, 0.9, 52, seg=12)
    nac = m.part("nacelle", "white"); nac.bevel_box(0, 53, 1.6, 2.4, 2.6, 6.5, 0.5)
    return m

def make_turbine_rotor():
    m = Model("turbine_rotor")
    hub = m.part("hub", "white"); hub.sphere(0, 0, 0, 1.25, seg=12, rings=9)
    blade = m.part("blades", "white")
    for i in range(3):
        a = i*2*math.pi/3
        dx, dy = math.cos(a), math.sin(a)
        px, py = -dy, dx
        blade.quad((dx*1.0+px*0.55, dy*1.0+py*0.55, 0),
                   (dx*1.0-px*0.55, dy*1.0-py*0.55, 0),
                   (dx*21-px*0.16, dy*21-py*0.16, 0.5),
                   (dx*21+px*0.16, dy*21+py*0.16, 0.5))
        blade.quad((dx*1.0-px*0.55, dy*1.0-py*0.55, 0),
                   (dx*1.0+px*0.55, dy*1.0+py*0.55, 0),
                   (dx*21+px*0.16, dy*21+py*0.16, 0.5),
                   (dx*21-px*0.16, dy*21-py*0.16, 0.5))
    return m

def make_water_tower():
    m = Model("water_tower")
    leg = m.part("legs", "steel")
    for sx in (-1, 1):
        for sz in (-1, 1):
            leg.tube((sx*5.2, 0, sz*5.2), (sx*3.4, 17, sz*3.4), 0.34, seg=8)
    tank = m.part("tank", "paint")
    tank.cylinder(0, 22.5, 0, 6.4, 6.4, 9, seg=18)
    tank.cylinder(0, 16.8, 0, 2.2, 6.4, 2.6, seg=18)
    roof = m.part("roof", "roof"); roof.cylinder(0, 29.2, 0, 6.9, 0.4, 4.4, seg=18)
    return m

def make_barn():
    m = Model("barn")
    wall = m.part("walls", "barn"); wall.bevel_box(0, 3.4, 0, 13, 6.8, 10, 0.3)
    roof = m.part("roof", "roof")
    roof.prism_roof(0, 6.8, 0, 14.2, 3.8, 11.2, ridge_along_z=True)
    trim = m.part("trim", "white")
    trim.box(0, 2.9, 5.08, 4.6, 5.4, 0.16)
    door = m.part("door", "barn"); door.box(0, 2.9, 5.18, 4.0, 4.8, 0.10)
    trim.box(0, 8.2, 5.62, 2.0, 2.0, 0.14)
    win = m.part("windows", "window"); win.box(0, 8.2, 5.72, 1.6, 1.6, 0.08)
    return m

def make_silo():
    m = Model("silo")
    body = m.part("body", "concrete"); body.cylinder(0, 9, 0, 3.1, 3.1, 18, seg=16)
    band = m.part("bands", "steel")
    for y in (3, 7, 11, 15): band.cylinder(0, y, 0, 3.22, 3.22, 0.35, seg=16)
    dome = m.part("dome", "steel"); dome.sphere(0, 18, 0, 3.15, seg=16, rings=8, sy=0.75)
    return m

def make_lighthouse():
    m = Model("lighthouse")
    wht = m.part("tower", "white"); red = m.part("stripes", "red")
    for i in range(5):
        part = red if i % 2 else wht
        part.cylinder(0, 3+i*5.4, 0, 3.3-i*0.28, 3.02-i*0.28, 5.4, seg=16)
    gal = m.part("gallery", "black"); gal.cylinder(0, 30.6, 0, 2.7, 2.7, 0.7, seg=16)
    lamp = m.part("lamp", "lamp"); lamp.cylinder(0, 32.6, 0, 1.7, 1.7, 3.2, seg=12)
    roof = m.part("roof", "red"); roof.cylinder(0, 35.6, 0, 2.3, 0.2, 2.8, seg=12)
    ped = m.part("pedsignal", "black")
    ped.bevel_box(0.55, 3.6, 0.3, 0.7, 0.9, 0.5, 0.08)
    walk = m.part("walklamp", "lamp")
    walk.box(0.55, 3.75, 0.58, 0.4, 0.35, 0.05)
    blade = m.part("nameblade", "signboard")
    blade.bevel_box(0, 9.15, 2.3, 6.4, 0.95, 0.14, 0.07)
    base = m.part("base", "concrete"); base.cylinder(0, 0.6, 0, 5.2, 4.4, 1.2, seg=16)
    return m

def make_sky_dome():
    """Inverted gradient sky dome (bands), radius 5200, unlit."""
    m = Model("sky_dome")
    bands = [("sky_low", -0.06, 0.04), ("sky_mid", 0.04, 0.16),
             ("sky_mid", 0.16, 0.34), ("sky_high", 0.34, 0.58),
             ("sky_high", 0.58, 0.80), ("sky_top", 0.80, 1.01)]
    seg, R = 28, 5200.0
    for mat, y0, y1 in bands:
        part = m.part(mat, mat)
        rings = []
        for yy in (y0, y1):
            r = R*math.sqrt(max(0.0, 1-yy*yy))
            rings.append([(r*math.cos(2*math.pi*i/seg), R*yy,
                           r*math.sin(2*math.pi*i/seg)) for i in range(seg)])
        for i in range(seg):
            j = (i+1) % seg
            part.quad(rings[0][j], rings[0][i], rings[1][i], rings[1][j])
    return m

def make_df_block(name, wall, w, d, h, floors):
    """Drive-Forever-style low wide block: flat pastel walls, big
    dark window bands, flat parapet roof. Front faces +Z."""
    m = Model(name)
    body = m.part("body", wall)
    body.box(0, h/2, 0, w, h, d)
    roof = m.part("roof", "df_roof")
    roof.box(0, h+0.25, 0, w+0.6, 0.5, d+0.6)
    trim = m.part("trim", "white")
    trim.box(0, 0.35, 0, w+0.3, 0.7, d+0.3)
    win = m.part("windows", "df_win")
    for f in range(floors):
        y = 2.2 + f*(h-2.5)/max(1,floors)
        wh = 2.6 if f == 0 else 1.9
        n = max(3, int(w//4.2))
        for i in range(n):
            x = -w/2 + (i+0.5)*w/n
            win.box(x, y, d/2+0.06, w/n-0.9, wh, 0.12)
            win.box(x, y, -d/2-0.06, w/n-0.9, wh, 0.12)
        n2 = max(2, int(d//4.2))
        for i in range(n2):
            z = -d/2 + (i+0.5)*d/n2
            win.box(w/2+0.06, y, z, 0.12, wh, d/n2-0.9)
            win.box(-w/2-0.06, y, z, 0.12, wh, d/n2-0.9)
    door = m.part("door", "df_win")
    door.box(0, 1.6, d/2+0.08, 2.2, 3.2, 0.14)
    return m

def make_df_parking():
    m = Model("df_parking")
    pad = m.part("pad", "asphalt2"); pad.box(0, 0.16, 0, 36, 0.32, 24)
    lane = m.part("stalls", "lane")
    for x in range(-15, 17, 5):
        lane.box(x, 0.35, -7.5, 0.28, 0.06, 8)
        lane.box(x, 0.35, 7.5, 0.28, 0.06, 8)
    lane.box(0, 0.35, -11.4, 35, 0.06, 0.3)
    lane.box(0, 0.35, 11.4, 35, 0.06, 0.3)
    return m

def make_df_tree():
    m = Model("df_tree")
    trunk = m.part("trunk", "trunk")
    trunk.cylinder(0, 2.2, 0, 0.42, 0.28, 4.4, seg=8)
    leaf = m.part("canopy", "leaves"); leaf2 = m.part("canopy2", "leaves2")
    leaf.sphere(0, 6.4, 0, 3.1, seg=9, rings=7, sy=1.15)
    leaf2.sphere(2.0, 5.2, 0.6, 2.0, seg=8, rings=6)
    leaf2.sphere(-2.0, 5.6, -0.5, 2.1, seg=8, rings=6)
    leaf.sphere(0.3, 8.4, -0.4, 1.9, seg=8, rings=6)
    return m

DF_BLOCKS = [
    ("df_block_a","df_tan",30,16,9,2), ("df_block_b","df_cream",26,16,12,3),
    ("df_block_c","df_brick",32,17,8,2), ("df_block_d","df_grey",28,16,13,3),
    ("df_block_e","df_white",24,15,10,2), ("df_block_f","df_orange",30,16,9,2),
    ("df_block_g","df_tan",22,15,15,4), ("df_block_h","df_grey",34,18,11,3),
]

def make_road_joint():
    """Asphalt joint pad sealing wedge gaps at chunk vertices."""
    m = Model("road_joint")
    asp = m.part("deck", "asphalt2")
    asp.cylinder(0, 0.23, 0, 17.6, 17.6, 0.46, seg=20)
    lane = m.part("ring", "lane")
    lane.cylinder(0, 0.47, 0, 15.9, 15.9, 0.04, seg=20)
    asp2 = m.part("deck2", "asphalt")
    asp2.cylinder(0, 0.48, 0, 15.2, 15.2, 0.04, seg=20)
    return m

def make_ramp_wedge():
    """next25 actual highway system: merge/exit gore wedge, 140u
    long (+Z travel), tapering asphalt acceleration lane with
    chevron gore markings, edge lines, guardrail + posts on the
    outer edge, embankment apron. Top y~0.46 flush highway deck."""
    m = Model("ramp_wedge")
    asp = m.part("asphalt", "asphalt"); lane = m.part("dashes", "lane")
    yell = m.part("edgeyellow", "lance"); rail = m.part("guardrail", "guardrail")
    post = m.part("posts", "steel"); apron = m.part("apron", "median")
    # tapered lane: wide (9u) at z=-70 narrowing to a point z=+70
    asp.quad((-4.5, 0.42, -70), (4.5, 0.42, -70),
             (0.4, 0.42, 70), (-4.5, 0.42, 70))
    asp.quad((4.5, 0.42, -70), (-4.5, 0.42, -70),
             (-4.5, 0.42, 70), (0.4, 0.42, 70))
    # gore chevrons in the taper
    for k in range(6):
        z = -52 + k * 20; w = 3.6 - k * 0.55
        lane.tri((-w, 0.47, z), (w, 0.47, z), (0, 0.47, z + 9))
    # edge lines: straight inner, diagonal outer
    lane.box(-4.3, 0.47, 0, 0.4, 0.05, 140)
    yell.quad((4.3, 0.47, -70), (4.7, 0.47, -70),
              (0.8, 0.47, 70), (0.4, 0.47, 70))
    # guardrail along outer diagonal edge + posts
    for k in range(8):
        t0, t1 = k / 8, (k + 1) / 8
        x0, z0 = 5.2 - 4.1 * t0, -70 + 140 * t0
        x1, z1 = 5.2 - 4.1 * t1, -70 + 140 * t1
        rail.tube((x0, 0.95, z0), (x1, 0.95, z1), 0.14, seg=6)
        post.box(x0, 0.5, z0, 0.22, 1.0, 0.22)
    apron.quad((5.4, 0.30, -70), (13, -1.8, -70),
               (5, -1.8, 70), (1.2, 0.30, 70))
    apron.quad((13, -1.8, -70), (5.4, 0.30, -70),
               (1.2, 0.30, 70), (5, -1.8, 70))
    return m

def make_sun_disc():
    m = Model("sun_disc")
    core = m.part("core", "gold"); core.sphere(0, 0, 0, 190, seg=18, rings=12)
    halo = m.part("halo", "lamp")
    halo.cylinder(0, 0, 0, 330, 330, 6, seg=28, axis="z")
    halo2 = m.part("halo2", "sign")
    halo2.cylinder(0, 0, -8, 520, 520, 4, seg=28, axis="z")
    return m

def main():
    import sys
    folder_meta()
    only = [a for a in sys.argv[1:] if not a.startswith("-")]
    builders = {
        "bridge_city": make_bridge_city, "bridge_truss": make_bridge_truss,
        "tunnel_tube": make_tunnel_tube, "bridge": make_bridge,
        "terrain_america": None, "avenue_100": make_avenue,
        "highway_1000": make_highway, "sign_gantry": make_gantry,
        "shield": make_shield, "street_name_sign": make_street_name_sign,
        "beacon": make_beacon, "taxi_checker": make_taxi_checker,
        "city_grid": make_city_grid, "traffic_light": make_traffic_light,
        "df_parking": make_df_parking, "df_tree": make_df_tree,
        "road_joint": make_road_joint, "ramp_wedge": make_ramp_wedge,
        **{n: (lambda n=n,w=w_,a=a,b=b,c=c,d=d: make_df_block(n,w,a,b,c,d)) for n,w_,a,b,c,d in DF_BLOCKS},
        "roadsign": make_roadsign, "car_detail": make_car_detail,
        "wheel": make_wheel,
    }
    if only:
        total = 0
        for name in only:
            if name == "terrain_america":
                total += make_terrain()
            elif name == "rivers":
                total += make_rivers()
            elif name in builders and builders[name]:
                total += builders[name]().write()
            else:
                print("unknown model", name)
        print(f"TOTAL {total} tris (filtered {only})")
        return
    models=[make_tower(),make_brick(),
            make_glass(),make_house(),make_gas(),make_diner(),
            make_passenger(),make_beacon(),make_roadsign(),make_mountain(),
            make_liberty(),make_goldengate(),make_arch(),
            make_needle(),make_whitehouse(),make_hollywood(),
            make_vegas(),make_highway(),make_ramp(),make_interchange(),
            make_bridge(),make_bridge_city(),make_bridge_truss(),make_tunnel_tube(),make_city_grid(),make_shield(),make_gantry(),
            make_overpass(),make_street_name_sign(),make_welcome_sign(),make_billboard(),make_flag(),
            make_rest_stop(),make_empire(),make_chrysler(),make_one_wtc(),make_willis(),make_transamerica(),make_washington_monument(),make_capitol(),make_la_tower(),make_stratosphere(),make_boa_atlanta(),make_reunion(),make_hancock(),make_miami_tower(),make_denver_tower(),make_avenue(),make_taxi_checker(),make_car_detail(),make_sea(),
            make_rock(),make_cloud(),make_bird(),make_turbine(),
            make_turbine_rotor(),make_water_tower(),make_barn(),
            make_silo(),make_lighthouse(),make_sky_dome(),make_sun_disc()]
    total=sum(m.write() for m in models)
    total+=make_terrain()+make_rivers()
    write_elevation_cs()
    models=models+[None]*11
    print(f"TOTAL {len(models)} models, {total} tris -> {OUT}")

if __name__=="__main__":
    main()
