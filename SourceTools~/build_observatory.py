"""Skyward Botanical Observatory - procedural Blender models (made by the team, not downloaded).
Run:  blender -b --factory-startup --python build_observatory.py -- <export_dir> <blend_out>
Follows "Langkah 1" spec:
  * Metric, unit scale 1.0 (1 BU = 1 m), naming SM_[Asset]_[Variant]
  * quad-dominant meshes, light bevels, smooth shading + sharp edges by angle (30 deg) + Weighted Normal
  * UVMap (channel 1) for PBR textures, LightmapUV (channel 2, non-overlapping, margin 0.02) for static architecture
  * pivots: dome / plants / pots = bottom centre, orrery rings = rotation centre (core)
  * plants: vertex colour R = 0 at the root -> 1 at the leaf tips (wind mask)
  * FBX: scale 1, Apply Scalings = All Local, -Z forward, Y up, Apply Transform, Apply Modifiers
Material slot names map 1:1 to Unity materials named M_<slot>.
Blender Z is up. Blender -Y becomes Unity +Z (forward) after export."""
import bpy, bmesh, math, random, os, sys
from mathutils import Vector, Matrix, noise

argv = sys.argv[sys.argv.index("--") + 1:]
EXPORT, BLEND_OUT = argv[0], argv[1]
os.makedirs(EXPORT, exist_ok=True)
random.seed(11)
rad = math.radians

# texture tile size (metres per UV unit) per material slot
TILE = {"Brass_Aged": 1.0, "Brass_Polished": 0.8, "Floor_Tiles": 2.0, "Pot_Stone": 1.2, "Soil": 1.5,
        "Wood_Deck": 2.0, "Console_Marble": 1.0, "Island_Rock": 4.0, "Orrery_Core": 1.0,
        "Lamp_Glow": 0.5, "Indicator": 0.5}

def clean():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.unit_settings.system = 'METRIC'
    sc.unit_settings.scale_length = 1.0

def get_mat(name):
    return bpy.data.materials.get(name) or bpy.data.materials.new(name)

# ------------------------------------------------------------------ geometry builder
class MB:
    def __init__(self, name):
        self.name = name; self.bm = bmesh.new(); self.mats = []
        self.col = {}   # BMVert -> wind mask value (vertex colour R)
    def mi(self, mat):
        if mat not in self.mats: self.mats.append(mat)
        return self.mats.index(mat)
    def tag(self, faces, mat):
        i = self.mi(mat)
        for f in faces: f.material_index = i
        return faces
    def v(self, co, w=None):
        vv = self.bm.verts.new(co)
        if w is not None: self.col[vv] = w
        return vv
    def f(self, verts, mat):
        fa = self.bm.faces.new(verts); fa.material_index = self.mi(mat); return fa

    def box(self, c, s, mat, rz=0.0, rx=0.0):
        r = bmesh.ops.create_cube(self.bm, size=1.0)
        vs = r["verts"]
        m = (Matrix.Translation(Vector(c)) @ Matrix.Rotation(rz, 4, 'Z') @ Matrix.Rotation(rx, 4, 'X')
             @ Matrix.Diagonal((s[0], s[1], s[2], 1)))
        bmesh.ops.transform(self.bm, matrix=m, verts=vs)
        return self.tag(list({f for v in vs for f in v.link_faces}), mat), vs

    def lathe(self, prof, segs, mat, cap0=True, cap1=True, c=(0, 0, 0), a0=0.0, a1=None, axis='Z'):
        """Revolve (r, h) profile. axis 'Z' (default) or 'Y' (tube pointing along +Y)."""
        full = a1 is None
        a1 = a1 if a1 is not None else a0 + 2 * math.pi
        n = segs if full else segs + 1
        rings = []
        for (r, h) in prof:
            ring = []
            for i in range(n):
                a = a0 + (a1 - a0) * i / segs
                if axis == 'Z': p = (c[0] + r * math.cos(a), c[1] + r * math.sin(a), c[2] + h)
                else:           p = (c[0] + r * math.cos(a), c[1] + h, c[2] + r * math.sin(a))
                ring.append(self.v(p))
            rings.append(ring)
        faces = []
        for k in range(len(rings) - 1):
            for i in range(segs):
                j = (i + 1) % n
                faces.append(self.bm.faces.new((rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i])))
        if full:
            if cap0 and prof[0][0] > 1e-4: faces.append(self.bm.faces.new(list(reversed(rings[0]))))
            if cap1 and prof[-1][0] > 1e-4: faces.append(self.bm.faces.new(rings[-1]))
        self.tag(faces, mat)
        return faces

    def sweep(self, pts, prof, mat, closed=False, normals=None, scale=None, caps=True, up=(0, 0, 1), w=None):
        """Sweep a 2D profile [(n, b), ...] along a polyline. normals: optional explicit frame normal per point.
        w: optional per-point wind value (vertex colour R)."""
        n = len(pts); rings = []; prev = None
        for i, p in enumerate(pts):
            if closed: t = (pts[(i + 1) % n] - pts[i - 1]).normalized()
            else:      t = (pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized()
            if normals: nr = (normals[i] - t * t.dot(normals[i])).normalized()
            elif prev is None:
                u = Vector(up)
                if abs(t.dot(u)) > 0.95: u = Vector((1, 0, 0))
                nr = (u - t * t.dot(u)).normalized()
            else: nr = (prev - t * t.dot(prev)).normalized()
            prev = nr
            b = t.cross(nr)
            s = scale(i / max(1, n - 1)) if scale else 1.0
            rings.append([self.v(p + nr * (a * s) + b * (c * s), w[i] if w else None) for (a, c) in prof])
        m = len(prof); faces = []
        for k in range(n if closed else n - 1):
            A = rings[k]; B = rings[(k + 1) % n]
            for j in range(m):
                jj = (j + 1) % m
                faces.append(self.bm.faces.new((A[j], A[jj], B[jj], B[j])))
        if caps and not closed and m > 2:
            faces.append(self.bm.faces.new(list(reversed(rings[0]))))
            faces.append(self.bm.faces.new(rings[-1]))
        self.tag(faces, mat)
        return faces, rings

    def sphere(self, c, r, mat, subdiv=1, w=None):
        res = bmesh.ops.create_icosphere(self.bm, subdivisions=subdiv, radius=r)
        bmesh.ops.translate(self.bm, vec=Vector(c), verts=res["verts"])
        if w is not None:
            for vv in res["verts"]: self.col[vv] = w
        return self.tag(list({f for v in res["verts"] for f in v.link_faces}), mat)

    def finish(self, uv='box', recalc=True, loc=(0, 0, 0)):
        bmesh.ops.remove_doubles(self.bm, verts=self.bm.verts, dist=1e-5)
        if recalc: bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
        ngons = [f for f in self.bm.faces if len(f.verts) > 4]
        if ngons: bmesh.ops.triangulate(self.bm, faces=ngons)
        if uv == 'box': box_uv(self.bm, self.mats)
        if self.col:
            cl = self.bm.loops.layers.color.new("Col")
            for fa in self.bm.faces:
                for l in fa.loops:
                    w = self.col.get(l.vert, 0.0)
                    l[cl] = (w, 0.0, 0.0, 1.0)
        # object origin = loc (pivot): shift geometry so that loc becomes (0,0,0) locally
        if Vector(loc).length > 0:
            bmesh.ops.translate(self.bm, vec=-Vector(loc), verts=self.bm.verts)
        me = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(me); self.bm.free()
        if me.uv_layers: me.uv_layers[0].name = "UVMap"
        ob = bpy.data.objects.new(self.name, me)
        ob.location = loc
        bpy.context.scene.collection.objects.link(ob)
        for m in self.mats: me.materials.append(get_mat(m))
        for p in me.polygons: p.use_smooth = True
        try: me.set_sharp_from_angle(angle=rad(30))
        except Exception as e: print("sharp-by-angle failed", e)
        return ob

def box_uv(bm, mats):
    """World-scale box projection: same texel density for every asset."""
    uv = bm.loops.layers.uv.verify()
    bm.normal_update()
    for fa in bm.faces:
        mat = mats[fa.material_index] if fa.material_index < len(mats) else ""
        t = TILE.get(mat, 2.0)
        n = fa.normal; ax = max(range(3), key=lambda i: abs(n[i]))
        for l in fa.loops:
            co = l.vert.co
            if ax == 0:   u, v = co.y * (1 if n.x > 0 else -1), co.z
            elif ax == 1: u, v = co.x * (-1 if n.y > 0 else 1), co.z
            else:         u, v = co.x, co.y
            l[uv].uv = (u / t, v / t)

def select_only(ob):
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active = ob; ob.select_set(True)

def smart_uv(ob, margin=0.02, layer=None):
    me = ob.data
    if layer:
        lay = me.uv_layers.get(layer) or me.uv_layers.new(name=layer)
        me.uv_layers.active = lay
    select_only(ob)
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    try:
        bpy.ops.uv.smart_project(angle_limit=rad(66), island_margin=margin, area_weight=0.0,
                                 scale_to_bounds=False, margin_method='FRACTION')
    except TypeError:
        bpy.ops.uv.smart_project(angle_limit=rad(66), island_margin=margin, scale_to_bounds=False)
    bpy.ops.object.mode_set(mode='OBJECT')
    if layer:
        me.uv_layers.active = me.uv_layers[0]
        me.uv_layers[0].active_render = True

def lightmap_uv(ob):
    """UV channel 2 'LightmapUV': non-overlapping, margin 0.02 (spec 3.1)."""
    if ob.data.uv_layers and ob.data.uv_layers[0].name != "UVMap": ob.data.uv_layers[0].name = "UVMap"
    smart_uv(ob, 0.02, "LightmapUV")

def polish(ob, bevel=0.0, weighted=True):
    if bevel > 0:
        m = ob.modifiers.new("Bevel", 'BEVEL'); m.width = bevel; m.segments = 1
        m.limit_method = 'ANGLE'; m.angle_limit = rad(30); m.harden_normals = False
    if weighted:
        w = ob.modifiers.new("WeightedNormal", 'WEIGHTED_NORMAL'); w.keep_sharp = True

def add_lods(ob, ratios):
    base = ob.name; ob.name = base + "_LOD0"; ob.data.name = ob.name
    out = [ob]
    for i, r in enumerate(ratios, start=1):
        c = ob.copy(); c.data = ob.data.copy(); c.name = f"{base}_LOD{i}"; c.data.name = c.name
        c.modifiers.clear()
        bpy.context.scene.collection.objects.link(c)
        m = c.modifiers.new("dec", 'DECIMATE'); m.ratio = r; m.use_collapse_triangulate = True
        select_only(c); bpy.ops.object.modifier_apply(modifier="dec")
        for mod in ob.modifiers:   # keep the same normal treatment on the LODs
            if mod.type == 'WEIGHTED_NORMAL':
                w = c.modifiers.new("WeightedNormal", 'WEIGHTED_NORMAL'); w.keep_sharp = True
        out.append(c)
    return out

def empty(name, loc=(0, 0, 0), parent=None):
    e = bpy.data.objects.new(name, None); e.location = loc; e.empty_display_size = 0.25
    bpy.context.scene.collection.objects.link(e)
    if parent: e.parent = parent
    return e

def parent_all(root, objs):
    for o in objs: o.parent = root

ASSETS = {}
def register(name, *roots): ASSETS[name] = list(roots)

def sph(r, az, el):
    return Vector((r * math.cos(el) * math.cos(az), r * math.cos(el) * math.sin(az), r * math.sin(el)))

# =================================================================== 2.1 DOME
R_DOME = 10.0
EL_TOP = math.acos(1.2 / R_DOME)          # oculus ring radius 1.2 m
RING_EL = [rad(17), rad(34), rad(51), rad(68)]
DOOR_AZ = [rad(90), rad(270)]            # Blender +Y / -Y  -> Unity south / north doors
BAY = rad(15)

def in_door(az, half=BAY / 2 - 1e-3):
    for d in DOOR_AZ:
        if abs((az - d + math.pi) % (2 * math.pi) - math.pi) < half: return True
    return False

def dome_structure(name, arc_steps, ring_segs):
    mb = MB(name)
    rib = [(-0.11, -0.07), (0.11, -0.07), (0.11, 0.07), (-0.11, 0.07)]      # (radial, tangential)
    for k in range(24):
        az = rad(7.5) + k * BAY
        els = [EL_TOP * i / arc_steps for i in range(arc_steps + 1)]
        pts = [sph(R_DOME, az, e) for e in els]
        mb.sweep(pts, rib, "Brass_Aged", normals=[p.normalized() for p in pts])
    ring = [(-0.1, -0.06), (0.1, -0.06), (0.1, 0.06), (-0.1, 0.06)]
    for e in RING_EL:
        pts = [sph(R_DOME, 2 * math.pi * i / ring_segs, e) for i in range(ring_segs)]
        mb.sweep(pts, ring, "Brass_Aged", closed=True, normals=[p.normalized() for p in pts])
    # oculus ring + finial
    pts = [sph(R_DOME, 2 * math.pi * i / 48, EL_TOP) for i in range(48)]
    mb.sweep(pts, [(-0.12, -0.12), (0.12, -0.12), (0.12, 0.12), (-0.12, 0.12)], "Brass_Aged", closed=True,
             normals=[p.normalized() for p in pts])
    ztop = R_DOME * math.sin(EL_TOP)
    mb.lathe([(1.25, ztop + 0.08), (0.9, ztop + 0.35), (0.25, ztop + 0.55), (0.12, ztop + 1.1), (0.0, ztop + 1.25)],
             16, "Brass_Aged")
    # base ring (thick plinth band), interrupted at both doors
    for d in DOOR_AZ:
        a0 = d + BAY / 2; a1 = d + math.pi - BAY / 2
        steps = max(8, ring_segs // 2)
        pts = [Vector((R_DOME * math.cos(a0 + (a1 - a0) * i / steps), R_DOME * math.sin(a0 + (a1 - a0) * i / steps), 0.0))
               for i in range(steps + 1)]
        mb.sweep(pts, [(-0.2, 0.0), (0.2, 0.0), (0.2, 0.4), (-0.2, 0.4)], "Brass_Aged",
                 normals=[Vector((p.x, p.y, 0)).normalized() for p in pts])
    # door frames: threshold plates
    for d in DOOR_AZ:
        c = Vector((R_DOME * math.cos(d), R_DOME * math.sin(d), 0.0))
        mb.box((c.x, c.y, 0.015), (2.6, 0.6, 0.03), "Brass_Aged", rz=d + math.pi / 2)
    return mb.finish()

def build_dome():
    lods = [dome_structure("Dome_Structure", 16, 96), dome_structure("Dome_Structure_LOD1", 9, 56),
            dome_structure("Dome_Structure_LOD2", 6, 40)]
    lods[0].name = "Dome_Structure_LOD0"
    for o in lods:
        lightmap_uv(o); polish(o)
    root = empty("SM_Dome_Structure"); parent_all(root, lods)
    register("SM_Dome_Structure", root)

    # glass: single thin shell, 72 az x 14 el, door bays open below the first ring
    mb = MB("SM_Dome_Glass")
    els = [rad(17) * i / 3 for i in range(13)] + [rad(75.5), EL_TOP]       # 0..68 step 5.67, then 75.5, top
    naz = 72
    grid = [[mb.v(sph(R_DOME, 2 * math.pi * i / naz + rad(7.5), e)) for i in range(naz)] for e in els]
    for r in range(len(els) - 1):
        for i in range(naz):
            j = (i + 1) % naz
            azc = 2 * math.pi * (i + 0.5) / naz + rad(7.5)
            if els[r] < rad(16.9) and in_door(azc): continue
            mb.f((grid[r][i], grid[r][j], grid[r + 1][j], grid[r + 1][i]), "Dome_Glass")
    ztop = R_DOME * math.sin(EL_TOP)
    cen = mb.v((0, 0, ztop + 0.05))
    for i in range(naz):
        mb.f((grid[-1][i], grid[-1][(i + 1) % naz], cen), "Dome_Glass")
    glass = mb.finish(uv=None, recalc=False)
    # spherical UV: frost normal tiles (u = azimuth, v = elevation)
    me = glass.data; uvl = me.uv_layers.new(name="UVMap")
    for p in me.polygons:
        for li in p.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            az = math.atan2(co.y, co.x); el = math.asin(max(-1, min(1, co.z / R_DOME)))
            uvl.data[li].uv = (az / (2 * math.pi) * 8.0, el / (math.pi / 2) * 4.0)
    # make normals point outward
    me.flip_normals() if me.polygons[0].normal.dot(Vector(me.polygons[0].center).normalized()) < 0 else None
    register("SM_Dome_Glass", glass)

# =================================================================== FLOOR / PLANTERS
def build_floor():
    mb = MB("SM_Floor_Tiles")
    radii = [2.0, 4.4, 6.8, 9.6, 10.35]
    segs = 72
    rings = [[mb.v((r * math.cos(2 * math.pi * i / segs), r * math.sin(2 * math.pi * i / segs), 0.0)) for i in range(segs)] for r in radii]
    c = mb.v((0, 0, 0))
    for i in range(segs):
        mb.f((c, rings[0][i], rings[0][(i + 1) % segs]), "Floor_Tiles")
    for k in range(len(radii) - 1):
        for i in range(segs):
            j = (i + 1) % segs
            mb.f((rings[k][i], rings[k + 1][i], rings[k + 1][j], rings[k][j]), "Floor_Tiles")
    bot = [mb.v((10.35 * math.cos(2 * math.pi * i / segs), 10.35 * math.sin(2 * math.pi * i / segs), -0.35)) for i in range(segs)]
    for i in range(segs):
        j = (i + 1) % segs
        mb.f((rings[-1][i], bot[i], bot[j], rings[-1][j]), "Pot_Stone")
    cb = mb.v((0, 0, -0.35))
    for i in range(segs):
        mb.f((bot[(i + 1) % segs], bot[i], cb), "Pot_Stone")
    ob = mb.finish()
    lightmap_uv(ob); polish(ob)
    register("SM_Floor_Tiles", ob)

def build_planter():
    """One quadrant planter bed (pivot = hall centre); placed 4x rotated in Unity. Gaps = radial walkways."""
    mb = MB("SM_Planter_Bed")
    r0, r1, h, wall = 4.4, 6.8, 0.45, 0.18
    half = rad(29.0); segs = 18
    def arc(r, z):
        return [mb.v((r * math.cos(-half + 2 * half * i / segs), r * math.sin(-half + 2 * half * i / segs), z)) for i in range(segs + 1)]
    o_b, o_t, oi_t, oi_b = arc(r1, 0), arc(r1, h), arc(r1 - wall, h), arc(r1 - wall, h - 0.07)
    i_b, i_t, ii_t, ii_b = arc(r0, 0), arc(r0, h), arc(r0 + wall, h), arc(r0 + wall, h - 0.07)
    for i in range(segs):
        j = i + 1
        mb.f((o_b[i], o_b[j], o_t[j], o_t[i]), "Pot_Stone")          # outer wall
        mb.f((o_t[i], o_t[j], oi_t[j], oi_t[i]), "Pot_Stone")        # outer cap
        mb.f((oi_t[i], oi_t[j], oi_b[j], oi_b[i]), "Pot_Stone")      # outer inner lip
        mb.f((i_t[i], i_t[j], i_b[j], i_b[i]), "Pot_Stone")          # inner wall
        mb.f((ii_t[i], ii_t[j], i_t[j], i_t[i]), "Pot_Stone")        # inner cap
        mb.f((ii_b[i], ii_b[j], ii_t[j], ii_t[i]), "Pot_Stone")
        mb.f((oi_b[i], oi_b[j], ii_b[j], ii_b[i]), "Soil")           # soil surface
    for e in (0, segs):   # end caps
        mb.f((o_b[e], o_t[e], i_t[e], i_b[e]), "Pot_Stone")
    ob = mb.finish()
    lightmap_uv(ob); polish(ob, bevel=0.015)
    register("SM_Planter_Bed", ob)

def build_pots():
    mb = MB("SM_Pot_Stone")
    mb.lathe([(0.0, 0.0), (0.3, 0.0), (0.34, 0.05), (0.42, 0.35), (0.46, 0.56), (0.5, 0.6), (0.5, 0.66),
              (0.43, 0.66), (0.41, 0.6)], 24, "Pot_Stone", cap0=False, cap1=False)
    mb.lathe([(0.41, 0.58), (0.0, 0.58)], 24, "Soil", cap0=False, cap1=False)
    ob = mb.finish()
    lightmap_uv(ob); polish(ob)
    register("SM_Pot_Stone", ob)

# =================================================================== 2.2 ORRERY
CORE_Z = 2.9

def ring_mesh(name, radius, normal_axis, planet_angle, sec=(0.07, 0.12), segs=56):
    mb = MB(name)
    if normal_axis == 'Y':   basis = (Vector((1, 0, 0)), Vector((0, 0, 1)))
    elif normal_axis == 'Z': basis = (Vector((1, 0, 0)), Vector((0, 1, 0)))
    else:                    basis = (Vector((0, 1, 0)), Vector((0, 0, 1)))
    a, b = basis
    c0 = Vector((0, 0, CORE_Z))
    pts = [c0 + a * radius * math.cos(2 * math.pi * i / segs) + b * radius * math.sin(2 * math.pi * i / segs) for i in range(segs)]
    nrm = [(p - c0).normalized() for p in pts]
    w, d = sec
    mb.sweep(pts, [(-w, -d / 2), (w, -d / 2), (w, d / 2), (-w, d / 2)], "Brass_Aged", closed=True, normals=nrm)
    # tick marks + one planet riding on the ring
    for k in range(8):
        ang = 2 * math.pi * k / 8
        p = c0 + a * (radius + 0.09) * math.cos(ang) + b * (radius + 0.09) * math.sin(ang)
        mb.sphere(p, 0.035, "Brass_Aged", subdiv=0)
    pp = c0 + a * (radius + 0.16) * math.cos(planet_angle) + b * (radius + 0.16) * math.sin(planet_angle)
    mb.sphere(pp, 0.13, "Orrery_Core", subdiv=1)
    return mb.finish(loc=tuple(c0))       # pivot exactly at the rotation centre

def build_orrery():
    root = empty("SM_Orrery_Core_01")
    mb = MB("Orrery_BasePedestal")
    mb.lathe([(0.0, 0.0), (2.0, 0.0), (2.0, 0.2), (1.62, 0.22), (1.6, 0.34), (0.0, 0.34)], 40, "Console_Marble",
             cap0=False, cap1=False)
    mb.lathe([(0.75, 0.34), (0.72, 0.42), (0.48, 0.5), (0.42, 0.62), (0.46, 0.66), (0.9, 0.72), (0.95, 0.78),
              (0.88, 0.8), (0.55, 0.74), (0.0, 0.72)], 40, "Brass_Aged", cap0=False, cap1=False)
    # glowing emitter ring inside the dish
    mb.lathe([(0.55, 0.745), (0.4, 0.75), (0.4, 0.77), (0.55, 0.765)], 40, "Orrery_Core", cap0=False, cap1=False)
    # four claw supports on the plinth
    for k in range(4):
        a = rad(45 + 90 * k)
        mb.box((1.25 * math.cos(a), 1.25 * math.sin(a), 0.5), (0.18, 0.18, 0.32), "Brass_Aged", rz=a)
    ped = mb.finish(); lightmap_uv(ped); polish(ped); ped.parent = root

    outer = ring_mesh("Orrery_Ring_Outer", 1.9, 'Y', rad(30))      # normal Unity Z, spins about Unity Y
    middle = ring_mesh("Orrery_Ring_Middle", 1.55, 'Z', rad(200))  # normal Unity Y, spins about Unity X
    inner = ring_mesh("Orrery_Ring_Inner", 1.2, 'X', rad(110))     # normal Unity X, spins about Unity Z
    mb = MB("Orrery_SunCore")
    mb.sphere((0, 0, CORE_Z), 0.45, "Orrery_Core", subdiv=3)
    core = mb.finish(loc=(0, 0, CORE_Z))
    for o in (outer, middle, inner, core):
        polish(o); o.parent = root
        o.location = (0, 0, CORE_Z)
    register("SM_Orrery_Core_01", root)

# =================================================================== CONSOLE (Zona 3)
def build_console():
    """Operator side = Blender -Y (Unity +Z). Levers hinge about X (Unity X)."""
    root = empty("SM_Weather_Console")
    mb = MB("Console_Desk")
    mb.box((0, 0, 0.05), (2.3, 0.9, 0.1), "Console_Marble")                          # foot
    f, vs = mb.box((0, 0.05, 0.5), (2.0, 0.6, 0.8), "Brass_Aged")                       # body
    # slanted top panel: high towards the orrery (+Y), low near the operator (-Y)
    f, vs = mb.box((0, 0.0, 0.95), (2.2, 0.8, 0.1), "Console_Marble")
    for v in vs:
        v.co.z += 0.09 if v.co.y > 0 else -0.06
    for x in (-1.06, 1.06):
        mb.box((x, 0.0, 0.5), (0.1, 0.84, 1.0), "Brass_Polished")                     # side cheeks
    # lever slots + gauge housings
    for x in (-0.6, 0.0, 0.6):
        mb.box((x, -0.08, 1.0), (0.12, 0.3, 0.04), "Brass_Polished", rx=math.atan2(0.15, 0.8))
        mb.lathe([(0.0, 1.02), (0.11, 1.02), (0.11, 1.08)], 16, "Brass_Polished", c=(x, 0.24, 0.02), cap1=False)
    # back screen frame (gauge board) facing the operator
    mb.box((0, 0.36, 1.32), (2.0, 0.06, 0.55), "Brass_Aged")
    mb.box((0, 0.33, 1.32), (1.84, 0.02, 0.42), "Console_Marble")
    desk = mb.finish(); lightmap_uv(desk); polish(desk, bevel=0.012); desk.parent = root
    names = {-0.6: "Clear", 0.0: "Rain", 0.6: "Wind"}
    for x, n in names.items():
        lm = MB("Lever_" + n)
        lm.box((x, -0.08, 1.16), (0.035, 0.035, 0.3), "Brass_Polished")
        lm.sphere((x, -0.08, 1.33), 0.055, "Indicator", subdiv=2)
        lm.lathe([(0.03, 0.0), (0.05, 0.0), (0.05, 0.05), (0.03, 0.05)], 12, "Brass_Polished", c=(x, -0.08, 1.0))
        lev = lm.finish(loc=(x, -0.08, 1.02)); polish(lev); lev.parent = root; lev.location = (x, -0.08, 1.02)
        gm = MB("Lamp_" + n)
        gm.sphere((x, 0.24, 1.1), 0.085, "Indicator", subdiv=2)
        lamp = gm.finish(loc=(x, 0.24, 1.1)); lamp.parent = root; lamp.location = (x, 0.24, 1.1)
    register("SM_Weather_Console", root)

# =================================================================== 2.3 BIOLUMINESCENT PLANTS
# atlas regions (T_BioPlant_Atlas): leaf u 0..0.5 ; bark u 0.5..1 v 0..0.85 ; glow pod u 0.5..1 v 0.88..1
def leaf_uv(lo): return (lo[0] * 0.5, lo[1])
def bark_uv(u, v): return (0.5 + u * 0.5, v * 0.85)
POD_UV = (0.75, 0.94)

class PlantMB(MB):
    """MB that also stores a UV per loop (atlas layout) instead of box projection."""
    def __init__(self, name):
        super().__init__(name); self.uvs = {}
    def fuv(self, verts, uvs, mat="BioPlant_Foliage"):
        fa = self.f(verts, mat); self.uvs[fa] = uvs; return fa
    def finish_plant(self):
        bm = self.bm
        uvl = bm.loops.layers.uv.verify()
        for fa in bm.faces:
            uvs = self.uvs.get(fa)
            for i, l in enumerate(fa.loops):
                l[uvl].uv = uvs[i] if uvs else POD_UV
        cl = bm.loops.layers.color.new("Col")
        for fa in bm.faces:
            for l in fa.loops: l[cl] = (self.col.get(l.vert, 0.0), 0, 0, 1)
        bm.normal_update()
        me = bpy.data.meshes.new(self.name); bm.to_mesh(me); bm.free()
        if me.uv_layers: me.uv_layers[0].name = "UVMap"
        ob = bpy.data.objects.new(self.name, me); bpy.context.scene.collection.objects.link(ob)
        for m in self.mats: me.materials.append(get_mat(m))
        for p in me.polygons: p.use_smooth = True
        return ob

def leaflet(pm, base, direction, side, length, width, w0, w1, droop=0.25):
    """Diamond leaf: base -> tip, folded along the mid rib (2 tris). UV covers the full leaf image."""
    d = direction.normalized(); s = side.normalized()
    up = d.cross(s).normalized()
    tip = base + d * length - up * droop * length
    mid = base + d * length * 0.45
    l = pm.v(mid + s * width + up * width * 0.35, (w0 + w1) / 2)
    r = pm.v(mid - s * width + up * width * 0.35, (w0 + w1) / 2)
    b = pm.v(base, w0); t = pm.v(tip, w1)
    pm.fuv((b, l, t), [leaf_uv((0.0, 0.0)), leaf_uv((0.0, 0.5)), leaf_uv((0.5, 1.0))])
    pm.fuv((b, t, r), [leaf_uv((0.5, 0.0)), leaf_uv((0.5, 1.0)), leaf_uv((1.0, 0.5))])

def ribbon(pm, pts, widths, w_vals, side_fn, v_range=(0.0, 1.0), uv_fn=None):
    """Flat strip along a curve (frond stem / hanging strand)."""
    L = []
    for i, p in enumerate(pts):
        s = side_fn(i) * widths[i]
        L.append((pm.v(p + s, w_vals[i]), pm.v(p - s, w_vals[i])))
    n = len(pts) - 1
    for i in range(n):
        v0 = v_range[0] + (v_range[1] - v_range[0]) * i / n
        v1 = v_range[0] + (v_range[1] - v_range[0]) * (i + 1) / n
        uv = uv_fn or bark_uv
        pm.fuv((L[i][0], L[i][1], L[i + 1][1], L[i + 1][0]), [uv(0.0, v0), uv(0.2, v0), uv(0.2, v1), uv(0.0, v1)])

def build_fern():
    pm = PlantMB("SM_BioPlant_Fern")
    rnd = random.Random(21)
    fronds = 12
    for k in range(fronds):
        az = 2 * math.pi * k / fronds + rnd.uniform(-0.15, 0.15)
        L = rnd.uniform(0.85, 1.15); lift = rnd.uniform(0.55, 0.8)
        n = 14
        out = Vector((math.cos(az), math.sin(az), 0))
        pts = []
        for i in range(n + 1):
            t = i / n
            # arching frond: rises then droops
            pts.append(Vector((0, 0, 0.05)) + out * (L * t) + Vector((0, 0, lift * math.sin(t * math.pi * 0.85) * (1.0 - 0.35 * t))))
        side = out.cross(Vector((0, 0, 1))).normalized()
        wv = [ (i / n) ** 1.1 for i in range(n + 1)]
        ribbon(pm, pts, [0.014 * (1 - 0.6 * i / n) for i in range(n + 1)], wv, lambda i: side)
        for i in range(1, n):
            t = i / n
            d = (pts[i + 1] - pts[i]).normalized()
            size = 0.2 * math.sin(math.pi * (0.15 + 0.85 * t)) + 0.04
            for sgn in (1, -1):
                ldir = (side * sgn * 0.85 + d * 0.55).normalized()
                leaflet(pm, pts[i], ldir, d * -sgn, size, size * 0.28, wv[i], min(1.0, wv[i] + 0.08), droop=0.3)
    # small glowing bulbs in the centre
    for k in range(3):
        a = 2 * math.pi * k / 3
        res = bmesh.ops.create_icosphere(pm.bm, subdivisions=1, radius=0.06)
        bmesh.ops.translate(pm.bm, vec=Vector((0.09 * math.cos(a), 0.09 * math.sin(a), 0.1)), verts=res["verts"])
        for v in res["verts"]: pm.col[v] = 0.05
        for fa in {f for v in res["verts"] for f in v.link_faces}: fa.material_index = pm.mi("BioPlant_Foliage")
    ob = pm.finish_plant()
    register("SM_BioPlant_Fern", ob)

def build_tree():
    pm = PlantMB("BioPlant_Tree")
    rnd = random.Random(33)
    H = 3.1
    def wz(z): return max(0.0, min(1.0, (z / H) ** 1.4))
    # trunk: gentle S-curve, 8 sides, tapered
    tpts = [Vector((0.12 * math.sin(t * 2.4), 0.08 * math.sin(t * 3.1), H * 0.82 * t)) for t in [i / 10 for i in range(11)]]
    prof = [(0.13 * math.cos(2 * math.pi * j / 8), 0.13 * math.sin(2 * math.pi * j / 8)) for j in range(8)]
    faces, rings = pm.sweep(tpts, prof, "BioPlant_Foliage", scale=lambda t: 1.15 - 0.75 * t, caps=False,
                            w=[wz(p.z) for p in tpts])
    for k, fa in enumerate(faces):
        seg = k // 8; j = k % 8
        pm.uvs[fa] = [bark_uv(j / 8, seg / 10), bark_uv((j + 1) / 8, seg / 10), bark_uv((j + 1) / 8, (seg + 1) / 10), bark_uv(j / 8, (seg + 1) / 10)]
    # root flare
    for k in range(5):
        a = 2 * math.pi * k / 5 + 0.3
        p0 = Vector((0, 0, 0.25)); p1 = Vector((0.38 * math.cos(a), 0.38 * math.sin(a), 0.0))
        fs, _ = pm.sweep([p0, (p0 + p1) / 2 + Vector((0, 0, 0.02)), p1], [(0.06, 0), (0, 0.06), (-0.06, 0), (0, -0.06)],
                         "BioPlant_Foliage", caps=False, w=[0, 0, 0])
        for fa in fs: pm.uvs[fa] = [bark_uv(0, 0), bark_uv(0.25, 0), bark_uv(0.25, 0.1), bark_uv(0, 0.1)]
    tips = [tpts[-1]]
    # branches
    for k in range(4):
        a = 2 * math.pi * k / 4 + rnd.uniform(-0.3, 0.3)
        z0 = H * rnd.uniform(0.55, 0.75)
        base = Vector((0.1 * math.sin(z0 / H * 2.4), 0, z0))
        out = Vector((math.cos(a), math.sin(a), 0))
        bpts = [base + out * (0.95 * t) + Vector((0, 0, 0.55 * math.sin(t * 1.4))) for t in [i / 6 for i in range(7)]]
        bprof = [(0.05 * math.cos(2 * math.pi * j / 6), 0.05 * math.sin(2 * math.pi * j / 6)) for j in range(6)]
        fs, _ = pm.sweep(bpts, bprof, "BioPlant_Foliage", scale=lambda t: 1.0 - 0.6 * t, caps=False, w=[wz(p.z) for p in bpts])
        for i2, fa in enumerate(fs):
            seg = i2 // 6; j = i2 % 6
            pm.uvs[fa] = [bark_uv(j / 6, seg / 6), bark_uv((j + 1) / 6, seg / 6), bark_uv((j + 1) / 6, (seg + 1) / 6), bark_uv(j / 6, (seg + 1) / 6)]
        tips.append(bpts[-1]); tips.append(bpts[4])
    # canopy: broad leaves around every tip
    for tp in tips:
        for k in range(8):
            a = 2 * math.pi * k / 8 + rnd.uniform(-0.2, 0.2)
            d = Vector((math.cos(a), math.sin(a), rnd.uniform(0.1, 0.5)))
            s = Vector((-math.sin(a), math.cos(a), 0))
            wv = wz(tp.z)
            leaflet(pm, tp, d, s, rnd.uniform(0.38, 0.55), 0.11, wv, 1.0, droop=0.35)
    # hanging glowing strands (willow-like) from the branch tips
    for tp in tips:
        for k in range(3):
            a = rnd.uniform(0, 2 * math.pi); r0 = rnd.uniform(0.1, 0.35)
            start = tp + Vector((r0 * math.cos(a), r0 * math.sin(a), -0.05))
            Ls = rnd.uniform(0.7, 1.25); n = 6
            pts = [start + Vector((0.08 * math.sin(i * 0.9), 0.06 * math.cos(i * 1.1), -Ls * i / n)) for i in range(n + 1)]
            w0 = wz(tp.z)
            wv = [min(1.0, w0 + (1 - w0) * i / n) for i in range(n + 1)]
            side = Vector((math.cos(a + 1.57), math.sin(a + 1.57), 0))
            ribbon(pm, pts, [0.045] * (n + 1), wv, lambda i: side, uv_fn=lambda u, v: leaf_uv((0.45 + u, 0.1 + v * 0.8)))
            # glowing pod at the strand end
            res = bmesh.ops.create_icosphere(pm.bm, subdivisions=1, radius=0.05)
            bmesh.ops.translate(pm.bm, vec=pts[-1], verts=res["verts"])
            for v in res["verts"]: pm.col[v] = 1.0
            for fa in {f for v in res["verts"] for f in v.link_faces}: fa.material_index = pm.mi("BioPlant_Foliage")
    ob = pm.finish_plant()
    lods = add_lods(ob, [0.5, 0.25])
    root = empty("SM_BioPlant_Tree"); parent_all(root, lods)
    register("SM_BioPlant_Tree", root)

# =================================================================== ISLANDS
def island(name, rtop, depth, seed, segs=64, rows=16):
    mb = MB(name)
    rnd = random.Random(seed)
    prof = []
    # top (flat, slightly below 0 so floors/decks sit on it)
    for r in (0.0, rtop * 0.45, rtop * 0.78, rtop * 0.95):
        prof.append((r, -0.3, 'top'))
    for i in range(rows - 3):
        t = (i + 1) / (rows - 2)
        r = rtop * (1.02 - 0.98 * t ** 0.85)
        z = -0.3 - depth * t ** 1.15
        prof.append((max(0.05, r), z, 'side'))
    prof.append((0.0, -0.3 - depth * 1.05, 'tip'))
    grid = []
    for (r, z, kind) in prof:
        row = []
        for i in range(segs):
            a = 2 * math.pi * i / segs
            p = Vector((r * math.cos(a), r * math.sin(a), z))
            if kind == 'side':
                n = noise.noise(Vector((math.cos(a) * 1.7, math.sin(a) * 1.7, z * 0.22 + seed)))
                n2 = noise.noise(Vector((math.cos(a) * 5.0, math.sin(a) * 5.0, z * 0.6 + seed * 2)))
                p.x *= 1 + 0.22 * n + 0.07 * n2; p.y *= 1 + 0.22 * n + 0.07 * n2
                p.z += 0.6 * noise.noise(Vector((p.x * 0.3, p.y * 0.3, seed)))
            elif kind == 'top' and r > rtop * 0.9:
                p.z += 0.12 * noise.noise(Vector((p.x * 0.4, p.y * 0.4, seed)))
                p.x *= 1 + 0.04 * noise.noise(Vector((a * 2, seed, 0))); p.y *= 1 + 0.04 * noise.noise(Vector((a * 2, seed, 0)))
            row.append(mb.v(p))
        grid.append(row)
    for k in range(len(grid) - 1):
        for i in range(segs):
            j = (i + 1) % segs
            if prof[k][0] < 1e-4:
                mb.f((grid[k][0], grid[k + 1][i], grid[k + 1][j]), "Island_Rock")
            elif prof[k + 1][0] < 1e-4:
                mb.f((grid[k][i], grid[k + 1][0], grid[k][j]), "Island_Rock")
            else:
                mb.f((grid[k][i], grid[k + 1][i], grid[k + 1][j], grid[k][j]), "Island_Rock")
    ob = mb.finish(recalc=False)
    # make sure normals face outward (top face up)
    me = ob.data
    up = [p for p in me.polygons if p.center.z > -0.31 and p.center.length < rtop * 0.5]
    if up and up[0].normal.z < 0: me.flip_normals()
    return ob

def build_islands():
    big = island("FloatingIsland_Base", 13.6, 15.0, 3.0)
    lightmap_uv(big); polish(big)
    lods = add_lods(big, [0.5, 0.25])
    root = empty("SM_FloatingIsland_Base"); parent_all(root, lods)
    register("SM_FloatingIsland_Base", root)
    sm = island("FloatingIsland_Small", 6.0, 7.5, 8.0, segs=40, rows=12)
    lightmap_uv(sm); polish(sm)
    lods = add_lods(sm, [0.5, 0.25])
    root = empty("SM_FloatingIsland_Small"); parent_all(root, lods)
    register("SM_FloatingIsland_Small", root)

# =================================================================== ZONA 1 / 4 : DOCK, BRIDGE, BALCONY
RAIL_H = 1.05

def railing(mb, pts, post_every=1.5):
    """Brass railing along a polyline at deck height 0 (posts + top rail + mid rail)."""
    total = sum((pts[i + 1] - pts[i]).length for i in range(len(pts) - 1))
    # posts
    acc = 0.0; nxt = 0.0
    for i in range(len(pts) - 1):
        a, b = pts[i], pts[i + 1]; L = (b - a).length
        while nxt <= acc + L + 1e-6:
            p = a + (b - a) * ((nxt - acc) / L)
            mb.box((p.x, p.y, RAIL_H / 2), (0.06, 0.06, RAIL_H), "Brass_Polished")
            nxt += post_every
        acc += L
    last = pts[-1]
    mb.box((last.x, last.y, RAIL_H / 2), (0.06, 0.06, RAIL_H), "Brass_Polished")
    for h, s in ((RAIL_H, 0.05), (0.55, 0.025)):
        p3 = [Vector((p.x, p.y, h)) for p in pts]
        mb.sweep(p3, [(-s, -s), (s, -s), (s, s), (-s, s)], "Brass_Polished", up=(0, 0, 1))

def build_bridge():
    """Pivot = bridge centre at deck level; runs along Blender Y (Unity Z). Length 9, width 3."""
    mb = MB("SM_Walkway_Bridge")
    L, W = 9.0, 3.0
    mb.box((0, 0, -0.08), (W, L, 0.16), "Wood_Deck")
    for x in (-W / 2 + 0.1, W / 2 - 0.1):
        mb.box((x, 0, -0.32), (0.16, L, 0.36), "Brass_Aged")
        # arched truss under each girder
        pts = [Vector((x, -L / 2 + L * t, -0.5 - 1.2 * math.sin(math.pi * t))) for t in [i / 12 for i in range(13)]]
        mb.sweep(pts, [(-0.08, -0.08), (0.08, -0.08), (0.08, 0.08), (-0.08, 0.08)], "Brass_Aged", up=(1, 0, 0))
        for t in [i / 6 for i in range(1, 6)]:
            zb = -0.5 - 1.2 * math.sin(math.pi * t)
            mb.box((x, -L / 2 + L * t, (zb - 0.5) / 2), (0.06, 0.06, abs(zb + 0.5) + 0.1), "Brass_Aged")
    for x in (-W / 2 + 0.05, W / 2 - 0.05):
        railing(mb, [Vector((x, -L / 2, 0)), Vector((x, L / 2, 0))])
    ob = mb.finish(); lightmap_uv(ob); polish(ob, bevel=0.01)
    register("SM_Walkway_Bridge", ob)

def build_dock():
    """Arrival balcony / dock. Pivot = deck centre at deck level. Opening towards Blender -Y (bridge side)."""
    mb = MB("SM_Dock_Platform")
    W, D = 8.0, 7.0
    mb.box((0, 0, -0.1), (W, D, 0.2), "Wood_Deck")
    mb.box((0, 0, -0.32), (W + 0.2, D + 0.2, 0.24), "Brass_Aged")
    hw, hd = W / 2 - 0.05, D / 2 - 0.05
    railing(mb, [Vector((-1.55, -hd, 0)), Vector((-hw, -hd, 0)), Vector((-hw, hd, 0)), Vector((hw, hd, 0)),
                 Vector((hw, -hd, 0)), Vector((1.55, -hd, 0))])
    ob = mb.finish(); lightmap_uv(ob); polish(ob, bevel=0.01)
    register("SM_Dock_Platform", ob)

def build_balcony():
    """Observation balcony (Zona 4): half disc radius 6.5 opening towards Blender -Y... pivot = door threshold.
    The deck extends towards Blender -Y (Unity +Z = north) when placed at the north door."""
    mb = MB("SM_Balcony_Observation")
    Rb = 6.5; segs = 32
    top = [mb.v((Rb * math.cos(math.pi + math.pi * i / segs), Rb * math.sin(math.pi + math.pi * i / segs), 0.0)) for i in range(segs + 1)]
    bot = [mb.v((p.co.x, p.co.y, -0.35)) for p in top]
    c = mb.v((0, 0, 0)); cb = mb.v((0, 0, -0.35))
    for i in range(segs):
        mb.f((c, top[i], top[i + 1]), "Floor_Tiles")
        mb.f((top[i], bot[i], bot[i + 1], top[i + 1]), "Pot_Stone")
        mb.f((cb, bot[i + 1], bot[i]), "Pot_Stone")
    mb.f((top[0], c, top[-1], bot[-1], cb, bot[0]), "Pot_Stone") if False else None
    # straight back edge (towards the dome)
    mb.f((top[-1], c, cb, bot[-1]), "Pot_Stone"); mb.f((c, top[0], bot[0], cb), "Pot_Stone")
    # support struts under the deck
    for k in range(5):
        a = math.pi + math.pi * (k + 0.5) / 5
        p0 = Vector((5.6 * math.cos(a), 5.6 * math.sin(a), -0.35)); p1 = Vector((1.8 * math.cos(a), 1.8 * math.sin(a), -3.2))
        mb.sweep([p0, (p0 + p1) / 2, p1], [(-0.09, -0.09), (0.09, -0.09), (0.09, 0.09), (-0.09, 0.09)], "Brass_Aged")
    arc = [Vector(((Rb - 0.08) * math.cos(math.pi + math.pi * i / segs), (Rb - 0.08) * math.sin(math.pi + math.pi * i / segs), 0)) for i in range(segs + 1)]
    railing(mb, [Vector((-1.45, 0.05, 0)), Vector((-Rb + 0.08, 0.05, 0))] , post_every=1.4)
    railing(mb, arc, post_every=1.4)
    railing(mb, [Vector((Rb - 0.08, 0.05, 0)), Vector((1.45, 0.05, 0))], post_every=1.4)
    ob = mb.finish(); lightmap_uv(ob); polish(ob, bevel=0.01)
    register("SM_Balcony_Observation", ob)

# =================================================================== PROPS
def build_lamps():
    mb = MB("SM_HangingLamp")
    mb.box((0, 0, -1.2), (0.03, 0.03, 2.4), "Brass_Aged")                         # rod from the dome ring
    mb.lathe([(0.0, -2.35), (0.08, -2.4), (0.32, -2.62), (0.34, -2.66), (0.0, -2.64)], 24, "Brass_Aged", cap0=False, cap1=False)
    mb.sphere((0, 0, -2.82), 0.2, "Lamp_Glow", subdiv=2)
    ob = mb.finish(); polish(ob)
    register("SM_HangingLamp", ob)
    mb = MB("SM_LampPost")
    mb.lathe([(0.16, 0), (0.16, 0.12), (0.07, 0.2), (0.05, 2.5), (0.08, 2.55), (0.0, 2.58)], 12, "Brass_Aged")
    pts = [Vector((0, 0, 2.3)), Vector((0.2, 0, 2.55)), Vector((0.5, 0, 2.6)), Vector((0.62, 0, 2.5))]
    mb.sweep(pts, [(-0.025, -0.025), (0.025, -0.025), (0.025, 0.025), (-0.025, 0.025)], "Brass_Aged", up=(0, 1, 0))
    ob = mb.finish(); lightmap_uv(ob); polish(ob)
    empty("LanternSocket", (0.62, 0, 2.48), ob)
    register("SM_LampPost", ob)

def build_telescope():
    root = empty("SM_Telescope")
    mb = MB("Telescope_Tripod")
    for k in range(3):
        a = rad(90 + 120 * k)
        foot = Vector((0.55 * math.cos(a), 0.55 * math.sin(a), 0.0))
        mb.sweep([foot, Vector((0, 0, 1.1))], [(-0.025, -0.025), (0.025, -0.025), (0.025, 0.025), (-0.025, 0.025)], "Brass_Aged")
    mb.lathe([(0.0, 1.05), (0.09, 1.05), (0.09, 1.2), (0.0, 1.2)], 16, "Brass_Polished")
    mb.box((0, 0, 1.25), (0.05, 0.18, 0.12), "Brass_Polished")
    tri = mb.finish(); lightmap_uv(tri); polish(tri); tri.parent = root
    mb = MB("Telescope_Tube")      # points to Blender -Y (Unity +Z); pivot on the mount
    mb.lathe([(0.0, 0.45), (0.06, 0.45), (0.065, 0.3), (0.08, 0.0), (0.095, -0.6), (0.11, -0.95), (0.12, -1.0), (0.0, -1.0)],
             20, "Brass_Polished", c=(0, 0, 1.3), axis='Y', cap0=False, cap1=False)
    for y in (-0.2, -0.75):
        mb.lathe([(0.1, y - 0.03), (0.115, y - 0.03), (0.115, y + 0.03), (0.1, y + 0.03)], 20, "Brass_Aged", c=(0, 0, 1.3), axis='Y')
    tube = mb.finish(loc=(0, 0, 1.3)); polish(tube); tube.parent = root; tube.location = (0, 0, 1.3)
    tube.rotation_euler = (0, 0, 0)
    register("SM_Telescope", root)

def build_lectern():
    mb = MB("SM_InfoLectern")
    mb.lathe([(0.25, 0), (0.25, 0.05), (0.06, 0.1), (0.05, 0.95), (0.0, 0.95)], 16, "Brass_Aged")
    f, vs = mb.box((0, 0, 1.0), (0.55, 0.4, 0.04), "Brass_Polished", rx=rad(-25))
    f, vs = mb.box((0, -0.01, 1.02), (0.48, 0.33, 0.02), "Console_Marble", rx=rad(-25))
    ob = mb.finish(); lightmap_uv(ob); polish(ob, bevel=0.006)
    register("SM_InfoLectern", ob)

# =================================================================== MAIN
clean()
build_dome(); build_floor(); build_planter(); build_pots(); build_orrery(); build_console()
build_fern(); build_tree(); build_islands(); build_bridge(); build_dock(); build_balcony()
build_lamps(); build_telescope(); build_lectern()

bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)

def tris(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)

report = []
for name, roots in ASSETS.items():
    bpy.ops.object.select_all(action='DESELECT')
    def sel(o):
        o.select_set(True)
        for c in o.children: sel(c)
    for r in roots: sel(r)
    bpy.context.view_layer.objects.active = roots[0]
    # spec 3.2: rotation (0,0,0) and scale (1,1,1) applied; locations are kept (pivots)
    plant = "BioPlant" in name
    kw = dict(filepath=os.path.join(EXPORT, name + ".fbx"), use_selection=True, global_scale=1.0,
              apply_scale_options='FBX_SCALE_NONE', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
              object_types={'MESH', 'EMPTY'}, use_mesh_modifiers=True, mesh_smooth_type='OFF', use_tspace=True,
              add_leaf_bones=False)
    try:
        bpy.ops.export_scene.fbx(colors_type='LINEAR' if plant else 'NONE', **kw)
    except TypeError:
        bpy.ops.export_scene.fbx(**kw)
    objs = [o for r in roots for o in [r] + list(r.children_recursive) if o.type == 'MESH']
    for o in objs:
        dg = bpy.context.evaluated_depsgraph_get(); ev = o.evaluated_get(dg)
        me = ev.to_mesh(); t = sum(len(p.vertices) - 2 for p in me.polygons); ev.to_mesh_clear()
        report.append(f"{name:28s} {o.name:28s} {t:6d} tris  uv={[u.name for u in o.data.uv_layers]} col={[c.name for c in o.data.color_attributes]}")
    print("exported", name)
with open(os.path.join(EXPORT, "polycount_report.txt"), "w") as f:
    f.write("\n".join(report))
print("\n".join(report))
print("ASSET COUNT", len(ASSETS))
