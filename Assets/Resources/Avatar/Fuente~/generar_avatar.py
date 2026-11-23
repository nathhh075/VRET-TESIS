"""Avatar del paciente: cuerpo humano de pocos polígonos (unos 5.000 triángulos) con ropa (camisa de manga larga,
pantalón, cinturón, zapatos) y manos en postura de agarre (sostienen el mando), con el esqueleto y los nombres de
huesos de Mixamo que usa AvatarPaciente.cs. Cada pieza se arma con anillos (secciones superelípticas) y sus pesos
se calculan a lo largo de la pieza, así que no depende del pesado automático de Blender.
Uso: blender --background --python generar_avatar.py -- <fbx_salida> <png_vista>
Ejes de Blender: Z arriba, el personaje mira hacia -Y, su izquierda es +X. Medidas en metros (1,72 m de alto)."""
import bpy, bmesh, sys, math
from mathutils import Vector

args = sys.argv[sys.argv.index("--") + 1:]
SALIDA, VISTA = args[0], args[1]

for ob in list(bpy.data.objects):
    bpy.data.objects.remove(ob, do_unlink=True)

# ---------------------------------------------------------------- materiales (colores sRGB; Unity los lee del FBX)
COLORES = {
    "Piel": (0.80, 0.60, 0.48), "Camisa": (0.33, 0.45, 0.58), "Pantalon": (0.20, 0.24, 0.32),
    "Cinturon": (0.24, 0.17, 0.12), "Zapato": (0.22, 0.22, 0.23), "Suela": (0.86, 0.85, 0.82), "Cabello": (0.16, 0.11, 0.08),
}
NOMBRES = list(COLORES)
def material(nombre):
    m = bpy.data.materials.new(nombre)
    c = COLORES[nombre] + (1.0,)
    m.diffuse_color = c
    m.use_nodes = True
    for n in m.node_tree.nodes:
        if n.type == "BSDF_PRINCIPLED":
            n.inputs["Base Color"].default_value = c
            n.inputs["Roughness"].default_value = 0.8
    return m
MAT = {n: i for i, n in enumerate(NOMBRES)}

# ---------------------------------------------------------------- esqueleto (Mixamo, sin prefijo)
HUESOS = [  # nombre, padre, cabeza, cola (lado izquierdo; el derecho se refleja)
    ("Hips", None, (0, 0, 0.97), (0, 0, 1.06)),
    ("Spine", "Hips", (0, 0, 1.06), (0, 0, 1.17)),
    ("Spine1", "Spine", (0, 0, 1.17), (0, 0, 1.29)),
    ("Spine2", "Spine1", (0, 0, 1.29), (0, 0, 1.44)),
    ("Neck", "Spine2", (0, 0, 1.44), (0, 0, 1.55)),
    ("Head", "Neck", (0, 0, 1.55), (0, 0, 1.745)),
    ("LeftShoulder", "Spine2", (0.03, 0, 1.40), (0.18, 0, 1.40)),
    ("LeftArm", "LeftShoulder", (0.18, 0, 1.40), (0.455, 0, 1.40)),
    ("LeftForeArm", "LeftArm", (0.455, 0, 1.40), (0.70, 0, 1.40)),
    ("LeftHand", "LeftForeArm", (0.70, 0, 1.40), (0.79, 0, 1.40)),
    ("LeftUpLeg", "Hips", (0.09, 0, 0.93), (0.10, 0, 0.50)),
    ("LeftLeg", "LeftUpLeg", (0.10, 0, 0.50), (0.10, 0, 0.085)),
    ("LeftFoot", "LeftLeg", (0.10, 0, 0.085), (0.10, -0.12, 0.025)),
    ("LeftToeBase", "LeftFoot", (0.10, -0.12, 0.025), (0.10, -0.20, 0.025)),
]
def reflejar(nombre):
    return nombre.replace("Left", "Right")
TODOS = []
for n, p, h, t in HUESOS:
    TODOS.append((n, p, h, t))
    if "Left" in n:
        TODOS.append((reflejar(n), reflejar(p) if p else None, (-h[0], h[1], h[2]), (-t[0], t[1], t[2])))

# ---------------------------------------------------------------- malla
bm = bmesh.new()
deform = bm.verts.layers.deform.verify()
GRUPO = {n: i for i, (n, *_r) in enumerate(TODOS)}

def superelipse(t, p):
    return math.copysign(abs(t) ** (2.0 / p), t)

def tienda(param, centros):
    """Pesos lineales entre centros consecutivos [(posición, hueso)], ordenados por posición."""
    if param <= centros[0][0]: return {centros[0][1]: 1.0}
    if param >= centros[-1][0]: return {centros[-1][1]: 1.0}
    for (p0, h0), (p1, h1) in zip(centros, centros[1:]):
        if p0 <= param <= p1:
            k = (param - p0) / (p1 - p0)
            w = {}
            w[h0] = w.get(h0, 0) + 1 - k
            w[h1] = w.get(h1, 0) + k
            return w

def anillo(c, a, b, ra, rb, p=2.0):
    return dict(c=Vector(c), a=Vector(a).normalized(), b=Vector(b).normalized(), ra=ra, rb=rb, p=p)

def pieza(anillos, segs, mat, pesos, tapa0=True, tapa1=True, redondo=0.0, mat_cara=None):
    """Une los anillos con cuadros y cierra los extremos. mat: índice o función(i) por tramo; pesos: función(anillo)->dict."""
    filas = []
    for an in anillos:
        fila = []
        w = pesos(an)
        for k in range(segs):
            th = 2 * math.pi * k / segs
            pos = an["c"] + an["a"] * an["ra"] * superelipse(math.cos(th), an["p"]) + an["b"] * an["rb"] * superelipse(math.sin(th), an["p"])
            v = bm.verts.new(pos)
            for h, x in w.items():
                if x > 1e-4: v[deform][GRUPO[h]] = x
            fila.append(v)
        filas.append((fila, w))
    caras = []
    for i in range(len(filas) - 1):
        f0, f1 = filas[i][0], filas[i + 1][0]
        m = mat(i) if callable(mat) else mat
        for k in range(segs):
            cara = bm.faces.new((f0[k], f0[(k + 1) % segs], f1[(k + 1) % segs], f1[k]))
            cara.material_index = m
            caras.append(cara)
    def tapa(idx, signo):
        fila, w = filas[idx]
        an = anillos[idx]
        vecino = anillos[idx + (1 if idx == 0 else -1)]["c"]
        eje = (an["c"] - vecino).normalized()
        centro = bm.verts.new(an["c"] + eje * redondo * min(an["ra"], an["rb"]))
        for h, x in w.items():
            if x > 1e-4: centro[deform][GRUPO[h]] = x
        m = mat(0 if idx == 0 else len(anillos) - 2) if callable(mat) else mat
        for k in range(segs):
            cara = bm.faces.new((fila[k], fila[(k + 1) % segs], centro))
            cara.material_index = m
            caras.append(cara)
    if tapa0: tapa(0, -1)
    if tapa1: tapa(len(filas) - 1, 1)
    if mat_cara:
        for cara in caras:
            m = mat_cara(cara.calc_center_median(), cara.material_index)
            cara.material_index = m
    return caras

X, Y, Z = (1, 0, 0), (0, 1, 0), (0, 0, 1)

# Torso: de la entrepierna a la base del cuello. Pantalón abajo, cinturón y camisa.
TORSO = [  # z, medio ancho (x), media profundidad (y), adelanto del centro (y)
    (0.87, 0.09, 0.065, 0.0), (0.91, 0.150, 0.095, 0.0), (0.96, 0.166, 0.106, 0.0), (0.99, 0.158, 0.101, 0.0),
    (1.025, 0.156, 0.100, 0.0), (1.035, 0.160, 0.104, 0.0), (1.10, 0.146, 0.096, 0.0), (1.20, 0.153, 0.100, -0.005),
    (1.28, 0.164, 0.106, -0.008), (1.35, 0.170, 0.102, -0.006), (1.40, 0.166, 0.094, 0.0), (1.435, 0.125, 0.076, 0.0),
    (1.465, 0.066, 0.060, 0.0)]
def mat_torso(i):
    z = TORSO[i][0]
    return MAT["Pantalon"] if z < 0.985 else MAT["Cinturon"] if z < 1.02 else MAT["Camisa"]
CENTROS_TORSO = [(0.95, "Hips"), (1.11, "Spine"), (1.23, "Spine1"), (1.36, "Spine2"), (1.50, "Neck")]
pieza([anillo((0, d, z), X, Y, a, b, 2.4) for z, a, b, d in TORSO], 20, mat_torso,
      lambda an: tienda(an["c"].z, CENTROS_TORSO))

# Cuello de la camisa, cuello y cabeza (la cabeza se oculta en el visor, pero la réplica puede verla).
pieza([anillo((0, 0.004, 1.44), X, Y, 0.070, 0.066), anillo((0, 0.006, 1.478), X, Y, 0.064, 0.062)], 16, MAT["Camisa"],
      lambda an: {"Spine2": 0.6, "Neck": 0.4})
pieza([anillo((0, 0.008, z), X, Y, r, r * 1.05) for z, r in ((1.43, 0.056), (1.50, 0.052), (1.56, 0.050))], 10, MAT["Piel"],
      lambda an: {"Head": 1.0})   # se oculta con la cabeza: nadie ve su propio cuello
CABEZA = [(1.54, 0.045, 0.050, 0.0), (1.575, 0.062, 0.074, -0.012), (1.62, 0.072, 0.092, -0.004), (1.67, 0.078, 0.098, 0.004),
          (1.71, 0.073, 0.090, 0.006), (1.735, 0.052, 0.066, 0.006), (1.745, 0.022, 0.028, 0.006)]
pieza([anillo((0, d, z), X, Y, a, b) for z, a, b, d in CABEZA], 16, MAT["Piel"], lambda an: {"Head": 1.0},
      mat_cara=lambda c, m: MAT["Cabello"] if c.z > 1.645 and (c.y > -0.05 or c.z > 1.70) else m)

def lado(s):
    """Brazo, mano, pierna y zapato de un lado: s = 1 izquierda (+X), s = -1 derecha."""
    L = lambda n: n if s > 0 else reflejar(n)
    def P(x, y, z): return (s * x, y, z)

    # Brazo con manga larga y puño. Eje +X; 'a' vertical, 'b' en profundidad.
    BRAZO = [(0.10, 0.048, 0.048), (0.16, 0.054, 0.051), (0.20, 0.052, 0.049), (0.26, 0.046, 0.044), (0.33, 0.044, 0.043),
             (0.43, 0.039, 0.040), (0.47, 0.038, 0.039), (0.54, 0.040, 0.037), (0.63, 0.033, 0.030), (0.675, 0.031, 0.028),
             (0.685, 0.035, 0.032), (0.712, 0.035, 0.032)]
    centros = [(0.15, "Spine2"), (0.25, L("LeftArm")), (0.42, L("LeftArm")), (0.49, L("LeftForeArm")), (0.67, L("LeftForeArm")), (0.74, L("LeftHand"))]
    pieza([anillo(P(x, 0, 1.40), Z, Y, a, b) for x, a, b in BRAZO], 12, MAT["Camisa"],
          lambda an: tienda(abs(an["c"].x), centros))

    # Mano en postura de agarre. Marco: u hacia los dedos (+X), n normal de la palma (adelante, -Y), t hacia el pulgar (+Z).
    muneca = Vector(P(0.70, 0, 1.40))
    u, n, t = Vector((s, 0, 0)), Vector((0, -1, 0)), Vector((0, 0, 1))
    def M(du, dt, dn): return muneca + u * du + t * dt + n * dn
    mano = lambda an: {L("LeftHand"): 1.0}
    PALMA = [(-0.035, 0.022, 0.019), (0.0, 0.026, 0.018), (0.03, 0.036, 0.017), (0.065, 0.042, 0.016), (0.088, 0.043, 0.015), (0.10, 0.040, 0.012)]
    pieza([anillo(M(du, -0.004, 0.002), t, n, a, b, 2.6) for du, a, b in PALMA], 10, MAT["Piel"], mano)
    # Dedos: índice, medio, anular y meñique; falanges (largo, giro hacia la palma en grados) y radio.
    DEDOS = [(0.025, [(0.040, 32), (0.025, 48), (0.020, 30)], 0.0105),
             (0.008, [(0.045, 55), (0.028, 72), (0.022, 40)], 0.0110),
             (-0.009, [(0.042, 60), (0.026, 75), (0.021, 40)], 0.0102),
             (-0.025, [(0.033, 65), (0.020, 75), (0.018, 40)], 0.0090)]
    for dt, falanges, r in DEDOS:
        pos = M(0.088, dt, 0.0)
        d = u.copy()
        puntos = [(pos - d * 0.012, r * 1.05)]
        for i, (largo, giro) in enumerate(falanges):
            ang = math.radians(giro)
            d = (d * math.cos(ang) + (n - n.project(d)).normalized() * math.sin(ang)).normalized()
            puntos.append((pos, r * (1.0 - 0.1 * i)))
            pos = pos + d * largo
            puntos.append((pos - d * largo * 0.5, r * (0.95 - 0.1 * i)))
        puntos.append((pos, r * 0.65))
        anillos = []
        for j, (c, radio) in enumerate(puntos):
            sig = puntos[min(j + 1, len(puntos) - 1)][0]
            ant = puntos[max(j - 1, 0)][0]
            eje = (sig - ant).normalized()
            anillos.append(anillo(c, t, eje.cross(t), radio * 1.05, radio * 0.92))
        pieza(anillos, 6, MAT["Piel"], mano, redondo=0.9)
    # Pulgar: sale del costado de la palma y se apoya arriba del mando.
    base = M(0.010, 0.022, 0.012)
    d = (u * 0.60 + t * 0.20 + n * 0.75).normalized()
    puntos = [(base - d * 0.01, 0.0135)]
    pos = base
    for i, (largo, giro) in enumerate([(0.034, 12), (0.028, 20), (0.022, 15)]):
        ang = math.radians(giro)
        d = (d * math.cos(ang) - (t - t.project(d)).normalized() * math.sin(ang)).normalized()
        pos = pos + d * largo
        puntos.append((pos, (0.0125, 0.0105, 0.0095)[i]))
    puntos.append((pos + d * 0.004, 0.006))
    anillos = []
    for j, (c, radio) in enumerate(puntos):
        sig = puntos[min(j + 1, len(puntos) - 1)][0]
        ant = puntos[max(j - 1, 0)][0]
        eje = (sig - ant).normalized()
        lado_a = eje.cross(n).normalized()
        anillos.append(anillo(c, lado_a, eje.cross(lado_a), radio * 1.05, radio * 0.9))
    pieza(anillos, 6, MAT["Piel"], mano, redondo=0.8)

    # Pierna con pantalón (eje -Z) y bota del pantalón al tobillo.
    PIERNA = [(1.00, 0.080, 0.078, 0.085, 0.0), (0.92, 0.092, 0.090, 0.088, 0.0), (0.82, 0.082, 0.083, 0.094, 0.0),
              (0.70, 0.069, 0.073, 0.098, 0.0), (0.56, 0.056, 0.059, 0.10, 0.0), (0.50, 0.054, 0.057, 0.10, 0.0),
              (0.44, 0.053, 0.058, 0.10, 0.008), (0.36, 0.054, 0.061, 0.10, 0.010), (0.24, 0.046, 0.049, 0.10, 0.004),
              (0.15, 0.044, 0.046, 0.10, 0.0), (0.10, 0.048, 0.050, 0.10, 0.0)]
    centros = [(-0.97, "Hips"), (-0.88, L("LeftUpLeg")), (-0.54, L("LeftUpLeg")), (-0.46, L("LeftLeg"))]
    pieza([anillo(P(x, d, z), X, Y, a, b) for z, a, b, x, d in PIERNA], 14, MAT["Pantalon"],
          lambda an: tienda(-an["c"].z, centros))

    # Zapato (eje -Y): talón, empeine y punta; la suela es de otro color.
    ZAPATO = [(0.060, 0.034, 0.050, 0.062), (0.035, 0.042, 0.063, 0.070), (0.0, 0.045, 0.055, 0.060), (-0.05, 0.048, 0.045, 0.050),
              (-0.10, 0.050, 0.038, 0.042), (-0.15, 0.045, 0.032, 0.036), (-0.185, 0.036, 0.026, 0.030), (-0.205, 0.024, 0.019, 0.029)]
    centros = [(-0.14, L("LeftToeBase")), (-0.08, L("LeftFoot"))]
    pieza([anillo(P(0.10, y, zc), X, Z, a, b, 2.3) for y, a, b, zc in ZAPATO], 14, MAT["Zapato"],
          lambda an: tienda(an["c"].y, centros), redondo=0.5,
          mat_cara=lambda c, m: MAT["Suela"] if c.z < 0.016 else m)

lado(1)
lado(-1)

bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
malla = bpy.data.meshes.new("Cuerpo")
bm.to_mesh(malla)
bm.free()
for nombre in NOMBRES:
    malla.materials.append(material(nombre))
for p in malla.polygons:
    p.use_smooth = True
cuerpo = bpy.data.objects.new("Cuerpo", malla)
bpy.context.scene.collection.objects.link(cuerpo)
for nombre, *_r in TODOS:
    cuerpo.vertex_groups.new(name=nombre)

arm_datos = bpy.data.armatures.new("Armature")
arm = bpy.data.objects.new("Armature", arm_datos)
bpy.context.scene.collection.objects.link(arm)
bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode="EDIT")
for nombre, padre, h, t in TODOS:
    b = arm_datos.edit_bones.new(nombre)
    b.head, b.tail = h, t
    if padre: b.parent = arm_datos.edit_bones[padre]
    b.use_connect = False
bpy.ops.object.mode_set(mode="OBJECT")
cuerpo.parent = arm
mod = cuerpo.modifiers.new("Armature", "ARMATURE")
mod.object = arm

tris = sum(len(p.vertices) - 2 for p in malla.polygons)
sin_peso = sum(1 for v in malla.vertices if not v.groups)
print("TRIANGULOS", tris, "VERTICES", len(malla.vertices), "SIN_PESO", sin_peso)
assert sin_peso == 0, "hay vértices sin peso"

bpy.ops.object.select_all(action="DESELECT")
arm.select_set(True); cuerpo.select_set(True)
bpy.context.view_layer.objects.active = arm
bpy.ops.export_scene.fbx(
    filepath=SALIDA, use_selection=True, object_types={"ARMATURE", "MESH"},
    apply_scale_options="FBX_SCALE_ALL", bake_space_transform=False, add_leaf_bones=False,
    bake_anim=False, use_armature_deform_only=False, mesh_smooth_type="FACE",
    primary_bone_axis="Y", secondary_bone_axis="X", axis_forward="-Z", axis_up="Y")
print("EXPORTADO", SALIDA)

# Vistas previas (Workbench): frente, lado y lo que ve el paciente al mirar hacia abajo.
escena = bpy.context.scene
escena.render.engine = "BLENDER_WORKBENCH"
if hasattr(escena.render.image_settings, "media_type"): escena.render.image_settings.media_type = "IMAGE"
escena.render.image_settings.file_format = "PNG"
escena.display.shading.color_type = "MATERIAL"
escena.display.shading.light = "STUDIO"
escena.render.resolution_x, escena.render.resolution_y = 900, 900
cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
escena.collection.objects.link(cam)
escena.camera = cam
for nombre, pos, mira in (("frente", (0, -3.2, 0.9), (0, 0, 0.9)), ("lado", (3.2, 0, 0.9), (0, 0, 0.9)),
                          ("mano", (0.78, -0.35, 1.48), (0.74, 0, 1.40)), ("abajo", (0, -0.10, 1.64), (0, -0.45, 0.6))):
    cam.location = pos
    cam.rotation_euler = (Vector(mira) - Vector(pos)).to_track_quat("-Z", "Y").to_euler()
    cam.data.lens = 50 if nombre in ("frente", "lado", "mano") else 14
    escena.render.filepath = VISTA.replace(".png", "_" + nombre + ".png")
    bpy.ops.render.render(write_still=True)
