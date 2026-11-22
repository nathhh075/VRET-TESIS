using UnityEngine;

namespace VRET
{
    /// <summary>
    /// Sonido de la rueda de la fortuna mientras gira: el motor que la mueve y los crujidos de las
    /// cabinas. Va en el rotor y lee cuánto giró en cada fotograma, así que no depende de quién lo
    /// mueva. Volumen y tono siguen la rapidez del aro; con la rueda quieta no suena. Donde no hay
    /// oyente de audio (la réplica de la consola) no hace nada.
    /// </summary>
    public class SonidoRueda : MonoBehaviour
    {
        [Tooltip("Radio del aro en metros: convierte el giro en rapidez de la cabina.")]
        [SerializeField] float radio = 20f;
        [Tooltip("Rapidez de la cabina (m/s) con la que el motor suena a su volumen máximo.")]
        [SerializeField] float rapidezPlena = 1.2f;

        // Un salto mayor en un fotograma es una recolocación (carga, peldaño nuevo), no un giro.
        const float SaltoMaximoGrados = 20f;

        AudioSource motor, crujidos;
        float anguloAnterior, rapidez;
        bool listo;

        void Awake()
        {
            if (FindAnyObjectByType<AudioListener>() == null) return;
            motor = Bucle("Efectos/RuedaMotor");
            crujidos = Bucle("Efectos/RuedaCrujido");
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
            if (motor == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            float angulo = transform.localEulerAngles.z;
            float giro = Mathf.Abs(Mathf.DeltaAngle(anguloAnterior, angulo));
            anguloAnterior = angulo;
            if (!listo || giro > SaltoMaximoGrados) { listo = true; giro = 0f; }

            float medida = giro * Mathf.Deg2Rad * radio / dt;
            rapidez = Mathf.Lerp(rapidez, medida, 1f - Mathf.Exp(-6f * dt));   // suaviza los fotogramas irregulares
            float fuerza = Mathf.Clamp01(rapidez / rapidezPlena);

            Ajustar(motor, fuerza * 0.45f, 0.9f + 0.15f * fuerza, dt);
            Ajustar(crujidos, Mathf.Clamp01(rapidez / (0.6f * rapidezPlena)) * 0.5f, 1f, dt);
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
