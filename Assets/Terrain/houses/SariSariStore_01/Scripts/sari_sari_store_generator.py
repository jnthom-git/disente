# PS1-style sari-sari store generator for Blender (run from the Scripting tab)
# Builds the base geometry with correct sizes, origins and names:
#   SM_SariSariStore_01  walls with a real window opening + shallow display space,
#                        roof, sign, shutter + stick, counter, grill, sachets, candy jars
#   SM_Bench_01, SM_BottleCrate_01, SM_LPGTank_01  (separate props, origin at bottom center)
# 1 unit = 1 m. Store origin at bottom center of the footprint, front (window) faces -Y.
# UVs are not generated here; the finished UVs and texture live in SariSariStore_01.blend.

import bpy, bmesh, math
from mathutils import Vector

# ---------- Settings ----------
W, D = 4.5, 3.5                 # footprint width (X) and depth (Y)
FRONT_H, BACK_H = 2.7, 2.3      # wall height at front and back
SPLIT = 1.0                     # hollow block below, wood above
WIN_W, WIN_Z0, WIN_Z1 = 2.8, 1.0, 2.1
DEPTH = 0.6                     # display space depth
ROOF_FRONT, ROOF_SIDE, ROOF_T = 0.6, 0.2, 0.06
SUFFIX = ""                     # e.g. "_v2" to build a second copy without replacing the first

XH, YF, YB = W/2, -D/2, D/2
WX, YR = WIN_W/2, YF + DEPTH
def wz(y): return FRONT_H + (BACK_H - FRONT_H) * (y - YF) / D

mat = bpy.data.materials.get("M_SariSariStore_01") or bpy.data.materials.new("M_SariSariStore_01")

class Mesh:
    def __init__(self): self.v, self.f, self.idx = [], [], {}
    def vert(self, p):
        k = tuple(round(c, 4) for c in p)
        if k not in self.idx: self.idx[k] = len(self.v); self.v.append(k)
        return self.idx[k]
    def face(self, *pts): self.f.append(tuple(self.vert(p) for p in pts))
    def box(self, x0, x1, y0, y1, z0, z1, skip=()):
        c = [(x0,y0,z0),(x1,y0,z0),(x1,y1,z0),(x0,y1,z0),(x0,y0,z1),(x1,y0,z1),(x1,y1,z1),(x0,y1,z1)]
        self.corners(c, skip)
    def corners(self, c, skip=()):
        faces = {"bottom":(0,3,2,1),"top":(4,5,6,7),"front":(0,1,5,4),"right":(1,2,6,5),"back":(2,3,7,6),"left":(3,0,4,7)}
        o = len(self.v); self.v += [tuple(p) for p in c]
        for k, f in faces.items():
            if k not in skip: self.f.append(tuple(o+i for i in f))
    def cyl(self, cx, cy, z0, z1, r, n, rot=0.0):
        o = len(self.v)
        for z in (z0, z1):
            for i in range(n):
                a = 2*math.pi*i/n + rot; self.v.append((cx + r*math.cos(a), cy + r*math.sin(a), z))
        self.f += [(o+i, o+(i+1)%n, o+(i+1)%n+n, o+i+n) for i in range(n)]
        self.f.append(tuple(o+n+i for i in range(n)))

def build(name, m, loc=(0,0,0), recalc=True):
    name += SUFFIX
    old = bpy.data.objects.get(name)
    if old: bpy.data.objects.remove(old, do_unlink=True)
    me = bpy.data.meshes.new(name); me.from_pydata(m.v, [], m.f); me.update()
    if recalc:
        bm = bmesh.new(); bm.from_mesh(me)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        bm.to_mesh(me); bm.free()
    for p in me.polygons: p.use_smooth = False
    me.materials.append(mat)
    ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
    ob.location = loc
    return ob

# ---------- Store ----------
s = Mesh()
# Front wall with window hole (normals -Y)
s.face((-XH,YF,0),(XH,YF,0),(XH,YF,SPLIT),(WX,YF,SPLIT),(-WX,YF,SPLIT),(-XH,YF,SPLIT))
s.face((-XH,YF,SPLIT),(-WX,YF,SPLIT),(-WX,YF,WIN_Z1),(-WX,YF,FRONT_H),(-XH,YF,FRONT_H))
s.face((WX,YF,SPLIT),(XH,YF,SPLIT),(XH,YF,FRONT_H),(WX,YF,FRONT_H),(WX,YF,WIN_Z1))
s.face((-WX,YF,WIN_Z1),(WX,YF,WIN_Z1),(WX,YF,FRONT_H),(-WX,YF,FRONT_H))
# Other walls, lower and upper bands
for (x0,y0),(x1,y1) in [((XH,YF),(XH,YB)), ((XH,YB),(-XH,YB)), ((-XH,YB),(-XH,YF))]:
    s.face((x0,y0,0),(x1,y1,0),(x1,y1,SPLIT),(x0,y0,SPLIT))
    s.face((x0,y0,SPLIT),(x1,y1,SPLIT),(x1,y1,wz(y1)),(x0,y0,wz(y0)))
# Display space (faces point into the opening)
s.face((-WX,YR,WIN_Z0),(WX,YR,WIN_Z0),(WX,YR,WIN_Z1),(-WX,YR,WIN_Z1))
s.face((-WX,YF,WIN_Z0),(-WX,YR,WIN_Z0),(-WX,YR,WIN_Z1),(-WX,YF,WIN_Z1))
s.face((WX,YR,WIN_Z0),(WX,YF,WIN_Z0),(WX,YF,WIN_Z1),(WX,YR,WIN_Z1))
s.face((-WX,YF,WIN_Z1),(-WX,YR,WIN_Z1),(WX,YR,WIN_Z1),(WX,YF,WIN_Z1))
s.face((-WX,YF,WIN_Z0),(WX,YF,WIN_Z0),(WX,YR,WIN_Z0),(-WX,YR,WIN_Z0))
store = build("SM_SariSariStore_01", s, recalc=False)
# The walls are an open shell, so recalc can't tell inside from outside.
# Point each face outward, or into the opening for the display space.
me = store.data
bm = bmesh.new(); bm.from_mesh(me)
for f in bm.faces:
    c = f.calc_center_median()
    want = None
    if abs(c.y - YF) < 1e-3: want = Vector((0,-1,0))
    elif abs(c.y - YR) < 1e-3: want = Vector((0,-1,0))
    elif abs(c.y - YB) < 1e-3: want = Vector((0,1,0))
    elif abs(c.x - XH) < 1e-3: want = Vector((1,0,0))
    elif abs(c.x + XH) < 1e-3: want = Vector((-1,0,0))
    elif abs(c.x + WX) < 1e-3: want = Vector((1,0,0))
    elif abs(c.x - WX) < 1e-3: want = Vector((-1,0,0))
    elif abs(c.z - WIN_Z1) < 1e-3: want = Vector((0,0,-1))
    elif abs(c.z - WIN_Z0) < 1e-3: want = Vector((0,0,1))
    if want is not None and f.normal.dot(want) < 0: f.normal_flip()
bm.to_mesh(me); bm.free()

# Closed parts added to the store mesh
extra = Mesh()
# Roof slab
rx, ry0, ry1 = XH + ROOF_SIDE, YF - ROOF_FRONT, YB + ROOF_SIDE
zf, zb = wz(ry0), wz(ry1)
extra.corners([(-rx,ry0,zf),(rx,ry0,zf),(rx,ry1,zb),(-rx,ry1,zb),
               (-rx,ry0,zf+ROOF_T),(rx,ry0,zf+ROOF_T),(rx,ry1,zb+ROOF_T),(-rx,ry1,zb+ROOF_T)])
# Sign under the roof's front edge
sy1 = ry0 + 0.02; sy0 = sy1 - 0.03; st = wz(sy1) - 0.005
extra.box(-1.6, 1.6, sy0, sy1, st - 0.4, st, skip=("top",))
# Counter ledge
extra.box(-1.55, 1.55, YF - 0.35, YF, 0.94, 1.0, skip=("back",))
# Shutter, hinged at window top, propped 15 degrees
A = math.radians(15); H = Vector((0, YF - 0.005, WIN_Z1))
d = Vector((0, -math.cos(A), math.sin(A))); n = Vector((0, math.sin(A), math.cos(A)))
sc = [H + d*sl + n*k + Vector((x,0,0)) for k in (0, 0.03) for (x, sl) in [(-1.45,0),(1.45,0),(1.45,0.85),(-1.45,0.85)]]
extra.corners([tuple(p) for p in sc])
# Support stick
a = Vector((1.25, YF - 0.3, 1.0)); b = H + d*0.68
ax = (b - a).normalized(); u = ax.cross(Vector((1,0,0))).normalized(); v = ax.cross(u).normalized()
ring = [u*0.02+v*0.02, -u*0.02+v*0.02, -u*0.02-v*0.02, u*0.02-v*0.02]
o = len(extra.v); extra.v += [tuple(a+r) for r in ring] + [tuple(b+r) for r in ring]
extra.f += [(o+i, o+(i+1)%4, o+(i+1)%4+4, o+i+4) for i in range(4)]
# Candy jars on the counter
for x, h in [(-1.3,0.24), (-1.1,0.20), (-0.9,0.24)]:
    extra.cyl(x, YF - 0.17, 1.0, 1.0 + h, 0.075, 6)
ex = build("TMP_StoreExtras", extra)

# Flat quads (normals -Y, facing the street)
flat = Mesh()
y = YF - 0.01
flat.v += [(-WX,y,WIN_Z0+0.15),(WX,y,WIN_Z0+0.15),(WX,y,WIN_Z1),(-WX,y,WIN_Z1)]; flat.f.append((0,1,2,3))   # grill
y = YF + 0.08
for x0, x1, z0 in [(-1.25,-0.35,1.5), (0.35,1.2,1.6)]:                                                       # sachets
    o = len(flat.v); flat.v += [(x0,y,z0),(x1,y,z0),(x1,y,2.08),(x0,y,2.08)]; flat.f.append((o,o+1,o+2,o+3))
x = XH + 0.01
o = len(flat.v); flat.v += [(x,1.3,0),(x,0.4,0),(x,0.4,2.1),(x,1.3,2.1)]; flat.f.append((o,o+3,o+2,o+1))     # door (+X)
fl = build("TMP_StoreFlats", flat, recalc=False)   # single quads: keep the winding as written

bpy.ops.object.select_all(action='DESELECT')
for ob in (store, ex, fl): ob.select_set(True)
bpy.context.view_layer.objects.active = store
bpy.ops.object.join()
bm = bmesh.new(); bm.from_mesh(store.data)
bmesh.ops.triangulate(bm, faces=bm.faces[:], quad_method='BEAUTY')
bm.to_mesh(store.data); bm.free()

# ---------- Props (origin at their own bottom center) ----------
bench = Mesh()
bench.box(-0.75, 0.75, -0.17, 0.17, 0.42, 0.46)
for x in (-0.62, 0.58): bench.box(x, x+0.04, -0.14, 0.14, 0.0, 0.42, skip=("bottom",))
build("SM_Bench_01", bench, loc=(-1.3, YF - 1.0, 0))

crate = Mesh(); crate.box(-0.23, 0.23, -0.16, 0.16, 0.0, 0.28, skip=("bottom",))
build("SM_BottleCrate_01", crate, loc=(1.85, YF - 0.55, 0))

tank = Mesh()
tank.cyl(0, 0, 0.0, 0.58, 0.16, 8, rot=math.pi/8)
tank.cyl(0, 0, 0.58, 0.68, 0.05, 6)
build("SM_LPGTank_01", tank, loc=(XH + 0.35, YF + 0.45, 0))

print("SM_SariSariStore_01 built:", len(store.data.polygons), "triangles")
