"""
Number Cannon - "game juice" made in Blender.

    blender --background --python BlenderSource/scripts/build_juice.py -- <project folder>

Writes
    BlenderSource/NumberCannon_Juice.blend           (open this one in Blender)
    BlenderSource/renders/Juice_Preview.png          (contact sheet of all effects)
    Assets/_Project/Art/Models/BrickDrop.fbx         (Drop: a new wall builds itself)
    Assets/_Project/Art/Models/Crate.fbx             (Spawn, Hover, Open - power-up crate)
    Assets/_Project/Art/Models/Smoke.fbx             (Puff: smoke at the muzzle)
    Assets/_Project/Art/Models/Dust.fbx              (Dust: dust and debris, ball lost)
    Assets/_Project/Resources/Juice/StarPop.png      (results star, 24 rendered frames, 6 x 4)

The crate used to be made by build_cannon.py; it now lives here because it
has a lid and three animations.

1 Blender unit = 1 Unity unit. Front of every model = -Y (towards the
camera), up = +Z, like the other Number Cannon assets.

Frame 0 is always the REST pose (that is what Unity shows when no clip is
playing). The clips start at frame 10 or later:

    BrickDrop   Drop   10 - 44   (lands on frame 22)
    Crate       Spawn  10 - 24     Hover 30 - 60 (loop)     Open 70 - 100
    Smoke       Puff   10 - 40
    Dust        Dust   10 - 50
    Star        frames 1 - 24 (rendered, not exported)

Object names are used by the Unity scripts, do not rename them.
"""
import bpy
import bmesh
import os
import random
import sys
from math import radians, pi, sin, cos
from mathutils import Matrix, Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
PROJECT = os.path.abspath(argv[0]) if argv else os.getcwd()
SRC = os.path.join(PROJECT, "BlenderSource")
ART = os.path.join(PROJECT, "Assets", "_Project", "Art")
JUICE = os.path.join(PROJECT, "Assets", "_Project", "Resources", "Juice")
for d in (os.path.join(SRC, "renders"), os.path.join(ART, "Models"), JUICE):
    os.makedirs(d, exist_ok=True)

random.seed(7)      # same result on every run

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.name = "Juice"
scene.render.fps = 30
scene.frame_start = 0
scene.frame_end = 100


# --------------------------------------------------------------------------
# materials (names = Unity materials, see NumberCannonSetup.BuildMaterials)
# --------------------------------------------------------------------------
def principled(name, base, metallic=0.0, rough=0.5, emission=None, strength=0.0, texture=None):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*base, 1.0)
    b.inputs["Metallic"].default_value = metallic
    b.inputs["Roughness"].default_value = rough
    if emission:
        b.inputs["Emission Color"].default_value = (*emission, 1.0)
        b.inputs["Emission Strength"].default_value = strength
    if texture and os.path.exists(texture):
        img = bpy.data.images.load(texture)
        img.pack()
        tex = m.node_tree.nodes.new("ShaderNodeTexImage")
        tex.image = img
        m.node_tree.links.new(tex.outputs["Color"], b.inputs["Base Color"])
    return m


TEX = os.path.join(ART, "Textures")
M_WOOD = principled("M_CannonWood", (0.45, 0.27, 0.13), rough=0.75, texture=os.path.join(TEX, "Tex_DockWood.png"))
M_BAND = principled("M_CannonBand", (0.02, 0.022, 0.03), metallic=0.6, rough=0.5)
M_GLOW = principled("M_CrateGlow", (1.0, 0.55, 0.12), rough=0.4, emission=(1.0, 0.45, 0.08), strength=3.0)
M_SMOKE = principled("M_Smoke", (0.62, 0.60, 0.74), rough=1.0)
M_DUST = principled("M_Dust", (0.55, 0.42, 0.30), rough=1.0)
M_DEBRIS = principled("M_Debris", (0.5, 0.4, 0.3), rough=0.9, texture=os.path.join(TEX, "Tex_Sandstone.png"))
M_GOLD = principled("M_StarGold", (1.0, 0.56, 0.10), metallic=0.35, rough=0.28,
                    emission=(1.0, 0.42, 0.04), strength=0.7)
M_TWINKLE = principled("M_Twinkle", (1.0, 0.85, 0.55), rough=0.5, emission=(1.0, 0.80, 0.45), strength=6.0)
M_PROXY = principled("M_PreviewBrick", (0.75, 0.55, 0.35), rough=0.8,
                     texture=os.path.join(TEX, "Tex_Sandstone.png"))


# --------------------------------------------------------------------------
# small modelling toolbox (same style as build_cannon.py)
# --------------------------------------------------------------------------
def add_box(bm, size, loc, mat, bevel=0.012):
    old_verts = set(bm.verts)
    old_faces = set(bm.faces)
    r = bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=Vector(size), verts=r["verts"])
    if bevel > 0:
        edges = list({e for v in r["verts"] for e in v.link_edges})
        bmesh.ops.bevel(bm, geom=edges, offset=bevel, segments=2, profile=0.5, affect='EDGES')
    verts = [v for v in bm.verts if v not in old_verts]
    bmesh.ops.translate(bm, vec=Vector(loc), verts=verts)
    for f in bm.faces:
        if f not in old_faces:
            f.material_index = mat
            f.smooth = False
    return verts


def add_disc(bm, radius, depth, loc, mat, segments=24):
    """A short cylinder along Y (an emblem plate on the crate)."""
    old_faces = set(bm.faces)
    r = bmesh.ops.create_cone(bm, cap_ends=True, segments=segments, radius1=radius, radius2=radius, depth=depth)
    bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=Matrix.Rotation(radians(90), 3, 'X'), verts=r["verts"])
    bmesh.ops.translate(bm, vec=Vector(loc), verts=r["verts"])
    for f in bm.faces:
        if f not in old_faces:
            f.material_index = mat
            f.smooth = True


def add_blob(bm, radius, mat, subdiv=2, wobble=0.0):
    """Icosphere at the origin. wobble > 0 makes it a lumpy stone."""
    old_faces = set(bm.faces)
    r = bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=radius)
    if wobble > 0:
        for v in r["verts"]:
            v.co *= 1.0 + random.uniform(-wobble, wobble)
    for f in bm.faces:
        if f not in old_faces:
            f.material_index = mat
            f.smooth = wobble == 0


def add_diamond(bm, length, width, mat):
    """A flat four-sided ray from the origin along +Z, facing -Y (a light ray / twinkle arm)."""
    a = bm.verts.new((0, 0, 0))
    b = bm.verts.new((width * 0.5, 0, length * 0.3))
    c = bm.verts.new((0, 0, length))
    d = bm.verts.new((-width * 0.5, 0, length * 0.3))
    f = bm.faces.new((a, d, c, b))
    f.material_index = mat


def finish(name, bm, mats, parent=None, loc=(0, 0, 0)):
    me = bpy.data.meshes.new(name)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    for m in mats:
        me.materials.append(m)
    ob = bpy.data.objects.new(name, me)
    scene.collection.objects.link(ob)
    ob.parent = parent
    ob.location = loc
    return ob


def box_uv(obj, u_size, v_size):
    me = obj.data
    if not me.uv_layers:
        me.uv_layers.new(name="UVMap")
    uv = me.uv_layers.active.data
    for poly in me.polygons:
        n = poly.normal
        ax = max(range(3), key=lambda i: abs(n[i]))
        for li in poly.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            u, v = (co.x, co.z) if ax == 1 else ((co.y, co.z) if ax == 0 else (co.x, co.y))
            uv[li].uv = (u / u_size + 0.5, v / v_size + 0.5)


def empty(name, parent=None, loc=(0, 0, 0), size=0.2):
    e = bpy.data.objects.new(name, None)
    e.empty_display_size = size
    scene.collection.objects.link(e)
    e.parent = parent
    e.location = loc
    return e


def key(obj, frame, loc=None, rot=None, scale=None):
    """rot in degrees. A single number for scale means uniform."""
    if loc is not None:
        obj.location = loc
        obj.keyframe_insert("location", frame=frame)
    if rot is not None:
        obj.rotation_euler = tuple(radians(a) for a in rot)
        obj.keyframe_insert("rotation_euler", frame=frame)
    if scale is not None:
        obj.scale = (scale, scale, scale) if isinstance(scale, (int, float)) else scale
        obj.keyframe_insert("scale", frame=frame)


def ease_out(t):
    return 1 - (1 - t) ** 3


# ==========================================================================
# 1. BRICK DROP - every brick of a new wall falls into place
# ==========================================================================
# Only the motion is exported: the empty "Brick_Drop" sits at the BOTTOM of
# the brick, so the squash happens on the ground. Unity copies its movement
# onto the real brick (script BlenderMotion). Blender brick: 2.0 x 1.0 x 0.9.
drop_root = empty("BrickDrop_Root", loc=(-6, 0, 0), size=0.3)
drop = empty("Brick_Drop", parent=drop_root, loc=(0, 0, -0.45), size=0.25)

bm = bmesh.new()
add_box(bm, (2.0, 1.0, 0.9), (0, 0, 0.45), 0, bevel=0.04)
proxy = finish("Preview_Brick", bm, [M_PROXY], parent=drop)   # only for looking at it, not exported
box_uv(proxy, 2.0, 1.0)

REST = dict(loc=(0, 0, -0.45), rot=(0, 0, 0), scale=1.0)
key(drop, 0, **REST)
key(drop, 9, **REST)
# frames 10 - 22: pops in tiny far ABOVE the screen, spins, falls faster and
# faster and stretches like rubber
for f in range(10, 23):
    t = (f - 10) / 12.0
    height = 9.0 * (1 - t * t)
    grow = min(1.0, 0.3 + t * 2.2)
    stretch = 1.0 + 0.6 * t
    key(drop, f, loc=(0, 0, -0.45 + height), rot=(0, 55 * (1 - t) ** 2, 0),
        scale=(grow / stretch ** 0.6, grow, grow * stretch))
# frame 22 is the impact: pancake flat, jump up, second smaller impact, wobble out
key(drop, 22, loc=(0, 0, -0.45), rot=(0, -6, 0), scale=(1.65, 1.0, 0.38))
key(drop, 25, loc=(0, 0, -0.45 + 0.75), rot=(0, 7, 0), scale=(0.78, 1.0, 1.35))
key(drop, 28, loc=(0, 0, -0.45), rot=(0, -5, 0), scale=(1.35, 1.0, 0.65))
key(drop, 31, loc=(0, 0, -0.45 + 0.22), rot=(0, 3, 0), scale=(0.88, 1.0, 1.15))
key(drop, 34, loc=(0, 0, -0.45), rot=(0, -2, 0), scale=(1.12, 1.0, 0.88))
key(drop, 38, loc=(0, 0, -0.45), rot=(0, 1, 0), scale=(0.96, 1.0, 1.04))
key(drop, 44, **REST)


# ==========================================================================
# 2. CRATE - spawn pop, hover rattle, lid bursts open when caught
# ==========================================================================
WOOD, BAND, GLOW = range(3)
CRATE_MATS = [M_WOOD, M_BAND, M_GLOW]

crate_root = empty("Crate_Root", loc=(-2, 0, 0), size=0.35)
bounce = empty("Crate_Bounce", parent=crate_root, size=0.3)

s = 0.50                # outer size
t = 0.07                # frame bar thickness
LID_Z = 0.20            # middle of the lid
h = s / 2 - t / 2

# ---- body: everything below the lid -------------------------------------------
bm = bmesh.new()
add_box(bm, (s - 0.05, s - 0.05, 0.38), (0, 0, -0.035), WOOD, bevel=0.01)
for a in (-h, h):
    add_box(bm, (s, t, t), (0, a, -h), WOOD)            # bottom ring along X
    add_box(bm, (t, s, t), (a, 0, -h), WOOD)            # bottom ring along Y
    add_box(bm, (s, t, t * 0.8), (0, a, 0.115), WOOD)   # top ring along X (under the lid)
    add_box(bm, (t, s, t * 0.8), (a, 0, 0.115), WOOD)   # top ring along Y
    for b in (-h, h):
        add_box(bm, (t, t, 0.40), (a, b, -0.05), WOOD)  # corner posts
c = 0.11
for x in (-1, 1):
    for y in (-1, 1):
        add_box(bm, (c, c, c), (x * (s / 2 - c / 2 + 0.006), y * (s / 2 - c / 2 + 0.006),
                                -(s / 2 - c / 2 + 0.006)), BAND)
for y in (-1, 1):
    add_disc(bm, 0.115, 0.02, (0, y * (s / 2 - 0.02), -0.045), GLOW, segments=28)
body = finish("Crate_Body", bm, CRATE_MATS, parent=bounce)
box_uv(body, 1.0, 0.5)

# ---- lid: its own object, origin in its middle --------------------------------
bm = bmesh.new()
add_box(bm, (s - 0.02, s - 0.02, 0.07), (0, 0, -0.015), WOOD, bevel=0.012)
for a in (-h, h):
    add_box(bm, (s, t, t * 0.75), (0, a, 0.02), WOOD)
    add_box(bm, (t, s, t * 0.75), (a, 0, 0.02), WOOD)
for x in (-1, 1):
    for y in (-1, 1):
        add_box(bm, (c, c, c * 0.8), (x * (s / 2 - c / 2 + 0.006), y * (s / 2 - c / 2 + 0.006), 0.012), BAND)
lid = finish("Crate_Lid", bm, CRATE_MATS, parent=bounce, loc=(0, 0, LID_Z))
box_uv(lid, 1.0, 0.5)

# ---- light rays and sparks that burst out when the lid flies off ---------------
rays = []
for i in range(12):
    bm = bmesh.new()
    add_diamond(bm, 1.9 if i % 2 == 0 else 1.25, 0.2, GLOW)
    r = finish("Crate_Ray_%02d" % (i + 1), bm, CRATE_MATS, parent=bounce, loc=(0, -0.27, 0.1))
    r.rotation_euler = (0, radians(i * 30), 0)
    rays.append(r)

sparks = []
for i in range(12):
    bm = bmesh.new()
    add_blob(bm, 0.07, GLOW, subdiv=1)
    sparks.append(finish("Crate_Spark_%02d" % (i + 1), bm, CRATE_MATS, parent=bounce, loc=(0, -0.1, 0.15)))


def crate_rest(frame):
    key(bounce, frame, loc=(0, 0, 0), rot=(0, 0, 0), scale=1.0)
    key(body, frame, scale=1.0)
    key(lid, frame, loc=(0, 0, LID_Z), rot=(0, 0, 0), scale=1.0)
    for r in rays:
        key(r, frame, scale=(0, 1, 0))
    for sp in sparks:
        key(sp, frame, loc=(0, -0.1, 0.15), scale=0.0)


for f in (0, 9, 24, 30, 60, 70):
    crate_rest(f)

# Spawn 10 - 24: bursts out of the brick, full spin, big overshoot
key(bounce, 10, rot=(0, -200, 0), scale=0.05)
key(bounce, 14, rot=(0, 25, 0), scale=1.75)
key(bounce, 17, rot=(0, -12, 0), scale=0.68)
key(bounce, 20, rot=(0, 6, 0), scale=1.25)
key(bounce, 22, rot=(0, -2, 0), scale=0.92)

# Hover 30 - 60 (loop): bobs, sways, breathes, the lid rattles like something wants out
key(bounce, 37, loc=(0, 0, 0.1), rot=(0, 7, 0))
key(bounce, 45, loc=(0, 0, 0.16), rot=(0, 0, 0))
key(bounce, 52, loc=(0, 0, 0.08), rot=(0, -7, 0))
key(body, 34, scale=(1.12, 1.12, 0.88))
key(body, 38, scale=(0.94, 0.94, 1.08))
key(body, 45, scale=1.0)
key(body, 49, scale=(1.1, 1.1, 0.9))
key(body, 53, scale=(0.95, 0.95, 1.06))
for start in (31, 46):
    key(lid, start + 2, loc=(0, 0, LID_Z + 0.11), rot=(12, 6, 0))
    key(lid, start + 4, loc=(0, 0, LID_Z), rot=(0, 0, 0))
    key(lid, start + 6, loc=(0, 0, LID_Z + 0.08), rot=(-10, -5, 0))
    key(lid, start + 8, loc=(0, 0, LID_Z), rot=(0, 0, 0))
    key(lid, start + 10, loc=(0, 0, LID_Z + 0.05), rot=(6, 0, 0))
    key(lid, start + 12, loc=(0, 0, LID_Z), rot=(0, 0, 0))

# Open 70 - 100: hard squash, the lid rockets away spinning, giant rays + sparks
key(body, 72, scale=(1.45, 1.45, 0.5))
key(body, 75, scale=(0.75, 0.75, 1.45))
key(body, 78, scale=(1.2, 1.2, 0.85))
key(body, 82, scale=(0.95, 0.95, 1.05))
key(body, 86, scale=1.1)
key(body, 94, scale=0.0)
key(lid, 72, loc=(0, 0, LID_Z - 0.12), rot=(0, 0, 0), scale=1.0)
key(lid, 75, loc=(0.1, 0, LID_Z + 1.0), rot=(-110, 25, 0), scale=1.4)
key(lid, 82, loc=(0.5, 0, LID_Z + 2.6), rot=(-420, 90, 0), scale=1.3)
key(lid, 90, loc=(0.8, 0, LID_Z + 3.3), rot=(-680, 150, 0), scale=0.9)
key(lid, 96, loc=(0.9, 0, LID_Z + 3.5), rot=(-800, 180, 0), scale=0.0)
for i, r in enumerate(rays):
    late = (i % 3)
    key(r, 72 + late, scale=(1, 1, 0.1))
    key(r, 76 + late, scale=(1.6, 1, 1.0))
    key(r, 86 + late, scale=(0, 1, 1.5))
for i, sp in enumerate(sparks):
    a = radians(-95 + i * 17.3)
    end = Vector((sin(a) * 2.3, -0.1, 0.15 + cos(a) * 2.3))
    key(sp, 72, loc=(0, -0.1, 0.15), scale=0.5)
    key(sp, 78, loc=tuple(end * 0.75), scale=2.2)
    key(sp, 88 + i % 4, loc=tuple(end + Vector((0, 0, -0.6))), scale=0.0)
crate_rest(100)
key(body, 100, scale=0.0)       # stays gone at the end (ClampForever in Unity)
key(lid, 100, scale=0.0)


# ==========================================================================
# 3. SMOKE PUFF - shoots out of the muzzle along +Z
# ==========================================================================
smoke_root = empty("Smoke_Root", loc=(2, 0, 0), size=0.3)
puffs = []
for i in range(14):
    bm = bmesh.new()
    add_blob(bm, 1.0, 0)
    puffs.append(finish("Puff_%02d" % (i + 1), bm, [M_SMOKE], parent=smoke_root))
blooms = []
for i in range(6):
    bm = bmesh.new()
    add_blob(bm, 1.0, 0)
    blooms.append(finish("Puff_Side_%02d" % (i + 1), bm, [M_SMOKE], parent=smoke_root))
bm = bmesh.new()
add_blob(bm, 1.0, 0)
core = finish("Puff_Core", bm, [M_SMOKE], parent=smoke_root)

# the main jet along +Z
for i, p in enumerate(puffs):
    k = i / (len(puffs) - 1)                     # 0 = first, close; 1 = last, far
    side = (-1) ** i * random.uniform(0.08, 0.45)
    dist = 0.4 + 2.3 * k
    radius = 0.52 - 0.26 * k + random.uniform(-0.04, 0.04)
    target = Vector((side * dist, random.uniform(-0.15, 0.15), dist))
    start = 10 + int(k * 3)
    key(p, 0, loc=(0, 0, 0), scale=0.0)
    key(p, start, loc=(0, 0, 0.05), scale=radius * 0.3)
    key(p, start + 2, loc=tuple(target * 0.7), scale=radius * 1.45)
    key(p, start + 8, loc=tuple(target), scale=radius * 1.1)
    gone = 28 + int(k * 7) + random.randint(0, 3)
    key(p, gone - 6, loc=tuple(target * 1.1 + Vector((side * 0.5, 0, 0.25))), scale=radius * 0.9)
    key(p, gone, loc=tuple(target * 1.15 + Vector((side * 0.7, 0, 0.4))), scale=0.0)
    key(p, 40, scale=0.0)
# a ring of smoke that blows out sideways right at the muzzle
for i, p in enumerate(blooms):
    a = radians(i * 60 + 30)
    target = Vector((cos(a) * 0.95, sin(a) * 0.4, 0.25 + 0.1 * (i % 2)))
    radius = random.uniform(0.3, 0.4)
    key(p, 0, loc=(0, 0, 0), scale=0.0)
    key(p, 10, loc=(0, 0, 0.1), scale=radius * 0.3)
    key(p, 13, loc=tuple(target), scale=radius * 1.3)
    key(p, 22, loc=tuple(target * 1.25 + Vector((0, 0, 0.15))), scale=radius)
    key(p, 30 + i % 3, loc=tuple(target * 1.35 + Vector((0, 0, 0.3))), scale=0.0)
    key(p, 40, scale=0.0)
key(core, 0, loc=(0, 0, 0.1), scale=0.0)
key(core, 10, loc=(0, 0, 0.1), scale=0.3)
key(core, 12, loc=(0, 0, 0.35), scale=0.85)
key(core, 15, loc=(0, 0, 0.5), scale=0.6)
key(core, 19, loc=(0, 0, 0.6), scale=0.0)
key(core, 40, scale=0.0)


# ==========================================================================
# 4. DUST + DEBRIS - the cannonball hits the parapet
# ==========================================================================
dust_root = empty("Dust_Root", loc=(6, 0, 0), size=0.3)
clouds = []
for i in range(16):
    bm = bmesh.new()
    add_blob(bm, 1.0, 0)
    clouds.append(finish("Dust_%02d" % (i + 1), bm, [M_DUST], parent=dust_root))
for i, cl in enumerate(clouds):
    if i >= 12:                                   # four balls shoot UP as a column
        j = i - 12
        x = random.uniform(-0.25, 0.25)
        z = 0.6 + 0.55 * j
        radius = 0.42 - 0.06 * j
        key(cl, 0, loc=(0, 0, 0.05), scale=0.0)
        key(cl, 10, loc=(0, 0, 0.1), scale=radius * 0.3)
        key(cl, 13 + j, loc=(x, 0, z), scale=radius * 1.3)
        key(cl, 24 + j, loc=(x * 1.3, 0, z + 0.35), scale=radius)
        key(cl, 36 + j * 2, loc=(x * 1.5, 0, z + 0.7), scale=0.0)
        key(cl, 50, scale=0.0)
        continue
    direction = -1 if i % 2 == 0 else 1
    k = (i // 2) / 5.0                            # 0 .. 1 from the middle outwards
    x = direction * (0.2 + 2.2 * k)
    radius = 0.5 - 0.22 * k + random.uniform(-0.04, 0.04)
    y = random.uniform(-0.3, 0.2)
    z = radius * 0.6 + random.uniform(0, 0.12)
    key(cl, 0, loc=(0, 0, 0.05), scale=0.0)
    key(cl, 10, loc=(x * 0.1, y, 0.05), scale=radius * 0.3)
    key(cl, 13, loc=(x * 0.7, y, z), scale=radius * 1.35)
    key(cl, 24, loc=(x, y, z + 0.12), scale=radius)
    gone = 38 + int(k * 6) + random.randint(0, 4)
    key(cl, gone - 8, loc=(x * 1.12, y, z + 0.3), scale=radius * 0.8)
    key(cl, gone, loc=(x * 1.2, y, z + 0.5), scale=0.0)
    key(cl, 50, scale=0.0)

stones = []
for i in range(12):
    bm = bmesh.new()
    size = random.uniform(0.09, 0.18)
    add_blob(bm, size, 0, subdiv=1, wobble=0.3)
    st = finish("Debris_%02d" % (i + 1), bm, [M_DEBRIS], parent=dust_root)
    box_uv(st, 0.4, 0.4)
    stones.append((st, size))

GRAVITY = 16.0
for i, (st, size) in enumerate(stones):
    vx = (-1) ** i * random.uniform(0.8, 3.6)
    vz = random.uniform(4.0, 7.0)
    y = random.uniform(-0.3, 0.1)
    spin = random.uniform(600, 1100) * (-1) ** i
    key(st, 0, loc=(0, 0, size), rot=(0, 0, 0), scale=0.0)
    x, z, bounces = 0.0, size, 0
    for f in range(10, 47):
        tt = 1.0 / 30.0
        if f > 10:
            x += vx * tt
            vz -= GRAVITY * tt
            z += vz * tt
            if z < size:                            # two bounces, then roll out
                z = size
                vz = -vz * 0.45 if bounces < 2 else 0.0
                vx *= 0.65
                bounces += 1
        sc = 1.0 if f < 40 else max(0.0, 1.0 - (f - 40) / 6.0)
        key(st, f, loc=(x, y, z), rot=(spin * (f - 10) / 30.0, 0, spin * 0.4 * (f - 10) / 30.0), scale=sc)
    key(st, 50, scale=0.0)


# ==========================================================================
# 5. RESULTS STAR - rendered into a flipbook for the UI
# ==========================================================================
# The star stands far below the other assets with its own camera and lights.
# Frames 1 - 24 of the timeline are rendered into the flipbook.
STAR_AT = Vector((0, 0, -12))
star_root = empty("Star_Root", loc=tuple(STAR_AT), size=0.4)


def star_obj(name, bm, mats, loc=(0, 0, 0)):
    return finish(name, bm, mats, parent=star_root, loc=loc)


# a puffy five-pointed star: outline in the XZ plane, extruded along Y, bevelled
bm = bmesh.new()
outline = []
for i in range(10):
    a = pi / 2 + i * pi / 5
    r = 1.0 if i % 2 == 0 else 0.47
    outline.append(bm.verts.new((r * cos(a), 0.14, r * sin(a))))
face = bm.faces.new(outline)
ext = bmesh.ops.extrude_face_region(bm, geom=[face])
bmesh.ops.translate(bm, vec=(0, -0.28, 0), verts=[v for v in ext["geom"] if isinstance(v, bmesh.types.BMVert)])
bmesh.ops.bevel(bm, geom=list(bm.edges), offset=0.09, segments=4, profile=0.5, affect='EDGES',
                clamp_overlap=True)
for f in bm.faces:
    f.smooth = True
star = star_obj("Star", bm, [M_GOLD])

star_rays = []
for i in range(14):
    bm = bmesh.new()
    add_diamond(bm, 1.9 if i % 2 == 0 else 1.4, 0.22, 0)
    r = star_obj("Star_Ray_%02d" % (i + 1), bm, [M_TWINKLE], loc=(0, 0.3, 0))
    r.rotation_euler = (0, radians(i * 360 / 14 + 9), 0)
    star_rays.append(r)

twinkles = []
for i, pos in enumerate([(-1.2, 0.95), (1.35, 0.6), (1.0, -1.2), (-1.15, -0.85),
                          (0.15, 1.75), (-1.75, 0.0), (1.8, -0.2), (-0.3, -1.7)]):
    bm = bmesh.new()
    for arm in range(4):
        add_diamond(bm, 0.42, 0.09, 0)
        bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=Matrix.Rotation(radians(90), 3, 'Y'),
                         verts=list(bm.verts))
    twinkles.append(star_obj("Twinkle_%02d" % (i + 1), bm, [M_TWINKLE], loc=(pos[0], -0.3, pos[1])))

key(star, 1, rot=(0, -60, -450), scale=0.0)
key(star, 6, rot=(0, 15, -25), scale=1.65)
key(star, 9, rot=(0, -8, 8), scale=0.75)
key(star, 12, rot=(0, 4, 0), scale=1.2)
key(star, 15, rot=(0, 0, 0), scale=0.92)
key(star, 18, scale=1.02)
key(star, 21, scale=1.0)
key(star, 24, rot=(0, 0, 0), scale=1.0)
for i, r in enumerate(star_rays):
    key(r, 1, scale=(1, 1, 0))
    key(r, 5, scale=(1, 1, 0.2))
    key(r, 8, scale=(1, 1, 1.0))
    key(r, 14 + i % 2, scale=(0, 1, 1.25))
    key(r, 24, scale=(0, 1, 1.25))
for i, tw in enumerate(twinkles):
    start = 7 + i * 2
    key(tw, 1, rot=(0, 0, 0), scale=0.0)
    key(tw, start, rot=(0, 0, 0), scale=0.0)
    key(tw, start + 3, rot=(0, 45, 0), scale=1.0)
    key(tw, start + 7, rot=(0, 90, 0), scale=0.0)
    key(tw, 24, scale=0.0)


# --------------------------------------------------------------------------
# lights, cameras and render settings
# --------------------------------------------------------------------------
def light(sc, name, kind, loc, energy, color, size=3.0, target=(0, 0, 0)):
    d = bpy.data.lights.new(name, kind)
    d.energy = energy
    d.color = color
    if kind == 'AREA':
        d.size = size
    o = bpy.data.objects.new(name, d)
    sc.collection.objects.link(o)
    o.location = loc
    o.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    return o


def camera(sc, name, loc, target, lens=50, ortho=None):
    d = bpy.data.cameras.new(name)
    d.lens = lens
    if ortho:
        d.type = 'ORTHO'
        d.ortho_scale = ortho
    o = bpy.data.objects.new(name, d)
    sc.collection.objects.link(o)
    o.location = loc
    o.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    return o


def render_setup(sc, size_x, size_y, samples, transparent):
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = samples
    sc.cycles.use_denoising = False
    sc.render.resolution_x = size_x
    sc.render.resolution_y = size_y
    sc.render.resolution_percentage = 100
    sc.render.film_transparent = transparent
    sc.render.image_settings.file_format = 'PNG'
    sc.render.image_settings.color_mode = 'RGBA'
    sc.view_settings.view_transform = 'Standard'


world = bpy.data.worlds.new("World_Night")
world.use_nodes = True
world.node_tree.nodes["Background"].inputs[0].default_value = (0.03, 0.028, 0.07, 1)
world.node_tree.nodes["Background"].inputs[1].default_value = 1.0
scene.world = world

light(scene, "Key", 'AREA', (-4, -7, 6), 1600, (1.0, 0.86, 0.70), size=5)
light(scene, "Rim", 'AREA', (5, 5, 4), 900, (0.35, 0.45, 1.0), size=5)
light(scene, "Star_Key", 'AREA', tuple(STAR_AT + Vector((-2.5, -5, 3.5))), 900, (1.0, 0.92, 0.8),
      size=3, target=tuple(STAR_AT))
light(scene, "Star_Rim", 'AREA', tuple(STAR_AT + Vector((3, 3, 2))), 500, (1.0, 0.6, 0.3),
      size=3, target=tuple(STAR_AT))
cam_star = camera(scene, "Cam_Star", tuple(STAR_AT + Vector((0, -10, 0))), tuple(STAR_AT), ortho=4.6)
cam_star.rotation_euler = (radians(90), 0, 0)        # straight along +Y (track-to is undefined here)

cam_preview = camera(scene, "Cam_Preview", (0, -16, 2.4), (0, 0, 0.5), lens=50)
scene.camera = cam_preview

render_setup(scene, 640, 400, 24, False)

scene.frame_set(0)
blend_path = os.path.join(SRC, "NumberCannon_Juice.blend")
bpy.ops.wm.save_as_mainfile(filepath=blend_path)
print("SAVED", blend_path)


# --------------------------------------------------------------------------
# preview contact sheet (renders, then glued together)
# --------------------------------------------------------------------------
import numpy as np                                                      # noqa: E402

tmp = os.path.join(bpy.app.tempdir or "/tmp", "nc_star_frame.png")
shots = [("Brick drop", drop_root, 17, 4.6, 5.2), ("Brick landing", drop_root, 22, 2.6, 0.0),
         ("Crate", crate_root, 0, 1.2, 0.0), ("Crate open", crate_root, 78, 4.2, 1.2),
         ("Smoke puff", smoke_root, 15, 3.6, 1.3), ("Dust + debris", dust_root, 16, 3.8, 0.7)]
PW, PH = 640, 400
contact = np.zeros((2 * PH, 3 * PW, 4), dtype=np.float32)
for i, (label, target, frame, dist, lift) in enumerate(shots):
    mine = set(target.children_recursive)
    for o in scene.objects:
        if o.type == 'MESH':
            o.hide_render = o not in mine          # one asset per picture
    centre = target.matrix_world.translation + Vector((0, 0, lift))
    cam_preview.location = centre + Vector((-dist * 0.35, -dist * 2.6, dist * 0.55))
    cam_preview.rotation_euler = (centre - cam_preview.location).to_track_quat('-Z', 'Y').to_euler()
    scene.frame_set(frame)
    bpy.context.view_layer.update()
    shot_file = os.path.join(bpy.app.tempdir or "/tmp", "nc_preview_%d.png" % i)   # one file per shot
    scene.render.filepath = shot_file
    bpy.ops.render.render(write_still=True)
    img = bpy.data.images.load(shot_file, check_existing=False)
    px = np.array(img.pixels[:], dtype=np.float32).reshape(PH, PW, 4)[::-1]
    bpy.data.images.remove(img)
    r, c = divmod(i, 3)
    contact[r * PH:(r + 1) * PH, c * PW:(c + 1) * PW] = px
    print("PREVIEW", label, "frame", frame)
for o in scene.objects:
    o.hide_render = False
prev = bpy.data.images.new("JuicePreview", 3 * PW, 2 * PH, alpha=True)
prev.pixels = contact[::-1].ravel()
prev.filepath_raw = os.path.join(SRC, "renders", "Juice_Preview.png")
prev.file_format = 'PNG'
prev.save()
print("RENDERED", prev.filepath_raw)


# --------------------------------------------------------------------------
# star flipbook: 24 frames -> one 6 x 4 sheet (top-left = frame 1)
# --------------------------------------------------------------------------
COLS, ROWS, CELL = 6, 4, 256
sheet = np.zeros((ROWS * CELL, COLS * CELL, 4), dtype=np.float32)
tmp = os.path.join(bpy.app.tempdir or "/tmp", "nc_star_frame.png")
star_parts = set(star_root.children_recursive) | {star_root}
others = [o for o in scene.objects if o.type == 'MESH' and o not in star_parts]


def show_only_star(star):
    for o in others:
        o.hide_render = star
    for o in star_parts:
        o.hide_render = not star


show_only_star(True)
scene.camera = cam_star
render_setup(scene, CELL, CELL, 24, True)
for i in range(COLS * ROWS):
    scene.frame_set(i + 1)
    scene.render.filepath = tmp
    bpy.ops.render.render(write_still=True)
    img = bpy.data.images.load(tmp, check_existing=False)
    px = np.array(img.pixels[:], dtype=np.float32).reshape(CELL, CELL, 4)[::-1]   # Blender rows start at the bottom
    bpy.data.images.remove(img)
    r, c = divmod(i, COLS)
    sheet[r * CELL:(r + 1) * CELL, c * CELL:(c + 1) * CELL] = px
out = bpy.data.images.new("StarPop", COLS * CELL, ROWS * CELL, alpha=True)
out.pixels = sheet[::-1].ravel()
out.filepath_raw = os.path.join(JUICE, "StarPop.png")
out.file_format = 'PNG'
out.save()
print("FLIPBOOK", out.filepath_raw)
show_only_star(False)
scene.camera = cam_preview
render_setup(scene, 640, 400, 24, False)


# --------------------------------------------------------------------------
# FBX export (root moved to the origin for the export, then put back)
# --------------------------------------------------------------------------
def export(root, filename, frame_end, skip=()):
    objects = [root] + [o for o in root.children_recursive if o.name not in skip]
    for o in scene.objects:
        o.select_set(False)
    for o in objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = root
    old = root.location.copy()
    root.location = (0, 0, 0)
    scene.frame_start = 0
    scene.frame_end = frame_end
    scene.frame_set(0)
    path = os.path.join(ART, "Models", filename)
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={'EMPTY', 'MESH'},
        apply_scale_options='FBX_SCALE_ALL', apply_unit_scale=True,
        axis_forward='-Z', axis_up='Y', use_mesh_modifiers=True, mesh_smooth_type='OFF',
        add_leaf_bones=False, bake_anim=True, bake_anim_use_all_bones=False,
        bake_anim_use_nla_strips=False, bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True, bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0, path_mode='AUTO', embed_textures=False)
    root.location = old
    print("EXPORTED", path)


export(drop_root, "BrickDrop.fbx", 44, skip={"Preview_Brick"})
export(crate_root, "Crate.fbx", 100)
export(smoke_root, "Smoke.fbx", 40)
export(dust_root, "Dust.fbx", 50)
scene.frame_start = 0
scene.frame_end = 100
scene.frame_set(0)
print("BUILD DONE")
