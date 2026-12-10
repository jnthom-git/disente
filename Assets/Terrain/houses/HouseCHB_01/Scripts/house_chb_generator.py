# PS1-style CHB house generator for Blender (run from the Scripting tab)
# Builds SM_HouseCHB_01: walls, shed roof, porch, door, windows (glass + grill),
# 3 roof tires, 3 rebar rods. UVs match the 256x256 atlas T_HouseCHB_01.png.
# 1 unit = 1 m, origin at bottom center of the footprint, front faces -Y.

import bpy, bmesh, math, os
from mathutils import Vector

# ---------- Settings ----------
W, D = 4.0, 5.0              # footprint width (X) and depth (Y)
FRONT_H, BACK_H = 3.3, 2.8   # wall height at front and back (shed roof slope)
ROOF_OV, ROOF_T = 0.3, 0.06  # roof overhang and thickness
TEXTURE_PATH = ""            # optional: full path to T_HouseCHB_01.png

S = 256.0
REG = {  # atlas regions in px: x, y, w, h (y from bottom)
    "wall": (0, 128, 128, 128), "roof": (128, 128, 128, 128),
    "door": (0, 0, 64, 128), "grill": (64, 64, 64, 64),
    "tire": (128, 64, 64, 64), "porch": (64, 0, 128, 64),
    "rebar": (192, 64, 32, 64), "glass": (192, 0, 64, 64),
}
def reg(name, u, v):
    x, y, w, h = REG[name]
    u = min(max(u, 0), 1); v = min(max(v, 0), 1)
    return ((x + u * w) / S, (y + v * h) / S)

XH, YF, YB = W / 2, -D / 2, D / 2
def wall_z(y): return FRONT_H + (BACK_H - FRONT_H) * (y - YF) / D

# ---------- Clean up previous run ----------
for n in ["SM_HouseCHB_01", "Cube"]:
    o = bpy.data.objects.get(n)
    if o: bpy.data.objects.remove(o, do_unlink=True)

mat = bpy.data.materials.get("M_HouseCHB_01") or bpy.data.materials.new("M_HouseCHB_01")
if TEXTURE_PATH and os.path.isfile(TEXTURE_PATH):
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(TEXTURE_PATH, check_existing=True)
    tex.interpolation = 'Closest'
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    gt = nt.nodes.new("ShaderNodeMath"); gt.operation = 'GREATER_THAN'
    gt.inputs[1].default_value = 0.5
    nt.links.new(tex.outputs["Alpha"], gt.inputs[0])
    nt.links.new(gt.outputs[0], bsdf.inputs["Alpha"])

bm = bmesh.new()
uvl = bm.loops.layers.uv.new("UVMap")

def add_face(cos, uvs):
    vs = [bm.verts.new(c) for c in cos]
    f = bm.faces.new(vs)
    for l, uv in zip(f.loops, uvs): l[uvl].uv = uv
    f.smooth = False
    return f

def quad_box(x0, x1, y0, y1, zb, zt, uvfn, top=True, bottom=True):
    """Box with optional sloped top: zb/zt are funcs of y. uvfn(face_kind, co)->uv."""
    P = lambda x, y, top_: Vector((x, y, zt(y) if top_ else zb(y)))
    faces = {
        "front": [P(x0,y0,0), P(x1,y0,0), P(x1,y0,1), P(x0,y0,1)],
        "right": [P(x1,y0,0), P(x1,y1,0), P(x1,y1,1), P(x1,y0,1)],
        "back":  [P(x1,y1,0), P(x0,y1,0), P(x0,y1,1), P(x1,y1,1)],
        "left":  [P(x0,y1,0), P(x0,y0,0), P(x0,y0,1), P(x0,y1,1)],
    }
    if top:    faces["top"] = [P(x0,y0,1), P(x1,y0,1), P(x1,y1,1), P(x0,y1,1)]
    if bottom: faces["bottom"] = [P(x0,y1,0), P(x1,y1,0), P(x1,y0,0), P(x0,y0,0)]
    for k, cos in faces.items():
        add_face(cos, [uvfn(k, c) for c in cos])

# ---------- Walls (no top or bottom) ----------
def uv_wall(k, c):
    u = {"front": (c.x + XH) / W, "back": (XH - c.x) / W,
         "right": (c.y - YF) / D, "left": (YB - c.y) / D}[k]
    return reg("wall", u, c.z / FRONT_H)
quad_box(-XH, XH, YF, YB, lambda y: 0.0, wall_z, uv_wall, top=False, bottom=False)

# ---------- Roof slab ----------
rx, ry0, ry1 = XH + ROOF_OV, YF - ROOF_OV, YB + ROOF_OV
def uv_roof(k, c):
    if k in ("top", "bottom"):
        return reg("roof", (c.x + rx) / (2 * rx), (c.y - ry0) / (ry1 - ry0))
    rel = 0.01 + (c.z - wall_z(c.y)) * 0.25
    if k in ("front", "back"): return reg("roof", (c.x + rx) / (2 * rx), rel)
    return reg("roof", (c.y - ry0) / (ry1 - ry0), rel)
quad_box(-rx, rx, ry0, ry1, wall_z, lambda y: wall_z(y) + ROOF_T, uv_roof)

# ---------- Porch slab ----------
PW, PD, PH = 2.4, 1.2, 0.15
def uv_porch(k, c):
    if k == "top": return reg("porch", (c.x + PW/2) / PW, (c.y - (YF - PD)) / PD)
    if k in ("front", "back"): return reg("porch", (c.x + PW/2) / PW, c.z / PD)
    return reg("porch", (c.y - (YF - PD)) / PD, c.z / PD)
quad_box(-PW/2, PW/2, YF - PD, YF, lambda y: 0.0, lambda y: PH, uv_porch, bottom=False)

# ---------- Flat inset quads (door, windows) ----------
def flat_quad(center, normal, right, w, z0, z1, off, region):
    base = Vector(center) + Vector(normal) * off
    r = Vector(right) * (w / 2)
    cos = [base - r + Vector((0,0,z0)), base + r + Vector((0,0,z0)),
           base + r + Vector((0,0,z1)), base - r + Vector((0,0,z1))]
    add_face(cos, [reg(region, 0, 0), reg(region, 1, 0), reg(region, 1, 1), reg(region, 0, 1)])

flat_quad((0, YF, 0), (0,-1,0), (1,0,0), 1.0, PH, 2.35, 0.01, "door")
windows = [((-1.3, YF, 0), (0,-1,0), (1,0,0)), ((1.3, YF, 0), (0,-1,0), (1,0,0)),
           ((XH, 0, 0), (1,0,0), (0,1,0)), ((-XH, 0, 0), (-1,0,0), (0,-1,0))]
for c, n, r in windows:
    flat_quad(c, n, r, 0.8, 1.1, 2.1, 0.01, "glass")    # curtain layer
    flat_quad(c, n, r, 0.8, 1.1, 2.1, 0.035, "grill")   # alpha cutout grill

# ---------- Tires (8-sided rings lying on the roof) ----------
slope = math.atan((FRONT_H - BACK_H) / D)
def add_tire(x, y, rz_deg, n=8, ro=0.32, ri=0.17, h=0.18):
    from mathutils import Matrix
    M = (Matrix.Translation((x, y, wall_z(y) + ROOF_T)) @
         Matrix.Rotation(-slope, 4, 'X') @ Matrix.Rotation(math.radians(rz_deg), 4, 'Z'))
    ring = []
    for i in range(n):
        a = 2 * math.pi * i / n + math.pi / n
        cx, sy = math.cos(a), math.sin(a)
        ring.append([M @ Vector(p) for p in
                     [(ro*cx, ro*sy, 0), (ro*cx, ro*sy, h), (ri*cx, ri*sy, h), (ri*cx, ri*sy, 0)]])
    bands = [(0.5, 1.0), (0.2, 0.5), (0.0, 0.2), (0.2, 0.5)]
    for i in range(n):
        j = (i + 1) % n
        for k in range(4):
            a0, a1 = ring[i][k], ring[i][(k+1) % 4]
            b0, b1 = ring[j][k], ring[j][(k+1) % 4]
            v0, v1 = bands[k]
            add_face([a0, b0, b1, a1],
                     [reg("tire", i/n, v0), reg("tire", (i+1)/n, v0),
                      reg("tire", (i+1)/n, v1), reg("tire", i/n, v1)])
for t in [(-1.1, -1.3, 10), (1.0, 0.2, 35), (-0.4, 1.6, 60)]:
    add_tire(*t)

# ---------- Rebar (thin square rods, back-right corner) ----------
def add_rebar(x, y, length, lean, w=0.03):
    z0 = BACK_H - 0.1; d = w / 2; lx, ly = lean
    b = [Vector((x-d,y-d,z0)), Vector((x+d,y-d,z0)), Vector((x+d,y+d,z0)), Vector((x-d,y+d,z0))]
    t = [Vector((p.x+lx, p.y+ly, z0+length)) for p in b]
    for i in range(4):
        j = (i + 1) % 4
        add_face([b[i], b[j], t[j], t[i]],
                 [reg("rebar", i*0.25, 0), reg("rebar", (i+1)*0.25, 0),
                  reg("rebar", (i+1)*0.25, 1), reg("rebar", i*0.25, 1)])
    add_face(t, [reg("rebar", 0, 0), reg("rebar", 0.2, 0), reg("rebar", 0.2, 0.05), reg("rebar", 0, 0.05)])
add_rebar(1.78, 2.28, 1.0, (0.03, 0.02))
add_rebar(1.88, 2.28, 0.85, (0.05, -0.02))
add_rebar(1.78, 2.38, 0.7, (-0.02, 0.04))

# ---------- Build object ----------
bmesh.ops.triangulate(bm, faces=bm.faces[:], quad_method='BEAUTY')
me = bpy.data.meshes.new("SM_HouseCHB_01")
bm.to_mesh(me); bm.free()
me.materials.append(mat)
ob = bpy.data.objects.new("SM_HouseCHB_01", me)
bpy.context.scene.collection.objects.link(ob)
bpy.context.view_layer.objects.active = ob
ob.select_set(True)
print("SM_HouseCHB_01 built:", len(me.polygons), "triangles")
