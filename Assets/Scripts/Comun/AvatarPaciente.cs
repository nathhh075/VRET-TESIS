using UnityEngine;
using UnityEngine.Rendering;

namespace VRET
{
    /// <summary>
    /// Cuerpo del paciente visto en primera persona: torso, brazos que siguen a los mandos, y piernas
    /// que dan pasos cuando el cuerpo se desplaza y cuelgan en la tirolesa. No tiene cabeza (la cámara
    /// es la cabeza). Se mueve por cinemática inversa de dos huesos, sin animaciones ni esqueleto.
    /// Lo usan igual el visor (con el seguimiento real) y la consola (con lo que informa el visor),
    /// para que el terapeuta vea lo mismo que el paciente.
    /// Las piezas vienen de Resources/Avatar/Avatar.fbx (generar_modelos.py); cada una tiene el pivote
    /// en su articulación y está modelada colgando hacia −Y (los pies, hacia +Z), para 1,70 m de alto.
    /// </summary>
    public class AvatarPaciente : MonoBehaviour
    {
        // Medidas del modelo (m, persona de 1,70 m); deben coincidir con generar_modelos.py.
        const float AlturaOjos = 1.58f, Columna = 0.48f, CaderaBajoTorso = 0.05f;
        const float Brazo = 0.29f, Antebrazo = 0.25f, Muslo = 0.43f, Pierna = 0.41f, Tobillo = 0.08f;
        static readonly Vector3 Hombro = new Vector3(0.19f, 0.42f, 0f);         // desde el pivote del torso
        static readonly Vector3 Cadera = new Vector3(0.10f, -0.03f, 0f);        // desde el pivote de la cadera
        // Más atrás que en una persona real: así, al mirar hacia abajo, el pecho no tapa la vista.
        static readonly Vector3 CuelloDesdeOjos = new Vector3(0f, -0.11f, -0.15f);

        const float DistanciaPaso = 0.17f, DuracionPaso = 0.3f, AlturaPaso = 0.07f;

        public struct Pose
        {
            public Vector3 posicion;
            public Quaternion rotacion;
            public bool valida;
            public Pose(Vector3 p, Quaternion r, bool v = true) { posicion = p; rotacion = r; valida = v; }
        }

        class Pie
        {
            public Transform muslo, pierna, pie;
            public float lado;
            public Vector3 apoyo;          // tobillo apoyado, en el espacio de apoyo
            public float giro;             // hacia dónde apunta el pie apoyado (grados, en el espacio de apoyo)
            public Vector3 desde, hacia;
            public float giroDesde, giroHacia;
            public float progreso = 1f;    // 1 = apoyado
            public bool Pisando => progreso < 1f;
        }

        Transform torso, cadera, brazoI, brazoD, antebrazoI, antebrazoD, manoI, manoD;
        readonly Pie[] pies = { new Pie { lado = -1f }, new Pie { lado = 1f } };
        Renderer[] dibujos;
        float escala = 1f, ojosMax, giroCuerpo, fase;
        bool iniciado;
        Transform espacioApoyo;            // vehículo que lleva al paciente, o null (mundo)
        Vector3 caderaAnterior;

        /// <summary>Carga el modelo y le pone colores. Devuelve null si falta Avatar.fbx.</summary>
        public static AvatarPaciente Crear(string nombre)
        {
            var modelo = Resources.Load<GameObject>("Avatar/Avatar");
            var plantilla = Resources.Load<Material>("Avatar/AvatarBase");
            if (modelo == null || plantilla == null) { Debug.LogWarning("[VRET] Falta Resources/Avatar: no hay avatar."); return null; }

            var raiz = Instantiate(modelo);
            raiz.name = nombre;
            var a = raiz.AddComponent<AvatarPaciente>();
            var colores = new System.Collections.Generic.Dictionary<string, Material>();
            a.dibujos = raiz.GetComponentsInChildren<Renderer>();
            foreach (var dibujo in a.dibujos)
            {
                dibujo.shadowCastingMode = ShadowCastingMode.Off;   // las sombras en tiempo real cuestan en el visor
                var lista = dibujo.sharedMaterials;
                for (int i = 0; i < lista.Length; i++)
                {
                    string clave = lista[i] != null ? lista[i].name : "";
                    if (!colores.TryGetValue(clave, out var material))
                    {
                        material = new Material(plantilla) { name = "Avatar " + clave };
                        material.SetColor("_BaseColor", ColorDe(clave));
                        colores[clave] = material;
                    }
                    lista[i] = material;
                }
                dibujo.sharedMaterials = lista;
            }
            a.torso = Buscar(raiz, "AvatarTorso");
            a.cadera = Buscar(raiz, "AvatarCadera");
            a.brazoI = Buscar(raiz, "AvatarBrazoI"); a.brazoD = Buscar(raiz, "AvatarBrazoD");
            a.antebrazoI = Buscar(raiz, "AvatarAntebrazoI"); a.antebrazoD = Buscar(raiz, "AvatarAntebrazoD");
            a.manoI = Buscar(raiz, "AvatarManoI"); a.manoD = Buscar(raiz, "AvatarManoD");
            a.pies[0].muslo = Buscar(raiz, "AvatarMusloI"); a.pies[0].pierna = Buscar(raiz, "AvatarPiernaI"); a.pies[0].pie = Buscar(raiz, "AvatarPieI");
            a.pies[1].muslo = Buscar(raiz, "AvatarMusloD"); a.pies[1].pierna = Buscar(raiz, "AvatarPiernaD"); a.pies[1].pie = Buscar(raiz, "AvatarPieD");
            a.Mostrar(false);
            return a;
        }

        static Transform Buscar(GameObject raiz, string nombre)
        {
            foreach (var t in raiz.GetComponentsInChildren<Transform>(true))
                if (t.name == nombre) return t;
            return raiz.transform;   // pieza ausente: queda en la raíz y no estorba
        }

        static Color ColorDe(string material)
        {
            // Los mismos colores que COLORES en generar_modelos.py (el FBX no los trae).
            string hex = material.StartsWith("Piel") ? "#D9A685" : material.StartsWith("Camisa") ? "#5E7FA3"
                       : material.StartsWith("Pantalon") ? "#3B4656" : material.StartsWith("Zapatos") ? "#2B2F36" : "#CCCCCC";
            ColorUtility.TryParseHtmlString(hex, out var color);
            return color;
        }

        public bool Visible { get; private set; }

        /// <summary>Centro de la cintura, donde va el cinturón del arnés en la tirolesa.</summary>
        public Vector3 Cintura => cadera.TransformPoint(new Vector3(0f, 0.05f, 0f));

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
            if (ojos > 0.9f && ojos < 2.2f) ojosMax = Mathf.Max(ojosMax, ojos);
            escala = ojosMax > 0f ? Mathf.Clamp(ojosMax / AlturaOjos, 0.8f, 1.2f) : 1f;
            float s = escala;
            foreach (Transform t in transform) t.localScale = Vector3.one * s;

            // El cuerpo gira con la cabeza solo cuando ella se aleja mucho, como al girar los hombros.
            Vector3 frenteCabeza = Vector3.ProjectOnPlane(cabeza.rotacion * Vector3.forward, Vector3.up);
            if (frenteCabeza.sqrMagnitude < 1e-4f) frenteCabeza = cabeza.rotacion * Vector3.up;   // mirando recto abajo
            float giroCabeza = Mathf.Atan2(frenteCabeza.x, frenteCabeza.z) * Mathf.Rad2Deg;
            if (!iniciado) giroCuerpo = giroCabeza;
            float diferencia = Mathf.DeltaAngle(giroCuerpo, giroCabeza);
            float seguir = Mathf.Abs(diferencia) > 35f ? 4f : 0.6f;
            giroCuerpo += diferencia * (1f - Mathf.Exp(-seguir * dt));
            var cuerpo = Quaternion.Euler(0f, giroCuerpo, 0f);

            // Torso: del cuello (bajo los ojos) hacia abajo; la cadera se queda sobre los pies.
            Vector3 cuello = cabeza.posicion + cuerpo * (CuelloDesdeOjos * s);
            Vector3 centroPies = Vector3.Lerp(PieMundo(pies[0], vehiculo), PieMundo(pies[1], vehiculo), 0.5f);
            Vector3 baseColumna = cuello + Vector3.down * Columna * s;
            if (iniciado && !colgando)
            {
                var sobrePies = new Vector3(centroPies.x, baseColumna.y, centroPies.z);
                if ((sobrePies - baseColumna).sqrMagnitude < 0.25f) baseColumna = Vector3.Lerp(baseColumna, sobrePies, 0.5f);
            }
            Vector3 arriba = (cuello - baseColumna).normalized;
            torso.SetPositionAndRotation(baseColumna, Quaternion.LookRotation(Vector3.ProjectOnPlane(cuerpo * Vector3.forward, arriba), arriba));
            cadera.SetPositionAndRotation(baseColumna - arriba * CaderaBajoTorso * s,
                Quaternion.Slerp(cuerpo, torso.rotation, 0.5f));

            // Marcha: cuánto se desplaza la cadera (en el vehículo, si lo hay).
            Vector3 caderaApoyo = AEspacio(cadera.position, vehiculo);
            float rapidez = iniciado ? Vector3.ProjectOnPlane(caderaApoyo - caderaAnterior, Vector3.up).magnitude / Mathf.Max(dt, 1e-4f) : 0f;
            caderaAnterior = caderaApoyo;
            fase += dt * Mathf.Lerp(0f, 6f, Mathf.Clamp01(rapidez / 1f));

            ColocarBrazo(brazoI, antebrazoI, manoI, -1f, manoIzq, cuerpo, s);
            ColocarBrazo(brazoD, antebrazoD, manoD, 1f, manoDer, cuerpo, s);

            if (vehiculo != espacioApoyo || !iniciado) { espacioApoyo = vehiculo; Plantar(cuerpo, suelo, vehiculo, s); }
            foreach (var pie in pies) ColocarPierna(pie, cuerpo, suelo, vehiculo, colgando, rapidez, s, dt);
            iniciado = true;
        }

        void ColocarBrazo(Transform brazo, Transform antebrazo, Transform mano, float lado, Pose mando, Quaternion cuerpo, float s)
        {
            Vector3 hombro = torso.TransformPoint(new Vector3(lado * Hombro.x, Hombro.y, Hombro.z));
            Vector3 muneca;
            Quaternion giroMano;
            if (mando.valida)
            {
                // La muñeca queda un poco detrás del mando; los dedos apuntan hacia el frente del mando.
                giroMano = mando.rotacion * Quaternion.Euler(-90f, 0f, 0f);
                muneca = mando.posicion - mando.rotacion * Vector3.forward * 0.07f;
            }
            else
            {
                // Sin mando, el brazo cuelga y se balancea al caminar.
                float vaiven = Mathf.Sin(fase + (lado > 0f ? 0f : Mathf.PI)) * 0.12f * Mathf.Clamp01(Mathf.Abs(Mathf.Sin(fase * 0.5f)) + 0.2f);
                muneca = hombro + cuerpo * new Vector3(lado * 0.03f, -(Brazo + Antebrazo) * 0.97f, 0.04f + vaiven) * s;
                giroMano = cuerpo;
            }
            Vector3 polo = cuerpo * new Vector3(lado * 0.4f, -0.3f, -1f);   // el codo va hacia atrás y afuera
            Vector3 codo = DosHuesos(hombro, muneca, Brazo * s, Antebrazo * s, polo);
            Orientar(brazo, hombro, codo, -polo);
            Orientar(antebrazo, codo, muneca, -polo);
            if (!mando.valida) giroMano = antebrazo.rotation;
            mano.SetPositionAndRotation(muneca, giroMano);
        }

        void Plantar(Quaternion cuerpo, float suelo, Transform vehiculo, float s)
        {
            foreach (var pie in pies)
            {
                pie.apoyo = AEspacio(Deseado(pie, cuerpo, suelo, s), vehiculo);
                pie.giro = GiroEnEspacio(cuerpo, vehiculo);
                pie.progreso = 1f;
            }
        }

        void ColocarPierna(Pie pie, Quaternion cuerpo, float suelo, Transform vehiculo, bool colgando, float rapidez, float s, float dt)
        {
            Vector3 cadera_ = cadera.TransformPoint(new Vector3(pie.lado * Cadera.x, Cadera.y, Cadera.z));
            Vector3 tobillo;
            Quaternion giroPie;
            if (colgando)
            {
                // En el arnés las piernas cuelgan, un poco adelante, y se mecen apenas.
                float mecer = Mathf.Sin(Time.time * 1.3f + pie.lado) * 0.04f;
                tobillo = cadera_ + cuerpo * new Vector3(pie.lado * 0.03f, -(Muslo + Pierna) * 0.93f, 0.16f + mecer) * s;
                giroPie = cuerpo * Quaternion.Euler(35f, 0f, 0f);
                pie.progreso = 1f;
                pie.apoyo = AEspacio(Deseado(pie, cuerpo, suelo, s), vehiculo);
                pie.giro = GiroEnEspacio(cuerpo, vehiculo);
            }
            else
            {
                Vector3 deseado = AEspacio(Deseado(pie, cuerpo, suelo, s), vehiculo);
                float giroDeseado = GiroEnEspacio(cuerpo, vehiculo);
                var otro = pies[pie.lado < 0f ? 1 : 0];
                float lejos = Vector3.Distance(pie.apoyo, deseado);
                if (lejos > 1.5f) { pie.apoyo = deseado; pie.giro = giroDeseado; pie.progreso = 1f; }   // salto: carga o recolocación
                else if (!pie.Pisando && !otro.Pisando && (lejos > DistanciaPaso * s || Mathf.Abs(Mathf.DeltaAngle(pie.giro, giroDeseado)) > 35f))
                {
                    pie.desde = pie.apoyo; pie.giroDesde = pie.giro;
                    // Al caminar, el pie se adelanta un poco a donde estará el cuerpo.
                    pie.hacia = deseado + (deseado - pie.apoyo).normalized * Mathf.Min(0.1f, rapidez * 0.1f) * s;
                    pie.giroHacia = giroDeseado;
                    pie.progreso = 0f;
                }
                if (pie.Pisando)
                {
                    pie.progreso = Mathf.Min(1f, pie.progreso + dt / (DuracionPaso / Mathf.Clamp(1f + rapidez * 0.5f, 1f, 2f)));
                    float k = Mathf.SmoothStep(0f, 1f, pie.progreso);
                    pie.apoyo = Vector3.Lerp(pie.desde, pie.hacia, k) + Vector3.up * Mathf.Sin(pie.progreso * Mathf.PI) * AlturaPaso * s;
                    pie.giro = Mathf.LerpAngle(pie.giroDesde, pie.giroHacia, k);
                    if (pie.progreso >= 1f) pie.apoyo = pie.hacia;
                }
                tobillo = DesdeEspacio(pie.apoyo, vehiculo);
                giroPie = DesdeEspacio(Quaternion.Euler(0f, pie.giro, 0f), vehiculo);
            }
            Vector3 frente = giroPie * Vector3.forward;
            Vector3 rodilla = DosHuesos(cadera_, tobillo, Muslo * s, Pierna * s, frente);   // la rodilla va hacia adelante
            Orientar(pie.muslo, cadera_, rodilla, frente);
            Orientar(pie.pierna, rodilla, tobillo, frente);
            pie.pie.SetPositionAndRotation(tobillo, giroPie);
        }

        Vector3 Deseado(Pie pie, Quaternion cuerpo, float suelo, float s)
        {
            Vector3 bajoCadera = cadera.position + cuerpo * new Vector3(pie.lado * 0.11f * s, 0f, 0.02f * s);
            return new Vector3(bajoCadera.x, suelo + Tobillo * s, bajoCadera.z);
        }

        Vector3 PieMundo(Pie pie, Transform vehiculo) => DesdeEspacio(pie.apoyo, vehiculo);

        static Vector3 AEspacio(Vector3 mundo, Transform vehiculo) => vehiculo != null ? vehiculo.InverseTransformPoint(mundo) : mundo;
        static Vector3 DesdeEspacio(Vector3 local, Transform vehiculo) => vehiculo != null ? vehiculo.TransformPoint(local) : local;
        static Quaternion DesdeEspacio(Quaternion local, Transform vehiculo) => vehiculo != null ? vehiculo.rotation * local : local;

        static float GiroEnEspacio(Quaternion cuerpo, Transform vehiculo)
        {
            Vector3 frente = cuerpo * Vector3.forward;
            if (vehiculo != null) frente = vehiculo.InverseTransformDirection(frente);
            return Mathf.Atan2(frente.x, frente.z) * Mathf.Rad2Deg;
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

        /// <summary>Pone una pieza modelada hacia −Y entre dos puntos, con su frente (+Z) hacia 'frente'.</summary>
        static void Orientar(Transform pieza, Vector3 desde, Vector3 hasta, Vector3 frente)
        {
            Vector3 dir = hasta - desde;
            if (dir.sqrMagnitude < 1e-8f) return;
            dir.Normalize();
            Vector3 f = Vector3.ProjectOnPlane(frente, dir);
            if (f.sqrMagnitude < 1e-6f) f = Vector3.ProjectOnPlane(Vector3.forward, dir);
            pieza.SetPositionAndRotation(desde, Quaternion.LookRotation(f.normalized, -dir));
        }
    }
}
