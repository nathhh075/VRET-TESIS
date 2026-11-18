"""Genera los modelos de la rueda de la fortuna y la tirolesa y los exporta a FBX.

Uso:  blender --background --python generar_modelos.py -- <carpeta_fbx> [carpeta_vistas]

Todo se modela en coordenadas de Unity (metros, Y arriba, Z al frente) y se convierte al
guardar. ConstructorVRET.cs arma las escenas con las piezas, que busca por nombre.
"""
import bpy, bmesh, math, os, random, sys
import numpy as np
from mathutils import Matrix, Vector, noise

args = sys.argv[sys.argv.index("--") + 1:]
CARPETA_FBX = args[0]
CARPETA_VISTAS = args[1] if len(args) > 1 else None

# Rueda. Los mismos valores están en ConstructorVRET.ConstruirRuedaFortuna.
RADIO, CABINAS, COLGADO, EJE_Y, SEPARACION = 20.0, 16, 2.5, 23.5, 1.6

# Tirolesa. Los mismos valores están en ConstructorVRET.AlturaCable.
CABLE_Z0, CABLE_Z1, CABLE_Y0, CABLE_CAIDA, CABLE_FLECHA = -0.6, 70.6, 3.35, 3.0, 1.5


def altura_cable(z):
    s = (z - CABLE_Z0) / (CABLE_Z1 - CABLE_Z0)
    return CABLE_Y0 - CABLE_CAIDA * s - 4 * CABLE_FLECHA * s * (1 - s)


# Los nombres coinciden con los materiales de Assets/Escenas/Entornos/Materiales.
COLORES = {
    "Estructura de acero": "E2E5E8", "Aro de la rueda": "F2C14E", "Radios de la rueda": "B7BEC6",
    "Gondolas": "E9675A", "Baranda": "3C4650", "Piso del carro (transparente)": "C3CDD6",
    "Piso de madera": "CDBA9C", "Acera": "C9CED4", "Roca": "8A8F96", "Valle": "8FB07E",
    "Plataforma (transparente)": "C9A27A", "Cable": "2B3138", "Arnes": "E07B24",
    "Pradera": "A8D5A2", "Follaje": "7FA68A", "Corteza": "7A6552", "Piedra": "8F949B", "Madera": "CDBA9C", "Rio": "6FA8C9",
}
bpy.ops.wm.read_factory_settings(use_empty=True)
MATERIALES = {}
for nombre, hexa in COLORES.items():
    MATERIALES[nombre] = bpy.data.materials.new(nombre)
    MATERIALES[nombre].diffuse_color = tuple(int(hexa[i:i + 2], 16) / 255 for i in (0, 2, 4)) + (1,)


class Pieza:
    def __init__(self, nombre):
        self.nombre, self.bm, self.ranuras = nombre, bmesh.new(), []
        self.metros_por_textura = 2.0

    def _marcar(self, verts, material, suave):
        if material not in self.ranuras:
            self.ranuras.append(material)
        caras = list({c for v in verts for c in v.link_faces})
        for c in caras:
            c.material_index = self.ranuras.index(material)
            c.smooth = suave
        return caras

    def tubo(self, a, b, radio, material, lados=8, tapas=True, radio_b=None):
        a, b = Vector(a), Vector(b)
        giro = Vector((0, 0, 1)).rotation_difference(b - a).to_matrix().to_4x4()
        r = bmesh.ops.create_cone(self.bm, cap_ends=tapas, segments=lados, radius1=radio,
                                  radius2=radio if radio_b is None else radio_b, depth=(b - a).length,
                                  matrix=Matrix.Translation((a + b) / 2) @ giro)
        self._marcar(r["verts"], material, True)

    def caja(self, centro, medidas, material, giro=None):
        m = Matrix.Translation(centro) @ (giro.to_4x4() if giro else Matrix.Identity(4)) @ Matrix.Diagonal((*medidas, 1))
        self._marcar(bmesh.ops.create_cube(self.bm, size=1.0, matrix=m)["verts"], material, False)

    def viga(self, a, b, ancho, alto, material):
        a, b = Vector(a), Vector(b)
        giro = Vector((0, 0, 1)).rotation_difference(b - a).to_matrix()
        self.caja((a + b) / 2, (ancho, alto, (b - a).length), material, giro)

    def anillo(self, centro, e1, e2, radio, grosor, material, tramos=64, lados=6):
        """Toro en el plano de e1 y e2."""
        centro, e1, e2 = Vector(centro), Vector(e1), Vector(e2)
        n = e1.cross(e2)
        filas = [[self.bm.verts.new(centro + (radio + grosor * math.cos(f)) * (e1 * math.cos(t) + e2 * math.sin(t))
                                    + n * grosor * math.sin(f))
                  for f in (2 * math.pi * j / lados for j in range(lados))]
                 for t in (2 * math.pi * i / tramos for i in range(tramos))]
        caras = [self.bm.faces.new((filas[i][j], filas[(i + 1) % tramos][j],
                                    filas[(i + 1) % tramos][(j + 1) % lados], filas[i][(j + 1) % lados]))
                 for i in range(tramos) for j in range(lados)]
        bmesh.ops.recalc_face_normals(self.bm, faces=caras)
        self._marcar([v for fila in filas for v in fila], material, True)

    def malla(self, puntos, material, hacia, suave=False):
        """Superficie abierta desde una rejilla de puntos; 'hacia' orienta las caras."""
        filas = [[self.bm.verts.new(p) for p in fila] for fila in puntos]
        caras = [self.bm.faces.new((filas[i][j], filas[i + 1][j], filas[i + 1][j + 1], filas[i][j + 1]))
                 for i in range(len(filas) - 1) for j in range(len(filas[0]) - 1)]
        self.bm.normal_update()
        if sum(c.normal.dot(Vector(hacia)) for c in caras) < 0:
            bmesh.ops.reverse_faces(self.bm, faces=caras)
        self._marcar([v for fila in filas for v in fila], material, suave)

    def icosfera(self, centro, radios, material, rugosidad=0.0, semilla=0.0):
        """Bola facetada y deformada con ruido (copas de árbol, rocas)."""
        r = bmesh.ops.create_icosphere(self.bm, subdivisions=2, radius=1.0)
        for v in r["verts"]:
            d = v.co.normalized()
            k = 1 + rugosidad * noise.noise(d * 1.7 + Vector((semilla, 0, 0)))
            v.co = Vector(centro) + Vector((d.x * radios[0], d.y * radios[1], d.z * radios[2])) * k
        self._marcar(r["verts"], material, False)

    def objeto(self):
        # UV por proyección según la cara: las texturas son repetibles y así no hace falta desplegar nada.
        uv = self.bm.loops.layers.uv.new("UVMap")
        self.bm.normal_update()
        for cara in self.bm.faces:
            eje = max(range(3), key=lambda i: abs(cara.normal[i]))
            for lazo in cara.loops:
                p = lazo.vert.co
                u, v = (p.x, p.z) if eje == 1 else (p.z if eje == 0 else p.x, p.y)
                lazo[uv].uv = (u / self.metros_por_textura, v / self.metros_por_textura)
        # Unity (x, y, z) -> Blender (-x, -z, y). Es un reflejo: hay que invertir las caras.
        for v in self.bm.verts:
            v.co = (-v.co.x, -v.co.z, v.co.y)
        bmesh.ops.reverse_faces(self.bm, faces=self.bm.faces[:])
        datos = bpy.data.meshes.new(self.nombre)
        self.bm.to_mesh(datos)
        self.bm.free()
        for ranura in self.ranuras:
            datos.materials.append(MATERIALES[ranura])
        datos.set_sharp_from_angle(angle=math.radians(40))
        ob = bpy.data.objects.new(self.nombre, datos)
        bpy.context.scene.collection.objects.link(ob)
        return ob


def en_aro(angulo, radio, z=0.0):
    """Punto del aro; el ángulo 0 es el punto más bajo."""
    return (radio * math.sin(angulo), -radio * math.cos(angulo), z)


def rotor():
    p = Pieza("Rotor")
    interior = RADIO - 1.8
    for z in (-SEPARACION, SEPARACION):
        p.anillo((0, 0, z), (0, -1, 0), (1, 0, 0), RADIO, 0.13, "Aro de la rueda")
        p.anillo((0, 0, z), (0, -1, 0), (1, 0, 0), interior, 0.09, "Estructura de acero")
        celosia = 2 * CABINAS
        for i in range(celosia):
            a0, a1 = 2 * math.pi * i / celosia, 2 * math.pi * (i + 1) / celosia
            medio = (a0 + a1) / 2
            p.tubo(en_aro(a0, interior, z), en_aro(a0, RADIO, z), 0.055, "Estructura de acero", 5, False)
            p.tubo(en_aro(a0, interior, z), en_aro(medio, RADIO, z), 0.045, "Estructura de acero", 5, False)
            p.tubo(en_aro(medio, RADIO, z), en_aro(a1, interior, z), 0.045, "Estructura de acero", 5, False)
        # Los radios salen de la brida del cubo, más separada que los aros.
        brida = math.copysign(2.0, z)
        for i in range(2 * CABINAS):
            a = 2 * math.pi * i / (2 * CABINAS)
            p.tubo(en_aro(a, 1.5, brida), en_aro(a, interior, z), 0.04, "Radios de la rueda", 5, False)
        p.tubo((0, 0, brida - 0.08), (0, 0, brida + 0.08), 1.7, "Aro de la rueda", 24)
        p.tubo((0, 0, brida), (0, 0, brida + math.copysign(0.7, z)), 0.95, "Aro de la rueda", 20, True, 0.4)

    for i in range(CABINAS):
        a = 2 * math.pi * i / CABINAS
        p.tubo(en_aro(a, RADIO, -SEPARACION), en_aro(a, RADIO, SEPARACION), 0.07, "Baranda", 8)
        b = a + math.pi / CABINAS
        p.tubo(en_aro(b, interior, -SEPARACION), en_aro(b, interior, SEPARACION), 0.05, "Estructura de acero", 5, False)
    p.tubo((0, 0, -2.1), (0, 0, 2.1), 0.95, "Estructura de acero", 20)
    return p.objeto()


def soporte():
    """Estructura fija: el suelo está en y = 0 y el eje en y = EJE_Y."""
    p = Pieza("Soporte")
    p.tubo((0, EJE_Y, -3.6), (0, EJE_Y, 3.6), 0.42, "Baranda", 16)
    for z in (-1, 1):
        cima = Vector((0, EJE_Y, 3.1 * z))
        p.caja(cima, (1.5, 1.5, 0.9), "Baranda")
        pies = [Vector((x, 0.5, 5.6 * z)) for x in (-10.5, 10.5)]
        for pie in pies:
            p.tubo(pie, cima, 0.46, "Estructura de acero", 12, True, 0.3)
            p.caja((pie.x, 0.3, pie.z), (2.4, 0.6, 2.4), "Acera")
        for t, radio in ((0.33, 0.16), (0.66, 0.13)):
            p.tubo(pies[0].lerp(cima, t), pies[1].lerp(cima, t), radio, "Estructura de acero", 8)
        p.tubo(pies[0].lerp(cima, 0.33), pies[1].lerp(cima, 0.66), 0.09, "Estructura de acero", 6)
        p.tubo(pies[1].lerp(cima, 0.33), pies[0].lerp(cima, 0.66), 0.09, "Estructura de acero", 6)

        # Andén de embarque a cada lado del paso de las cabinas, con escalera hacia afuera.
        p.caja((0, 0.95, 2.7 * z), (8.0, 0.1, 3.4), "Piso de madera")
        p.caja((0, 0.45, 2.7 * z), (7.8, 0.9, 3.2), "Acera")
        for i in range(4):
            p.caja((0, 0.8 - 0.2 * i, (4.55 + 0.3 * i) * z), (2.4, 0.2, 0.3), "Acera")
        for x in (-3.95, 3.95):
            for zz in (1.05, 2.7, 4.35):
                p.tubo((x, 1.0, zz * z), (x, 2.05, zz * z), 0.035, "Baranda", 6)
            for y in (1.55, 2.05):
                p.tubo((x, y, 1.05 * z), (x, y, 4.35 * z), 0.03, "Baranda", 6)
        for lado in (-1, 1):
            p.tubo((lado * 1.3, 2.05, 4.35 * z), (lado * 3.95, 2.05, 4.35 * z), 0.03, "Baranda", 6)
            p.tubo((lado * 1.3, 1.0, 4.35 * z), (lado * 1.3, 2.05, 4.35 * z), 0.035, "Baranda", 6)

        # Mecanismo de giro: motores con rueda de fricción contra el aro.
        for x in (-2.7, 2.7):
            aro_y = EJE_Y - math.sqrt(RADIO ** 2 - x ** 2)
            p.caja((x, (aro_y - 0.55 + 1.0) / 2, SEPARACION * z), (0.3, aro_y - 0.55 - 1.0, 0.3), "Baranda")
            p.tubo((x, aro_y - 0.5, SEPARACION * z - 0.16), (x, aro_y - 0.5, SEPARACION * z + 0.16), 0.3, "Cable", 16)
    for x in (-10.5, 10.5):
        p.caja((x, 0.25, 0), (1.2, 0.5, 9.0), "Acera")
    return p.objeto()


def cabina():
    """Cabina abierta. El origen es el centro del piso; cuelga de un eje a COLGADO metros."""
    cuerpo, piso, barandas = Pieza("Cabina"), Pieza("CabinaPiso"), Pieza("CabinaBarandas")
    m = 0.8
    piso.caja((0, -0.025, 0), (2 * m - 0.04, 0.05, 2 * m - 0.04), "Piso del carro (transparente)")
    for s in (-1, 1):
        cuerpo.caja((s * m, -0.04, 0), (0.08, 0.1, 2 * m + 0.08), "Baranda")
        cuerpo.caja((0, -0.04, s * m), (2 * m + 0.08, 0.1, 0.08), "Baranda")
        cuerpo.caja((s * m, 0.24, 0), (0.04, 0.46, 2 * m), "Gondolas")
        cuerpo.caja((0, 0.24, s * m), (2 * m, 0.46, 0.04), "Gondolas")
        cuerpo.caja((s * 0.56, 0.45, 0), (0.4, 0.05, 2 * m - 0.1), "Baranda")
        cuerpo.caja((0, 2.3, s * 0.95), (0.14, 0.5, 0.05), "Baranda")
        for z in (-m, m):
            cuerpo.tubo((s * m, 0, z), (s * m, 2.08, z), 0.035, "Baranda", 8)
    cuerpo.caja((0, 2.1, 0), (2 * m + 0.3, 0.06, 2 * m + 0.3), "Gondolas")
    cuerpo.tubo((0, 2.13, 0), (0, 2.42, 0), 1.05, "Gondolas", 16, True, 0.2)
    cuerpo.tubo((0, COLGADO, -1.0), (0, COLGADO, 1.0), 0.11, "Baranda", 10)

    for s in (-1, 1):
        for y in (0.75, 1.05):
            barandas.tubo((s * m, y, -m), (s * m, y, m), 0.028, "Baranda", 6)
            barandas.tubo((-m, y, s * m), (m, y, s * m), 0.028, "Baranda", 6)
        for k in (-0.4, 0.0, 0.4):
            barandas.tubo((s * m, 0.47, k), (s * m, 1.05, k), 0.012, "Baranda", 4, False)
            barandas.tubo((k, 0.47, s * m), (k, 1.05, s * m), 0.012, "Baranda", 4, False)
    return cuerpo.objeto(), piso.objeto(), barandas.objeto()


def ruido(x, y, escala, octavas=3):
    return sum(noise.noise(Vector((x / escala * 2 ** o, y / escala * 2 ** o, 3.7 * o))) / 2 ** o for o in range(octavas))


def roca():
    """Acantilado. El origen es el centro del borde superior; la pared mira hacia +Z."""
    p = Pieza("Roca")
    ancho, fondo, alto = 60.0, 34.0, 95.0

    def borde(x):
        # Recto junto a la plataforma (|x| < 3 m), irregular más allá.
        return 1.6 * ruido(x, 0, 14) * min(1.0, max(0.0, (abs(x) - 3) / 6))

    # Contorno en planta: costado izquierdo, frente y costado derecho. (x, z, normal hacia afuera)
    contorno = [(-ancho, -fondo + fondo * i / 6, (-1, 0)) for i in range(6)]
    contorno += [(-ancho + 2 * ancho * i / 48, None, (0, 1)) for i in range(49)]
    contorno += [(ancho, -fondo * i / 6, (1, 0)) for i in range(1, 7)]

    filas = []
    for f in range(31):
        y = -alto * f / 30
        fila = []
        for k, (x, z, (nx, nz)) in enumerate(contorno):
            z0 = borde(x) if z is None else z
            calma = min(1.0, -y / 2.5) * (min(1.0, max(0.15, abs(x) / 5)) if z is None else 1.0)
            salida = 9.0 * (-y / alto) ** 1.6 + calma * (2.4 * ruido(k * 2.2, y, 9) + 0.8 * ruido(k * 2.2, y, 2.5, 2))
            fila.append((x + nx * salida, y, z0 + nz * salida))
        filas.append(fila)
    p.malla(filas, "Roca", (0, 0, 1))

    cima = []
    for f in range(11):
        t = f / 10
        fila = []
        for i in range(49):
            x = -ancho + 2 * ancho * i / 48
            z = -fondo + (borde(x) + fondo) * t
            lejos = min(1.0, max(0.0, (math.hypot(x, z) - 5) / 8)) * (1 - t)
            fila.append((x, 0.9 * lejos * ruido(x, z, 11), z))
        cima.append(fila)
    p.malla(cima, "Valle", (0, 1, 0))
    return p.objeto()


def plataforma():
    """Plataforma de salida en voladizo. El origen es el borde del acantilado; el piso queda en y = 0."""
    piso, estructura, barandas = Pieza("PlataformaPiso"), Pieza("PlataformaEstructura"), Pieza("PlataformaBarandas")
    for i in range(10):
        piso.caja((0, -0.02, 0.15 + 0.3 * i), (3.0, 0.04, 0.27), "Plataforma (transparente)")
    for x in (-1.2, 1.2):
        estructura.caja((x, -0.14, 1.0), (0.14, 0.2, 4.0), "Piso de madera")
        estructura.viga((x, -0.24, 2.7), (x, -2.6, 0.25), 0.12, 0.12, "Piso de madera")
    for z in (0.2, 1.5, 2.8):
        estructura.caja((0, -0.1, z), (3.0, 0.12, 0.1), "Piso de madera")
    for x in (-1.46, 1.46):
        for z in (0.05, 1.5, 2.95):
            barandas.caja((x, 0.55, z), (0.08, 1.1, 0.08), "Piso de madera")
        barandas.caja((x, 1.1, 1.5), (0.1, 0.05, 3.0), "Piso de madera")
        barandas.caja((x, 0.6, 1.5), (0.06, 0.05, 2.9), "Piso de madera")
    return piso.objeto(), estructura.objeto(), barandas.objeto()


def torre():
    """Pórtico de anclaje del cable. El origen es el centro de la base; el cable llega a y = CABLE_Y0."""
    p = Pieza("Torre")
    for x in (-1.3, 1.3):
        p.tubo((x, 0, 0), (x, CABLE_Y0 + 0.3, 0), 0.11, "Estructura de acero", 10)
        p.caja((x, 0.1, 0), (0.5, 0.2, 0.5), "Acera")
        p.tubo((x, CABLE_Y0 + 0.2, 0), (x * 1.4, 0.1, -3.4), 0.018, "Cable", 5, False)
        p.caja((x * 1.4, 0.12, -3.4), (0.45, 0.25, 0.45), "Acera")
    p.tubo((-1.3, CABLE_Y0, 0), (1.3, CABLE_Y0, 0), 0.09, "Estructura de acero", 10)
    p.tubo((-1.3, 1.4, 0), (1.3, CABLE_Y0, 0), 0.035, "Estructura de acero", 6)
    p.tubo((1.3, 1.4, 0), (-1.3, CABLE_Y0, 0), 0.035, "Estructura de acero", 6)
    p.caja((0, CABLE_Y0, 0), (0.22, 0.26, 0.26), "Cable")
    return p.objeto()


def cable():
    p = Pieza("Cable")
    tramos = 48
    zs = [CABLE_Z0 + (CABLE_Z1 - CABLE_Z0) * i / tramos for i in range(tramos + 1)]
    for a, b in zip(zs, zs[1:]):
        p.tubo((0, altura_cable(a), a), (0, altura_cable(b), b + 0.01), 0.016, "Cable", 6, False)
    return p.objeto()


def polea():
    """Polea y arnés. El origen son los pies del paciente; el cable pasa a 'arriba' metros."""
    p = Pieza("Polea")
    arriba = altura_cable(2.6)
    for x in (-0.03, 0.03):
        p.caja((x, arriba - 0.03, 0), (0.012, 0.16, 0.28), "Cable")
    for z in (-0.09, 0.09):
        p.tubo((-0.022, arriba + 0.066, z), (0.022, arriba + 0.066, z), 0.05, "Estructura de acero", 14)
    p.anillo((0, arriba - 0.17, 0), (0, 1, 0), (0, 0, 1), 0.055, 0.011, "Estructura de acero", 16, 5)
    barra = 2.0
    for x in (-0.07, 0.07):
        p.viga((0, arriba - 0.22, 0), (x * 3, barra, 0), 0.035, 0.008, "Arnes")
    p.tubo((-0.3, barra, 0), (0.3, barra, 0), 0.016, "Estructura de acero", 8)
    for x in (-1, 1):
        p.tubo((x * 0.3, barra, 0), (x * 0.18, barra, 0), 0.021, "Cable", 8)
        p.viga((x * 0.27, barra, 0), (x * 0.23, 1.02, 0), 0.04, 0.008, "Arnes")
    p.anillo((0, 1.0, 0), (1, 0, 0), (0, 0, 1), 0.23, 0.022, "Arnes", 24, 6)
    return p.objeto()


def suave(t):
    t = min(1.0, max(0.0, t))
    return t * t * (3 - 2 * t)


LAGO = (9.0, 34.0)


def altura_terreno(x, z):
    """Plano alrededor del paciente, lomas que crecen hacia el borde y una hondonada para el lago."""
    r = math.hypot(x, z)
    lomas = 2.0 * ruido(x, z, 70) + 15.0 * max(0.0, (r - 40) / 70) ** 1.8 * (1 + 0.4 * ruido(x + 40, z, 55, 2))
    h = suave((r - 9) / 22) * lomas
    orilla = suave(1 - math.hypot(x - LAGO[0], z - LAGO[1]) / 14)
    return h + (-1.6 - h) * orilla


def zona_calma():
    azar = random.Random(5)
    terreno = Pieza("Terreno")
    terreno.metros_por_textura = 5.0
    lado, celdas = 110.0, 56
    marcas = [-lado + 2 * lado * i / celdas for i in range(celdas + 1)]
    terreno.malla([[(x, altura_terreno(x, z), z) for x in marcas] for z in marcas], "Pradera", (0, 1, 0), suave=True)

    arboles = Pieza("Arboles")
    puestos = 0
    while puestos < 42:
        x, z = azar.uniform(-95, 95), azar.uniform(-95, 95)
        r = math.hypot(x, z)
        # Ni encima del paciente, ni en el lago, ni tapando la vista al frente.
        if r < 13 or r > 98 or math.hypot(x - LAGO[0], z - LAGO[1]) < 14 or (abs(x) < 6 and 0 < z < 22):
            continue
        puestos += 1
        base = Vector((x, altura_terreno(x, z) - 0.15, z))
        s = azar.uniform(0.85, 1.5)
        if azar.random() < 0.6:
            copa = base + Vector((azar.uniform(-0.3, 0.3), 3.0 * s, azar.uniform(-0.3, 0.3)))
            arboles.tubo(base, copa, 0.24 * s, "Corteza", 7, False, 0.13 * s)
            for dx, dy, dz, k in ((0, 0.6, 0, 1.0), (0.9, 0, 0.3, 0.75), (-0.7, 0.1, -0.6, 0.8), (0.1, -0.1, 0.9, 0.7)):
                arboles.icosfera(copa + Vector((dx, dy, dz)) * s, (1.7 * k * s, 1.4 * k * s, 1.7 * k * s),
                                 "Follaje", 0.25, azar.uniform(0, 50))
        else:
            arboles.tubo(base, base + Vector((0, 1.4 * s, 0)), 0.17 * s, "Corteza", 6, False)
            for k in range(4):
                pie = base + Vector((0, (1.0 + 1.15 * k) * s, 0))
                arboles.tubo(pie, pie + Vector((0, 1.9 * s, 0)), (1.55 - 0.32 * k) * s, "Follaje", 9, True, 0.0)

    rocas = Pieza("Rocas")
    for _ in range(16):
        angulo, r = azar.uniform(0, 2 * math.pi), azar.uniform(6, 60)
        x, z, a = r * math.cos(angulo), r * math.sin(angulo), azar.uniform(0.35, 1.3)
        rocas.icosfera((x, altura_terreno(x, z) + 0.15 * a, z), (a, 0.55 * a, 0.8 * a), "Piedra", 0.35, azar.uniform(0, 50))

    # Banco a la izquierda del paciente, de cara a su camino.
    banco = Pieza("Banco")
    cx, cz = -2.8, 3.2
    for k in range(4):
        banco.caja((cx + 0.06 + 0.115 * k, 0.45, cz), (0.1, 0.035, 1.5), "Madera")
    for y in (0.62, 0.78):
        banco.caja((cx - 0.02, y, cz), (0.035, 0.11, 1.5), "Madera")
    for dz in (-0.6, 0.6):
        banco.caja((cx + 0.2, 0.22, cz + dz), (0.42, 0.44, 0.05), "Baranda")
        banco.caja((cx - 0.02, 0.62, cz + dz), (0.05, 0.42, 0.05), "Baranda")

    lago = Pieza("Lago")
    lago.tubo((LAGO[0], -0.72, LAGO[1]), (LAGO[0], -0.7, LAGO[1]), 12.0, "Rio", 28)
    return [terreno.objeto(), arboles.objeto(), rocas.objeto(), banco.objeto(), lago.objeto()]


def texturas(carpeta):
    """Texturas repetibles de 512 px hechas con ruido periódico (se sintetiza en frecuencia)."""
    os.makedirs(carpeta, exist_ok=True)
    azar, n = np.random.default_rng(7), 512

    def campo(exponente, estirar=(1.0, 1.0)):
        # 'estirar' alarga las manchas: (7, 1) da vetas verticales y (1, 7) horizontales.
        f = np.hypot(np.fft.fftfreq(n)[:, None] * estirar[0], np.fft.fftfreq(n)[None, :] * estirar[1])
        f[0, 0] = 1.0
        espectro = (azar.standard_normal((n, n)) + 1j * azar.standard_normal((n, n))) / f ** exponente
        espectro[0, 0] = 0
        c = np.fft.ifft2(espectro).real
        return (c - c.min()) / (c.max() - c.min())

    def guardar(nombre, valor, oscuro, claro):
        valor = np.clip((valor - valor.mean()) * 1.6 + 0.5, 0, 1)[..., None]
        a, b = (np.array([int(c[i:i + 2], 16) / 255 for i in (0, 2, 4)]) for c in (oscuro, claro))
        rgba = np.concatenate([a + (b - a) * valor, np.ones((n, n, 1))], axis=2).astype(np.float32)
        imagen = bpy.data.images.new(nombre, n, n)
        imagen.pixels.foreach_set(rgba.ravel())
        imagen.filepath_raw, imagen.file_format = os.path.join(carpeta, nombre + ".png"), "PNG"
        imagen.save()

    guardar("Pasto", 0.55 * campo(1.6) + 0.45 * campo(0.4, (3, 1)), "7FB277", "B9E0AC")
    guardar("Follaje", 0.6 * campo(1.3) + 0.4 * campo(0.5), "5E8E68", "93BE99")
    guardar("Corteza", 0.7 * campo(1.2, (7, 1)) + 0.3 * campo(0.6), "5A4838", "917A65")
    guardar("Piedra", 0.7 * campo(1.7) + 0.3 * campo(0.7), "777C84", "AEB2B8")
    guardar("Madera", 0.75 * campo(1.3, (1, 7)) + 0.25 * campo(0.5), "B49B78", "DCCBAD")



def exportar(nombre, objetos):
    bpy.ops.object.select_all(action="DESELECT")
    for ob in objetos:
        ob.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(CARPETA_FBX, nombre + ".fbx"), use_selection=True, object_types={"MESH"},
        apply_scale_options="FBX_SCALE_UNITS", bake_space_transform=True, mesh_smooth_type="FACE",
        add_leaf_bones=False, bake_anim=False)
    print(nombre, {ob.name: len(ob.data.loop_triangles) or sum(len(c.vertices) - 2 for c in ob.data.polygons)
                   for ob in objetos})


def a_blender(x, y, z):
    return (-x, -z, y)


def copia(ob, posicion, giro_y=0.0):
    c = bpy.data.objects.new(ob.name + " vista", ob.data)
    c.location = a_blender(*posicion)
    c.rotation_euler = (0, 0, -giro_y)
    bpy.context.scene.collection.objects.link(c)
    return c


def vista(nombre, ojo, mira, lente=35):
    escena = bpy.context.scene
    camara = bpy.data.objects.new("Camara", bpy.data.cameras.new("Camara"))
    camara.data.lens, camara.data.clip_end = lente, 2000
    camara.location = a_blender(*ojo)
    camara.rotation_euler = (Vector(a_blender(*mira)) - camara.location).to_track_quat("-Z", "Y").to_euler()
    escena.collection.objects.link(camara)
    escena.camera = camara
    escena.render.filepath = os.path.join(CARPETA_VISTAS, nombre + ".png")
    bpy.ops.render.render(write_still=True)


piezas_rueda = [rotor(), soporte(), *cabina()]
piezas_tirolesa = [roca(), *plataforma(), torre(), cable(), polea()]
piezas_calma = zona_calma()
os.makedirs(CARPETA_FBX, exist_ok=True)
texturas(os.path.join(CARPETA_FBX, "Texturas"))
exportar("ZonaCalma", piezas_calma)
exportar("RuedaFortuna", piezas_rueda)
exportar("Tirolesa", piezas_tirolesa)

if CARPETA_VISTAS:
    os.makedirs(CARPETA_VISTAS, exist_ok=True)
    escena = bpy.context.scene
    escena.render.engine = "BLENDER_WORKBENCH"
    escena.render.resolution_x, escena.render.resolution_y = 1280, 800
    escena.display.shading.light = "STUDIO"
    escena.display.shading.color_type = "MATERIAL"
    escena.display.shading.show_cavity = True
    escena.display.shading.show_shadows = True
    escena.world = bpy.data.worlds.new("Cielo")
    escena.world.color = (0.55, 0.72, 0.9)
    escena.render.film_transparent = False

    rot, sop, cab, cab_piso, cab_bar = piezas_rueda
    roc, pl_piso, pl_est, pl_bar, tor, cab_le, pol = piezas_tirolesa
    for ob in piezas_tirolesa + piezas_calma:
        ob.hide_render = True
    rot.location = a_blender(0, EJE_Y, 0)
    fijas = [cab, cab_piso, cab_bar]
    for ob in fijas:
        ob.location = a_blender(0, EJE_Y - COLGADO - RADIO, 0)
    extras = []
    for i in range(1, CABINAS):
        x, y, _ = en_aro(2 * math.pi * i / CABINAS, RADIO)
        extras += [copia(ob, (x, EJE_Y + y - COLGADO, 0)) for ob in fijas]
    vista("rueda_general", (38, 14, -52), (0, 21, 0))
    vista("rueda_cabina", (4.5, 3.2, -5.5), (0, 2.0, 0))
    vista("rueda_dentro", (-0.2, 2.6, 0), (6, 2.4, 0.5), 18)

    for ob in piezas_rueda + extras:
        ob.hide_render = True
    for ob in piezas_tirolesa:
        ob.hide_render = False
    llegada_y = altura_cable(69) - altura_cable(2.6)
    tor.location = a_blender(0, 0, CABLE_Z0)
    pol.location = a_blender(0, 0, 2.6)
    copia(roc, (0, llegada_y, 70), math.pi)
    for ob in (pl_piso, pl_est, pl_bar):
        copia(ob, (0, llegada_y, 70), math.pi)
    copia(tor, (0, CABLE_Y0 - CABLE_CAIDA - CABLE_Y0, CABLE_Z1), math.pi)
    vista("tirolesa_general", (75, 18, 20), (0, -12, 38), 28)
    vista("tirolesa_plataforma", (5.5, 3.2, 7.5), (0, 1.6, 0.5))
    vista("tirolesa_paciente", (0, 1.65, 1.2), (0, -1.5, 30), 16)

    for ob in escena.objects:
        ob.hide_render = ob.type == "MESH" and ob not in piezas_calma
    vista("calma_paciente", (0, 1.6, 0), (2, 1.3, 30), 20)
    vista("calma_general", (45, 32, -70), (5, 0, 25), 30)
