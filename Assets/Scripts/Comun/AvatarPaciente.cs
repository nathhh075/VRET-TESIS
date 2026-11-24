using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRET
{
    /// <summary>
    /// Cuerpo del paciente visto en primera persona: el personaje del equipo (Resources/Avatar/Personaje.fbx,
    /// esqueleto de Mixamo) movido por cinemática inversa de dos huesos, sin animaciones. Los brazos siguen a
    /// los mandos, las piernas dan pasos cuando el cuerpo se desplaza y cuelgan en la tirolesa, y la cabeza
    /// se oculta (la cámara es la cabeza). Lo usan igual el visor (con el seguimiento real) y la consola (con
    /// lo que informa el visor), para que el terapeuta vea lo mismo que el paciente.
    /// Las medidas (largo de huesos, altura de ojos, tobillo) se toman del propio modelo al cargarlo.
    /// </summary>
    public class AvatarPaciente : MonoBehaviour
    {
        // Un poco más atrás de los ojos que en una persona real: así, al mirar hacia abajo, el pecho no tapa la vista.
        const float CuelloAtras = 0.10f;
        const float DistanciaPaso = 0.17f, DuracionPaso = 0.3f, AlturaPaso = 0.07f;

        public struct Pose
        {
            public Vector3 posicion;
            public Quaternion rotacion;
            public bool valida;
            public Pose(Vector3 p, Quaternion r, bool v = true) { posicion = p; rotacion = r; valida = v; }
        }

        class Brazo
        {
            public Transform hombro, codo, mano;   // huesos Arm, ForeArm, Hand
            public float lado, largoBrazo, largoAntebrazo;
            public Quaternion manoDesdeMarco;      // giro de la mano respecto a su marco dedos-palma, en reposo
            public Quaternion manoEnAntebrazo;     // giro de la mano respecto al antebrazo, en reposo
            public Vector3 ejeAntebrazo;           // dirección codo-muñeca en el espacio local del antebrazo
            public Vector3 dobleCodo;              // hacia dónde se dobló el codo en el fotograma anterior (0 = sin historia)
            public Pose ultimoMando;               // última pose rastreada del mando
            public float sinMando = 99f;           // segundos desde que se perdió el mando
            public float peso;                     // 0 = brazo colgando, 1 = mano en el mando (transición suave)
            public Vector3 haciaMuneca;            // última dirección hombro-muñeca válida
        }

        class Pierna
        {
            public Transform cadera, rodilla, pie;  // huesos UpLeg, Leg, Foot
            public float lado, largoMuslo, largoPierna;
            public Quaternion pieEnReposo;          // giro del pie respecto al marco del cuerpo
            public Vector3 apoyo;                   // tobillo apoyado, en el espacio de apoyo
            public float giro;                      // hacia dónde apunta el pie apoyado (grados, en el espacio de apoyo)
            public Vector3 desde, hacia;
            public float giroDesde, giroHacia;
            public float progreso = 1f;             // 1 = apoyado
            public bool Pisando => progreso < 1f;
        }

        Transform caderas, cuello;
        Brazo brazoI, brazoD;
        Pierna piernaI, piernaD;
        readonly List<(Transform hueso, Quaternion reposo)> huesos = new List<(Transform, Quaternion)>();
        Renderer[] dibujos;
        Quaternion marcoReposo;                     // frente y arriba del modelo en reposo
        float ojosModelo, cuelloModelo, tobilloModelo;
        float escala = 1f, ojosMax, giroCuerpo, fase;
        // 'escala' pasa de unidades del modelo a metros; 'Talla' es el tamaño de la persona respecto a 1,58 m de ojos.
        float Talla => escala * ojosModelo / 1.58f;
        bool iniciado;
        Transform espacioApoyo;                     // vehículo que lleva al paciente, o null (mundo)
        Vector3 caderaAnterior;

        /// <summary>Carga el personaje y le pone colores. Devuelve null si falta Personaje.fbx.</summary>
        public static AvatarPaciente Crear(string nombre)
        {
            var modelo = Resources.Load<GameObject>("Avatar/Personaje");
            var plantilla = Resources.Load<Material>("Avatar/AvatarBase");
            if (modelo == null || plantilla == null) { Debug.LogWarning("[VRET] Falta Resources/Avatar: no hay avatar."); return null; }

            var raiz = Instantiate(modelo);
            raiz.name = nombre;
            raiz.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var a = raiz.AddComponent<AvatarPaciente>();
            if (!a.Preparar()) { Destroy(raiz); return null; }
            a.Mostrar(false);
            return a;
        }

        bool Preparar()
        {
            transform.localScale = Vector3.one;   // las medidas se toman a escala 1 del FBX
            // Materiales URP con el color que trae el FBX (el modelo no usa texturas).
            var copias = new Dictionary<Material, Material>();
            var plantilla = Resources.Load<Material>("Avatar/AvatarBase");
            dibujos = GetComponentsInChildren<Renderer>();
            foreach (var dibujo in dibujos)
            {
                dibujo.shadowCastingMode = ShadowCastingMode.Off;   // las sombras en tiempo real cuestan en el visor
                if (dibujo is SkinnedMeshRenderer piel) piel.updateWhenOffscreen = true;   // el cuerpo se mueve lejos de su caja original
                var lista = dibujo.sharedMaterials;
                for (int i = 0; i < lista.Length; i++)
                {
                    var original = lista[i];
                    if (original == null) continue;
                    if (!copias.TryGetValue(original, out var copia))
                    {
                        copia = new Material(plantilla) { name = "Avatar " + original.name };
                        copia.SetColor("_BaseColor", original.HasProperty("_BaseColor") ? original.GetColor("_BaseColor") : original.color);
                        copias[original] = copia;
                    }
                    lista[i] = copia;
                }
                dibujo.sharedMaterials = lista;
            }

            caderas = Hueso("Hips");
            cuello = Hueso("Neck");
            var cabeza = Hueso("Head");
            brazoI = new Brazo { lado = -1f, hombro = Hueso("LeftArm"), codo = Hueso("LeftForeArm"), mano = Hueso("LeftHand") };
            brazoD = new Brazo { lado = 1f, hombro = Hueso("RightArm"), codo = Hueso("RightForeArm"), mano = Hueso("RightHand") };
            piernaI = new Pierna { lado = -1f, cadera = Hueso("LeftUpLeg"), rodilla = Hueso("LeftLeg"), pie = Hueso("LeftFoot") };
            piernaD = new Pierna { lado = 1f, cadera = Hueso("RightUpLeg"), rodilla = Hueso("RightLeg"), pie = Hueso("RightFoot") };
            if (caderas == null || cuello == null || cabeza == null || brazoI.mano == null || brazoD.mano == null || piernaI.pie == null || piernaD.pie == null)
            {
                Debug.LogWarning("[VRET] Personaje.fbx no tiene el esqueleto de Mixamo esperado: no hay avatar.");
                return false;
            }
            foreach (var t in GetComponentsInChildren<Transform>(true)) huesos.Add((t, t.localRotation));

            // Medidas del modelo en reposo, con la escala del FBX.
            var caja = new Bounds(dibujos[0].bounds.center, Vector3.zero);
            foreach (var d in dibujos) caja.Encapsulate(d.bounds);
            float suelo = caja.min.y;
            ojosModelo = cabeza.position.y + 0.45f * (caja.max.y - cabeza.position.y) - suelo;   // a media cabeza
            cuelloModelo = cuello.position.y - suelo;
            tobilloModelo = (piernaI.pie.position.y + piernaD.pie.position.y) / 2f - suelo;

            Vector3 derecha = (brazoD.hombro.position - brazoI.hombro.position).normalized;
            Vector3 frente = Vector3.Cross(derecha, Vector3.up).normalized;
            marcoReposo = Quaternion.LookRotation(frente, Vector3.up);

            foreach (var b in new[] { brazoI, brazoD })
            {
                b.largoBrazo = Vector3.Distance(b.hombro.position, b.codo.position);
                b.largoAntebrazo = Vector3.Distance(b.codo.position, b.mano.position);
                // En la pose de reposo de este personaje las palmas miran hacia adelante.
                var marco = Quaternion.LookRotation((b.mano.position - b.codo.position).normalized, frente);
                b.manoDesdeMarco = Quaternion.Inverse(marco) * b.mano.rotation;
                b.manoEnAntebrazo = Quaternion.Inverse(b.codo.rotation) * b.mano.rotation;
                b.ejeAntebrazo = b.codo.InverseTransformDirection(b.mano.position - b.codo.position).normalized;
            }
            foreach (var p in new[] { piernaI, piernaD })
            {
                p.largoMuslo = Vector3.Distance(p.cadera.position, p.rodilla.position);
                p.largoPierna = Vector3.Distance(p.rodilla.position, p.pie.position);
                p.pieEnReposo = Quaternion.Inverse(marcoReposo) * p.pie.rotation;
            }

            cabeza.localScale = Vector3.one * 0.001f;   // sin cabeza: la cámara está ahí
            return true;
        }

        Transform Hueso(string nombre)
        {
            // Mixamo antepone "mixamorig:"; se busca por el final del nombre.
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name == nombre || t.name.EndsWith(":" + nombre)) return t;
            return null;
        }

        public bool Visible { get; private set; }

        /// <summary>Centro de la cintura, donde va el cinturón del arnés en la tirolesa.</summary>
        public Vector3 Cintura => caderas.position + Vector3.up * 0.05f * Talla;

        /// <summary>Hacia dónde mira el cuerpo (horizontal).</summary>
        public Vector3 Frente => Quaternion.Euler(0f, giroCuerpo, 0f) * Vector3.forward;

        public void Mostrar(bool visible)
        {
            Visible = visible;
            if (dibujos == null) return;
            foreach (var d in dibujos) if (d != null) d.enabled = visible;
        }

        /// <summary>
        /// Coloca el cuerpo. 'suelo' es la altura del piso bajo el paciente; 'vehiculo' (o null) es lo que
        /// lo lleva: los pies se apoyan en él y no caminan cuando el vehículo se mueve. 'colgando': tirolesa.
        /// </summary>
        public void Actualizar(Pose cabeza, Pose manoIzq, Pose manoDer, float suelo, Transform vehiculo, bool colgando, float dt)
        {
            if (!cabeza.valida) { Mostrar(false); return; }
            Mostrar(true);
            dt = Mathf.Clamp(dt, 0f, 0.1f);

            // Escala: la mayor altura de ojos vista (de pie), dentro de lo razonable.
            float ojos = cabeza.posicion.y - suelo;
            // Sube despacio: un salto de un fotograma (recentrado, carga) no debe agrandar el cuerpo de golpe.
            if (ojos > 0.9f && ojos < 2.2f)
                ojosMax = ojosMax <= 0f ? ojos : ojos > ojosMax ? ojosMax + (ojos - ojosMax) * (1f - Mathf.Exp(-3f * dt)) : ojosMax;
            escala = Mathf.Clamp((ojosMax > 0f ? ojosMax : 1.58f) / ojosModelo, 0.05f, 50f);
            transform.localScale = Vector3.one * escala;
            foreach (var (hueso, reposo) in huesos) hueso.localRotation = reposo;

            // El cuerpo gira con la cabeza solo cuando ella se aleja mucho, como al girar los hombros.
            Vector3 frenteCabeza = Vector3.ProjectOnPlane(cabeza.rotacion * Vector3.forward, Vector3.up);
            if (frenteCabeza.sqrMagnitude < 1e-4f) frenteCabeza = cabeza.rotacion * Vector3.up;   // mirando recto abajo
            float giroCabeza = Mathf.Atan2(frenteCabeza.x, frenteCabeza.z) * Mathf.Rad2Deg;
            if (!iniciado) giroCuerpo = giroCabeza;
            float diferencia = Mathf.DeltaAngle(giroCuerpo, giroCabeza);
            giroCuerpo += diferencia * (1f - Mathf.Exp(-(Mathf.Abs(diferencia) > 35f ? 4f : 0.6f) * dt));
            var cuerpo = Quaternion.Euler(0f, giroCuerpo, 0f);

            // Todo el modelo cuelga del cuello, que queda bajo los ojos y un poco atrás.
            transform.rotation = cuerpo * Quaternion.Inverse(marcoReposo);
            Vector3 objetivoCuello = cabeza.posicion + Vector3.down * (ojosModelo - cuelloModelo) * escala + cuerpo * Vector3.back * CuelloAtras * Talla;
            transform.position += objetivoCuello - cuello.position;

            // Marcha: cuánto se desplaza la cadera (en el vehículo, si lo hay).
            Vector3 caderaApoyo = AEspacio(caderas.position, vehiculo);
            float rapidez = iniciado ? Vector3.ProjectOnPlane(caderaApoyo - caderaAnterior, Vector3.up).magnitude / Mathf.Max(dt, 1e-4f) : 0f;
            caderaAnterior = caderaApoyo;
            fase += dt * Mathf.Lerp(0f, 6f, Mathf.Clamp01(rapidez / 1f));

            ColocarBrazo(brazoI, manoIzq, cuerpo, dt);
            ColocarBrazo(brazoD, manoDer, cuerpo, dt);

            if (vehiculo != espacioApoyo || !iniciado) { espacioApoyo = vehiculo; Plantar(cuerpo, suelo, vehiculo); }
            ColocarPierna(piernaI, piernaD, cuerpo, suelo, vehiculo, colgando, rapidez, dt);
            ColocarPierna(piernaD, piernaI, cuerpo, suelo, vehiculo, colgando, rapidez, dt);
            iniciado = true;
        }

        // Un mando que se pierde menos de esto (oclusión breve) conserva su última pose; después el brazo baja.
        const float MandoPerdidoTolerado = 0.35f, TransicionBrazo = 0.25f;

        void ColocarBrazo(Brazo b, Pose mando, Quaternion cuerpo, float dt)
        {
            Vector3 hombro = b.hombro.position;
            float s = Talla, brazo = b.largoBrazo * escala, antebrazo = b.largoAntebrazo * escala;

            if (mando.valida) { b.ultimoMando = mando; b.sinMando = 0f; }
            else { b.sinMando += dt; if (b.sinMando < MandoPerdidoTolerado) mando = b.ultimoMando; }
            b.peso = iniciado ? Mathf.MoveTowards(b.peso, mando.valida ? 1f : 0f, dt / TransicionBrazo) : mando.valida ? 1f : 0f;

            // Sin mando, el brazo cuelga y se balancea al caminar.
            float vaiven = Mathf.Sin(fase + (b.lado > 0f ? 0f : Mathf.PI)) * 0.12f;
            Vector3 colgando = hombro + cuerpo * new Vector3(b.lado * 0.03f * s, -(brazo + antebrazo) * 0.97f, (0.04f + vaiven) * s);
            Vector3 enMando = b.ultimoMando.posicion - b.ultimoMando.rotacion * Vector3.forward * 0.07f;   // la muñeca, un poco detrás del mando
            float k = Mathf.SmoothStep(0f, 1f, b.peso);
            Vector3 muneca = b.sinMando > 90f ? colgando : Vector3.Lerp(colgando, enMando, k);
            // Una muñeca pegada al hombro es imposible (mando mal rastreado): la dirección del brazo se volvería
            // inestable y el codo daría vueltas. Se mantiene a una distancia mínima, en la última dirección.
            Vector3 aMuneca = muneca - hombro;
            float minimo = 0.18f * s;
            if (aMuneca.magnitude < minimo)
                muneca = hombro + (b.haciaMuneca.sqrMagnitude > 0f ? b.haciaMuneca : cuerpo * Vector3.down) * minimo;
            else
                b.haciaMuneca = aMuneca.normalized;

            // Si el mando queda más lejos de lo que alcanza el brazo del personaje, el brazo entero se alarga un
            // poco (la ropa con él) y la mano conserva su tamaño: importa más que la mano esté en el mando.
            float alargar = Mathf.Lerp(1f, Mathf.Clamp(Vector3.Distance(hombro, muneca) / ((brazo + antebrazo) * 0.98f), 1f, 1.35f), k);
            b.hombro.localScale = Vector3.one * alargar;
            b.mano.localScale = Vector3.one / alargar;
            brazo *= alargar;
            antebrazo *= alargar;

            // El codo se dobla hacia afuera, abajo y un poco atrás: así no entra en el pecho al cruzar los brazos,
            // y se recuerda hacia dónde se dobló para que no se dé la vuelta de un fotograma a otro.
            Vector3 polo = cuerpo * new Vector3(b.lado * 0.85f, -0.5f, -0.3f);
            Vector3 codo = DosHuesos(hombro, muneca, brazo, antebrazo, polo, ref b.dobleCodo, 7f * dt);
            Apuntar(b.hombro, b.codo, codo);
            Apuntar(b.codo, b.mano, muneca);
            if (k > 0f)
            {
                // Los dedos hacia el frente del mando y la palma hacia el otro mando.
                var marco = Quaternion.LookRotation(b.ultimoMando.rotacion * Vector3.forward, b.ultimoMando.rotacion * Vector3.right * -b.lado);
                Quaternion objetivo = Quaternion.Slerp(b.mano.rotation, marco * b.manoDesdeMarco, k);
                RepartirGiro(b, objetivo);
            }
        }

        /// <summary>
        /// Pone la mano en 'objetivo' y pasa la mitad de su giro alrededor del antebrazo al propio antebrazo, como
        /// hacen el radio y el cúbito: así la manga no se retuerce en la muñeca. El resto del giro se limita a lo
        /// que permite una muñeca (±80°).
        /// </summary>
        static void RepartirGiro(Brazo b, Quaternion objetivo)
        {
            Quaternion relativo = Quaternion.Inverse(b.codo.rotation) * objetivo * Quaternion.Inverse(b.manoEnAntebrazo);
            float giro = Torsion(relativo, b.ejeAntebrazo);
            b.codo.rotation = b.codo.rotation * Quaternion.AngleAxis(giro * 0.5f, b.ejeAntebrazo);
            // Lo que aún sobra tras el reparto, limitado; el resto del giro de la mano (flexión) se respeta.
            Quaternion resto = Quaternion.Inverse(b.codo.rotation) * objetivo * Quaternion.Inverse(b.manoEnAntebrazo);
            float sobra = Torsion(resto, b.ejeAntebrazo);
            float limite = Mathf.Clamp(sobra, -80f, 80f);
            b.mano.rotation = b.codo.rotation * Quaternion.AngleAxis(limite - sobra, b.ejeAntebrazo) * resto * b.manoEnAntebrazo;
        }

        /// <summary>Ángulo (grados, de -180 a 180) del giro de 'q' alrededor de 'eje' (descomposición giro-torsión).</summary>
        public static float Torsion(Quaternion q, Vector3 eje)
        {
            Vector3 v = new Vector3(q.x, q.y, q.z);
            float p = Vector3.Dot(v, eje);
            float angulo = 2f * Mathf.Atan2(p, q.w) * Mathf.Rad2Deg;
            return Mathf.DeltaAngle(0f, angulo);
        }

        void Plantar(Quaternion cuerpo, float suelo, Transform vehiculo)
        {
            foreach (var p in new[] { piernaI, piernaD })
            {
                p.apoyo = AEspacio(Deseado(p, cuerpo, suelo), vehiculo);
                p.giro = GiroEnEspacio(cuerpo, vehiculo);
                p.progreso = 1f;
            }
        }

        void ColocarPierna(Pierna p, Pierna otra, Quaternion cuerpo, float suelo, Transform vehiculo, bool colgando, float rapidez, float dt)
        {
            float s = Talla, muslo = p.largoMuslo * escala, pierna = p.largoPierna * escala;
            Vector3 cadera = p.cadera.position;
            Vector3 tobillo;
            Quaternion giroPie;
            if (colgando)
            {
                // En el arnés las piernas cuelgan, un poco adelante, y se mecen apenas.
                float mecer = Mathf.Sin(Time.time * 1.3f + p.lado) * 0.04f;
                tobillo = cadera + cuerpo * new Vector3(p.lado * 0.03f, -(muslo + pierna) * 0.93f, 0.16f * s + mecer);
                giroPie = cuerpo * Quaternion.Euler(35f, 0f, 0f);
                p.progreso = 1f;
                p.apoyo = AEspacio(Deseado(p, cuerpo, suelo), vehiculo);
                p.giro = GiroEnEspacio(cuerpo, vehiculo);
            }
            else
            {
                Vector3 deseado = AEspacio(Deseado(p, cuerpo, suelo), vehiculo);
                float giroDeseado = GiroEnEspacio(cuerpo, vehiculo);
                float lejos = Vector3.Distance(p.apoyo, deseado);
                if (lejos > 1.5f) { p.apoyo = deseado; p.giro = giroDeseado; p.progreso = 1f; }   // salto: carga o recolocación
                else if (!p.Pisando && !otra.Pisando && (lejos > DistanciaPaso * s || Mathf.Abs(Mathf.DeltaAngle(p.giro, giroDeseado)) > 35f))
                {
                    p.desde = p.apoyo; p.giroDesde = p.giro;
                    // Al caminar, el pie se adelanta un poco a donde estará el cuerpo.
                    p.hacia = deseado + (deseado - p.apoyo).normalized * Mathf.Min(0.1f, rapidez * 0.1f) * s;
                    p.giroHacia = giroDeseado;
                    p.progreso = 0f;
                }
                if (p.Pisando)
                {
                    p.progreso = Mathf.Min(1f, p.progreso + dt / (DuracionPaso / Mathf.Clamp(1f + rapidez * 0.5f, 1f, 2f)));
                    float k = Mathf.SmoothStep(0f, 1f, p.progreso);
                    p.apoyo = Vector3.Lerp(p.desde, p.hacia, k) + Vector3.up * Mathf.Sin(p.progreso * Mathf.PI) * AlturaPaso * s;
                    p.giro = Mathf.LerpAngle(p.giroDesde, p.giroHacia, k);
                    if (p.progreso >= 1f) p.apoyo = p.hacia;
                }
                tobillo = DesdeEspacio(p.apoyo, vehiculo);
                giroPie = DesdeEspacio(Quaternion.Euler(0f, p.giro, 0f), vehiculo);
            }
            Vector3 rodilla = DosHuesos(cadera, tobillo, muslo, pierna, giroPie * Vector3.forward);   // la rodilla va hacia adelante
            Apuntar(p.cadera, p.rodilla, rodilla);
            Apuntar(p.rodilla, p.pie, tobillo);
            p.pie.rotation = giroPie * p.pieEnReposo;
        }

        Vector3 Deseado(Pierna p, Quaternion cuerpo, float suelo)
        {
            Vector3 bajoCadera = p.cadera.position + cuerpo * Vector3.forward * 0.02f * Talla;
            return new Vector3(bajoCadera.x, suelo + tobilloModelo * escala, bajoCadera.z);
        }

        static Vector3 AEspacio(Vector3 mundo, Transform vehiculo) => vehiculo != null ? vehiculo.InverseTransformPoint(mundo) : mundo;
        static Vector3 DesdeEspacio(Vector3 local, Transform vehiculo) => vehiculo != null ? vehiculo.TransformPoint(local) : local;
        static Quaternion DesdeEspacio(Quaternion local, Transform vehiculo) => vehiculo != null ? vehiculo.rotation * local : local;

        static float GiroEnEspacio(Quaternion cuerpo, Transform vehiculo)
        {
            Vector3 frente = cuerpo * Vector3.forward;
            if (vehiculo != null) frente = vehiculo.InverseTransformDirection(frente);
            return Mathf.Atan2(frente.x, frente.z) * Mathf.Rad2Deg;
        }

        /// <summary>Gira un hueso para que su hijo quede en dirección al objetivo (giro mínimo).</summary>
        static void Apuntar(Transform hueso, Transform hijo, Vector3 objetivo)
        {
            Vector3 actual = hijo.position - hueso.position, deseado = objetivo - hueso.position;
            if (actual.sqrMagnitude < 1e-10f || deseado.sqrMagnitude < 1e-10f) return;
            hueso.rotation = Quaternion.FromToRotation(actual, deseado) * hueso.rotation;
        }

        /// <summary>Articulación intermedia (codo o rodilla) de una cadena de dos huesos, doblada hacia 'polo'.</summary>
        public static Vector3 DosHuesos(Vector3 raiz, Vector3 objetivo, float a, float b, Vector3 polo)
        {
            Vector3 d = objetivo - raiz;
            float largo = Mathf.Clamp(d.magnitude, 1e-3f, a + b - 1e-3f);
            Vector3 dir = d.sqrMagnitude > 1e-8f ? d.normalized : Vector3.down;
            float x = (a * a - b * b + largo * largo) / (2f * largo);
            float h = Mathf.Sqrt(Mathf.Max(0f, a * a - x * x));
            Vector3 perpendicular = Vector3.ProjectOnPlane(polo, dir);
            if (perpendicular.sqrMagnitude < 1e-6f) perpendicular = Vector3.ProjectOnPlane(Vector3.forward, dir);
            return raiz + dir * x + perpendicular.normalized * h;
        }

        /// <summary>
        /// Igual, pero la dirección en que se dobla la articulación gira como mucho 'maxRadianes' por llamada desde
        /// la anterior ('previo', que se actualiza): cuando el objetivo cruza la línea del polo, el codo pasa al otro
        /// lado de forma continua en vez de saltar.
        /// </summary>
        public static Vector3 DosHuesos(Vector3 raiz, Vector3 objetivo, float a, float b, Vector3 polo, ref Vector3 previo, float maxRadianes)
        {
            Vector3 d = objetivo - raiz;
            float largo = Mathf.Clamp(d.magnitude, 1e-3f, a + b - 1e-3f);
            Vector3 dir = d.sqrMagnitude > 1e-8f ? d.normalized : Vector3.down;
            float x = (a * a - b * b + largo * largo) / (2f * largo);
            float h = Mathf.Sqrt(Mathf.Max(0f, a * a - x * x));
            Vector3 deseada = Vector3.ProjectOnPlane(polo, dir);
            if (deseada.sqrMagnitude < 1e-6f) deseada = Vector3.ProjectOnPlane(Vector3.forward, dir);
            deseada.Normalize();
            Vector3 anterior = Vector3.ProjectOnPlane(previo, dir);
            Vector3 doblez = anterior.sqrMagnitude > 1e-6f
                ? Vector3.ProjectOnPlane(Vector3.RotateTowards(anterior.normalized, deseada, maxRadianes, 0f), dir).normalized
                : deseada;
            if (doblez.sqrMagnitude < 1e-6f) doblez = deseada;
            previo = doblez;
            return raiz + dir * x + doblez * h;
        }
    }
}
