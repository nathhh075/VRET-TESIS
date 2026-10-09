using System.Collections;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Serialization;
using UnityEngine.Splines;
using VRET;

/// <summary>
/// Desplaza al paciente (el Camera Rig completo) a lo largo de una SplineContainer.
/// El paciente no tiene control locomotor: solo el operador (vía red) o la lógica de
/// sesión invocan los métodos públicos. El seguimiento de cabeza 6DoF se conserva intacto,
/// de modo que el paciente puede mirar alrededor e inclinarse físicamente.
///
/// Jerarquía esperada:
///   PortadorPaciente            ← este script (se mueve por la spline)
///     └ AjusteCalibracion       ← lo ajusta Calibrar()
///         └ [BuildingBlock] Camera Rig
///             └ TrackingSpace → CenterEyeAnchor
///
/// Requiere el paquete com.unity.splines. El modo de rotación (ModoRotacion) está en
/// Scripts/Comun/RutaEntorno.cs porque cada entorno declara el suyo.
/// </summary>
public class RecorridoPaciente : MonoBehaviour
{
    [Header("Trayectoria")]
    [FormerlySerializedAs("path")]
    [SerializeField] SplineContainer trayectoria;
    [Tooltip("Paradas en metros desde el inicio de la spline (p. ej. el borde del balcón).")]
    [FormerlySerializedAs("stopsMeters")]
    [SerializeField] float[] paradasMetros = new float[0];

    [Header("Cinemática (valores iniciales; calibrar con SSQ)")]
    [Tooltip("Velocidad de crucero en m/s.")]
    [FormerlySerializedAs("cruiseSpeed")]
    [SerializeField, Range(0.1f, 10f)] float velocidadCrucero = 1.0f;
    [Tooltip("Tope de velocidad que el operador no puede superar, en m/s.")]
    [FormerlySerializedAs("maxAllowedSpeed")]
    [SerializeField, Range(0.1f, 15f)] float velocidadMaximaPermitida = 3.0f;
    [Tooltip("Aceleración y frenado en m/s². Valores bajos reducen el mareo.")]
    [FormerlySerializedAs("acceleration")]
    [SerializeField, Range(0.05f, 3f)] float aceleracion = 0.5f;

    [Header("Rotación")]
    [FormerlySerializedAs("rotationMode")]
    [SerializeField] ModoRotacion modoRotacion = ModoRotacion.SinGiro;
    [Tooltip("Velocidad angular máxima en el modo Giro Horizontal, en grados/s.")]
    [FormerlySerializedAs("maxYawSpeed")]
    [SerializeField, Range(5f, 90f)] float velocidadGiroMaxima = 20f;
    [Tooltip("En el modo Giro Completo ignora el alabeo (roll) de la vía para mantener el horizonte nivelado.")]
    [FormerlySerializedAs("keepHorizonLevel")]
    [SerializeField] bool mantenerHorizonteNivelado = true;

    [Header("Calibración de posición del paciente")]
    [FormerlySerializedAs("calibrationOffset")]
    [SerializeField] Transform ajusteCalibracion;
    [Tooltip("CenterEyeAnchor del Camera Rig.")]
    [FormerlySerializedAs("centerEye")]
    [SerializeField] Transform ojoCentral;
    [FormerlySerializedAs("calibrateOnStart")]
    [SerializeField] bool calibrarAlIniciar = true;

    [Header("Eventos (para retroalimentar al operador y registrar la sesión)")]
    [FormerlySerializedAs("onStopReached")]
    public UnityEvent<int> alLlegarAParada = new UnityEvent<int>();
    [FormerlySerializedAs("onEndReached")]
    public UnityEvent alLlegarAlFinal = new UnityEvent();
    [FormerlySerializedAs("onProgress")]
    public UnityEvent<float> alCambiarProgreso = new UnityEvent<float>();

    float distancia;           // metros recorridos (sin acotar en spline cerrada)
    float velocidad;           // m/s con signo
    float distanciaDestino;    // destino actual en metros
    bool avanzando;            // true = avanzando hacia el destino; false = pausado/detenido
    bool destinoPendiente;     // hay un destino que Reanudar() puede retomar
    int paradaPendiente = -1;
    float longitud;
    bool cerrada;
    bool suscritoARecentrado;

    public int CantidadParadas => paradasMetros != null ? paradasMetros.Length : 0;
    public float VelocidadCrucero => velocidadCrucero;
    public float DistanciaMetros => cerrada ? Mathf.Repeat(distancia, longitud) : distancia;
    public float LongitudMetros => longitud;
    public float Progreso => longitud > 0f ? DistanciaMetros / longitud : 0f;
    public float VelocidadActual => Mathf.Abs(velocidad);
    public bool EnMovimiento => Mathf.Abs(velocidad) > 0.001f;
    /// <summary>true mientras viaja hacia un destino (false si está pausado o detenido).</summary>
    public bool Avanzando => avanzando;
    /// <summary>Hay un destino que Reanudar() puede retomar (es decir, está en pausa).</summary>
    public bool TieneDestinoPendiente => destinoPendiente;
    /// <summary>Parada hacia la que viaja, o -1.</summary>
    public int ParadaDestino => paradaPendiente;
    /// <summary>Última parada alcanzada, o -1.</summary>
    public int UltimaParada { get; private set; } = -1;

    // Start, OnDestroy, Update y OnDrawGizmosSelected conservan su nombre en inglés:
    // Unity los reconoce y los llama por ese nombre exacto.
    IEnumerator Start()
    {
        ActualizarTrayectoria();
        AplicarPose(0f, girarDeInmediato: true);

        if (calibrarAlIniciar && ojoCentral != null && ajusteCalibracion != null)
        {
            // Espera a que el seguimiento entregue una pose válida (máx. 3 s).
            float tiempoLimite = 3f;
            while (ojoCentral.localPosition.sqrMagnitude < 0.01f && tiempoLimite > 0f)
            {
                tiempoLimite -= Time.deltaTime;
                yield return null;
            }
            Calibrar();
        }

        // Si el paciente recentra el visor (botón Meta), se vuelve a centrar sobre la ruta.
        if (OVRManager.display != null)
        {
            OVRManager.display.RecenteredPose += Calibrar;
            suscritoARecentrado = true;
        }
    }

    void OnDestroy()
    {
        if (suscritoARecentrado && OVRManager.display != null)
            OVRManager.display.RecenteredPose -= Calibrar;
    }

    /// <summary>Recalcula la longitud y el tipo de spline. Llamar si se cambia la trayectoria en ejecución.</summary>
    public void ActualizarTrayectoria()
    {
        if (trayectoria == null) return;
        longitud = trayectoria.CalculateLength();
        cerrada = trayectoria.Spline.Closed;
    }

    /// <summary>Asigna otra trayectoria (p. ej. al cambiar de nivel de la jerarquía de exposición).</summary>
    public void CambiarTrayectoria(SplineContainer nuevaTrayectoria, float[] nuevasParadasMetros, ModoRotacion modo)
    {
        trayectoria = nuevaTrayectoria;
        paradasMetros = nuevasParadasMetros ?? new float[0];
        modoRotacion = modo;
        distancia = 0f;
        velocidad = 0f;
        avanzando = false;
        destinoPendiente = false;
        paradaPendiente = -1;
        UltimaParada = -1;
        ActualizarTrayectoria();
        AplicarPose(0f, girarDeInmediato: true);
    }

    // ───────────── API para la consola del operador ─────────────

    /// <summary>Avanza hasta el final (o en bucle indefinido si la spline es cerrada).</summary>
    public void Avanzar()
    {
        paradaPendiente = -1;
        distanciaDestino = cerrada ? float.PositiveInfinity : longitud;
        avanzando = true;
        destinoPendiente = true;
    }

    /// <summary>Viaja con frenado suave hasta la parada indicada.</summary>
    public void IrAParada(int indice)
    {
        if (indice < 0 || indice >= paradasMetros.Length) return;
        float parada = Mathf.Clamp(paradasMetros[indice], 0f, longitud);

        if (cerrada)
        {
            // Próxima aparición de la parada hacia adelante.
            float inicioVuelta = Mathf.Floor(distancia / longitud) * longitud;
            float candidata = inicioVuelta + parada;
            if (candidata < distancia - 0.01f) candidata += longitud;
            distanciaDestino = candidata;
        }
        else
        {
            distanciaDestino = parada;
        }
        paradaPendiente = indice;
        avanzando = true;
        destinoPendiente = true;
    }

    /// <summary>Viaja hasta una distancia arbitraria (en metros) sobre una spline abierta.</summary>
    public void IrADistancia(float metros)
    {
        distanciaDestino = Mathf.Clamp(metros, 0f, longitud);
        paradaPendiente = -1;
        avanzando = true;
        destinoPendiente = true;
    }

    /// <summary>Retirada: regresa al inicio de la trayectoria (o al inicio de la vuelta actual).</summary>
    public void RegresarAlInicio()
    {
        distanciaDestino = cerrada ? Mathf.Floor(distancia / longitud) * longitud : 0f;
        paradaPendiente = -1;
        avanzando = true;
        destinoPendiente = true;
    }

    /// <summary>Frena suavemente hasta detenerse. Reanudar() retoma el mismo destino.</summary>
    public void Pausar() { avanzando = false; }

    public void Reanudar() { if (destinoPendiente) avanzando = true; }

    /// <summary>Detención inmediata de seguridad (sin rampa de frenado).</summary>
    public void DetenerEmergencia()
    {
        avanzando = false;
        destinoPendiente = false;   // tras una detención de emergencia el operador debe dar una orden nueva
        velocidad = 0f;
    }

    public void FijarVelocidadCrucero(float metrosPorSegundo)
    {
        velocidadCrucero = Mathf.Clamp(metrosPorSegundo, 0.05f, velocidadMaximaPermitida);
    }

    /// <summary>
    /// Alinea la cabeza del paciente con el portador: su posición horizontal queda sobre la
    /// trayectoria y su mirada hacia el frente del recorrido. Llamarla con el paciente ya
    /// ubicado (de pie o sentado) y cada vez que el visor se recentre.
    /// </summary>
    public void Calibrar()
    {
        if (ajusteCalibracion == null || ojoCentral == null) return;

        ajusteCalibracion.localPosition = Vector3.zero;
        ajusteCalibracion.localRotation = Quaternion.identity;

        Vector3 posCabezaLocal = transform.InverseTransformPoint(ojoCentral.position);
        Vector3 frenteCabezaLocal = transform.InverseTransformDirection(ojoCentral.forward);
        frenteCabezaLocal.y = 0f;

        float giro = frenteCabezaLocal.sqrMagnitude > 1e-4f
            ? Vector3.SignedAngle(Vector3.forward, frenteCabezaLocal.normalized, Vector3.up)
            : 0f;

        Quaternion deshacerGiro = Quaternion.Euler(0f, -giro, 0f);
        Vector3 cabezaGirada = deshacerGiro * posCabezaLocal;

        ajusteCalibracion.localRotation = deshacerGiro;
        // Se conserva la altura real (seguimiento a nivel de piso); solo se corrige X/Z.
        ajusteCalibracion.localPosition = new Vector3(-cabezaGirada.x, 0f, -cabezaGirada.z);
    }

    // ───────────── Integración por fotograma ─────────────

    void Update()
    {
        if (trayectoria == null || longitud <= 0f) return;
        float dt = Time.deltaTime;

        if (avanzando)
        {
            float restante = distanciaDestino - distancia;

            if (Mathf.Abs(restante) < 0.005f && Mathf.Abs(velocidad) < 0.05f)
            {
                distancia = distanciaDestino;
                velocidad = 0f;
                Llegar();
            }
            else
            {
                // Velocidad máxima que aún permite frenar suave antes del destino: v = √(2·a·d)
                float limitePorFrenado = Mathf.Sqrt(2f * aceleracion * Mathf.Abs(restante));
                float deseada = Mathf.Sign(restante) * Mathf.Min(velocidadCrucero, limitePorFrenado);
                velocidad = Mathf.MoveTowards(velocidad, deseada, aceleracion * dt);
            }
        }
        else
        {
            velocidad = Mathf.MoveTowards(velocidad, 0f, aceleracion * dt);
        }

        float paso = velocidad * dt;
        if (avanzando)
        {
            float restante = distanciaDestino - distancia;
            // Nunca sobrepasar el destino.
            if (restante * paso >= 0f && Mathf.Abs(paso) > Mathf.Abs(restante)) paso = restante;
        }
        distancia += paso;

        if (!cerrada)
        {
            if (distancia <= 0f || distancia >= longitud) velocidad = 0f;
            distancia = Mathf.Clamp(distancia, 0f, longitud);
        }

        AplicarPose(dt, girarDeInmediato: false);
        alCambiarProgreso.Invoke(Progreso);
    }

    void Llegar()
    {
        avanzando = false;
        destinoPendiente = false;
        if (paradaPendiente >= 0)
        {
            int alcanzada = paradaPendiente;
            paradaPendiente = -1;
            UltimaParada = alcanzada;
            alLlegarAParada.Invoke(alcanzada);
        }
        else if (!cerrada && distancia >= longitud)
        {
            alLlegarAlFinal.Invoke();
        }
    }

    void AplicarPose(float dt, bool girarDeInmediato)
    {
        if (trayectoria == null || longitud <= 0f) return;

        float t = DistanciaMetros / longitud;
        float3 posicion, tangente, arriba;
        if (!trayectoria.Evaluate(t, out posicion, out tangente, out arriba)) return;

        transform.position = (Vector3)posicion;

        Vector3 frente = (Vector3)tangente;
        if (frente.sqrMagnitude < 1e-8f) return;
        frente.Normalize();

        switch (modoRotacion)
        {
            case ModoRotacion.SinGiro:
                // Solo se orienta una vez (al inicio) hacia la dirección de la trayectoria.
                if (girarDeInmediato) transform.rotation = MirarHorizontal(frente, transform.rotation);
                break;

            case ModoRotacion.GiroHorizontal:
            {
                Quaternion objetivo = MirarHorizontal(frente, transform.rotation);
                transform.rotation = girarDeInmediato
                    ? objetivo
                    : Quaternion.RotateTowards(transform.rotation, objetivo, velocidadGiroMaxima * dt);
                break;
            }

            case ModoRotacion.GiroCompleto:
            {
                Vector3 arribaRef = mantenerHorizonteNivelado ? Vector3.up : ((Vector3)arriba).normalized;
                // Evita la degeneración de LookRotation en tramos verticales.
                if (Mathf.Abs(Vector3.Dot(frente, arribaRef)) > 0.99f) arribaRef = ((Vector3)arriba).normalized;
                transform.rotation = Quaternion.LookRotation(frente, arribaRef);
                break;
            }
        }
    }

    static Quaternion MirarHorizontal(Vector3 frente, Quaternion respaldo)
    {
        frente.y = 0f;
        return frente.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(frente.normalized, Vector3.up) : respaldo;
    }

#if UNITY_EDITOR
    void OnDrawGizmosSelected()
    {
        if (trayectoria == null || paradasMetros == null) return;
        float largo = trayectoria.CalculateLength();
        if (largo <= 0f) return;
        Gizmos.color = Color.cyan;
        foreach (float p in paradasMetros)
            Gizmos.DrawWireSphere((Vector3)trayectoria.EvaluatePosition(Mathf.Clamp01(p / largo)), 0.3f);
    }
#endif
}
