using System;
using UnityEngine;

namespace VRET
{
    /// <summary>
    /// Formato de los mensajes entre la consola (PC) y el visor (Quest).
    ///
    ///   • Descubrimiento: el visor difunde por UDP, cada segundo, el texto
    ///     "VRET-VISOR|nombre|puertoTcp". La consola lo escucha y obtiene la IP del visor.
    ///   • Sesión: la consola abre una conexión TCP con el visor. Cada mensaje es un objeto
    ///     JSON en una sola línea terminada en '\n'. El campo "tipo" dice cómo leer el resto.
    ///
    /// La consola envía <see cref="Comando"/>; el visor responde con <see cref="EstadoVisor"/>
    /// (telemetría, 20 veces por segundo) y con <see cref="Eco"/> a cada ping. El ping es además la
    /// señal de presencia de la consola: si deja de llegar, el visor detiene al paciente.
    /// </summary>
    public static class Protocolo
    {
        public const int PuertoTcp = 47800;
        public const int PuertoBaliza = 47801;
        public const string PrefijoBaliza = "VRET-VISOR";
        public const float SegundosEntreBalizas = 1f;
        public const float EstadosPorSegundo = 20f;
        public const float SegundosEntrePings = 0.25f;
        /// <summary>Silencio de la consola tras el cual el visor la da por perdida.</summary>
        public const float SegundosSinSenal = 1f;

        public const string TipoComando = "comando";
        public const string TipoEstado = "estado";
        public const string TipoEco = "eco";

        [Serializable] class Encabezado { public string tipo; }

        /// <summary>Lee solo el campo "tipo" de un mensaje. Devuelve null si el texto no es JSON válido.</summary>
        public static string TipoDe(string json)
        {
            try { return JsonUtility.FromJson<Encabezado>(json)?.tipo; }
            catch (ArgumentException) { return null; }
        }
    }

    /// <summary>Acciones que la consola le pide al visor (campo <see cref="Comando.accion"/>).</summary>
    public static class Accion
    {
        public const string CargarEntorno = "cargarEntorno";  // texto = nombre de la escena de entorno
        public const string Altura = "altura";                // valor = metros
        public const string Barandas = "barandas";            // activo
        public const string Transparencia = "transparencia";  // valor = 0 (opaco) … 1 (vidrio)
        public const string Avanzar = "avanzar";
        public const string Pausar = "pausar";
        public const string Reanudar = "reanudar";
        public const string IrAParada = "irAParada";          // indice
        public const string Regresar = "regresar";
        public const string Velocidad = "velocidad";          // valor = m/s
        public const string Calibrar = "calibrar";
        public const string Felicitar = "felicitar";      // refuerzo positivo en el visor
        public const string Emergencia = "emergencia";
        public const string Ping = "ping";                    // marca = reloj de la consola (ms)
    }

    /// <summary>Orden de la consola al visor.</summary>
    [Serializable]
    public class Comando
    {
        public string tipo = Protocolo.TipoComando;
        public string accion;
        public string texto;
        public float valor;
        public int indice;
        public bool activo;
        public double marca;

        public Comando() { }
        public Comando(string accion) { this.accion = accion; }
    }

    /// <summary>Valores de <see cref="EstadoVisor.movimiento"/>.</summary>
    public static class EstadoMovimiento
    {
        public const string Detenido = "detenido";
        public const string Avanzando = "avanzando";
        public const string Pausado = "pausado";
    }

    /// <summary>
    /// Telemetría del visor. La consola la usa para mover la cámara réplica y para aplicar
    /// en su copia del entorno exactamente los mismos parámetros que ve el paciente.
    /// </summary>
    [Serializable]
    public class EstadoVisor
    {
        public string tipo = Protocolo.TipoEstado;
        public string nombreVisor;
        public string entorno;              // escena de entorno cargada ("" si ninguna)
        public bool cargando;
        public bool emergencia;             // pausa de emergencia activa (paciente en la zona de calma)
        public Vector3 cabezaPosicion;      // ojo central, en coordenadas del mundo
        public Quaternion cabezaRotacion;
        public float altura;
        public bool barandas;
        public float transparencia;
        public string movimiento;           // ver EstadoMovimiento
        public float distancia;             // metros recorridos sobre la ruta
        public float longitud;              // largo total de la ruta
        public float velocidadCrucero;
        public int ultimaParada = -1;
        public int paradaDestino = -1;
        public float hz;                    // fotogramas por segundo reales del visor
        public float tiempo;                // reloj del visor al enviar, en s; la consola interpola con él
        public int felicitaciones;          // felicitaciones mostradas al paciente desde que arrancó el visor
        public bool felicitacionAutomatica; // la última fue automática, al llegar a la última parada
        // Avatar del paciente: manos (mandos) y piso bajo sus pies, en coordenadas del mundo.
        public Vector3 manoIzquierdaPosicion, manoDerechaPosicion;
        public Quaternion manoIzquierdaRotacion, manoDerechaRotacion;
        public bool manoIzquierdaVisible, manoDerechaVisible;
        public float sueloAltura;
    }

    /// <summary>Respuesta del visor a un ping; sirve para medir la latencia de ida y vuelta.</summary>
    [Serializable]
    public class Eco
    {
        public string tipo = Protocolo.TipoEco;
        public double marca;
    }
}
