using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace VRET
{
    /// <summary>
    /// Lado de red de la consola:
    ///   • escucha las balizas UDP para descubrir visores en la red local,
    ///   • se conecta por TCP al visor (automáticamente al primero que encuentre, o a una IP escrita a mano),
    ///   • mide la latencia con ping/eco y recibe la telemetría (EstadoVisor).
    /// </summary>
    public class ClienteConsola : MonoBehaviour
    {
        public enum Fase { Buscando, Conectando, Conectado }

        public struct VisorEncontrado
        {
            public string direccion;
            public string nombre;
            public DateTime vistoUtc;
        }

        [SerializeField] bool conectarAutomaticamente = true;
        [Tooltip("Segundos sin telemetría tras los cuales se da la conexión por perdida.")]
        [SerializeField] float segundosSinEstadoParaCortar = 4f;

        readonly object candado = new object();
        readonly Dictionary<string, VisorEncontrado> encontrados = new Dictionary<string, VisorEncontrado>();
        readonly Stopwatch reloj = Stopwatch.StartNew();
        UdpClient oyente;
        volatile bool activo;
        ConexionTcp conexion;
        Task<TcpClient> intento;
        string direccionIntento = "";
        string ultimaDireccion = "";
        Timer latido;
        float proximoReintento;
        float ultimoEstadoEn;

        public Fase Estado { get; private set; } = Fase.Buscando;
        public string DireccionVisor { get; private set; } = "";
        /// <summary>Latencia de ida y vuelta en milisegundos, suavizada. -1 mientras no se haya medido.</summary>
        public float LatenciaMs { get; private set; } = -1f;
        public EstadoVisor UltimoEstado { get; private set; }
        public string UltimoError { get; private set; } = "";
        public bool Conectado => Estado == Fase.Conectado;
        public bool AutoConectar { get => conectarAutomaticamente; set => conectarAutomaticamente = value; }

        public event Action<EstadoVisor> alRecibirEstado;
        public event Action alConectar;
        public event Action alDesconectar;

        void OnEnable()
        {
            activo = true;
            try
            {
                oyente = new UdpClient();
                oyente.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                oyente.Client.Bind(new IPEndPoint(IPAddress.Any, Protocolo.PuertoBaliza));
                UdpClient socket = oyente;
                new Thread(() => EscucharBalizas(socket)) { IsBackground = true, Name = "VRET balizas" }.Start();
            }
            catch (SocketException e)
            {
                Debug.LogWarning("[VRET] No se pueden escuchar balizas en el puerto " + Protocolo.PuertoBaliza + ": " + e.Message +
                                 ". Conéctese escribiendo la IP del visor.");
            }
        }

        void OnDisable()
        {
            activo = false;
            try { oyente?.Close(); } catch (Exception) { }
            oyente = null;
            CerrarConexion(avisar: false);
        }

        // Hilo de fondo: recibe "VRET-VISOR|nombre|puerto" y anota quién lo envió.
        void EscucharBalizas(UdpClient socket)
        {
            var remoto = new IPEndPoint(IPAddress.Any, 0);
            while (activo)
            {
                try
                {
                    byte[] datos = socket.Receive(ref remoto);
                    string[] partes = Encoding.UTF8.GetString(datos).Split('|');
                    if (partes.Length < 2 || partes[0] != Protocolo.PrefijoBaliza) continue;
                    string direccion = remoto.Address.ToString();
                    lock (candado)
                        encontrados[direccion] = new VisorEncontrado { direccion = direccion, nombre = partes[1], vistoUtc = DateTime.UtcNow };
                }
                catch (SocketException) { if (!activo) return; }
                catch (ObjectDisposedException) { return; }
            }
        }

        /// <summary>Visores que enviaron baliza en los últimos 5 segundos, del más reciente al más antiguo.</summary>
        public List<VisorEncontrado> VisoresEncontrados()
        {
            var lista = new List<VisorEncontrado>();
            lock (candado)
            {
                foreach (var visor in encontrados.Values)
                    if ((DateTime.UtcNow - visor.vistoUtc).TotalSeconds < 5) lista.Add(visor);
            }
            lista.Sort((a, b) => b.vistoUtc.CompareTo(a.vistoUtc));
            return lista;
        }

        public void Conectar(string direccion)
        {
            CerrarConexion(avisar: true);
            direccionIntento = (direccion ?? "").Trim();
            if (direccionIntento.Length == 0) return;
            conectarAutomaticamente = true;
            Estado = Fase.Conectando;
            UltimoError = "";
            string destino = direccionIntento;
            intento = Task.Run(() => AbrirTcp(destino));
        }

        static TcpClient AbrirTcp(string direccion)
        {
            var cliente = new TcpClient();
            Task espera = cliente.ConnectAsync(direccion, Protocolo.PuertoTcp);
            if (!espera.Wait(3000))
            {
                cliente.Close();
                throw new TimeoutException("El visor no respondió");
            }
            return cliente;
        }

        /// <summary>Corta la conexión y deja de reconectar sola hasta el próximo Conectar().</summary>
        public void Desconectar()
        {
            ultimaDireccion = "";
            conectarAutomaticamente = false;
            CerrarConexion(avisar: true);
        }

        /// <summary>Envía un comando al visor. Devuelve false si no hay conexión.</summary>
        public bool Enviar(Comando comando) => conexion != null && conexion.Enviar(JsonUtility.ToJson(comando));

        void Update()
        {
            if (intento != null && intento.IsCompleted) TerminarIntento();

            if (conexion != null)
            {
                while (conexion != null && conexion.Recibir(out string linea)) Procesar(linea);

                if (conexion != null && (!conexion.Abierta || Time.unscaledTime - ultimoEstadoEn > segundosSinEstadoParaCortar))
                {
                    UltimoError = "Se perdió la conexión con el visor";
                    CerrarConexion(avisar: true);
                    proximoReintento = Time.unscaledTime + 1f;
                }
            }

            if (Estado == Fase.Buscando && conectarAutomaticamente && Time.unscaledTime >= proximoReintento)
            {
                proximoReintento = Time.unscaledTime + 2f;
                var visores = VisoresEncontrados();
                if (visores.Count > 0) Conectar(visores[0].direccion);
                else if (ultimaDireccion.Length > 0) Conectar(ultimaDireccion);
            }
        }

        void TerminarIntento()
        {
            if (intento.Status == TaskStatus.RanToCompletion)
            {
                conexion = new ConexionTcp(intento.Result);
                // Los pings salen de un hilo aparte: si la ventana de la consola se congela un momento
                // (al cargar una escena), el visor no debe creer que la perdió y frenar al paciente.
                ConexionTcp destino = conexion;
                latido = new Timer(_ => destino.Enviar(JsonUtility.ToJson(new Comando(Accion.Ping) { marca = reloj.Elapsed.TotalMilliseconds })),
                    null, 0, Mathf.RoundToInt(Protocolo.SegundosEntrePings * 1000f));
                Estado = Fase.Conectado;
                DireccionVisor = direccionIntento;
                ultimaDireccion = direccionIntento;
                LatenciaMs = -1f;
                ultimoEstadoEn = Time.unscaledTime;
                Debug.Log("[VRET] Conectado al visor " + DireccionVisor);
                alConectar?.Invoke();
            }
            else
            {
                Exception error = intento.Exception?.GetBaseException();
                UltimoError = "No se pudo conectar con " + direccionIntento + (error != null ? ": " + error.Message : "");
                Estado = Fase.Buscando;
                proximoReintento = Time.unscaledTime + 2f;
            }
            intento = null;
        }

        void Procesar(string linea)
        {
            string tipo = Protocolo.TipoDe(linea);
            if (tipo == Protocolo.TipoEstado)
            {
                UltimoEstado = JsonUtility.FromJson<EstadoVisor>(linea);
                ultimoEstadoEn = Time.unscaledTime;
                alRecibirEstado?.Invoke(UltimoEstado);
            }
            else if (tipo == Protocolo.TipoEco)
            {
                var eco = JsonUtility.FromJson<Eco>(linea);
                float idaYVuelta = (float)(reloj.Elapsed.TotalMilliseconds - eco.marca);
                LatenciaMs = LatenciaMs < 0f ? idaYVuelta : Mathf.Lerp(LatenciaMs, idaYVuelta, 0.3f);
            }
        }

        void CerrarConexion(bool avisar)
        {
            bool estabaConectado = conexion != null;
            latido?.Dispose();
            latido = null;
            conexion?.Cerrar();
            conexion = null;
            // Un intento que todavía no terminó se descarta; si llega a conectar, se cierra.
            if (intento != null && !intento.IsCompleted)
                intento.ContinueWith(t => { if (t.Status == TaskStatus.RanToCompletion) t.Result.Close(); });
            intento = null;
            UltimoEstado = null;
            LatenciaMs = -1f;
            Estado = Fase.Buscando;
            if (estabaConectado && avisar) alDesconectar?.Invoke();
        }
    }
}
