using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

/// <summary>
/// SOLO PARA PRUEBAS en el editor (Quest Link): controla RecorridoPaciente desde el
/// teclado del PC mientras no exista la consola del operador. Retirar o desactivar
/// cuando la consola por red esté lista.
///
///   Enter      → Avanzar (hasta el final)
///   Espacio    → Pausar / reanudar
///   1 … 9      → Ir a la parada N
///   R          → Regresar al inicio
///   Retroceso  → Detención de emergencia
///   + / −      → Velocidad ± 0,25 m/s
///   C          → Recalibrar posición del paciente
/// </summary>
[RequireComponent(typeof(RecorridoPaciente))]
public class ControlTecladoPrueba : MonoBehaviour
{
    [FormerlySerializedAs("showOverlay")]
    [SerializeField] bool mostrarPanel = true;

    RecorridoPaciente recorrido;
    bool pausado;
    string ultimoEvento = "—";

    void Awake()
    {
        recorrido = GetComponent<RecorridoPaciente>();
        recorrido.alLlegarAParada.AddListener(i => ultimoEvento = "Llegó a la parada " + (i + 1));
        recorrido.alLlegarAlFinal.AddListener(() => ultimoEvento = "Llegó al final");
    }

    void Update()
    {
        var teclado = Keyboard.current;
        if (teclado == null) return;

        if (teclado.enterKey.wasPressedThisFrame || teclado.numpadEnterKey.wasPressedThisFrame)
        {
            recorrido.Avanzar(); pausado = false; ultimoEvento = "Avanzar";
        }
        if (teclado.spaceKey.wasPressedThisFrame)
        {
            if (pausado) { recorrido.Reanudar(); ultimoEvento = "Reanudar"; }
            else { recorrido.Pausar(); ultimoEvento = "Pausa"; }
            pausado = !pausado;
        }
        if (teclado.rKey.wasPressedThisFrame)
        {
            recorrido.RegresarAlInicio(); pausado = false; ultimoEvento = "Regresar al inicio";
        }
        if (teclado.backspaceKey.wasPressedThisFrame)
        {
            recorrido.DetenerEmergencia(); pausado = false; ultimoEvento = "DETENCIÓN DE EMERGENCIA";
        }
        if (teclado.cKey.wasPressedThisFrame)
        {
            recorrido.Calibrar(); ultimoEvento = "Calibrado";
        }
        if (teclado.equalsKey.wasPressedThisFrame || teclado.numpadPlusKey.wasPressedThisFrame)
            recorrido.FijarVelocidadCrucero(recorrido.VelocidadCrucero + 0.25f);
        if (teclado.minusKey.wasPressedThisFrame || teclado.numpadMinusKey.wasPressedThisFrame)
            recorrido.FijarVelocidadCrucero(recorrido.VelocidadCrucero - 0.25f);

        for (int i = 0; i < 9 && i < recorrido.CantidadParadas; i++)
        {
            if (teclado[Key.Digit1 + i].wasPressedThisFrame || teclado[Key.Numpad1 + i].wasPressedThisFrame)
            {
                recorrido.IrAParada(i); pausado = false; ultimoEvento = "Ir a la parada " + (i + 1);
            }
        }
    }

    void OnGUI()
    {
        if (!mostrarPanel) return;
        GUI.Box(new Rect(10, 10, 360, 118), "Recorrido del paciente (prueba)");
        GUI.Label(new Rect(20, 34, 340, 20),
            string.Format("Distancia: {0:0.0} / {1:0.0} m  ({2:0%})", recorrido.DistanciaMetros, recorrido.LongitudMetros, recorrido.Progreso));
        GUI.Label(new Rect(20, 54, 340, 20),
            string.Format("Velocidad: {0:0.00} m/s   Crucero: {1:0.00} m/s", recorrido.VelocidadActual, recorrido.VelocidadCrucero));
        GUI.Label(new Rect(20, 74, 340, 20), "Último evento: " + ultimoEvento);
        GUI.Label(new Rect(20, 94, 340, 32),
            "Enter Avanzar · Espacio Pausa · 1-9 Parada · R Inicio\nRetroceso Emergencia · +/- Velocidad · C Calibrar");
    }
}
