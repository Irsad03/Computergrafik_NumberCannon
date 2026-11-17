"""
Number Cannon - render the background as separate DEPTH LAYERS.

Run (nothing is saved back into the .blend, it only reads it):

    blender --background BlenderSource/NumberCannon_All_Assets.blend \
            --python BlenderSource/scripts/render_layers.py -- Assets/_Project/Art/Backgrounds

Every layer is rendered from the same Blender camera as the old single
background picture. Stacked on top of each other they give exactly that
picture again. In Unity each layer hangs at its own distance from the
camera, so when the camera moves a little the layers slide against each
other (parallax) and the background gets real depth.

What comes out (all 1920 x 1080):
    Layer_Sky.png         sky and moon (opaque, the very back)
    Layer_Far.png         the far row of towers and roofs        (transparent)
    Layer_Near.png        the near row of towers, the town wall
                          with its lit windows, and the ground   (transparent)
    Layer_TitleFrame.png  title only: the two big frame towers,
                          the side walls, the parapet, torches   (transparent)
    Layer_TitleLogo.png   title only: the golden NUMBER CANNON   (transparent)

All lights stay switched on for every layer, so each layer is lit exactly
like in the full picture.
"""
import bpy
import os
import sys

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = os.path.abspath(argv[0]) if argv else os.path.abspath("Assets/_Project/Art/Backgrounds")
os.makedirs(OUT, exist_ok=True)

S = bpy.data.scenes


def starts(name, prefixes):
    return any(name == p or name.startswith(p) for p in prefixes)


def render_layer(scene_name, filename, keep, transparent):
    sc = S[scene_name]
    if bpy.context.window is not None:
        bpy.context.window.scene = sc

    changed = []
    for o in sc.objects:
        if o.type == 'LIGHT' or o.type == 'CAMERA':
            continue
        show = starts(o.name, keep)
        if o.hide_render == show:          # hide_render must be "not show"
            changed.append((o, o.hide_render))
            o.hide_render = not show

    sc.render.film_transparent = transparent
    sc.render.resolution_x = 1920
    sc.render.resolution_y = 1080
    sc.render.resolution_percentage = 100
    sc.render.image_settings.file_format = 'PNG'
    sc.render.image_settings.color_mode = 'RGBA' if transparent else 'RGB'
    sc.render.filepath = os.path.join(OUT, filename)
    sc.frame_set(1)
    bpy.ops.render.render(write_still=True, scene=sc.name)

    # put everything back (scenes 07 and 08 share their objects)
    for o, value in changed:
        o.hide_render = value
    sc.render.film_transparent = False

    shown = sorted(o.name for o in sc.objects if o.type == 'MESH' and starts(o.name, keep))
    print("LAYER", filename, "objects:", len(shown), shown)


SKY = ["Sky", "Mond"]
FAR = ["Turm_Hinten", "Dach_Hinten"]
NEAR = ["Turm_Vorne", "Dach_Vorne", "Fenster_", "Mauer", "Zinnen", "Boden"]
FRAME = ["Rahmenturm", "Seitenmauer", "Bruestung", "Fackel"]
LOGO = ["Titel_"]

render_layer("07_Background", "Layer_Sky.png", SKY, transparent=False)
render_layer("07_Background", "Layer_Far.png", FAR, transparent=True)
render_layer("07_Background", "Layer_Near.png", NEAR, transparent=True)
render_layer("08_Title", "Layer_TitleFrame.png", FRAME, transparent=True)
render_layer("08_Title", "Layer_TitleLogo.png", LOGO, transparent=True)

print("LAYERS DONE ->", OUT)
