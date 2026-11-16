"""
Number Cannon - builds the cannon and the power-up crate from scratch.

    blender --background --python BlenderSource/scripts/build_cannon.py -- <project folder>

Writes
    BlenderSource/NumberCannon_Cannon.blend          (open this one in Blender)
    BlenderSource/renders/Cannon_Preview.png         (beauty shot)
    BlenderSource/renders/Cannon_GameView.png        (flat front view, as seen in the game)
    Assets/_Project/Art/Models/Cannon.fbx            (with the Fire and Catch animation)
    Assets/_Project/Art/Models/Crate.fbx

Everything is modelled at game scale: 1 Blender unit = 1 Unity unit, the
carriage is 2.2 wide, the origin is the middle of the carriage.

Hierarchy (the names are used by the Unity scripts, do not rename):

    Cannon_Root
      Carriage            wooden gun carriage with iron straps   (animated: kick)
        Wheel_FL/FR/BL/BR four wheels, turn around Y
      Barrel_Pivot        rotate this around Y to aim
        Barrel            iron barrel                             (animated: recoil)
          Barrel_Rings    glowing ember rings (heat up with the streak)
        Muzzle            empty at the muzzle, the ball sits here

Timeline (30 fps):  Fire = frames 0-24,  Catch = frames 30-48
"""
import bpy
import bmesh
import os
import sys
from math import radians, pi, sin, cos
from mathutils import Matrix, Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
PROJECT = os.path.abspath(argv[0]) if argv else os.getcwd()
SRC = os.path.join(PROJECT, "BlenderSource")
ART = os.path.join(PROJECT, "Assets", "_Project", "Art")
os.makedirs(os.path.join(SRC, "renders"), exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.name = "Cannon"
scene.render.fps = 30
scene.frame_start = 0
scene.frame_end = 48


# --------------------------------------------------------------------------
# materials
# --------------------------------------------------------------------------
def principled(name, base, metallic=0.0, rough=0.5, emission=None, strength=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*base, 1.0)
    b.inputs["Metallic"].default_value = metallic
    b.inputs["Roughness"].default_value = rough
    if emission:
        b.inputs["Emission Color"].default_value = (*emission, 1.0)
        b.inputs["Emission Strength"].default_value = strength
    return m


M_IRON = principled("M_CannonIron", (0.07, 0.085, 0.125), metallic=0.75, rough=0.34)
M_BAND = principled("M_CannonBand", (0.02, 0.022, 0.03), metallic=0.6, rough=0.5)
M_BRASS = principled("M_CannonBrass", (0.78, 0.50, 0.16), metallic=0.9, rough=0.28)
M_BORE = principled("M_CannonBore", (0.004, 0.004, 0.006), rough=0.9)
M_EMBER = principled("M_EmberRing", (1.0, 0.30, 0.04), rough=0.4,
                     emission=(1.0, 0.25, 0.02), strength=4.0)
M_GLOW = principled("M_CrateGlow", (1.0, 0.55, 0.12), rough=0.4,
                    emission=(1.0, 0.45, 0.08), strength=3.0)

M_WOOD = principled("M_CannonWood", (0.45, 0.27, 0.13), rough=0.75)
wood_png = os.path.join(ART, "Textures", "Tex_DockWood.png")
if os.path.exists(wood_png):
    img = bpy.data.images.load(wood_png)
    img.pack()
    nt = M_WOOD.node_tree
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = img
    nt.links.new(tex.outputs["Color"], nt.nodes["Principled BSDF"].inputs["Base Color"])

MATS = [M_IRON, M_WOOD, M_BAND, M_BRASS, M_BORE, M_EMBER, M_GLOW]
IRON, WOOD, BAND, BRASS, BORE, EMBER, GLOW = range(7)


# --------------------------------------------------------------------------
# small modelling toolbox (everything is added into one bmesh per object)
# --------------------------------------------------------------------------
def add_box(bm, size, loc, mat, bevel=0.015, rot=None):
    old_faces = set(bm.faces)
    old_verts = set(bm.verts)
    r = bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=Vector(size), verts=r["verts"])
    if bevel > 0:
        edges = list({e for v in r["verts"] for e in v.link_edges})
        bmesh.ops.bevel(bm, geom=edges, offset=bevel, segments=2, profile=0.5, affect='EDGES')
    # everything that did not exist before belongs to this box
    verts = [v for v in bm.verts if v not in old_verts]
    faces = [f for f in bm.faces if f not in old_faces]
    if rot is not None:
        bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=rot, verts=verts)
    bmesh.ops.translate(bm, vec=Vector(loc), verts=verts)
    for f in faces:
        f.material_index = mat
        f.smooth = False
    return verts


def add_lathe(bm, profile, mat, segments=40, matrix=None, mats=None):
    """Revolve a list of (radius, height) points around Z. mats: optional material per segment."""
    rings = []
    for (r, h) in profile:
        if r <= 1e-6:
            rings.append([bm.verts.new((0, 0, h))])
        else:
            rings.append([bm.verts.new((r * cos(2 * pi * i / segments), r * sin(2 * pi * i / segments), h))
                          for i in range(segments)])
    new_faces = []
    for k in range(len(rings) - 1):
        a, b = rings[k], rings[k + 1]
        m = mats[k] if mats else mat
        for i in range(segments):
            j = (i + 1) % segments
            if len(a) == 1 and len(b) == 1:
                continue
            if len(a) == 1:
                f = bm.faces.new((a[0], b[j], b[i]))
            elif len(b) == 1:
                f = bm.faces.new((a[i], a[j], b[0]))
            else:
                f = bm.faces.new((a[i], a[j], b[j], b[i]))
            f.material_index = m
            f.smooth = True
            new_faces.append(f)
    verts = [v for ring in rings for v in ring]
    if matrix is not None:
        bmesh.ops.transform(bm, matrix=matrix, verts=verts)
    return verts


def add_cylinder(bm, radius, depth, loc, mat, axis='Y', segments=28, bevel=0.0, cap_mat=None):
    b = min(bevel, radius * 0.5, depth * 0.25)
    h = depth / 2
    profile = [(0, -h), (radius - b, -h), (radius, -h + b), (radius, h - b), (radius - b, h), (0, h)]
    if b <= 0:
        profile = [(0, -h), (radius, -h), (radius, h), (0, h)]
    mats = None
    if cap_mat is not None:
        mats = [cap_mat] + [mat] * (len(profile) - 3) + [cap_mat]
    m = Matrix.Identity(4)
    if axis == 'Y':
        m = Matrix.Rotation(radians(-90), 4, 'X')
    elif axis == 'X':
        m = Matrix.Rotation(radians(90), 4, 'Y')
    m = Matrix.Translation(Vector(loc)) @ m
    return add_lathe(bm, profile, mat, segments=segments, matrix=m, mats=mats)


def add_ring(bm, radius, tube, half_width, height, mat, segments=40, matrix=None):
    """A flat reinforcing band around Z at 'height' (rounded rectangle cross-section)."""
    r0 = radius - tube * 0.2
    r1 = radius + tube
    w = half_width
    c = min(tube, w) * 0.45
    profile = [(r0, height - w), (r1 - c, height - w), (r1, height - w + c),
               (r1, height + w - c), (r1 - c, height + w), (r0, height + w)]
    return add_lathe(bm, profile, mat, segments=segments, matrix=matrix)


def finish(name, bm, parent=None, loc=(0, 0, 0), uv_size=None, sharp=38):
    me = bpy.data.meshes.new(name)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    for m in MATS:
        me.materials.append(m)
    try:
        me.set_sharp_from_angle(angle=radians(sharp))
    except Exception as ex:
        print("set_sharp_from_angle skipped:", ex)
    ob = bpy.data.objects.new(name, me)
    scene.collection.objects.link(ob)
    ob.parent = parent
    ob.location = loc
    if uv_size:
        box_uv(ob, *uv_size)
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
            if ax == 1:
                u, v = co.x, co.z
            elif ax == 0:
                u, v = co.y, co.z
            else:
                u, v = co.x, co.y
            uv[li].uv = (u / u_size + 0.5, v / v_size + 0.5)


def empty(name, parent=None, loc=(0, 0, 0), size=0.15):
    e = bpy.data.objects.new(name, None)
    e.empty_display_size = size
    scene.collection.objects.link(e)
    e.parent = parent
    e.location = loc
    return e


# --------------------------------------------------------------------------
# cannon
# --------------------------------------------------------------------------
PIVOT_Z = 0.44          # height of the trunnion above the carriage centre
BARREL_LEN = 1.02       # pivot -> muzzle
WHEEL_R = 0.30
WHEEL_X = 0.74
WHEEL_Z = -0.20
WHEEL_Y = 0.43

root = empty("Cannon_Root", size=0.4)

# ---- carriage -------------------------------------------------------------
bm = bmesh.new()
# bed: two stacked beams, a classic stepped truck carriage seen from the side
add_box(bm, (2.06, 0.62, 0.20), (0, 0, -0.14), WOOD, bevel=0.025)
add_box(bm, (1.56, 0.58, 0.14), (0, 0, 0.03), WOOD, bevel=0.02)
# cheeks (front and back) that carry the trunnion: three steps each
for y in (-0.31, 0.31):
    add_box(bm, (1.20, 0.09, 0.20), (0, y, 0.18), WOOD, bevel=0.018)
    add_box(bm, (0.80, 0.09, 0.18), (0, y, 0.35), WOOD, bevel=0.018)
    add_box(bm, (0.44, 0.09, 0.14), (0, y, 0.49), WOOD, bevel=0.018)
    # iron cap square holding the trunnion + brass boss
    add_box(bm, (0.30, 0.035, 0.24), (0, y * 1.16, PIVOT_Z), BAND, bevel=0.012)
    add_cylinder(bm, 0.085, 0.05, (0, y * 1.27, PIVOT_Z), BRASS, axis='Y', bevel=0.012)
# iron straps around the bed
for x in (-0.86, -0.36, 0.36, 0.86):
    add_box(bm, (0.075, 0.66, 0.23), (x, 0, -0.14), BAND, bevel=0.008)
# rivets on the straps, front and back
for x in (-0.86, -0.36, 0.36, 0.86):
    for z in (-0.20, -0.08):
        for y in (-0.335, 0.335):
            add_cylinder(bm, 0.022, 0.03, (x, y, z), BRASS, axis='Y', segments=10, bevel=0.008)
# axle beams
for x in (-WHEEL_X, WHEEL_X):
    add_box(bm, (0.16, 0.80, 0.12), (x, 0, WHEEL_Z), BAND, bevel=0.015)
# tow ring at both ends
for x in (-1.05, 1.05):
    add_cylinder(bm, 0.05, 0.06, (x, 0, -0.12), BAND, axis='X', segments=14, bevel=0.01)
carriage = finish("Carriage", bm, parent=root, uv_size=(2.0, 1.0))


# ---- wheels ---------------------------------------------------------------
def make_wheel(name, x, y):
    bm = bmesh.new()
    rot_y = Matrix.Rotation(radians(-90), 4, 'X')     # lathe axis Z -> Y
    # iron tyre
    add_ring(bm, WHEEL_R - 0.045, 0.045, 0.055, 0.0, BAND, segments=36, matrix=rot_y)
    # wooden felloe (rim)
    add_ring(bm, WHEEL_R - 0.115, 0.075, 0.045, 0.0, WOOD, segments=36, matrix=rot_y)
    # spokes
    for i in range(8):
        a = i * pi / 4
        m = Matrix.Rotation(a, 4, 'Y')
        add_box(bm, (0.045, 0.05, WHEEL_R - 0.10), (0, 0, 0), WOOD, bevel=0.008,
                rot=m @ Matrix.Translation((0, 0, (WHEEL_R - 0.10) / 2 + 0.02)))
    # hub + brass cap
    add_cylinder(bm, 0.085, 0.13, (0, 0, 0), BAND, axis='Y', segments=20, bevel=0.015)
    add_cylinder(bm, 0.045, 0.17, (0, 0, 0), BRASS, axis='Y', segments=16, bevel=0.012)
    return finish(name, bm, parent=carriage, loc=(x, y, WHEEL_Z), uv_size=(0.6, 0.6))


wheels = [
    make_wheel("Wheel_FL", -WHEEL_X, -WHEEL_Y),
    make_wheel("Wheel_FR", WHEEL_X, -WHEEL_Y),
    make_wheel("Wheel_BL", -WHEEL_X, WHEEL_Y),
    make_wheel("Wheel_BR", WHEEL_X, WHEEL_Y),
]

# ---- barrel ---------------------------------------------------------------
pivot = empty("Barrel_Pivot", parent=root, loc=(0, 0, PIVOT_Z), size=0.25)

L = BARREL_LEN
profile = [
    (0.000, -0.455),            # cascabel knob
    (0.060, -0.450),
    (0.098, -0.415),
    (0.100, -0.375),
    (0.062, -0.335),            # neck
    (0.070, -0.305),
    (0.200, -0.290),            # breech face
    (0.305, -0.240),
    (0.335, -0.170),
    (0.340, -0.060),            # first reinforce
    (0.332, 0.060),
    (0.318, 0.100),
    (0.300, 0.300),             # chase, slight taper
    (0.272, L - 0.26),
    (0.262, L - 0.20),          # muzzle neck
    (0.272, L - 0.15),
    (0.318, L - 0.085),         # muzzle swell
    (0.338, L - 0.045),
    (0.334, L - 0.012),
    (0.312, L),                 # lip
    (0.262, L),                 # bore edge
    (0.250, L - 0.03),
    (0.245, L - 0.34),
    (0.000, L - 0.34),          # bottom of the bore
]
seg_mats = [IRON] * (len(profile) - 1)
seg_mats[-1] = BORE
seg_mats[-2] = BORE
seg_mats[-3] = BORE

bm = bmesh.new()
add_lathe(bm, profile, IRON, segments=48, mats=seg_mats)
# trunnions (the axle the barrel swings on)
add_cylinder(bm, 0.075, 0.74, (0, 0, 0), IRON, axis='Y', segments=24, bevel=0.015)
# moulding rings in plain iron (astragals)
for h in (-0.20, 0.085, L - 0.235):
    add_ring(bm, 0.30 if h > 0.5 else 0.335, 0.02, 0.018, h, IRON, segments=48)
# touch hole + brass vent patch on the front side
add_cylinder(bm, 0.035, 0.03, (0, -0.335, -0.12), BRASS, axis='Y', segments=14, bevel=0.008)
barrel = finish("Barrel", bm, parent=pivot)

# glowing ember rings (their emission is driven by the streak in Unity)
bm = bmesh.new()
add_ring(bm, 0.338, 0.03, 0.035, -0.02, EMBER, segments=48)
add_ring(bm, 0.300, 0.03, 0.032, 0.30, EMBER, segments=48)
add_ring(bm, 0.276, 0.03, 0.030, L - 0.30, EMBER, segments=48)
rings = finish("Barrel_Rings", bm, parent=barrel)

muzzle = empty("Muzzle", parent=pivot, loc=(0, 0, L), size=0.12)


# --------------------------------------------------------------------------
# animation: Fire (0-24) and Catch (30-48)
# --------------------------------------------------------------------------
def key(obj, frame, loc=None, scale=None):
    if loc is not None:
        obj.location = loc
        obj.keyframe_insert("location", frame=frame)
    if scale is not None:
        obj.scale = scale
        obj.keyframe_insert("scale", frame=frame)


# Fire: the barrel swells, slams back, overshoots forward and settles.
key(barrel, 0, loc=(0, 0, 0), scale=(1, 1, 1))
key(barrel, 1, loc=(0, 0, -0.03), scale=(1.14, 1.14, 0.86))
key(barrel, 3, loc=(0, 0, -0.22), scale=(0.95, 0.95, 1.07))
key(barrel, 7, loc=(0, 0, -0.12), scale=(1.03, 1.03, 0.97))
key(barrel, 12, loc=(0, 0, 0.035), scale=(0.99, 0.99, 1.02))
key(barrel, 17, loc=(0, 0, -0.008), scale=(1, 1, 1))
key(barrel, 22, loc=(0, 0, 0), scale=(1, 1, 1))
key(barrel, 24, loc=(0, 0, 0), scale=(1, 1, 1))
# the carriage is pushed into the ground and springs back
key(carriage, 0, loc=(0, 0, 0), scale=(1, 1, 1))
key(carriage, 2, loc=(0, 0, -0.045), scale=(1.04, 1, 0.88))
key(carriage, 6, loc=(0, 0, 0.03), scale=(0.98, 1, 1.05))
key(carriage, 11, loc=(0, 0, -0.008), scale=(1.005, 1, 0.985))
key(carriage, 16, loc=(0, 0, 0), scale=(1, 1, 1))
key(carriage, 24, loc=(0, 0, 0), scale=(1, 1, 1))

# Catch: the ball drops into the muzzle, the whole gun gives a little.
key(barrel, 30, loc=(0, 0, 0), scale=(1, 1, 1))
key(barrel, 32, loc=(0, 0, -0.07), scale=(1.09, 1.09, 0.90))
key(barrel, 36, loc=(0, 0, 0.02), scale=(0.97, 0.97, 1.04))
key(barrel, 41, loc=(0, 0, -0.005), scale=(1.01, 1.01, 0.99))
key(barrel, 46, loc=(0, 0, 0), scale=(1, 1, 1))
key(barrel, 48, loc=(0, 0, 0), scale=(1, 1, 1))
key(carriage, 30, loc=(0, 0, 0), scale=(1, 1, 1))
key(carriage, 33, loc=(0, 0, -0.03), scale=(1.03, 1, 0.92))
key(carriage, 37, loc=(0, 0, 0.012), scale=(0.99, 1, 1.03))
key(carriage, 42, loc=(0, 0, 0), scale=(1, 1, 1))
key(carriage, 48, loc=(0, 0, 0), scale=(1, 1, 1))

for name, f in (("Fire", 0), ("Fire_End", 24), ("Catch", 30), ("Catch_End", 48)):
    scene.timeline_markers.new(name, frame=f)
scene.frame_set(0)

# --------------------------------------------------------------------------
# power-up crate (0.5 units), separate collection so it can be hidden
# --------------------------------------------------------------------------
bm = bmesh.new()
s = 0.50
add_box(bm, (s - 0.05, s - 0.05, s - 0.05), (0, 0, 0), WOOD, bevel=0.01)
t = 0.07
h = s / 2 - t / 2
for a in (-h, h):
    for b in (-h, h):
        add_box(bm, (s, t, t), (0, a, b), WOOD, bevel=0.012)      # along X
        add_box(bm, (t, s, t), (a, 0, b), WOOD, bevel=0.012)      # along Y
        add_box(bm, (t, t, s), (a, b, 0), WOOD, bevel=0.012)      # along Z
# iron corner caps
c = 0.11
for x in (-1, 1):
    for y in (-1, 1):
        for z in (-1, 1):
            add_box(bm, (c, c, c), (x * (s / 2 - c / 2 + 0.006), y * (s / 2 - c / 2 + 0.006),
                                    z * (s / 2 - c / 2 + 0.006)), BAND, bevel=0.012)
# glowing emblem plate on the front and the back
for y in (-1, 1):
    add_cylinder(bm, 0.125, 0.02, (0, y * (s / 2 - 0.02), 0), GLOW, axis='Y', segments=28, bevel=0.006)
crate = finish("Crate", bm, loc=(2.6, 0, -0.25), uv_size=(1.0, 0.5))

# --------------------------------------------------------------------------
# little studio so the file looks good when it is opened
# --------------------------------------------------------------------------
world = bpy.data.worlds.new("World_Night")
world.use_nodes = True
world.node_tree.nodes["Background"].inputs[0].default_value = (0.012, 0.014, 0.035, 1)
world.node_tree.nodes["Background"].inputs[1].default_value = 1.0
scene.world = world

bm = bmesh.new()
add_box(bm, (14, 9, 0.2), (0, 2.0, -0.60), BAND, bevel=0)
floor = finish("Studio_Floor", bm)
M_FLOOR = principled("M_StudioFloor", (0.05, 0.045, 0.085), rough=0.8)
floor.data.materials.clear()
floor.data.materials.append(M_FLOOR)


def light(name, kind, loc, energy, color, size=3.0, target=(0, 0, 0.4)):
    d = bpy.data.lights.new(name, kind)
    d.energy = energy
    d.color = color
    if kind == 'AREA':
        d.size = size
    o = bpy.data.objects.new(name, d)
    scene.collection.objects.link(o)
    o.location = loc
    direction = Vector(target) - Vector(loc)
    o.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()
    return o


light("Key", 'AREA', (-3.5, -5.0, 4.5), 900, (1.0, 0.86, 0.70))
light("Rim", 'AREA', (4.0, 3.0, 3.0), 700, (0.25, 0.40, 1.0))
light("Fill", 'AREA', (3.0, -6.0, 0.5), 220, (0.55, 0.65, 1.0))


def camera(name, loc, target, lens=50, ortho=None):
    d = bpy.data.cameras.new(name)
    d.lens = lens
    if ortho:
        d.type = 'ORTHO'
        d.ortho_scale = ortho
    o = bpy.data.objects.new(name, d)
    scene.collection.objects.link(o)
    o.location = loc
    direction = Vector(target) - Vector(loc)
    o.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()
    return o


cam_beauty = camera("Cam_Beauty", (-3.4, -6.2, 2.3), (0.55, 0, 0.42), lens=60)
cam_game = camera("Cam_GameView", (0.9, -10, 0.45), (0.9, 0, 0.45), ortho=6.0)

try:
    scene.render.engine = 'BLENDER_EEVEE'
except TypeError:
    scene.render.engine = 'BLENDER_EEVEE_NEXT'
scene.render.resolution_x = 1280
scene.render.resolution_y = 720
scene.render.image_settings.file_format = 'PNG'

# save the .blend first (pose: aimed a bit to the right so it reads as a cannon)
blend_path = os.path.join(SRC, "NumberCannon_Cannon.blend")
scene.camera = cam_beauty
bpy.ops.wm.save_as_mainfile(filepath=blend_path)
print("SAVED", blend_path)

# --------------------------------------------------------------------------
# previews
# --------------------------------------------------------------------------
pivot.rotation_euler = (0, radians(32), 0)
scene.frame_set(0)
scene.camera = cam_beauty
scene.render.filepath = os.path.join(SRC, "renders", "Cannon_Preview.png")
bpy.ops.render.render(write_still=True)
print("RENDERED", scene.render.filepath)

scene.camera = cam_game
scene.render.filepath = os.path.join(SRC, "renders", "Cannon_GameView.png")
bpy.ops.render.render(write_still=True)
print("RENDERED", scene.render.filepath)
pivot.rotation_euler = (0, 0, 0)

# --------------------------------------------------------------------------
# FBX export
# --------------------------------------------------------------------------
def export(objects, filename, anim):
    for o in scene.objects:
        o.select_set(False)
    for o in objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    scene.frame_set(0)
    path = os.path.join(ART, "Models", filename)
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={'EMPTY', 'MESH'},
        apply_scale_options='FBX_SCALE_ALL', apply_unit_scale=True,
        axis_forward='-Z', axis_up='Y', use_mesh_modifiers=True, mesh_smooth_type='OFF',
        add_leaf_bones=False, bake_anim=anim, bake_anim_use_all_bones=False,
        bake_anim_use_nla_strips=False, bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True, bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0, path_mode='AUTO', embed_textures=False)
    print("EXPORTED", path)


export([root, carriage, pivot, barrel, rings, muzzle] + wheels, "Cannon.fbx", True)

crate_loc = crate.location.copy()
crate.location = (0, 0, 0)
export([crate], "Crate.fbx", False)
crate.location = crate_loc

tris = sum(len(p.vertices) - 2 for o in [carriage, barrel, rings] + wheels for p in o.data.polygons)
print("CANNON TRIS", tris)
print("BUILD DONE")
