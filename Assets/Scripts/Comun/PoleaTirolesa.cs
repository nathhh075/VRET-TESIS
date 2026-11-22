using UnityEngine;

namespace VRET
{
    /// <summary>
    /// Movimiento y sonido de la polea de la tirolesa: las ruedas giran con el avance, el arnés se
    /// balancea un poco al acelerar o frenar, la polea suena al rodar por el cable y las tablas crujen
    /// al caminar por la plataforma. Lee el movimiento del propio objeto, así que funciona igual en el
    /// visor y en la réplica de la consola; donde no hay oyente de audio (la consola) no suena nada.
    /// La cámara del paciente no se balancea: solo el arnés que ve.
    /// </summary>
    public class PoleaTirolesa : MonoBehaviour
    {
        [SerializeField] Transform[] ruedas = new Transform[0];
        [SerializeField] float radioRueda = 0.05f;
        [Tooltip("Parte que cuelga del gancho y se balancea (cintas, barra y arnés); su pivote es el gancho.")]
        [SerializeField] Transform arnes;
        [Tooltip("Coordenada Z local, en el padre, donde termina la plataforma y empieza el cable.")]
        [SerializeField] float finPlataforma = 2.6f;
        [Tooltip("Metros caminados sobre la plataforma entre un crujido y el siguiente.")]
        [SerializeField] float pasoTablas = 0.6f;

        const float Gravedad = 9.81f, LargoArnes = 1.1f, Amortiguacion = 1.8f, BalanceoMaximo = 8f;
        // Del gancho al cinturón, en el modelo (generar_modelos.py: gancho a 2,79 m de los pies, cinturón a 1,0 m).
        const float GanchoACinturon = 1.79f;
        int siguiendoHasta = -1;   // fotograma hasta el que el arnés sigue al cuerpo del avatar

        /// <summary>El paciente cuelga del cable (ya dejó la plataforma); el avatar deja las piernas colgando.</summary>
        public bool EnCable { get; private set; }

        AudioSource rodando, pisadas;
        AudioClip[] tablas;
        bool conAudio, listo;
        Vector3 anterior;
        float velocidad, angulo, velocidadAngular, caminado;

        void Awake()
        {
            conAudio = FindAnyObjectByType<AudioListener>() != null;
            if (!conAudio) return;
            rodando = gameObject.AddComponent<AudioSource>();
            rodando.clip = Resources.Load<AudioClip>("Efectos/PoleaRodando");
            rodando.loop = true;
            rodando.playOnAwake = false;
            rodando.volume = 0f;
            pisadas = gameObject.AddComponent<AudioSource>();
            pisadas.playOnAwake = false;
            tablas = new[]
            {
                Resources.Load<AudioClip>("Efectos/Tablas1"),
                Resources.Load<AudioClip>("Efectos/Tablas2"),
                Resources.Load<AudioClip>("Efectos/Tablas3"),
            };
        }

        void OnEnable() => listo = false;

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            // En el espacio del padre (la cumbre): subir o bajar todo el entorno no cuenta como avance.
            Vector3 posicion = transform.localPosition;
            if (!listo || (posicion - anterior).sqrMagnitude > 1f)
            {
                anterior = posicion;   // primer fotograma, o salto al cargar o recolocar: no es movimiento
                listo = true;
                return;
            }
            Vector3 paso = posicion - anterior;
            anterior = posicion;
            EnCable = posicion.z > finPlataforma + 0.1f;

            foreach (var rueda in ruedas)
                if (rueda != null) rueda.Rotate(Vector3.right, paso.z / radioRueda * Mathf.Rad2Deg, Space.Self);

            // Velocidad suavizada: entre fotogramas llega con ruido, sobre todo en la réplica de la consola.
            float anteriorVelocidad = velocidad;
            velocidad = Mathf.Lerp(velocidad, paso.z / dt, 1f - Mathf.Exp(-10f * dt));
            float aceleracion = Mathf.Clamp((velocidad - anteriorVelocidad) / dt, -3f, 3f);
            if (Time.frameCount > siguiendoHasta) Balancear(aceleracion, dt);   // con avatar, lo coloca SeguirCuerpo

            if (conAudio) Sonar(EnCable, paso.magnitude, Mathf.Abs(velocidad), dt);
        }

        /// <summary>
        /// Pone el arnés en el cuerpo del paciente: el cinturón en su cintura y el frente hacia donde mira; las
        /// cintas van del gancho hasta ahí (se estiran o acortan un poco). Sin avatar, el arnés se balancea solo.
        /// </summary>
        public void SeguirCuerpo(Vector3 cintura, Vector3 frente)
        {
            if (arnes == null) return;
            Vector3 hacia = cintura - arnes.position;
            float largo = hacia.magnitude;
            if (largo < 0.3f) return;
            Vector3 arriba = -hacia / largo;
            Vector3 f = Vector3.ProjectOnPlane(frente, arriba);
            if (f.sqrMagnitude < 1e-4f) return;
            arnes.rotation = Quaternion.LookRotation(f.normalized, arriba);   // el modelo cuelga hacia −Y con el frente en +Z
            arnes.localScale = new Vector3(1f, Mathf.Clamp(largo / GanchoACinturon, 0.6f, 1.5f), 1f);
            siguiendoHasta = Time.frameCount + 1;
            angulo = velocidadAngular = 0f;
        }

        // Péndulo amortiguado; al frenar, el arnés se adelanta.
        void Balancear(float aceleracion, float dt)
        {
            if (arnes == null) return;
            velocidadAngular += (-Gravedad / LargoArnes * Mathf.Sin(angulo) - Amortiguacion * velocidadAngular - aceleracion / LargoArnes) * dt;
            angulo += velocidadAngular * dt;
            float maximo = BalanceoMaximo * Mathf.Deg2Rad;
            if (Mathf.Abs(angulo) > maximo) { angulo = Mathf.Sign(angulo) * maximo; velocidadAngular = 0f; }
            // Girar sobre +X lleva la parte de abajo hacia -Z: el signo se invierte para que "adelante" sea +Z.
            arnes.localRotation = Quaternion.Euler(-angulo * Mathf.Rad2Deg, 0f, 0f);
            arnes.localScale = Vector3.one;
        }

        void Sonar(bool enCable, float distancia, float rapidez, float dt)
        {
            float volumen = enCable ? Mathf.Clamp01(rapidez / 1.5f) * 0.8f : 0f;
            rodando.volume = Mathf.MoveTowards(rodando.volume, volumen, 2f * dt);
            rodando.pitch = 0.85f + 0.35f * Mathf.Clamp01(rapidez / 2f);
            if (rodando.volume > 0.01f && !rodando.isPlaying) rodando.Play();
            else if (rodando.volume <= 0.01f && rodando.isPlaying) rodando.Stop();

            if (enCable || rapidez < 0.05f) return;
            caminado += distancia;
            if (caminado < pasoTablas) return;
            caminado = 0f;
            var clip = tablas[Random.Range(0, tablas.Length)];
            if (clip != null) pisadas.PlayOneShot(clip, 0.7f);
        }
    }
}
