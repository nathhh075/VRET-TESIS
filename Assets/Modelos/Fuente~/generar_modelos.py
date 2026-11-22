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
    "Acero": "E8EAEC", "Bombilla": "FFE6A0",
    # Feria, cielo, paisaje y mobiliario
    "Lona roja": "D9453F", "Lona blanca": "F4F0E6", "Pintura azul": "3F7FD0", "Pintura verde": "4FB36B",
    "Pintura rosa": "EF8FB0", "Tela": "7E9CC0", "Tela verde": "7BA383", "Alfombra": "B5655A",
    "Madera oscura": "7B5B43", "Nube": "F8FAFF", "Pantalla": "1E2430", "Ceramica": "D98E6B",
    "Roca montana": "8C8F94",
    # Avatar y panorama lejano
    "Piel": "D9A685", "Camisa": "5E7FA3", "Pantalon": "3B4656", "Zapatos": "2B2F36", "Panorama": "9FB2C2",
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
        self.uv_propio = False   # True: la pieza trae sus UV y objeto() no las proyecta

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

    def icosfera(self, centro, radios, material, rugosidad=0.0, semilla=0.0, subdivisiones=2):
        """Bola facetada y deformada con ruido (copas de árbol, rocas)."""
        r = bmesh.ops.create_icosphere(self.bm, subdivisions=subdivisiones, radius=1.0)
        for v in r["verts"]:
            d = v.co.normalized()
            k = 1 + rugosidad * noise.noise(d * 1.7 + Vector((semilla, 0, 0)))
            v.co = Vector(centro) + Vector((d.x * radios[0], d.y * radios[1], d.z * radios[2])) * k
        self._marcar(r["verts"], material, False)

    def tri(self, puntos, material, hacia):
        """Polígono suelto (triángulos del techo, hastiales); 'hacia' orienta la cara."""
        vs = [self.bm.verts.new(p) for p in puntos]
        cara = self.bm.faces.new(vs)
        cara.normal_update()
        if cara.normal.dot(Vector(hacia)) < 0:
            cara.normal_flip()
        self._marcar(vs, material, False)

    def agregar(self, otra, pos=(0, 0, 0), giro=0.0, escala=1.0):
        """Copia otra pieza dentro de esta, girada 'giro' sobre Y (el +Z local pasa a (sen, cos))."""
        m = Matrix.Translation(pos) @ Matrix.Rotation(giro, 4, "Y") @ Matrix.Scale(escala, 4)
        nuevos = {v: self.bm.verts.new(m @ v.co) for v in otra.bm.verts}
        for c in otra.bm.faces:
            f = self.bm.faces.new([nuevos[v] for v in c.verts])
            mat = otra.ranuras[c.material_index]
            if mat not in self.ranuras:
                self.ranuras.append(mat)
            f.material_index, f.smooth = self.ranuras.index(mat), c.smooth
        otra.bm.free()

    def objeto(self, pivote=None):
        """'pivote' (coordenadas de Unity) es el origen del objeto: sobre él gira en Unity."""
        # UV por proyección según la cara: las texturas son repetibles y así no hace falta desplegar nada.
        self.bm.normal_update()
        if not self.uv_propio:
            uv = self.bm.loops.layers.uv.new("UVMap")
            for cara in self.bm.faces:
                eje = max(range(3), key=lambda i: abs(cara.normal[i]))
                for lazo in cara.loops:
                    p = lazo.vert.co
                    u, v = (p.x, p.z) if eje == 1 else (p.z if eje == 0 else p.x, p.y)
                    lazo[uv].uv = (u / self.metros_por_textura, v / self.metros_por_textura)
        if pivote:
            for v in self.bm.verts:
                v.co -= Vector(pivote)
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
        if pivote:
            ob.location = a_blender(*pivote)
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
        for i in range(48):
            x, y, _ = en_aro(2 * math.pi * (i + 0.5) / 48, RADIO)
            p.icosfera((x, y, z + math.copysign(0.17, z)), (0.07, 0.07, 0.07), "Bombilla", subdivisiones=1)
        p.anillo((0, 0, z), (0, -1, 0), (1, 0, 0), interior, 0.09, "Acero")
        celosia = 2 * CABINAS
        for i in range(celosia):
            a0, a1 = 2 * math.pi * i / celosia, 2 * math.pi * (i + 1) / celosia
            medio = (a0 + a1) / 2
            p.tubo(en_aro(a0, interior, z), en_aro(a0, RADIO, z), 0.055, "Acero", 5, False)
            p.tubo(en_aro(a0, interior, z), en_aro(medio, RADIO, z), 0.045, "Acero", 5, False)
            p.tubo(en_aro(medio, RADIO, z), en_aro(a1, interior, z), 0.045, "Acero", 5, False)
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
        p.tubo(en_aro(b, interior, -SEPARACION), en_aro(b, interior, SEPARACION), 0.05, "Acero", 5, False)
    p.tubo((0, 0, -2.1), (0, 0, 2.1), 0.95, "Acero", 20)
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
            p.tubo(pie, cima, 0.46, "Acero", 12, True, 0.3)
            p.caja((pie.x, 0.3, pie.z), (2.4, 0.6, 2.4), "Acera")
        for t, radio in ((0.33, 0.16), (0.66, 0.13)):
            p.tubo(pies[0].lerp(cima, t), pies[1].lerp(cima, t), radio, "Acero", 8)
        p.tubo(pies[0].lerp(cima, 0.33), pies[1].lerp(cima, 0.66), 0.09, "Acero", 6)
        p.tubo(pies[1].lerp(cima, 0.33), pies[0].lerp(cima, 0.66), 0.09, "Acero", 6)

        # Andén de embarque a cada lado del paso de las cabinas, con escalera hacia afuera.
        p.caja((0, 0.95, 2.7 * z), (8.0, 0.1, 3.4), "Madera")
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
        cuerpo.caja((s * 0.56, 0.45, 0), (0.4, 0.05, 2 * m - 0.1), "Madera")
        cuerpo.caja((s * 0.74, 0.7, 0), (0.04, 0.42, 2 * m - 0.1), "Madera")
        for z in (-0.62, 0.62):
            cuerpo.caja((s * 0.56, 0.22, z), (0.36, 0.44, 0.04), "Baranda")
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
    p.metros_por_textura = 6.0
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
    p.malla(cima, "Pradera", (0, 1, 0))
    return p.objeto()


def plataforma():
    """Plataforma de salida en voladizo. El origen es el borde del acantilado; el piso queda en y = 0."""
    piso, estructura, barandas = Pieza("PlataformaPiso"), Pieza("PlataformaEstructura"), Pieza("PlataformaBarandas")
    for i in range(10):
        piso.caja((0, -0.02, 0.15 + 0.3 * i), (3.0, 0.04, 0.27), "Plataforma (transparente)")
    for x in (-1.2, 1.2):
        estructura.caja((x, -0.14, 1.0), (0.14, 0.2, 4.0), "Madera")
        estructura.viga((x, -0.24, 2.7), (x, -2.6, 0.25), 0.12, 0.12, "Madera")
    for z in (0.2, 1.5, 2.8):
        estructura.caja((0, -0.1, z), (3.0, 0.12, 0.1), "Madera")
    for x in (-1.46, 1.46):
        for z in (0.05, 1.5, 2.95):
            barandas.caja((x, 0.55, z), (0.08, 1.1, 0.08), "Madera")
        barandas.caja((x, 1.1, 1.5), (0.1, 0.05, 3.0), "Madera")
        barandas.caja((x, 0.6, 1.5), (0.06, 0.05, 2.9), "Madera")
    return piso.objeto(), estructura.objeto(), barandas.objeto()


def torre():
    """Pórtico de anclaje del cable. El origen es el centro de la base; el cable llega a y = CABLE_Y0."""
    p = Pieza("Torre")
    for x in (-1.3, 1.3):
        p.tubo((x, 0, 0), (x, CABLE_Y0 + 0.3, 0), 0.11, "Acero", 10)
        p.caja((x, 0.1, 0), (0.5, 0.2, 0.5), "Acera")
        p.tubo((x, CABLE_Y0 + 0.2, 0), (x * 1.4, 0.1, -3.4), 0.018, "Cable", 5, False)
        p.caja((x * 1.4, 0.12, -3.4), (0.45, 0.25, 0.45), "Acera")
    p.tubo((-1.3, CABLE_Y0, 0), (1.3, CABLE_Y0, 0), 0.09, "Acero", 10)
    p.tubo((-1.3, 1.4, 0), (1.3, CABLE_Y0, 0), 0.035, "Acero", 6)
    p.tubo((1.3, 1.4, 0), (-1.3, CABLE_Y0, 0), 0.035, "Acero", 6)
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
    """Polea y arnés. El origen son los pies del paciente; el cable pasa a 'arriba' metros.
    Tres piezas: el cuerpo, una rueda (se usa dos veces y gira sobre su eje X) y el arnés, que cuelga
    del gancho y se balancea (PoleaTirolesa en Unity)."""
    arriba = altura_cable(2.6)
    cuerpo = Pieza("Polea")
    for x in (-0.03, 0.03):
        cuerpo.caja((x, arriba - 0.03, 0), (0.012, 0.16, 0.28), "Cable")
    for z in (-0.09, 0.09):   # ejes de las ruedas
        cuerpo.tubo((-0.04, arriba + 0.066, z), (0.04, arriba + 0.066, z), 0.008, "Acero", 8)
    cuerpo.tubo((0, arriba - 0.12, 0), (0, arriba - 0.06, 0), 0.012, "Acero", 8)

    rueda = Pieza("PoleaRueda")   # centrada en su eje
    rueda.tubo((-0.02, 0, 0), (0.02, 0, 0), 0.05, "Acero", 16)
    rueda.anillo((0, 0, 0), (0, 1, 0), (0, 0, 1), 0.05, 0.007, "Cable", 16, 4)
    for k in range(3):   # marcas en las caras para que se vea el giro
        a = 2 * math.pi * k / 3
        for x in (-0.021, 0.021):
            rueda.caja((x, 0.03 * math.sin(a), 0.03 * math.cos(a)), (0.004, 0.014, 0.014), "Cable")

    gancho = (0, arriba - 0.17, 0)
    arnes = Pieza("PoleaArnes")
    arnes.anillo(gancho, (0, 1, 0), (0, 0, 1), 0.055, 0.011, "Acero", 16, 5)
    barra = 2.0
    for x in (-0.07, 0.07):
        arnes.viga((0, arriba - 0.22, 0), (x * 3, barra, 0), 0.035, 0.008, "Arnes")
    arnes.tubo((-0.3, barra, 0), (0.3, barra, 0), 0.016, "Acero", 8)
    for x in (-1, 1):
        arnes.tubo((x * 0.3, barra, 0), (x * 0.18, barra, 0), 0.021, "Cable", 8)
        arnes.viga((x * 0.27, barra, 0), (x * 0.23, 1.02, 0), 0.04, 0.008, "Arnes")
    arnes.anillo((0, 1.0, 0), (1, 0, 0), (0, 0, 1), 0.23, 0.022, "Arnes", 24, 6)   # cinturón
    for x in (-0.11, 0.11):   # perneras, unidas al cinturón por delante
        arnes.anillo((x, 0.82, 0.02), (1, 0, 0), (0, 0, 1), 0.09, 0.018, "Arnes", 18, 5)
        arnes.viga((x, 0.99, 0.21), (x, 0.84, 0.1), 0.035, 0.008, "Arnes")
    return cuerpo.objeto(), rueda.objeto(), arnes.objeto(pivote=gancho)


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


def arbol(p, azar, base, s, copudo, copas=4, sub=2):
    """Árbol de copa de bolas (copudo) o de conos (pino). Mismo orden de azar que siempre."""
    if copudo:
        copa = base + Vector((azar.uniform(-0.3, 0.3), 3.0 * s, azar.uniform(-0.3, 0.3)))
        p.tubo(base, copa, 0.24 * s, "Corteza", 7, False, 0.13 * s)
        for dx, dy, dz, k in ((0, 0.6, 0, 1.0), (0.9, 0, 0.3, 0.75), (-0.7, 0.1, -0.6, 0.8), (0.1, -0.1, 0.9, 0.7))[:copas]:
            p.icosfera(copa + Vector((dx, dy, dz)) * s, (1.7 * k * s, 1.4 * k * s, 1.7 * k * s),
                       "Follaje", 0.25, azar.uniform(0, 50), sub)
    else:
        p.tubo(base, base + Vector((0, 1.4 * s, 0)), 0.17 * s, "Corteza", 6, False)
        for k in range(copas):
            pie = base + Vector((0, (1.0 + 1.15 * k) * s, 0))
            p.tubo(pie, pie + Vector((0, 1.9 * s, 0)), (1.55 - 0.32 * k) * s, "Follaje", 9, True, 0.0)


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
        arbol(arboles, azar, base, s, azar.random() < 0.6)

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

    def guardar(nombre, valor, oscuro, claro, contraste=1.6):
        valor = np.clip((valor - valor.mean()) * contraste + 0.5, 0, 1)[..., None]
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
    guardar("AceroBlanco", 0.6 * campo(1.8) + 0.4 * campo(0.5, (1, 6)), "C9CDD1", "F2F3F4")
    guardar("AceroAmarillo", 0.6 * campo(1.8) + 0.4 * campo(0.5, (1, 6)), "D8A63A", "F7CF5F")
    guardar("Hormigon", 0.7 * campo(1.6) + 0.3 * campo(0.9), "A9ADB0", "D3D5D6")

    # Roca con estratos horizontales (filas = v) y grietas finas, para acantilados y montañas.
    estratos = np.round(campo(1.1, (1, 25)) * 12) / 12
    grietas = sum(np.exp(-((campo(2.4, (3, 1)) - 0.5) / 0.018) ** 2) for _ in range(2))
    guardar("RocaEstratos", 0.5 * estratos + 0.2 * campo(0.9, (1, 8)) + 0.2 * campo(1.5) + 0.1 * campo(0.6)
            - 0.5 * grietas, "55585F", "BDBFC4", 2.4)
    # Lona: trama de hilos casi blanca, para teñir con el color del material.
    hilo = np.arange(n)
    trama = 0.5 + 0.25 * np.sin(2 * np.pi * hilo / 8)[None, :] * np.sin(2 * np.pi * hilo / 8)[:, None]
    guardar("Lona", trama + 0.15 * campo(1.2), "D6D6D6", "FFFFFF", 1.2)
    # Va al final: usa su propio azar y no altera las texturas de arriba.
    pintar_panorama(carpeta)



def colocar(destino, fn, pos=(0, 0, 0), giro=0.0, escala=1.0, **kw):
    """Arma un objeto suelto con 'fn' (coordenadas locales, frente +Z) y lo copia en 'destino'."""
    t = Pieza("t")
    fn(t, **kw)
    destino.agregar(t, pos, giro, escala)


def hacia(x, z, ox=0.0, oz=0.0):
    """Giro para que el frente (+Z local) mire del punto (x, z) hacia (ox, oz)."""
    return math.atan2(ox - x, oz - z)


def techo(p, c, y0, radio, y1, n, mats):
    """Cono de gajos alternados (carpas, techos de atracciones). c = (x, z)."""
    for i in range(n):
        a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        medio = (a0 + a1) / 2
        p.tri([(c[0] + radio * math.cos(a0), y0, c[1] + radio * math.sin(a0)),
               (c[0] + radio * math.cos(a1), y0, c[1] + radio * math.sin(a1)), (c[0], y1, c[1])],
              mats[i % len(mats)], (math.cos(medio), 1, math.sin(medio)))


# ---------------------------------------------------------------- objetos sueltos (frente +Z)

def construir_farol(p):
    """Poste de 4,12 m. La bombilla está en y = 3,75 (centro)."""
    p.tubo((0, 0, 0), (0, 0.35, 0), 0.2, "Baranda", 8, True, 0.12)
    p.tubo((0, 0.35, 0), (0, 3.55, 0), 0.08, "Baranda", 8, False, 0.05)
    p.tubo((0, 3.5, 0), (0, 3.62, 0), 0.2, "Baranda", 8, True, 0.12)
    p.icosfera((0, 3.75, 0), (0.14, 0.18, 0.14), "Bombilla")
    for k in range(4):
        a = math.pi / 2 * k + math.pi / 4
        p.tubo((0.17 * math.cos(a), 3.62, 0.17 * math.sin(a)), (0.17 * math.cos(a), 3.93, 0.17 * math.sin(a)),
               0.018, "Baranda", 4, False)
    p.tubo((0, 3.93, 0), (0, 4.12, 0), 0.27, "Baranda", 8, True, 0.0)


def construir_banco(p):
    p.caja((0, 0.45, 0), (1.5, 0.06, 0.45), "Madera")
    p.caja((0, 0.75, -0.2), (1.5, 0.4, 0.05), "Madera")
    for x in (-0.65, 0.65):
        p.caja((x, 0.22, -0.02), (0.06, 0.44, 0.4), "Baranda")
        p.caja((x, 0.6, -0.2), (0.06, 0.3, 0.06), "Baranda")


def construir_papelera(p):
    p.tubo((0, 0, 0), (0, 0.8, 0), 0.22, "Pintura verde", 8, True, 0.27)
    p.tubo((0, 0.8, 0), (0, 0.88, 0), 0.3, "Baranda", 8)


def construir_puesto(p, cuerpo="Pintura azul", tablero="Madera oscura"):
    """Puesto de 3 x 2 m con toldo a rayas. El frente (mostrador) mira a +Z."""
    p.caja((0, 0.5, 0.7), (3.0, 1.0, 0.6), cuerpo)
    p.caja((0, 1.03, 0.7), (3.2, 0.06, 0.8), tablero)
    p.caja((0, 1.2, -0.95), (3.0, 2.4, 0.1), cuerpo)
    for s in (-1, 1):
        p.caja((s * 1.45, 1.2, -0.1), (0.1, 2.4, 1.8), cuerpo)
        p.tubo((s * 1.6, 0, 1.2), (s * 1.6, 2.35, 1.2), 0.05, "Baranda", 6)
    # Toldo: franjas alternadas, inclinadas hacia el frente, y faldón.
    largo, ang = math.hypot(2.3, 0.4), math.atan2(0.4, 2.3)
    w = 3.4 / 6
    for i in range(6):
        x, mat = -1.7 + w * (i + 0.5), ("Lona roja", "Lona blanca")[i % 2]
        p.caja((x, 2.5, 0.15), (w, 0.04, largo), mat, Matrix.Rotation(ang, 3, "X"))
        p.caja((x, 2.2, 1.31), (w, 0.2, 0.03), mat)
    p.caja((0, 2.95, -0.9), (2.2, 0.45, 0.06), "Lona blanca")
    p.caja((0, 2.95, -0.86), (2.0, 0.3, 0.02), "Gondolas")
    for x, c in ((-1.0, "Gondolas"), (-0.4, "Aro de la rueda"), (0.2, "Pintura rosa"), (0.9, "Pintura verde")):
        p.caja((x, 1.2, 0.7), (0.3, 0.15, 0.3), c)


def construir_caseta(p):
    """Taquilla con techo de carpa."""
    p.caja((0, 1.2, 0), (1.6, 2.4, 1.4), "Pintura rosa")
    p.caja((0, 1.45, 0.71), (0.9, 0.5, 0.03), "Rio")
    p.caja((0, 1.1, 0.9), (1.2, 0.06, 0.4), "Madera oscura")
    p.caja((0.81, 1.0, -0.2), (0.03, 1.8, 0.6), "Madera oscura")
    p.tubo((0, 2.35, 0), (0, 2.45, 0), 1.4, "Lona blanca", 8)
    techo(p, (0, 0), 2.45, 1.4, 3.4, 8, ("Lona roja", "Lona blanca"))


def construir_silla_giro(p, mat="Gondolas"):
    """Asiento de atracción: respaldo atrás y barra de seguridad al frente."""
    p.caja((0, 0, 0), (0.7, 0.08, 0.6), mat)
    p.caja((0, 0.25, -0.3), (0.7, 0.5, 0.06), mat)
    for s in (-1, 1):
        p.caja((s * 0.35, 0.15, 0.0), (0.05, 0.05, 0.5), "Baranda")
    p.caja((0, 0.3, 0.28), (0.6, 0.04, 0.04), "Baranda")


def construir_caballo(p, mat="Lona blanca"):
    p.caja((0, 0.95, 0), (0.34, 0.38, 0.95), mat)
    for x in (-0.1, 0.1):
        for z in (-0.35, 0.35):
            p.caja((x, 0.35, z), (0.09, 0.7, 0.09), mat)
    p.viga((0, 1.05, 0.35), (0, 1.55, 0.52), 0.2, 0.26, mat)
    p.viga((0, 1.55, 0.52), (0, 1.45, 0.85), 0.16, 0.2, mat)
    p.caja((0, 1.17, 0), (0.4, 0.05, 0.4), "Gondolas")
    p.viga((0, 1.05, -0.45), (0, 0.6, -0.6), 0.07, 0.07, "Madera oscura")
    p.viga((0, 1.2, 0.32), (0, 1.68, 0.47), 0.05, 0.12, "Madera oscura")
    for x in (-0.06, 0.06):
        p.caja((x, 1.75, 0.56), (0.04, 0.1, 0.04), mat)


def construir_cabana(p):
    """Cabaña de 5 x 4 m con porche; el frente mira a +Z. Los muros bajan 0,5 m bajo el suelo."""
    p.caja((0, 1.05, 0), (5, 3.1, 4), "Madera")
    p.caja((0, 0.2, 0), (5.1, 0.5, 4.1), "Piedra")
    p.caja((0.8, 1.0, 2.03), (0.9, 1.9, 0.06), "Madera oscura")
    p.caja((-1.3, 1.6, 2.03), (1.0, 0.9, 0.06), "Rio")
    for s in (-1, 1):
        p.caja((s * 2.53, 1.6, 0), (0.06, 0.9, 1.0), "Rio")
    ang = math.atan2(1.35, 2.4)
    largo = math.hypot(2.4, 1.35)
    p.caja((0, 3.27, 1.2), (5.6, 0.1, largo), "Gondolas", Matrix.Rotation(ang, 3, "X"))
    p.caja((0, 3.27, -1.2), (5.6, 0.1, largo), "Gondolas", Matrix.Rotation(-ang, 3, "X"))
    p.tubo((-2.8, 3.92, 0), (2.8, 3.92, 0), 0.09, "Madera oscura", 6)
    for s in (-1, 1):
        p.tri([(s * 2.5, 2.6, -2.0), (s * 2.5, 2.6, 2.0), (s * 2.5, 3.88, 0)], "Madera", (s, 0, 0))
    p.caja((1.4, 3.8, -0.9), (0.5, 1.8, 0.5), "Piedra")
    p.caja((0, 0.12, 2.9), (4.6, 0.24, 1.8), "Madera oscura")
    p.caja((0, 0.06, 3.95), (1.2, 0.12, 0.3), "Madera oscura")
    for s in (-1, 1):
        p.tubo((s * 2.1, 0.24, 3.7), (s * 2.1, 2.62, 3.7), 0.06, "Madera oscura", 6)
        p.tubo((s * 0.7, 0.95, 3.7), (s * 2.1, 0.95, 3.7), 0.03, "Madera oscura", 5, False)
        p.tubo((s * 2.1, 0.95, 2.0), (s * 2.1, 0.95, 3.7), 0.03, "Madera oscura", 5, False)
    p.caja((0, 2.72, 3.0), (4.9, 0.08, 1.7), "Gondolas", Matrix.Rotation(0.124, 3, "X"))


def construir_mesa_picnic(p):
    p.caja((0, 0.76, 0), (1.8, 0.06, 0.8), "Madera")
    for s in (-1, 1):
        p.caja((0, 0.45, s * 0.62), (1.8, 0.05, 0.26), "Madera")
        for x in (-0.65, 0.65):
            p.viga((x, 0.0, s * 0.62), (x, 0.74, s * 0.1), 0.05, 0.08, "Madera oscura")


def construir_letrero(p):
    p.tubo((0, 0, 0), (0, 1.95, 0), 0.05, "Madera oscura", 6)
    p.caja((0, 1.65, 0.04), (1.0, 0.6, 0.05), "Madera oscura")
    p.caja((0, 1.65, 0.07), (0.88, 0.48, 0.02), "Lona blanca")
    p.caja((0, 2.0, 0.04), (1.1, 0.06, 0.2), "Madera")


def guirnalda(p, a, b, flecha, mats):
    """Cuerda con banderines entre dos puntos."""
    a, b = Vector(a), Vector(b)
    n = 14
    pts = [a.lerp(b, i / n) - Vector((0, 4 * flecha * (i / n) * (1 - i / n), 0)) for i in range(n + 1)]
    for q, r in zip(pts, pts[1:]):
        p.tubo(q, r, 0.012, "Cable", 4, False)
    for i in range(1, n):
        p.tubo(pts[i], pts[i] - Vector((0, 0.35, 0)), 0.14, mats[i % len(mats)], 3, True, 0.0)


# ---------------------------------------------------------------- Feria

def feria_carrusel(cx=-34.0, cz=-18.0):
    p = Pieza("FeriaCarrusel")
    p.tubo((cx, 0, cz), (cx, 0.35, cz), 5.0, "Madera", 24)
    p.tubo((cx, 0.28, cz), (cx, 0.42, cz), 5.12, "Pintura azul", 24)
    p.tubo((cx, 0.42, cz), (cx, 5.0, cz), 0.7, "Pintura rosa", 12)
    for y in (1.2, 3.6):
        p.tubo((cx, y, cz), (cx, y + 0.25, cz), 0.85, "Aro de la rueda", 12)
    p.tubo((cx, 4.95, cz), (cx, 5.2, cz), 5.45, "Aro de la rueda", 24)
    techo(p, (cx, cz), 5.2, 5.5, 7.4, 12, ("Lona roja", "Lona blanca"))
    p.icosfera((cx, 7.55, cz), (0.25, 0.3, 0.25), "Aro de la rueda")
    for i in range(24):
        a = 2 * math.pi * i / 24
        p.icosfera((cx + 5.5 * math.cos(a), 4.9, cz + 5.5 * math.sin(a)), (0.1, 0.1, 0.1), "Bombilla", subdivisiones=1)
    mats = ("Lona blanca", "Pintura rosa", "Aro de la rueda", "Pintura azul")
    for i in range(12):
        a = 2 * math.pi * i / 12
        x, z, y = cx + 3.8 * math.cos(a), cz + 3.8 * math.sin(a), 0.42 + (0.35 if i % 2 else 0.0)
        p.tubo((x, 0.42, z), (x, 4.97, z), 0.04, "Acero", 6, False)
        colocar(p, construir_caballo, (x, y, z), -a, mat=mats[i % 4])
    return p.objeto()


def feria_atracciones():
    p = Pieza("FeriaAtracciones")
    mats = ("Gondolas", "Pintura azul", "Aro de la rueda", "Pintura verde")

    # Sillas voladoras
    cx, cz = 34.0, -22.0
    p.tubo((cx, 0, cz), (cx, 0.4, cz), 3.6, "Madera", 20)
    p.tubo((cx, 0.4, cz), (cx, 8.4, cz), 0.7, "Pintura azul", 12, True, 0.4)
    p.tubo((cx, 8.0, cz), (cx, 8.5, cz), 4.0, "Aro de la rueda", 20)
    techo(p, (cx, cz), 8.5, 4.1, 10.0, 10, ("Lona roja", "Lona blanca"))
    p.icosfera((cx, 10.2, cz), (0.3, 0.3, 0.3), "Bombilla")
    for i in range(12):
        a = 2 * math.pi * i / 12
        d, t = (math.cos(a), math.sin(a)), (-math.sin(a), math.cos(a))
        for s in (-1, 1):
            p.tubo((cx + 3.7 * d[0] + s * 0.33 * t[0], 8.0, cz + 3.7 * d[1] + s * 0.33 * t[1]),
                   (cx + 5.0 * d[0] + s * 0.33 * t[0], 3.72, cz + 5.0 * d[1] + s * 0.33 * t[1]),
                   0.015, "Acero", 4, False)
        colocar(p, construir_silla_giro, (cx + 5.0 * d[0], 3.55, cz + 5.0 * d[1]), -a, mat=mats[i % 4])

    # Torre de caída
    cx, cz = 37.0, -6.0
    p.caja((cx, 0.25, cz), (3.4, 0.5, 3.4), "Acera")
    for sx in (-1, 1):
        for sz in (-1, 1):
            p.tubo((cx + sx * 0.8, 0.5, cz + sz * 0.8), (cx + sx * 0.8, 16, cz + sz * 0.8), 0.11, "Pintura verde", 6, False)
    for y in range(2, 16, 2):
        for k in range(4):
            a, b = [(1, 1), (1, -1), (-1, -1), (-1, 1)][k], [(1, 1), (1, -1), (-1, -1), (-1, 1)][(k + 1) % 4]
            p.tubo((cx + a[0] * 0.8, y, cz + a[1] * 0.8), (cx + b[0] * 0.8, y, cz + b[1] * 0.8), 0.04, "Pintura verde", 4, False)
    p.caja((cx, 16.3, cz), (2.4, 0.6, 2.4), "Gondolas")
    p.tubo((cx, 16.6, cz), (cx, 17.4, cz), 0.12, "Baranda", 6)
    p.icosfera((cx, 17.7, cz), (0.3, 0.3, 0.3), "Bombilla")
    p.tubo((cx, 5.0, cz), (cx, 5.25, cz), 1.35, "Aro de la rueda", 16)
    for i in range(8):
        a = 2 * math.pi * i / 8
        colocar(p, construir_silla_giro, (cx + 1.75 * math.cos(a), 5.1, cz + 1.75 * math.sin(a)),
                math.pi / 2 - a, mat=mats[i % 4])

    # Tazas giratorias
    cx, cz = -22.0, -40.0
    p.tubo((cx, 0, cz), (cx, 0.3, cz), 6.5, "Acera", 24)
    p.tubo((cx, 0.3, cz), (cx, 4.0, cz), 0.6, "Pintura verde", 12)
    techo(p, (cx, cz), 4.0, 3.4, 5.4, 8, ("Lona roja", "Lona blanca"))
    for i, (plato, taza) in enumerate((("Aro de la rueda", "Pintura rosa"), ("Pintura azul", "Gondolas"),
                                       ("Pintura verde", "Aro de la rueda"))):
        a = 2 * math.pi * i / 3 + 0.3
        d = (math.cos(a), math.sin(a))
        x, z = cx + 3.6 * d[0], cz + 3.6 * d[1]
        p.tubo((x, 0.3, z), (x, 0.42, z), 2.3, plato, 16)
        p.tubo((x, 0.42, z), (x, 1.2, z), 0.95, taza, 12, True, 1.15)
        p.tubo((x, 1.2, z), (x, 1.22, z), 0.9, "Lona blanca", 12)
        p.caja((x + 1.2 * d[0], 0.85, z + 1.2 * d[1]), (0.14, 0.4, 0.14), taza)
        p.tubo((x, 1.22, z), (x, 1.5, z), 0.05, "Acero", 5)
        p.tubo((x - 0.25, 1.5, z), (x + 0.25, 1.5, z), 0.03, "Acero", 5)
    return p.objeto()


def feria_puestos():
    p = Pieza("FeriaPuestos")
    cuerpos = ["Pintura azul", "Pintura verde", "Pintura rosa", "Aro de la rueda"]
    # Junto al camino (|x| 5..9) y alrededor de la explanada.
    puestos = [(-7, -17, math.pi / 2), (7, -22, -math.pi / 2), (-7, -30, math.pi / 2), (7, -37, -math.pi / 2),
               (-28, -6, math.pi / 2), (28, -8, -math.pi / 2)]
    puestos += [(x, z, hacia(x, z)) for x, z in ((22, -24), (-18, -34))]
    for i, (x, z, g) in enumerate(puestos):
        colocar(p, construir_puesto, (x, 0, z), g, cuerpo=cuerpos[i % 4])
    colocar(p, construir_caseta, (6.5, 0, -14), -math.pi / 2)
    for x, z, g in ((-4.2, -12, math.pi / 2), (4.2, -26, -math.pi / 2), (-4.2, -35, math.pi / 2),
                    (-24, -20, hacia(-24, -20)), (20, -14, hacia(20, -14))):
        colocar(p, construir_banco, (x, 0, z), g)
    for x, z in ((4.2, -12.8), (-4.2, -26), (-4.2, -13.2), (4.2, -33)):
        colocar(p, construir_papelera, (x, 0, z))
    # Guirnaldas a lo largo del camino (por fuera de |x| < 4).
    banderas = ("Lona roja", "Aro de la rueda", "Pintura azul", "Pintura verde", "Lona blanca")
    for x in (-4.3, 4.3):
        zs = [-8 - 8 * k for k in range(5)]
        for z in zs:
            p.tubo((x, 0, z), (x, 4.2, z), 0.06, "Baranda", 6)
        for z0, z1 in zip(zs, zs[1:]):
            guirnalda(p, (x, 4.1, z0), (x, 4.1, z1), 0.6, banderas)
    # Valla baja al final del camino, con paso libre.
    for lado in (-1, 1):
        xs = [lado * (3 + 1.5 * k) for k in range(12)]
        for x in xs:
            p.caja((x, 0.45, -43.5), (0.1, 0.9, 0.1), "Madera")
        for y in (0.4, 0.75):
            p.tubo((xs[0], y, -43.5), (xs[-1], y, -43.5), 0.03, "Madera", 4, False)
    return p.objeto()


def farol():
    p = Pieza("Farol")
    construir_farol(p)
    return p.objeto()


# ---------------------------------------------------------------- Cielo

def cielo():
    azar = random.Random(11)
    p = Pieza("Nubes")
    for i in range(12):
        a, r, y = 2 * math.pi * (i + azar.uniform(-0.3, 0.3)) / 12, azar.uniform(150, 350), azar.uniform(110, 170)
        cx, cz = r * math.cos(a), r * math.sin(a)
        g, L = azar.uniform(0, math.pi), azar.uniform(16, 28)
        n = 3 + i % 2
        for k in range(n):
            t = (k - (n - 1) / 2) * L * 0.85
            tam = L * azar.uniform(0.65, 1.0) * (1.0 if 0 < k < n - 1 else 0.75)
            p.icosfera((cx + t * math.cos(g), y + azar.uniform(0, 4) + (0 if 0 < k < n - 1 else -1.5), cz + t * math.sin(g)),
                       (tam, tam * 0.5, tam * 0.8), "Nube", 0.15, azar.uniform(0, 50))
    return p.objeto()


# ---------------------------------------------------------------- Paisaje

def borde_roca(x):
    # Igual que 'borde' dentro de roca().
    return 1.6 * ruido(x, 0, 14) * min(1.0, max(0.0, (abs(x) - 3) / 6))


def altura_cima(x, z):
    """Altura de la cara superior de Roca (sin la pradera bajo 0,9 m) en coordenadas locales."""
    t = (z + 34.0) / (borde_roca(x) + 34.0)
    lejos = min(1.0, max(0.0, (math.hypot(x, z) - 5) / 8)) * (1 - t)
    return 0.9 * lejos * ruido(x, z, 11)


def libre_valle(x, z):
    """Fuera del río (z = 35, ancho 8) y de los volúmenes de roca de ambos acantilados."""
    if abs(z - 35) < 6.5 or (abs(x) < 70 and not 14 <= z <= 56):
        return False
    return -35 <= z <= 105


RESERVAS = [(30, 18, 9), (36, 21, 3), (-25, 35, 6), (31, 27, 10)]


def punto_valle(azar, ocupados, sep, margen=0.0):
    while True:
        x, z = azar.uniform(-120, 120), azar.uniform(-35, 105)
        if not libre_valle(x, z) or any(math.hypot(x - a, z - b) < r + margen for a, b, r in RESERVAS):
            continue
        if all(math.hypot(x - a, z - b) > sep for a, b in ocupados):
            ocupados.append((x, z))
            return x, z


def valle_arboles():
    azar = random.Random(23)
    p = Pieza("ValleArboles")
    ocupados = []
    for _ in range(70):
        x, z = punto_valle(azar, ocupados, 5.0, 3.0)
        s = azar.uniform(1.1, 2.0)
        arbol(p, azar, Vector((x, -0.1, z)), s, azar.random() < 0.55, 3 if azar.random() < 0.5 else 4)
    for _ in range(26):
        x, z = punto_valle(azar, ocupados, 3.0, 1.0)
        r = azar.uniform(0.7, 1.3)
        p.icosfera((x, 0.3 * r, z), (r, 0.7 * r, r), "Follaje", 0.25, azar.uniform(0, 50))
    return p.objeto()


def valle_detalles():
    azar = random.Random(31)
    p = Pieza("ValleDetalles")
    ocupados = []
    for _ in range(24):
        x, z = punto_valle(azar, ocupados, 4.0)
        a = azar.uniform(0.5, 2.0)
        p.icosfera((x, 0.3 * a, z), (a, 0.6 * a, 0.85 * a), "Piedra", 0.35, azar.uniform(0, 50))

    # Pasarela sobre el río en x = -25.
    x0 = -25.0
    for i in range(22):
        p.caja((x0, 0.8, 29.65 + 0.5 * i), (1.6, 0.06, 0.46), "Madera")
    for s in (-1, 1):
        p.viga((x0 + s * 0.6, 0.7, 29.5), (x0 + s * 0.6, 0.7, 40.5), 0.15, 0.2, "Madera oscura")
        for z in (30.5, 39.5):
            p.tubo((x0 + s * 0.7, -0.8, z), (x0 + s * 0.7, 0.7, z), 0.12, "Madera oscura", 6)
        for k in range(6):
            z = 29.8 + 2.08 * k
            p.tubo((x0 + s * 0.78, 0.8, z), (x0 + s * 0.78, 1.8, z), 0.05, "Madera oscura", 6)
        for y in (1.3, 1.8):
            p.tubo((x0 + s * 0.78, y, 29.8), (x0 + s * 0.78, y, 40.2), 0.035, "Madera oscura", 5, False)
    for z in (29.1, 40.9):
        p.caja((x0, 0.3, z), (1.6, 0.6, 0.5), "Madera")

    colocar(p, construir_cabana, (30, 0, 18), 0.0)
    colocar(p, construir_mesa_picnic, (36, 0, 21), 0.4)
    # Cerca delante de la cabaña, con un hueco para la puerta.
    for k in range(13):
        x = 22 + 1.5 * k
        if abs(x - 31) > 1.2:
            p.caja((x, 0.5, 27), (0.1, 1.0, 0.1), "Madera")
    for y in (0.45, 0.85):
        p.tubo((22, y, 27), (29.6, y, 27), 0.03, "Madera", 4, False)
        p.tubo((32.4, y, 27), (40, y, 27), 0.03, "Madera", 4, False)

    flores = ("Gondolas", "Aro de la rueda", "Pintura rosa", "Lona blanca")
    centros = [(25, 24), (35, 15), (27, 12)]
    for _ in range(3):
        centros.append(punto_valle(azar, ocupados, 8.0, 3.0))
    for cx, cz in centros:
        for k in range(10):
            fx, fz = cx + azar.uniform(-2.0, 2.0), cz + azar.uniform(-2.0, 2.0)
            p.icosfera((fx, 0.12, fz), (0.12, 0.1, 0.12), flores[k % 4], subdivisiones=1)
    return p.objeto()


def montana(p, cx, cz, R, H, semilla):
    nr, ns = 6, 20

    def punto(t, j):
        a = 2 * math.pi * j / ns
        irregular = 1 + 0.2 * ruido(cx + R * math.cos(a) + semilla, cz + R * math.sin(a), 60)
        x, z = cx + R * (1 - t) * irregular * math.cos(a), cz + R * (1 - t) * irregular * math.sin(a)
        y = -3.0 if t == 0 else -3 + (H + 3) * t ** 0.85 * (1 + 0.3 * ruido(x + semilla, z, 45))
        return (x, y, z)

    filas = [[punto(k / nr, j) for j in range(ns + 1)] for k in range(nr)]
    p.malla(filas[:4], "Roca montana", (0, 1, 0))
    arriba = "Pradera" if H < 110 else "Piedra"
    p.malla(filas[3:], arriba, (0, 1, 0))
    for j in range(ns):
        p.tri([filas[-1][j], filas[-1][j + 1], (cx, H, cz)], arriba, (0, 1, 0))


def montanas():
    azar = random.Random(41)
    p = Pieza("Montanas")
    p.metros_por_textura = 30.0
    n = 16
    for i in range(n):
        a, r = 2 * math.pi * (i + azar.uniform(-0.3, 0.3)) / n, azar.uniform(220, 400)
        montana(p, r * math.cos(a), 35 + r * math.sin(a), azar.uniform(90, 150), azar.uniform(70, 170), azar.uniform(0, 100))
    return p.objeto()


def cumbre_detalles():
    """Coordenadas locales del acantilado de salida; se copia girada 180 grados en el de llegada."""
    azar = random.Random(53)
    p = Pieza("CumbreDetalles")
    ocupados = [(0, 0), (-3.5, -3.5), (3.5, -3.5), (6, -5), (-5, -4), (-14, -11)]

    def lugar(xmin, xmax, zmin, zmax, sep):
        while True:
            x, z = azar.uniform(xmin, xmax), azar.uniform(zmin, zmax)
            if abs(x) < 3 and z > -3:
                continue
            if all(math.hypot(x - a, z - b) > sep for a, b in ocupados):
                ocupados.append((x, z))
                return x, z

    for _ in range(6):
        x, z = lugar(-40, 40, -30, -8, 6)
        arbol(p, azar, Vector((x, altura_cima(x, z) - 0.1, z)), azar.uniform(0.6, 0.95), azar.random() < 0.55)
    for _ in range(8):
        x, z = lugar(-40, 40, -30, -5, 3)
        r = azar.uniform(0.6, 1.0)
        p.icosfera((x, altura_cima(x, z) + 0.25 * r, z), (r, 0.6 * r, r), "Follaje", 0.25, azar.uniform(0, 50))
    for _ in range(7):
        x, z = lugar(-40, 40, -30, -4, 3)
        a = azar.uniform(0.4, 1.1)
        p.icosfera((x, altura_cima(x, z) + 0.15 * a, z), (a, 0.55 * a, 0.8 * a), "Piedra", 0.35, azar.uniform(0, 50))
    colocar(p, construir_banco, (6, altura_cima(6, -5), -5), 0.0)
    colocar(p, construir_letrero, (-5, altura_cima(-5, -4), -4), 0.0)
    colocar(p, construir_cabana, (-14, altura_cima(-14, -11), -11), 0.0, 0.65)
    faroles = []
    for x in (-3.5, 3.5):
        y = altura_cima(x, -3.5)
        colocar(p, construir_farol, (x, y, -3.5), 0.0, 0.9)
        faroles.append((x, round(y + 3.75 * 0.9, 3), -3.5))
    print("CumbreDetalles bombillas (x, y, z locales):", faroles)
    return p.objeto()


# ---------------------------------------------------------------- Mobiliario

def construir_sillon(p):
    p.caja((0, 0.25, 0), (0.85, 0.4, 0.85), "Tela verde")
    p.caja((0, 0.55, 0.05), (0.6, 0.16, 0.6), "Pintura verde")
    p.caja((0, 0.7, -0.37), (0.85, 0.8, 0.12), "Tela verde")
    for s in (-1, 1):
        p.caja((s * 0.36, 0.5, 0.05), (0.14, 0.3, 0.7), "Tela verde")


def construir_silla_comedor(p):
    p.caja((0, 0.45, 0), (0.42, 0.04, 0.42), "Madera")
    for x in (-0.19, 0.19):
        for z in (-0.19, 0.19):
            p.caja((x, 0.22, z), (0.04, 0.44, 0.04), "Madera oscura")
    p.caja((0, 0.75, -0.2), (0.42, 0.5, 0.04), "Madera")


def construir_estante(p):
    azar = random.Random(3)
    p.caja((0, 1.0, -0.16), (1.36, 2.0, 0.02), "Madera oscura")
    for s in (-1, 1):
        p.caja((s * 0.68, 1.0, 0), (0.04, 2.0, 0.34), "Madera oscura")
    for y in (0.04, 0.5, 0.95, 1.4, 1.98):
        p.caja((0, y, 0), (1.36, 0.03, 0.34), "Madera oscura")
    colores = ("Gondolas", "Pintura azul", "Pintura verde", "Aro de la rueda", "Lona blanca", "Pintura rosa", "Lona roja")
    for base in (0.055, 0.515, 0.965, 1.415):
        x = -0.62
        while x < 0.58:
            w, h = azar.uniform(0.03, 0.07), azar.uniform(0.2, 0.34)
            p.caja((x + w / 2, base + h / 2, -0.02), (w, h, 0.22), azar.choice(colores))
            x += w + 0.004
            if azar.random() < 0.08:
                x += 0.12


def construir_tele(p):
    p.caja((0, 0.25, 0), (1.6, 0.5, 0.45), "Madera oscura")
    for x in (-0.4, 0.4):
        p.caja((x, 0.25, 0.226), (0.7, 0.4, 0.01), "Madera")
    p.caja((0, 0.52, 0), (0.6, 0.03, 0.25), "Baranda")
    p.caja((0, 0.6, 0), (0.12, 0.14, 0.08), "Baranda")
    p.caja((0, 1.0, 0), (1.3, 0.78, 0.05), "Baranda")
    p.caja((0, 1.0, 0.03), (1.24, 0.7, 0.012), "Pantalla")


def construir_cuadro(p, ancho=1.0, alto=0.7, tela="Pintura azul", detalle="Aro de la rueda"):
    p.caja((0, 0, 0), (ancho, alto, 0.03), "Madera oscura")
    p.caja((0, 0, 0.012), (ancho - 0.12, alto - 0.12, 0.02), tela)
    p.caja((-ancho * 0.12, alto * 0.08, 0.025), (ancho * 0.3, alto * 0.3, 0.01), detalle)


def mobiliario():
    p = Pieza("Mobiliario")
    # Sofá contra la pared izquierda, de cara a +X.
    p.caja((-3.5, 0.28, -3.0), (0.9, 0.46, 2.2), "Tela")
    p.caja((-3.82, 0.7, -3.0), (0.2, 0.8, 2.2), "Tela")
    for s in (-1, 1):
        p.caja((-3.5, 0.5, -3.0 + s * 1.0), (0.9, 0.6, 0.2), "Tela")
        p.caja((-3.45, 0.58, -3.0 + s * 0.35), (0.6, 0.16, 0.6), "Pintura azul")
        p.caja((-3.68, 0.8, -3.0 + s * 0.8), (0.12, 0.35, 0.35), "Lona roja" if s < 0 else "Aro de la rueda")
    for z in (-4.0, -2.0):
        for x in (-3.9, -3.1):
            p.caja((x, 0.025, z), (0.06, 0.05, 0.06), "Madera oscura")
    # Mesa de centro con alfombra.
    p.caja((-2.4, 0.01, -3.0), (1.9, 0.02, 2.6), "Alfombra")
    p.caja((-2.4, 0.4, -3.0), (0.7, 0.05, 1.2), "Madera")
    p.caja((-2.4, 0.15, -3.0), (0.6, 0.03, 1.1), "Madera oscura")
    for x in (-2.7, -2.1):
        for z in (-3.55, -2.45):
            p.caja((x, 0.2, z), (0.05, 0.4, 0.05), "Madera oscura")
    p.caja((-2.4, 0.445, -3.2), (0.2, 0.04, 0.28), "Gondolas")
    p.tubo((-2.4, 0.425, -2.7), (-2.4, 0.52, -2.7), 0.06, "Ceramica", 8, True, 0.05)
    colocar(p, construir_sillon, (-3.1, 0, -5.2), math.pi / 4)
    colocar(p, construir_estante, (2.5, 0, -5.82), 0.0)
    colocar(p, construir_tele, (3.74, 0, -3.2), -math.pi / 2)
    # Comedor.
    p.caja((2.9, 0.74, -1.0), (0.9, 0.05, 0.9), "Madera")
    for x in (2.55, 3.25):
        for z in (-1.35, -0.65):
            p.caja((x, 0.36, z), (0.06, 0.72, 0.06), "Madera oscura")
    colocar(p, construir_silla_comedor, (2.9, 0, -1.95), 0.0)
    colocar(p, construir_silla_comedor, (1.95, 0, -1.0), math.pi / 2)
    # Lámpara de pie.
    x, z = -3.6, -0.8
    p.tubo((x, 0, z), (x, 0.03, z), 0.2, "Baranda", 12)
    p.tubo((x, 0.03, z), (x, 1.55, z), 0.025, "Baranda", 6, False)
    p.tubo((x, 1.5, z), (x, 1.95, z), 0.27, "Lona blanca", 12, True, 0.17)
    p.icosfera((x, 1.97, z), (0.08, 0.06, 0.08), "Bombilla", subdivisiones=1)
    # Planta en maceta.
    x, z = 3.5, -5.5
    p.tubo((x, 0, z), (x, 0.42, z), 0.2, "Ceramica", 10, True, 0.27)
    p.tubo((x, 0.42, z), (x, 0.47, z), 0.29, "Ceramica", 10)
    p.tubo((x, 0.47, z), (x, 0.85, z), 0.03, "Corteza", 5, False)
    for dx, dy, dz, r in ((0, 0.9, 0, 0.3), (0.12, 1.2, 0.05, 0.22), (-0.1, 1.15, -0.1, 0.2)):
        p.icosfera((x + dx, dy, z + dz), (r, r, r), "Follaje", 0.2, dx * 7)
    # Cuadros separados 1,5 cm de la pared.
    colocar(p, construir_cuadro, (-3.97, 1.6, -3.0), math.pi / 2, ancho=1.1, alto=0.75)
    colocar(p, construir_cuadro, (-1.0, 1.7, -5.97), 0.0, tela="Pintura verde", detalle="Lona blanca")
    colocar(p, construir_cuadro, (3.97, 2.05, -3.2), -math.pi / 2, ancho=0.8, alto=0.5, tela="Pintura rosa", detalle="Lona roja")
    # Lámpara de techo: plato pegado al techo y difusor de luz.
    p.tubo((0, 2.93, -3), (0, 2.99, -3), 0.31, "Baranda", 16)
    p.icosfera((0, 2.92, -3), (0.27, 0.07, 0.27), "Bombilla")
    return p.objeto()


# ---------------------------------------------------------------- Avatar del paciente

def elipsoide(p, c, r, mat, sub=2, ymin=None):
    """Elipsoide liso (sub 2 = 80 triángulos, sub 3 = 320). 'ymin' aplana el fondo (suela)."""
    base = bmesh.new()   # esfera unitaria aparte: así se copian solo sus vértices y caras
    bmesh.ops.create_icosphere(base, subdivisions=sub, radius=1.0)
    nuevos = []
    for v in base.verts:
        q = Vector((c[0] + v.co.x * r[0], c[1] + v.co.y * r[1], c[2] + v.co.z * r[2]))
        if ymin is not None:
            q.y = max(q.y, ymin)
        v.index = len(nuevos)
        nuevos.append(p.bm.verts.new(q))
    for cara in base.faces:
        p.bm.faces.new([nuevos[v.index] for v in cara.verts])
    base.free()
    p._marcar(nuevos, mat, True)


def faja(p, y0, y1, rx, rz, mat, lados=12):
    """Cilindro vertical de sección elíptica (cinturón, cuello de la camisa)."""
    res = bmesh.ops.create_cone(p.bm, cap_ends=True, segments=lados, radius1=rx, radius2=rx, depth=1.0)
    for v in res["verts"]:
        v.co = Vector((v.co.x, y0 + (v.co.z + 0.5) * (y1 - y0), v.co.y * rz / rx))
    p._marcar(res["verts"], mat, False)


def avatar():
    """Cuerpo sin cabeza (la cámara es la cabeza), 1,70 m, pies en y = 0, de frente a +Z, brazos colgando.
    Cada pieza tiene su origen en la articulación proximal. Izquierda = -X (sufijo I), derecha = +X (D).
    Los extremos distales llevan una bola que tapa la unión con el segmento siguiente al flexionar."""
    cadera, torso = Pieza("AvatarCadera"), Pieza("AvatarTorso")
    elipsoide(cadera, (0, 0.99, 0), (0.165, 0.13, 0.115), "Pantalon", 2)
    faja(cadera, 1.0, 1.05, 0.168, 0.12, "Zapatos")
    for s in (-1, 1):
        elipsoide(cadera, (s * 0.10, 0.92, 0), (0.09, 0.09, 0.09), "Pantalon", 2)
    elipsoide(torso, (0, 1.29, 0), (0.17, 0.20, 0.115), "Camisa", 3)
    elipsoide(torso, (0, 1.12, 0), (0.15, 0.15, 0.105), "Camisa", 2)
    elipsoide(torso, (0, 1.41, 0), (0.21, 0.065, 0.09), "Camisa", 2)
    for s in (-1, 1):
        elipsoide(torso, (s * 0.19, 1.42, 0), (0.062, 0.062, 0.062), "Camisa", 2)
    faja(torso, 1.465, 1.495, 0.06, 0.06, "Camisa", 10)
    torso.tubo((0, 1.44, 0), (0, 1.54, 0), 0.045, "Piel", 8)
    piezas = [cadera.objeto(pivote=(0, 0.95, 0)), torso.objeto(pivote=(0, 1.0, 0))]

    for s, lado in ((-1, "I"), (1, "D")):
        x = s * 0.19
        brazo, antebrazo, mano = Pieza("AvatarBrazo" + lado), Pieza("AvatarAntebrazo" + lado), Pieza("AvatarMano" + lado)
        brazo.tubo((x, 1.42, 0), (x, 1.13, 0), 0.052, "Camisa", 12, False, 0.043)
        elipsoide(brazo, (x, 1.13, 0), (0.046,) * 3, "Camisa", 2)
        antebrazo.tubo((x, 1.13, 0), (x, 0.88, 0), 0.042, "Camisa", 12, True, 0.034)
        elipsoide(mano, (x, 0.88, 0), (0.03,) * 3, "Piel", 2)
        elipsoide(mano, (x, 0.79, 0), (0.022, 0.09, 0.045), "Piel", 2)       # palma, hacia el cuerpo
        elipsoide(mano, (x, 0.82, 0.05), (0.017, 0.035, 0.02), "Piel", 2)    # pulgar hacia +Z
        piezas += [brazo.objeto(pivote=(x, 1.42, 0)), antebrazo.objeto(pivote=(x, 1.13, 0)),
                   mano.objeto(pivote=(x, 0.88, 0))]

    for s, lado in ((-1, "I"), (1, "D")):
        x = s * 0.10
        muslo, pierna, pie = Pieza("AvatarMuslo" + lado), Pieza("AvatarPierna" + lado), Pieza("AvatarPie" + lado)
        muslo.tubo((x, 0.92, 0), (x, 0.49, 0), 0.085, "Pantalon", 12, False, 0.066)
        elipsoide(muslo, (x, 0.49, 0), (0.067,) * 3, "Pantalon", 2)
        pierna.tubo((x, 0.49, 0), (x, 0.08, 0), 0.062, "Pantalon", 12, False, 0.046)
        elipsoide(pierna, (x, 0.08, 0), (0.047,) * 3, "Pantalon", 2)
        elipsoide(pie, (x, 0.055, 0.08), (0.052, 0.055, 0.13), "Zapatos", 3, ymin=0.0)
        piezas += [muslo.objeto(pivote=(x, 0.92, 0)), pierna.objeto(pivote=(x, 0.49, 0)),
                   pie.objeto(pivote=(x, 0.08, 0))]
    return piezas


# ---------------------------------------------------------------- Panorama y bosque lejanos

PANO_R, PANO_COLS, PANO_Y0 = 420.0, 720, -2.0
_PERFIL = {}


def perfil_panorama():
    """Silueta del aro: alturas de borde izquierdo/derecho de cada columna, tipo y id (para pintar la textura).
    Tipos: 0 loma o campo, 1 bosque, 2 pared, 3 pared con techo (sobre 'techo'), 4 tanque de agua."""
    if _PERFIL:
        return _PERFIL
    azar, N = random.Random(61), PANO_COLS
    fase = [azar.uniform(0, 2 * math.pi) for _ in range(12)]
    hv = []
    for j in range(N):
        a = 2 * math.pi * j / N
        hv.append(max(3.0, 11 + 4.5 * math.sin(2 * a + fase[0]) + 3.5 * math.sin(3 * a + fase[1])
                      + 2.5 * math.sin(5 * a + fase[2]) + 1.8 * math.sin(8 * a + fase[3])
                      + 1.0 * math.sin(13 * a + fase[4]) + 0.6 * math.sin(21 * a + fase[5])))
    campo, bosque = [False] * N, [False] * N
    for j in range(N):
        a = 2 * math.pi * j / N
        campo[j] = math.sin(3 * a + fase[6]) + 0.5 * math.sin(7 * a + fase[7]) < -0.8
        bosque[j] = not campo[j] and math.sin(4 * a + fase[8]) + 0.7 * math.sin(11 * a + fase[9]) > 0.3
        if campo[j]:
            hv[j] = 3.0 + 0.2 * (hv[j] - 3.0)
    for j in range(N):   # copas: dientes de sierra irregulares
        if bosque[j]:
            hv[j] += azar.uniform(3, 5.5) if j % 2 == 0 else azar.uniform(1.5, 3)
    c1 = azar.randrange(N)
    c2 = (c1 + azar.randrange(240, 480)) % N
    pueblos = [(c1, 42, "iglesia"), (c2, 32, "tanque")]
    for c0, largo, _ in pueblos:   # terreno plano bajo el pueblo
        for j in range(c0 - 1, c0 + largo + 2):
            hv[j % N], bosque[j % N] = 4.5, False
    hv.append(hv[0])
    bosque.append(bosque[0])
    TL, TR = [hv[i] for i in range(N)], [hv[i + 1] for i in range(N)]
    tipo = [1 if bosque[i] and bosque[i + 1] else 0 for i in range(N)]
    ident, techo_y = [0] * N, [0.0] * N
    for c0, largo, especial in pueblos:
        c, k = 0, 0
        while c < largo:
            k += 1
            i = (c0 + c) % N
            if especial == "iglesia" and c == 20:       # torre de la iglesia con remate piramidal
                for d, (a, b) in enumerate(((26, 40), (40, 26))):
                    j = (i + d) % N
                    TL[j], TR[j], tipo[j], ident[j], techo_y[j] = a, b, 3, 900 + k, 26.0
                c += 2
                continue
            if especial == "tanque" and c == 14:        # tanque elevado sobre patas
                for d, (a, b) in enumerate(((30, 33), (33, 33), (33, 33), (33, 30))):
                    j = (i + d) % N
                    TL[j], TR[j], tipo[j], ident[j] = a, b, 4, 700
                c += 4
                continue
            ancho = min(azar.choice((2, 3, 3, 4)), largo - c)
            alto = azar.uniform(8, 22)
            if ancho == 2 and azar.random() < 0.4:      # casa de techo a dos aguas
                for d, (a, b) in enumerate(((alto, alto + 4), (alto + 4, alto))):
                    j = (i + d) % N
                    TL[j], TR[j], tipo[j], ident[j], techo_y[j] = a, b, 3, k, alto
            else:
                for d in range(ancho):
                    j = (i + d) % N
                    TL[j] = TR[j] = alto
                    tipo[j], ident[j] = 2, k
            c += ancho
    _PERFIL.update(TL=np.array(TL), TR=np.array(TR), tipo=np.array(tipo), ident=np.array(ident),
                   techo=np.array(techo_y), altura=float(math.ceil(max(max(TL), max(TR)))))
    return _PERFIL


def pintar_panorama(carpeta):
    """Panorama.png (4096 x 512): u = ángulo, v = altura de PANO_Y0 a 'altura'. Con bruma y sombreado ya
    pintados (se ve sin luz). La silueta sale de los mismos datos que la malla."""
    pf = perfil_panorama()
    N, W, H = PANO_COLS, 4096, 512
    azar = np.random.default_rng(91)

    def ruido2d(exponente):
        f = np.hypot(np.fft.fftfreq(H)[:, None] * 1.0, np.fft.fftfreq(W)[None, :] * 0.25)
        f[0, 0] = 1.0
        c = np.fft.ifft2((azar.standard_normal((H, W)) + 1j * azar.standard_normal((H, W))) / f ** exponente).real
        return (c - c.min()) / (c.max() - c.min()) - 0.5

    u = (np.arange(W) + 0.5) / W
    col = np.minimum((u * N).astype(int), N - 1)
    fr = u * N - col
    yt = pf["TL"][col] + (pf["TR"][col] - pf["TL"][col]) * fr
    tipo, ident, techo = pf["tipo"][col], pf["ident"][col], pf["techo"][col]
    y = PANO_Y0 + (np.arange(H)[:, None] + 0.5) / H * (pf["altura"] - PANO_Y0)
    prof = yt[None, :] - y                      # metros bajo el borde superior
    dentro = prof > 0
    cerca = np.clip(1 - prof / 22, 0, 1)[..., None]   # 1 en el borde: lo lejano se ve más claro
    ruido = ruido2d(1.2)[..., None]
    bruma = np.array([0.74, 0.82, 0.90])

    def color(*rgb):
        return np.broadcast_to(np.array(rgb), (H, W, 3)).copy()

    img = color(0.46, 0.60, 0.50) + 0.10 * ruido                       # lomas
    campo = (yt < 7.0)[None, :, None] & ((tipo == 0)[None, :, None])
    img = np.where(campo, color(0.62, 0.71, 0.48) + 0.08 * ruido + 0.02 * np.sin(y * 2.5)[..., None], img)
    arboles = (tipo == 1)[None, :, None] & (prof < 13)[..., None]
    img = np.where(arboles, color(0.23, 0.39, 0.29) + 0.16 * ruido, img)
    tinte = (0.9 + 0.1 * ((ident * 37) % 11) / 10.0)[None, :, None]
    pared = color(0.50, 0.57, 0.66) * tinte + 0.04 * ruido
    ventana = ((y % 3.0 > 0.9) & (y % 3.0 < 2.1) & (y > 2.5))[..., None] & ((fr > 0.28) & (fr < 0.72))[None, :, None] \
        & (prof > 1.2)[..., None]
    pared = np.where(ventana, pared * np.where(((ident * 7) % 3 == 0)[None, :, None], 1.10, 0.86), pared)
    es_pared = ((tipo == 2) | (tipo == 3))[None, :, None]
    img = np.where(es_pared, pared, img)
    tejado = (tipo == 3)[None, :, None] & (y > techo[None, :])[..., None]
    img = np.where(tejado, color(0.42, 0.43, 0.52) * tinte, img)
    tanque = (tipo == 4)[None, :, None]
    patas = (y < 26.0)[..., None] & ((fr < 0.12) | (fr > 0.88))[None, :, None]
    img = np.where(tanque & (y >= 26.0)[..., None], color(0.62, 0.68, 0.75) + 0.03 * ruido, img)
    img = np.where(tanque & (y < 26.0)[..., None], np.where(patas, color(0.40, 0.45, 0.53), bruma), img)
    mezcla = np.where(tipo == 0, 0.30, 0.22)[None, :, None] + 0.38 * cerca   # bruma, más fuerte hacia el borde
    img = img + (bruma - img) * np.clip(mezcla, 0, 1)
    img = np.where(dentro[..., None], img, bruma)
    rgba = np.concatenate([np.clip(img, 0, 1), np.ones((H, W, 1))], axis=2).astype(np.float32)
    imagen = bpy.data.images.new("Panorama", W, H)
    imagen.pixels.foreach_set(rgba.ravel())
    imagen.filepath_raw, imagen.file_format = os.path.join(carpeta, "Panorama.png"), "PNG"
    imagen.save()


def panorama():
    """Aro de 420 m con las caras hacia adentro y UV propias: u = ángulo, v = (y + 2) / (altura + 2)."""
    pf = perfil_panorama()
    N, p = PANO_COLS, Pieza("Panorama")
    p.uv_propio = True
    uv = p.bm.loops.layers.uv.new("UVMap")
    ymax = pf["altura"] - PANO_Y0
    verts = []
    for i in range(N):
        a0, a1 = 2 * math.pi * i / N, 2 * math.pi * (i + 1) / N
        izq, der = float(pf["TL"][i]), float(pf["TR"][i])
        q = [(PANO_R * math.cos(a0), PANO_Y0, PANO_R * math.sin(a0)), (PANO_R * math.cos(a1), PANO_Y0, PANO_R * math.sin(a1)),
             (PANO_R * math.cos(a1), der, PANO_R * math.sin(a1)), (PANO_R * math.cos(a0), izq, PANO_R * math.sin(a0))]
        vs = [p.bm.verts.new(c) for c in q]
        cara = p.bm.faces.new(vs)
        for lazo, uvs in zip(cara.loops, ((i / N, 0), ((i + 1) / N, 0), ((i + 1) / N, (der - PANO_Y0) / ymax),
                                          (i / N, (izq - PANO_Y0) / ymax))):
            lazo[uv].uv = uvs
        verts += vs
    p._marcar(verts, "Panorama", False)
    return p.objeto()


def bosque():
    """Cinturón de arboledas a 140-260 m: bolas de copa sobre troncos cortos y pinos de dos conos."""
    azar = random.Random(71)
    p = Pieza("Bosque")
    triangulos = 0
    while triangulos < 5600:
        a, r = azar.uniform(0, 2 * math.pi), azar.uniform(140, 260)
        for _ in range(azar.randint(3, 8)):   # un grupo: árboles a pocos metros del centro
            x = r * math.cos(a) + azar.uniform(-14, 14)
            z = r * math.sin(a) + azar.uniform(-14, 14)
            alto = azar.uniform(6, 14)
            base = Vector((x, -0.2, z))
            if azar.random() < 0.5:
                tope = base + Vector((0, alto * 0.45, 0))
                p.tubo(base, tope, 0.012 * alto + 0.15, "Corteza", 4, False)
                p.icosfera(tope + Vector((0, alto * 0.3, 0)), (alto * 0.38, alto * 0.36, alto * 0.38), "Follaje",
                           0.25, azar.uniform(0, 50), 2)
                triangulos += 88
            else:
                p.tubo(base, base + Vector((0, alto * 0.25, 0)), 0.15, "Corteza", 4, False)
                for k in range(2):
                    pie = base + Vector((0, alto * (0.2 + 0.32 * k), 0))
                    p.tubo(pie, pie + Vector((0, alto * 0.55, 0)), alto * (0.27 - 0.07 * k), "Follaje", 6, False, 0.0)
                triangulos += 20
    return p.objeto()


# ---------------------------------------------------------------- Árboles del parque

def parque_arboles():
    """Árboles y arbustos entre 45 y 120 m del centro de la feria, lejos de las atracciones y del camino."""
    azar = random.Random(83)
    p = Pieza("ParqueArboles")
    atracciones = [(-34, -18), (-22, -40), (34, -22), (37, -6)]
    puestos = [(-7, -17), (7, -22), (-7, -30), (7, -37), (-28, -6), (28, -8), (22, -24), (-18, -34), (6.5, -14)]
    ocupados = []

    def lugar(sep):
        while True:
            x, z = azar.uniform(-120, 120), azar.uniform(-120, 120)
            if not 45 <= math.hypot(x, z) <= 120:
                continue
            if abs(x) < 6 and -48 <= z <= 0:
                continue
            if any(math.hypot(x - a, z - b) < 12 for a, b in atracciones):
                continue
            if any(math.hypot(x - a, z - b) < 5 for a, b in puestos):
                continue
            if all(math.hypot(x - a, z - b) > sep for a, b in ocupados):
                ocupados.append((x, z))
                return x, z

    for _ in range(60):
        x, z = lugar(6.0)
        s = azar.uniform(0.9, 1.6)
        arbol(p, azar, Vector((x, -0.1, z)), s, azar.random() < 0.5, 2, 2)
    for _ in range(14):
        x, z = lugar(3.0)
        r = azar.uniform(0.7, 1.2)
        p.icosfera((x, 0.3 * r, z), (r, 0.7 * r, r), "Follaje", 0.25, azar.uniform(0, 50), 2)
    return p.objeto()


def exportar(nombre, objetos, carpeta=None):
    bpy.ops.object.select_all(action="DESELECT")
    for ob in objetos:
        ob.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(carpeta or CARPETA_FBX, nombre + ".fbx"), use_selection=True, object_types={"MESH"},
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
piezas_tirolesa = [roca(), *plataforma(), torre(), cable(), *polea()]
piezas_calma = zona_calma()
piezas_feria = [feria_carrusel(), feria_atracciones(), feria_puestos(), farol(), parque_arboles()]
piezas_cielo = [cielo()]
piezas_paisaje = [valle_arboles(), valle_detalles(), montanas(), cumbre_detalles()]
piezas_mobiliario = [mobiliario()]
piezas_avatar = avatar()
piezas_fondo = [panorama(), bosque()]
for ob in piezas_feria + piezas_cielo + piezas_paisaje + piezas_mobiliario + piezas_avatar + piezas_fondo:
    ob.hide_render = True   # las vistas de arriba no deben verlas
os.makedirs(CARPETA_FBX, exist_ok=True)
texturas(os.path.join(CARPETA_FBX, "Texturas"))
exportar("ZonaCalma", piezas_calma)
exportar("RuedaFortuna", piezas_rueda)
exportar("Tirolesa", piezas_tirolesa)
exportar("Feria", piezas_feria)
exportar("Cielo", piezas_cielo)
exportar("Paisaje", piezas_paisaje)
exportar("Mobiliario", piezas_mobiliario)
exportar("Fondo", piezas_fondo)
CARPETA_AVATAR = os.path.normpath(os.path.join(CARPETA_FBX, "..", "Resources", "Avatar"))
os.makedirs(CARPETA_AVATAR, exist_ok=True)
exportar("Avatar", piezas_avatar, CARPETA_AVATAR)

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
    roc, pl_piso, pl_est, pl_bar, tor, cab_le, pol, pol_rueda, pol_arnes = piezas_tirolesa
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

    # ---- Feria, cielo, paisaje y mobiliario
    def caja_vista(centro, medidas, material):
        q = Pieza("aux")
        q.caja(centro, medidas, material)
        return q.objeto()

    def solo(*grupos):
        for ob in escena.objects:
            ob.hide_render = True
        for g in grupos:
            for ob in g:
                ob.hide_render = False

    def suelo(cx, cz, w, d):
        return [caja_vista((cx, -0.05, cz), (w, 0.1, d), "Pradera")]

    camino = [caja_vista((0, 0.01, -22), (4, 0.02, 40), "Acera")]
    farol_ob = piezas_feria[3]
    feria = piezas_feria[:3]
    solo(feria, suelo(0, -30, 220, 220), camino, [rot, sop], fijas, extras)
    vista("feria_general", (0, 40, -100), (0, 6, -25), 28)
    vista("feria_carrusel", (-21, 6.5, -32), (-34, 3, -18))
    vista("feria_columpios", (20, 9, -38), (34, 5.5, -22))
    vista("feria_torre", (25, 9, -22), (37, 7, -6))
    vista("feria_tazas", (-10, 6, -52), (-22, 2, -40))
    vista("feria_puestos", (0, 6, -5), (0, 2, -30), 24)
    vista("feria_plaza", (-12, 5, -3), (-24, 1.5, -22), 24)
    solo([farol_ob], suelo(0, 0, 20, 20))
    vista("farol", (3.5, 2.4, -5.0), (0, 2.2, 0), 35)

    solo(piezas_cielo)
    vista("cielo_lado", (0, 30, 0), (0, 125, 300), 20)
    vista("cielo_arriba", (0.5, 700, 0), (0, 0, 0), 30)

    # Roca y plataforma de ambos acantilados a la altura que les da Unity.
    cumbre = piezas_paisaje[3]
    copias = [copia(roc, (0, 40, 0)), copia(roc, (0, 40, 70), math.pi)]
    for ob in (pl_piso, pl_est, pl_bar):
        copias += [copia(ob, (0, 40, 0)), copia(ob, (0, 40, 70), math.pi)]
    copias += [copia(cumbre, (0, 40, 0)), copia(cumbre, (0, 40, 70), math.pi)]
    rio = [caja_vista((0, -0.3, 35), (600, 0.1, 8), "Rio")]
    solo(piezas_paisaje[:3], copias, suelo(0, 35, 800, 800), rio)
    vista("paisaje_general", (110, 70, -60), (0, 20, 35), 28)
    vista("paisaje_arriba", (0.5, 450, 35), (0, 0, 35), 30)
    vista("paisaje_puente", (-17, 4, 24), (-25, 1, 35), 30)
    vista("paisaje_cabana", (20, 5, 8), (30, 2, 19), 30)
    vista("paisaje_cumbre", (14, 47, -19), (0, 40.5, -8), 35)
    vista("paisaje_cumbre2", (0, 44, 12), (0, 41, -14), 30)
    solo([piezas_paisaje[2]], suelo(0, 35, 1200, 1200))
    vista("montanas_lado", (0, 20, 35), (0, 60, 300), 20)
    vista("montanas_arriba", (0.5, 900, 35), (0, 0, 35), 30)

    paredes = [caja_vista((0, -0.05, -3), (8.2, 0.1, 6.2), "Piso de madera"),
               caja_vista((-4.05, 1.5, -3), (0.1, 3, 6.2), "Acera"), caja_vista((4.05, 1.5, -3), (0.1, 3, 6.2), "Acera"),
               caja_vista((0, 1.5, -6.05), (8.2, 3, 0.1), "Acera")]
    solo(piezas_mobiliario, paredes)
    vista("mobiliario_entrada", (0, 2.0, 2.2), (0, 1.0, -5), 18)
    vista("mobiliario_izq", (3.5, 2.4, 0.3), (-3, 0.7, -4), 22)
    vista("mobiliario_der", (-3.5, 2.4, 0.3), (3, 0.7, -3.5), 22)
    vista("mobiliario_arriba", (0, 9, -2.5), (0, 0, -3), 30)

    # ---- Avatar (de pie y con una pose de prueba) y fondo lejano
    piezas_avatar_sin_pose = {ob.name: ob for ob in piezas_avatar}
    solo(piezas_avatar, suelo(0, 0, 4, 4))
    vista("avatar_frente", (0, 0.9, 3.6), (0, 0.85, 0), 35)
    vista("avatar_lado", (3.6, 0.9, 0), (0, 0.85, 0), 35)
    vista("avatar_3_4", (2.2, 1.3, 2.6), (0, 0.8, 0), 35)
    bpy.context.view_layer.update()
    av = piezas_avatar_sin_pose
    for hijo, padre in (("AvatarAntebrazoD", "AvatarBrazoD"), ("AvatarManoD", "AvatarAntebrazoD"),
                        ("AvatarPiernaI", "AvatarMusloI"), ("AvatarPieI", "AvatarPiernaI")):
        av[hijo].parent = av[padre]
        av[hijo].matrix_parent_inverse = av[padre].matrix_world.inverted()
    av["AvatarBrazoD"].rotation_euler.x = math.radians(-50)
    av["AvatarAntebrazoD"].rotation_euler.x = math.radians(-80)
    av["AvatarMusloI"].rotation_euler.x = math.radians(-50)
    av["AvatarPiernaI"].rotation_euler.x = math.radians(70)
    vista("avatar_pose", (-2.4, 1.3, 2.4), (0, 0.8, 0), 35)

    def con_textura(mat, imagen):
        mat.use_nodes = True
        t = mat.node_tree.nodes.new("ShaderNodeTexImage")
        t.image = imagen
        mat.node_tree.links.new(t.outputs["Color"], mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"])

    con_textura(MATERIALES["Panorama"], bpy.data.images["Panorama"])
    escena.display.shading.light, escena.display.shading.color_type = "FLAT", "TEXTURE"
    escena.display.shading.show_cavity = escena.display.shading.show_shadows = False
    solo(piezas_fondo, suelo(0, 0, 1000, 1000))
    for nombre, mira in (("zp", (0, 3, 100)), ("xp", (100, 3, 0)), ("zn", (0, 3, -100)), ("xn", (-100, 3, 0))):
        vista("fondo_ojo_" + nombre, (0, 1.6, 0), mira, 18)
    vista("fondo_alto_zp", (0, 40, 0), (0, 10, 100), 18)
    vista("fondo_alto_xn", (0, 40, 0), (-100, 10, 0), 18)
