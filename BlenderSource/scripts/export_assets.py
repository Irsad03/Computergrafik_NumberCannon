"""
Number Cannon - export game assets from NumberCannon_All_Assets.blend.

Run (nothing is saved back into the .blend, it only reads it):

    blender --background BlenderSource/NumberCannon_All_Assets.blend \
            --python BlenderSource/scripts/export_assets.py -- Assets/_Project/Art [steps...]

Steps (default: all):  textures  ball  brick  burst  button  torch  renders

What comes out
    Textures/Tex_Sandstone.png, Tex_DockWood.png, Tex_BasaltEmber.png   (packed images, scene 06)
    Models/Ball.fbx        scene 01 - squash & stretch (Maintain Volume baked into the keys)
    Models/Brick.fbx       scene 04 - wrong-hit wobble + plaque flip
    Models/BrickBurst.fbx  scene 03 - 17 fragments, plaque, shockwave, fact-text anchor
    Models/MenuButton.fbx  scene 08 - stone menu button
    Models/Torch.fbx       scene 07 - torch
    Backgrounds/Background.png        scene 07 without the near frame (the frame is real 3D in Unity)
    Backgrounds/TitleBackground.png   scene 08 without buttons (buttons are real 3D in Unity)

Frame numbers are kept identical to the .blend (scene start is set to 0), so the
Unity importer can cut clips with the same frame numbers you see in Blender.
"""
import bpy
import os
import sys
from mathutils import Matrix

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = os.path.abspath(argv[0]) if argv else os.path.abspath("Assets/_Project/Art")
STEPS = set(argv[1:]) or {"textures", "ball", "brick", "burst", "button", "torch", "renders"}

for sub in ("Textures", "Models", "Backgrounds"):
    os.makedirs(os.path.join(OUT, sub), exist_ok=True)


# --------------------------------------------------------------------------
# helpers
# --------------------------------------------------------------------------
def channelbags(action):
    for layer in action.layers:
        for strip in layer.strips:
            for cb in strip.channelbags:
                yield cb


def remove_fcurves(action, prefix):
    for cb in channelbags(action):
        for fc in list(cb.fcurves):
            if fc.data_path.startswith(prefix):
                cb.fcurves.remove(fc)


def activate(scene):
    bpy.context.window.scene = scene
    return scene.view_layers[0]


def new_empty(scene, name, parent=None, location=(0, 0, 0)):
    e = bpy.data.objects.new(name, None)
    e.empty_display_size = 0.2
    scene.collection.objects.link(e)
    e.parent = parent
    e.location = location
    return e


def give_animation(target, source):
    """Let 'target' play the same action (and slot) that 'source' plays."""
    ad = source.animation_data
    target.animation_data_create()
    target.animation_data.action = ad.action
    try:
        target.animation_data.action_slot = ad.action_slot
    except Exception as ex:  # older builds without slots
        print("slot assign skipped:", ex)


def box_uv(obj, u_size, v_size):
    """Simple box mapping for meshes that were textured with generated coordinates."""
    me = obj.data
    if not me.uv_layers:
        me.uv_layers.new(name="UVMap")
    uv = me.uv_layers.active.data
    for poly in me.polygons:
        n = poly.normal
        ax = max(range(3), key=lambda i: abs(n[i]))
        for li in poly.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            if ax == 1:      # front / back  -> X,Z
                u, v = co.x, co.z
            elif ax == 0:    # sides         -> Y,Z
                u, v = co.y, co.z
            else:            # top / bottom  -> X,Y
                u, v = co.x, co.y
            uv[li].uv = (u / u_size + 0.5, v / v_size + 0.5)


def box_uv_in(obj, reference, u_size, v_size):
    """Box mapping in the space of 'reference', so a brick and its fragments get the SAME picture."""
    me = obj.data
    if not me.uv_layers:
        me.uv_layers.new(name="UVMap")
    uv = me.uv_layers.active.data
    to_ref = reference.matrix_world.inverted() @ obj.matrix_world
    rot = to_ref.to_3x3()
    for poly in me.polygons:
        n = rot @ poly.normal
        ax = max(range(3), key=lambda i: abs(n[i]))
        for li in poly.loop_indices:
            co = to_ref @ me.vertices[me.loops[li].vertex_index].co
            if ax == 1:
                u, v = co.x, co.z
            elif ax == 0:
                u, v = co.y, co.z
            else:
                u, v = co.x, co.y
            uv[li].uv = (u / u_size + 0.5, v / v_size + 0.5)


def export_fbx(scene, objects, filename, frame_end=None, anim=True):
    vl = activate(scene)
    for o in scene.objects:
        try:
            o.select_set(False)
        except RuntimeError:
            pass
    for o in objects:
        o.hide_viewport = False
        o.hide_select = False
        o.hide_set(False)
        o.select_set(True)
    vl.objects.active = objects[0]
    scene.frame_start = 0
    if frame_end is not None:
        scene.frame_end = frame_end
    scene.frame_set(0)
    path = os.path.join(OUT, "Models", filename)
    bpy.ops.export_scene.fbx(
        filepath=path,
        use_selection=True,
        object_types={'EMPTY', 'MESH'},
        apply_scale_options='FBX_SCALE_ALL',
        apply_unit_scale=True,
        axis_forward='-Z',
        axis_up='Y',
        use_mesh_modifiers=True,
        mesh_smooth_type='OFF',
        add_leaf_bones=False,
        bake_anim=anim,
        bake_anim_use_all_bones=False,
        bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0,
        path_mode='AUTO',
        embed_textures=False,
    )
    print("EXPORTED", path, [o.name for o in objects])


S = bpy.data.scenes

# --------------------------------------------------------------------------
# 0. background renders (first: later steps move objects that scenes share)
# --------------------------------------------------------------------------
if "renders" in STEPS:
    def render(scene_name, filename, hide):
        sc = S[scene_name]
        activate(sc)
        hidden = []
        for o in sc.objects:
            if any(o.name.startswith(p) for p in hide):
                o.hide_render = True
                hidden.append(o.name)
        sc.render.resolution_x = 1920
        sc.render.resolution_y = 1080
        sc.render.resolution_percentage = 100
        sc.render.image_settings.file_format = 'PNG'
        sc.render.filepath = os.path.join(OUT, "Backgrounds", filename)
        sc.frame_set(1)
        bpy.ops.render.render(write_still=True, scene=sc.name)
        # scenes 07 and 08 share their objects, so always undo the hiding
        for name in hidden:
            sc.objects[name].hide_render = False
        print("RENDERED", sc.render.filepath, "hidden:", hidden)

    # In-game: only the far skyline. The near towers, the parapet and the
    # torches are rebuilt as real 3D objects around the play field in Unity.
    render("07_Background", "Background.png",
           ["Rahmenturm", "Seitenmauer", "Fackel", "Bruestung"])
    # Title: everything except the buttons, which are 3D objects in Unity so
    # the cannon can really shoot at them.
    render("08_Title", "TitleBackground.png", ["Button_"])

# --------------------------------------------------------------------------
# 1. textures (packed images -> png)
# --------------------------------------------------------------------------
if "textures" in STEPS:
    names = {
        "Sandstone-Brick-texture.png": "Tex_Sandstone.png",
        "Dockwood-Brick-texture.png": "Tex_DockWood.png",
        "Basalt-brick-texture.png": "Tex_BasaltEmber.png",
    }
    for src, dst in names.items():
        img = bpy.data.images[src]
        path = os.path.join(OUT, "Textures", dst)
        img.save(filepath=path)
        print("TEXTURE", path, list(img.size))

# --------------------------------------------------------------------------
# 2. ball: squash & stretch only (the flight path is done by Unity physics)
#    Ball_Squash (animated scale, Maintain Volume) > Ball_Unrotate > Ball
# --------------------------------------------------------------------------
if "ball" in STEPS:
    sc = S["01_Ball_SquashStretch"]
    activate(sc)
    ball = sc.objects["Ball"]
    act = ball.animation_data.action
    remove_fcurves(act, "location")

    squash = new_empty(sc, "Ball_Squash")
    unrot = new_empty(sc, "Ball_Unrotate", parent=squash)
    give_animation(squash, ball)

    src = ball.constraints[0]
    con = squash.constraints.new('MAINTAIN_VOLUME')
    con.free_axis = src.free_axis
    con.mode = src.mode
    con.volume = src.volume
    con.owner_space = src.owner_space

    ball.animation_data_clear()
    for c in list(ball.constraints):
        ball.constraints.remove(c)
    # The origin of the ball mesh is the point that touches the wall, so the
    # squash happens against the wall. Keep that: Ball_Squash sits on the
    # contact point, Ball_Unrotate sits in the middle of the ball.
    from mathutils import Vector
    centre = sum((Vector(c) for c in ball.bound_box), Vector()) / 8.0
    unrot.location = centre
    ball.parent = unrot
    ball.matrix_parent_inverse = Matrix.Identity(4)
    ball.location = -centre
    ball.rotation_euler = (0, 0, 0)
    ball.scale = (1, 1, 1)
    print("BALL centre relative to contact point:", [round(v, 3) for v in centre])

    export_fbx(sc, [squash, unrot, ball], "Ball.fbx", frame_end=60)

# --------------------------------------------------------------------------
# 3. brick: wrong-hit reaction (wobble + plaque flip), scene 04
# --------------------------------------------------------------------------
if "brick" in STEPS:
    sc = S["04_Brick_B_HitReaction"]
    activate(sc)
    root = sc.objects["B_Brick_Root"]
    brick = sc.objects["B_Brick"]
    plaque = sc.objects["B_Plaque"]
    # The Blender material maps the texture with generated coordinates. A game
    # engine needs real UVs: the front face shows the whole 2:1 texture.
    sc.frame_set(1)
    bpy.context.view_layer.update()
    box_uv_in(brick, root, 2.0, 1.0)
    export_fbx(sc, [root, brick, plaque], "Brick.fbx", frame_end=75)

# --------------------------------------------------------------------------
# 4. burst: correct-hit destruction, scene 03
# --------------------------------------------------------------------------
if "burst" in STEPS:
    sc = S["03_Brick_A_Destruction"]
    activate(sc)
    top = new_empty(sc, "Burst_Root")

    brick_root = sc.objects["A_Brick_Root"]
    brick_root.parent = top
    shock = sc.objects["A_Shockwave"]
    shock.parent = top

    fact_src = sc.objects["A_Fact_Text"]
    fact = new_empty(sc, "Fact_Anchor", parent=top, location=fact_src.location)
    give_animation(fact, fact_src)

    objs = [top, brick_root, shock, fact, sc.objects["A_Plaque"]]
    fragments = sorted([o for o in sc.objects if o.name.startswith("A_Fragment_")], key=lambda o: o.name)
    objs += fragments

    # Same UVs as the intact brick, so the picture does not jump when it breaks.
    sc.frame_set(1)
    bpy.context.view_layer.update()
    for f in fragments:
        box_uv_in(f, brick_root, 2.0, 1.0)
    export_fbx(sc, objs, "BrickBurst.fbx", frame_end=75)

# --------------------------------------------------------------------------
# 5. menu button, scene 08
# --------------------------------------------------------------------------
if "button" in STEPS:
    sc = S["08_Title"]
    vl = activate(sc)
    src = sc.objects["Button_Settings"]
    deps = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(src.evaluated_get(deps))   # bevel applied
    btn = bpy.data.objects.new("MenuButton", me)
    sc.collection.objects.link(btn)
    for slot in src.material_slots:
        if len(btn.data.materials) < len(src.material_slots):
            btn.data.materials.append(slot.material)
    # One copy of the 2:1 sandstone picture across the whole 4.4 wide button
    # (2.2 made it repeat twice, which looked like separate stone blocks).
    box_uv(btn, 4.4, 2.2)
    export_fbx(sc, [btn], "MenuButton.fbx", anim=False)

# --------------------------------------------------------------------------
# 6. torch, scene 07
# --------------------------------------------------------------------------
if "torch" in STEPS:
    sc = S["07_Background"]
    activate(sc)
    stick = sc.objects["Fackel_L_Stiel"]
    flame = sc.objects["Fackel_L_Flamme"]
    top = new_empty(sc, "Torch")
    base = stick.location.copy()
    for o in (stick, flame):
        o.parent = top
        o.matrix_parent_inverse = Matrix.Identity(4)
        o.location = o.location - base
    export_fbx(sc, [top, stick, flame], "Torch.fbx", anim=False)

print("EXPORT DONE")
