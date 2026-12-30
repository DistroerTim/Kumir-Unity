"""Run in Blender 4.x to build the native project and Unity FBX from Forklift.obj."""
import bpy
from pathlib import Path

folder = Path(__file__).resolve().parent
obj_path = folder / 'Forklift.obj'
blend_path = folder / 'Forklift.blend'
fbx_path = folder / 'Forklift.fbx'

# Generate the matching OBJ/MTL from the companion source inside Blender's Python.
exec(compile((folder / 'ForkliftModel.py').read_text(encoding='utf-8'),
             str(folder / 'ForkliftModel.py'), 'exec'), {'__file__': str(folder / 'ForkliftModel.py')})

bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.delete(use_global=False)
bpy.ops.wm.obj_import(filepath=str(obj_path), forward_axis='Y', up_axis='Z')
objects = [o for o in bpy.context.scene.objects if o.type == 'MESH']

# OBJ carries the palette. Build proper Principled materials with matching colors.
palette = {
    'Safety_Orange': (1.0, .39, .015, 1),
    'Graphite': (.105, .12, .15, 1),
    'Tire_Rubber': (.035, .04, .05, 1),
    'Seat_Charcoal': (.075, .085, .10, 1),
    'Hub_Dark': (.16, .18, .21, 1),
}
for name, color in palette.items():
    mat = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    mat.diffuse_color = color
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get('Principled BSDF')
    bsdf.inputs['Base Color'].default_value = color
    bsdf.inputs['Roughness'].default_value = .58 if name == 'Tire_Rubber' else .38
    for obj in objects:
        if any(s.material and s.material.name == name for s in obj.material_slots):
            obj.data.materials.clear()
            obj.data.materials.append(mat)

# Low-profile bevels on box-like parts; two segments at most. Wheels stay crisp.
for obj in objects:
    if obj.name.startswith(('Rubber_Tire', 'Wheel_Hub', 'Hub_Cap', 'Steering_Wheel', 'Amber_Beacon')):
        continue
    bevel = obj.modifiers.new('Small_Edge_Bevel', 'BEVEL')
    bevel.width = .025
    bevel.segments = 2
    bevel.limit_method = 'ANGLE'
    bevel.angle_limit = .35
    bevel.profile = .5
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.modifier_apply(modifier=bevel.name)
    obj.select_set(False)

# Apply Blender's angle-based auto smooth to every part, preserving hard low-poly edges.
for obj in objects:
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.shade_smooth()
    if hasattr(bpy.ops.object, 'shade_auto_smooth'):
        bpy.ops.object.shade_auto_smooth(angle=0.523599)
    elif hasattr(bpy.ops.object, 'shade_smooth_by_angle'):
        bpy.ops.object.shade_smooth_by_angle(angle=0.523599)
    obj.select_set(False)

# Group as one convenient asset collection; no camera, lights, or environment.
collection = bpy.data.collections.new('Forklift_Game_Asset')
bpy.context.scene.collection.children.link(collection)
for obj in objects:
    for col in list(obj.users_collection):
        col.objects.unlink(obj)
    collection.objects.link(obj)
for col in list(bpy.data.collections):
    if col != collection and not col.objects and not col.children:
        bpy.data.collections.remove(col)

bpy.ops.wm.save_as_mainfile(filepath=str(blend_path))
bpy.ops.object.select_all(action='DESELECT')
for obj in objects:
    obj.select_set(True)
bpy.context.view_layer.objects.active = next((o for o in objects if o.name.startswith('Chassis')), objects[0])
bpy.ops.export_scene.fbx(filepath=str(fbx_path), use_selection=True, apply_unit_scale=True,
                         axis_forward='-Z', axis_up='Y', object_types={'MESH'},
                         mesh_smooth_type='FACE', path_mode='AUTO', embed_textures=False)
print('Saved:', blend_path, fbx_path)
