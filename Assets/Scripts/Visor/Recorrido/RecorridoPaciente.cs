using System.Collections;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;

/// <summary>
/// Desplaza al paciente (el Camera Rig completo) a lo largo de la ruta del entorno cargado.
/// El paciente no tiene control locomotor: solo la sesión (por orden de la consola) invoca
/// los métodos públicos. El seguimiento de cabeza 6DoF se conserva intacto.
///
/// Jerarquía esperada:
///   PortadorPaciente            ← este script (se mueve por la spline)
///     └ AjusteCalibracion       ← lo ajusta Calibrar()
///         └ [BuildingBlock] Camera Rig
///             └ TrackingSpace → CenterEyeAnchor
/// </summary>
public class RecorridoPaciente : MonoBehaviour
{
    [Header("Cinemática (valores iniciales; calibrar con SSQ)")]
    [Tooltip("Velocidad de crucero en m/s.")]
    [SerializeField, Range(0.1f, 10f)] float velocidadCrucero = 1.0f;
    [Tooltip("Tope de velocidad que el operador no puede superar, en m/s.")]
    [SerializeField, Range(0.1f, 15f)] float velocidadMaximaPermitida = 3.0f;
    [Tooltip("Aceleración y frenado en m/s². Valores bajos reducen el mareo.")]
    [SerializeField, Range(0.05f, 3f)] float aceleracion = 0.5f;

    [Header("Calibración de posición del paciente")]
    [SerializeField] Transform ajusteCalibracion;
    [Tooltip("CenterEyeAnchor del Camera Rig.")]
    [SerializeField] Transform ojoCentral;
    [SerializeField] bool calibrarAlIniciar = true;

    SplineContainer trayectoria;
    float[] paradasMetros = new float[0];
    float distancia;           // metros recorridos (sin acotar en spline cerrada)
    float velocidad;           // m/s con signo
    float distanciaDestino;
    float frenado;             // m/s² con que se detiene cuando no avanza
    bool avanzando;            // false = pausado o detenido
    bool destinoPendiente;     // hay un destino que Reanudar() puede retomar
    int paradaPendiente = -1;
    float longitud;
    bool cerrada;
    bool suscritoARecentrado;

    public float VelocidadCrucero => velocidadCrucero;
    public float DistanciaMetros => cerrada ? Mathf.Repeat(distancia, longitud) : distancia;
    public float LongitudMetros => longitud;
    public bool Avanzando => avanzando;
    /// <summary>Velocidad actual en m/s, con signo. 0 = detenido.</summary>
    public float Velocidad => velocidad;
    /// <summary>Hay un destino que Reanudar() puede retomar (es decir, está en pausa).</summary>
    public bool TieneDestinoPendiente => destinoPendiente;
    /// <summary>Parada hacia la que viaja, o -1.</summary>
    public int ParadaDestino => paradaPendiente;
    /// <summary>Última parada alcanzada, o -1.</summary>
    public int UltimaParada { get; private set; } = -1;

    float InicioVuelta => Mathf.Floor(distancia / longitud) * longitud;

    IEnumerator Start()
    {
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

    /// <summary>Pone al paciente, detenido, al inicio de la ruta de un entorno.</summary>
    public void CambiarTrayectoria(SplineContainer nuevaTrayectoria, float[] nuevasParadasMetros)
    {
        trayectoria = nuevaTrayectoria;
        paradasMetros = nuevasParadasMetros ?? new float[0];
        longitud = trayectoria != null ? trayectoria.CalculateLength() : 0f;
        cerrada = trayectoria != null && trayectoria.Spline.Closed;
        distancia = 0f;
        velocidad = 0f;
        avanzando = false;
        destinoPendiente = false;
        paradaPendiente = -1;
        UltimaParada = -1;
        AplicarPose(orientar: true);
    }

    /// <summary>Avanza hasta el final (o en bucle indefinido si la spline es cerrada).</summary>
    public void Avanzar() => Viajar(cerrada ? float.PositiveInfinity : longitud, -1);

    /// <summary>Viaja con frenado suave hasta la parada indicada.</summary>
    public void IrAParada(int indice)
    {
        if (indice < 0 || indice >= paradasMetros.Length) return;
        float parada = Mathf.Clamp(paradasMetros[indice], 0f, longitud);
        if (cerrada)
        {
            // Próxima aparición de la parada hacia adelante.
            parada += InicioVuelta;
            if (parada < distancia - 0.01f) parada += longitud;
        }
        Viajar(parada, indice);
    }

    /// <summary>Viaja hasta una distancia de la ruta, en metros (dentro de la vuelta actual si es cerrada).</summary>
    public void IrADistancia(float metros) =>
        Viajar(Mathf.Clamp(metros, 0f, longitud) + (cerrada ? InicioVuelta : 0f), -1);

    /// <summary>Retirada: regresa al inicio de la trayectoria (en una ruta cerrada, por el lado más corto).</summary>
    public void RegresarAlInicio() => Viajar(cerrada ? Mathf.Round(distancia / longitud) * longitud : 0f, -1);

    void Viajar(float destino, int parada)
    {
        if (longitud <= 0f) return;
        distanciaDestino = destino;
        paradaPendiente = parada;
        avanzando = true;
        destinoPendiente = true;
    }

    /// <summary>Frena suavemente hasta detenerse. Reanudar() retoma el mismo destino.</summary>
    public void Pausar() => FrenarEn(float.PositiveInfinity);

    /// <summary>Como Pausar(), pero se detiene en 'segundos' como máximo aunque el frenado sea más brusco.</summary>
    public void FrenarEn(float segundos)
    {
        avanzando = false;
        frenado = Mathf.Max(aceleracion, Mathf.Abs(velocidad) / segundos);
    }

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
            velocidad = Mathf.MoveTowards(velocidad, 0f, frenado * dt);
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

        AplicarPose(orientar: false);
    }

    void Llegar()
    {
        avanzando = false;
        destinoPendiente = false;
        if (paradaPendiente < 0) return;
        UltimaParada = paradaPendiente;
        paradaPendiente = -1;
    }

    void AplicarPose(bool orientar)
    {
        if (trayectoria == null || longitud <= 0f) return;
        if (!trayectoria.Evaluate(DistanciaMetros / longitud, out float3 posicion, out float3 tangente, out _)) return;
        transform.position = posicion;
        if (!orientar) return;

        // El paciente nunca gira con la ruta (conflicto visuovestibular): solo se orienta al cargarla.
        Vector3 frente = tangente;
        frente.y = 0f;
        if (frente.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(frente.normalized, Vector3.up);
    }
}
