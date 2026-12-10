from pathlib import Path
import bpy
from mathutils import Matrix

repository = Path(__file__).resolve().parent.parent
source = repository / 'SourceModels/TrainingStand.blend'
destination = repository / 'Pressure Imitation/Assets/3D models/SensorHousings.fbx'
bpy.ops.wm.open_mainfile(filepath=str(source))
bpy.ops.object.select_all(action='DESELECT')
for number, name in enumerate(('Основа', 'Основа.001'), 2):
    original = bpy.data.objects[name]
    evaluated = original.evaluated_get(bpy.context.evaluated_depsgraph_get())
    mesh = bpy.data.meshes.new_from_object(evaluated, preserve_all_data_layers=True,
                                         depsgraph=bpy.context.evaluated_depsgraph_get())
    mesh.transform(Matrix.Scale(.01, 4))
    mesh.update()
    model = bpy.data.objects.new(f'PD{number}_Housing', mesh)
    bpy.context.collection.objects.link(model)
    model.select_set(True)
bpy.ops.export_scene.fbx(filepath=str(destination), use_selection=True,
    object_types={'MESH'}, axis_forward='-Z', axis_up='Y',
    apply_unit_scale=True, global_scale=1, apply_scale_options='FBX_SCALE_ALL',
    use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False,
    bake_anim=False, path_mode='AUTO')
