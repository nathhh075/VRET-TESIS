using UnityEngine;

namespace VRET
{
    /// <summary>
    /// Sonido de la rueda de la fortuna: la maquinaria (motor eléctrico, engranajes, cadena y golpes
    /// del mecanismo) mientras gira, y una música de feria (vals de organillo) de fondo siempre.
    /// Va en el rotor y lee cuánto giró en cada fotograma, así que no depende de quién lo mueva.
    /// Volumen y tono de la maquinaria siguen la rapidez del aro; con la rueda quieta solo suena la
    /// música. Donde no hay oyente de audio (la réplica de la consola) no hace nada.
    /// </summary>
    public class SonidoRueda : MonoBehaviour
    {
        [Tooltip("Radio del aro en metros: convierte el giro en rapidez de la cabina.")]
        [SerializeField] float radio = 20f;
        [Tooltip("Rapidez de la cabina (m/s) con la que la maquinaria suena a su volumen máximo.")]
        [SerializeField] float rapidezPlena = 1.2f;

        // Un salto mayor en un fotograma es una recolocación (carga, peldaño nuevo), no un giro.
        const float SaltoMaximoGrados = 20f;

        AudioSource mecanismo;
        float anguloAnterior, rapidez;
        bool listo;

        void Awake()
        {
            if (FindAnyObjectByType<AudioListener>() == null) return;
            mecanismo = Bucle("Efectos/RuedaMecanismo");
            var musica = Bucle("Efectos/MusicaFeria");
            if (musica.clip == null) return;
            // Música lejana de feria: 3D a medias (se oye más cerca de la rueda), con mucho alcance y caída lineal.
            musica.volume = 0.25f;
            musica.spatialBlend = 0.5f;
            musica.rolloffMode = AudioRolloffMode.Linear;
            musica.minDistance = 10f;
            musica.maxDistance = 120f;
            musica.Play();
        }

        AudioSource Bucle(string recurso)
        {
            var fuente = gameObject.AddComponent<AudioSource>();
            fuente.clip = Resources.Load<AudioClip>(recurso);
            fuente.loop = true;
            fuente.playOnAwake = false;
            fuente.volume = 0f;
            return fuente;
        }

        void OnEnable() => listo = false;

        void LateUpdate()
        {
            if (mecanismo == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            float angulo = transform.localEulerAngles.z;
            float giro = Mathf.Abs(Mathf.DeltaAngle(anguloAnterior, angulo));
            anguloAnterior = angulo;
            if (!listo || giro > SaltoMaximoGrados) { listo = true; giro = 0f; }

            float medida = giro * Mathf.Deg2Rad * radio / dt;
            rapidez = Mathf.Lerp(rapidez, medida, 1f - Mathf.Exp(-6f * dt));   // suaviza los fotogramas irregulares
            float fuerza = Mathf.Clamp01(rapidez / rapidezPlena);

            Ajustar(mecanismo, fuerza * 0.7f, 0.9f + 0.15f * fuerza, dt);
        }

        static void Ajustar(AudioSource fuente, float volumen, float tono, float dt)
        {
            if (fuente.clip == null) return;
            fuente.volume = Mathf.MoveTowards(fuente.volume, volumen, 1.5f * dt);
            fuente.pitch = tono;
            if (fuente.volume > 0.01f && !fuente.isPlaying) fuente.Play();
            else if (fuente.volume <= 0.01f && fuente.isPlaying) fuente.Stop();
        }
    }
}
