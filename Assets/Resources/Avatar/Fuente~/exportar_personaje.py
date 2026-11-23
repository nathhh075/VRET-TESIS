"""Exporta el personaje vestido para el avatar del visor: la ropa (ROPA.001), las manos (sacadas de Cuerpo.001;
la cabeza no se usa porque la cámara es la cabeza y el resto del cuerpo queda bajo la ropa) y el esqueleto.
Uso: blender --background --disable-autoexec PersonajeRig2.blend --python exportar.py -- <fbx_salida> <png_vista> [triangulos]"""
import bpy, sys, math
from mathutils import Vector

args = sys.argv[sys.argv.index("--") + 1:]
SALIDA, VISTA = args[0], args[1]
OBJETIVO = int(args[2]) if len(args) > 2 else 15000

arm = bpy.data.objects["Armature.001"]
malla = bpy.data.objects["ROPA.001"]
manos = bpy.data.objects["Cuerpo.001"]
for ob in list(bpy.data.objects):
    if ob not in (arm, malla, manos):
        bpy.data.objects.remove(ob, do_unlink=True)
# En el archivo la armadura está oculta: oculta, el exportador la salta y la malla sale sin esqueleto.
def mostrar_colecciones(capa):
    capa.exclude = False
    capa.hide_viewport = False
    for hija in capa.children:
        mostrar_colecciones(hija)
mostrar_colecciones(bpy.context.view_layer.layer_collection)
for ob in (arm, malla, manos):
    ob.hide_viewport = ob.hide_render = False
    ob.hide_set(False)

# Pose de reposo, sin animaciones.
arm.animation_data_clear()
for hueso in arm.pose.bones:
    hueso.location = (0, 0, 0); hueso.rotation_quaternion = (1, 0, 0, 0); hueso.rotation_euler = (0, 0, 0); hueso.scale = (1, 1, 1)
arm.data.pose_position = "REST"
for accion in list(bpy.data.actions):
    bpy.data.actions.remove(accion)

# Colores: el FBX lleva el color base del Principled; también se copia al color de vista.
for ranura in list(malla.material_slots) + list(manos.material_slots):
    mat = ranura.material
    color = None
    if mat and mat.use_nodes:
        for n in mat.node_tree.nodes:
            if n.type == "BSDF_PRINCIPLED":
                color = tuple(n.inputs["Base Color"].default_value)
    if mat and color:
        mat.diffuse_color = color
    print("COLOR", mat.name if mat else None, tuple(round(c, 3) for c in color) if color else None)

# Del cuerpo solo quedan las manos: los vértices cuyo hueso dominante es una mano.
import bmesh
grupos = {g.index: g.name for g in manos.vertex_groups}
bm = bmesh.new(); bm.from_mesh(manos.data)
capa = bm.verts.layers.deform.verify()
fuera = [v for v in bm.verts if not v[capa] or not grupos[max(v[capa].items(), key=lambda x: x[1])[0]].endswith("Hand")]
bmesh.ops.delete(bm, geom=fuera, context="VERTS")
bm.to_mesh(manos.data); bm.free()
manos.name = manos.data.name = "Manos"

def simplificar(ob, objetivo):
    if ob.data.shape_keys:
        ob.shape_key_clear()
    antes = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    mod = ob.modifiers.new("Simplificar", "DECIMATE")
    mod.ratio = min(1.0, objetivo / max(antes, 1))
    mod.use_collapse_triangulate = True
    bpy.context.view_layer.objects.active = ob
    while ob.modifiers[0] != mod:
        bpy.ops.object.modifier_move_up(modifier=mod.name)
    bpy.ops.object.modifier_apply(modifier=mod.name)
    print("TRIANGULOS", ob.name, antes, "->", sum(len(p.vertices) - 2 for p in ob.data.polygons))

simplificar(manos, 3000)

# Simplificar: el decimado va antes del modificador de armadura y conserva los pesos.
if malla.data.shape_keys:
    malla.shape_key_clear()
tris = sum(len(p.vertices) - 2 for p in malla.data.polygons)
dec = malla.modifiers.new("Simplificar", "DECIMATE")
dec.ratio = min(1.0, OBJETIVO / tris)
dec.use_collapse_triangulate = True
bpy.context.view_layer.objects.active = malla
while malla.modifiers[0] != dec:
    bpy.ops.object.modifier_move_up(modifier=dec.name)
bpy.ops.object.modifier_apply(modifier=dec.name)
tris2 = sum(len(p.vertices) - 2 for p in malla.data.polygons)
print("TRIANGULOS", tris, "->", tris2)

# Altura del personaje en el mundo (para escalar en Unity).
malla_eval = malla.evaluated_get(bpy.context.evaluated_depsgraph_get())
zs = [(malla.matrix_world @ v.co).z for v in malla.data.vertices]
print("ALTURA", round(max(zs) - min(zs), 3), "MIN_Z", round(min(zs), 3))

bpy.ops.object.select_all(action="DESELECT")
arm.select_set(True); malla.select_set(True); manos.select_set(True)
bpy.context.view_layer.objects.active = arm
bpy.ops.export_scene.fbx(
    filepath=SALIDA, use_selection=True, object_types={"ARMATURE", "MESH"},
    apply_scale_options="FBX_SCALE_ALL", bake_space_transform=False, add_leaf_bones=False,
    bake_anim=False, use_armature_deform_only=True, mesh_smooth_type="FACE",
    primary_bone_axis="Y", secondary_bone_axis="X", axis_forward="-Z", axis_up="Y")
print("EXPORTADO", SALIDA, "seleccionados:", [o.name for o in bpy.context.selected_objects])

# Vista previa de frente y de lado (Workbench).
escena = bpy.context.scene
escena.render.engine = "BLENDER_WORKBENCH"
if hasattr(escena.render.image_settings, "media_type"): escena.render.image_settings.media_type = "IMAGE"
escena.render.image_settings.file_format = "PNG"
escena.display.shading.color_type = "MATERIAL"
escena.render.resolution_x, escena.render.resolution_y = 1200, 900
bb = [malla.matrix_world @ Vector(c) for c in malla.bound_box]
c = sum(bb, Vector()) / 8
alto = max(p.z for p in bb) - min(p.z for p in bb)
cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
escena.collection.objects.link(cam)
escena.camera = cam
for nombre, direccion in (("frente", Vector((0, -1, 0))), ("lado", Vector((1, 0, 0)))):
    # El personaje mira hacia -Y o +X según el archivo: se renderizan las dos vistas.
    cam.location = c + direccion * alto * 1.6
    cam.rotation_euler = (c - cam.location).to_track_quat("-Z", "Y").to_euler()
    escena.render.filepath = VISTA.replace(".png", "_" + nombre + ".png")
    bpy.ops.render.render(write_still=True)
