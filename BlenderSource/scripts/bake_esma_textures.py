"""
Number Cannon - bake Esma's procedural brick materials to image textures.

    blender --background BlenderSource/NC_Brick_Textures_Esma.blend \
            --python BlenderSource/scripts/bake_esma_textures.py -- Assets/_Project/Art

The three flat planes in the file (Stein, Steinwand, Holzplanken) carry the
node materials. Each one is baked (Cycles, diffuse colour only, no lighting)
into a square PNG so Blender and Unity use exactly the same picture.
"""
import bpy
import os
import sys

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = os.path.join(os.path.abspath(argv[0]) if argv else os.path.abspath("Assets/_Project/Art"), "Textures")
os.makedirs(OUT, exist_ok=True)
SIZE = 1024

sc = bpy.context.scene
sc.render.engine = 'CYCLES'
sc.cycles.device = 'CPU'
sc.cycles.samples = 8
sc.render.bake.use_pass_direct = False
sc.render.bake.use_pass_indirect = False
sc.render.bake.use_pass_color = True
sc.render.bake.margin = 4

jobs = {
    "Stein": "Tex_Stein.png",
    "Steinwand": "Tex_Steinwand.png",
    "Holzplanken": "Tex_Holzplanken.png",
}

for obj_name, filename in jobs.items():
    obj = sc.objects[obj_name]
    me = obj.data
    if not me.uv_layers:
        me.uv_layers.new(name="UVMap")
    mat = obj.material_slots[0].material
    nt = mat.node_tree

    img = bpy.data.images.new("bake_" + obj_name, SIZE, SIZE, alpha=False)
    node = nt.nodes.new("ShaderNodeTexImage")
    node.image = img
    for n in nt.nodes:
        n.select = False
    node.select = True
    nt.nodes.active = node

    for o in sc.objects:
        o.select_set(False)
    obj.hide_viewport = False
    obj.hide_set(False)
    obj.hide_render = False
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj

    bpy.ops.object.bake(type='DIFFUSE')
    path = os.path.join(OUT, filename)
    img.filepath_raw = path
    img.file_format = 'PNG'
    img.save()
    uv = [tuple(round(c, 2) for c in d.uv) for d in me.uv_layers.active.data]
    print("BAKED", path, "material:", mat.name, "uv:", uv)

print("BAKE DONE")
