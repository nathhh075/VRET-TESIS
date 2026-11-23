using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

namespace VRET
{
    /// <summary>
    /// Lado de red del visor:
    ///   • anuncia su presencia en la red local (baliza UDP cada segundo),
    ///   • acepta la conexión TCP de la consola (una a la vez; una nueva reemplaza a la anterior),
    ///   • responde los ping y entrega el resto de los comandos a quien se suscriba a alRecibirComando,
    ///   • da la consola por perdida si pasa un segundo sin recibir nada de ella.
    /// </summary>
    public class ServidorVisor : MonoBehaviour
    {
        [SerializeField] string nombreVisor = "Visor VRET";

        readonly object candado = new object();
        TcpListener escucha;
        TcpClient pendiente;          // conexión aceptada por el hilo, aún no tomada por Update
        ConexionTcp consola;
        UdpClient baliza;
        IPEndPoint[] destinosBaliza = new IPEndPoint[0];
        byte[] mensajeBaliza;
        float proximaBaliza;
        int balizasEnviadas;
        float ultimaSenal;
        volatile bool activo;

        /// <summary>Se dispara en el hilo principal por cada comando recibido (salvo los ping).</summary>
        public event Action<Comando> alRecibirComando;

        public string NombreVisor => nombreVisor;
        /// <summary>
        /// Se calcula en Update, después de leer lo que llegó: así un fotograma lento del visor,
        /// con los pings esperando en la cola, no se confunde con el silencio de la consola.
        /// </summary>
        public bool ConsolaConectada { get; private set; }
        /// <summary>Time.unscaledTime del último mensaje recibido de la consola.</summary>
        public float UltimaSenal => ultimaSenal;

        void OnEnable()
        {
            activo = true;
            try
            {
                escucha = new TcpListener(IPAddress.Any, Protocolo.PuertoTcp);
                escucha.Start();
                new Thread(Aceptar) { IsBackground = true, Name = "VRET aceptar" }.Start();
            }
            catch (SocketException e)
            {
                Debug.LogError("[VRET] El visor no pudo abrir el puerto " + Protocolo.PuertoTcp + ": " + e.Message);
            }

            baliza = new UdpClient { EnableBroadcast = true };
            mensajeBaliza = Encoding.UTF8.GetBytes(Protocolo.PrefijoBaliza + "|" + nombreVisor + "|" + Protocolo.PuertoTcp);
            destinosBaliza = DireccionesDeDifusion(Protocolo.PuertoBaliza);
        }

        void OnDisable()
        {
            activo = false;
            try { escucha?.Stop(); } catch (Exception) { }
            lock (candado) { pendiente?.Close(); pendiente = null; }
            consola?.Cerrar();
            consola = null;
            ConsolaConectada = false;
            baliza?.Close();
            baliza = null;
        }

        // Hilo de fondo: espera conexiones de la consola.
        void Aceptar()
        {
            while (activo)
            {
                try
                {
                    TcpClient nuevo = escucha.AcceptTcpClient();
                    lock (candado)
                    {
                        pendiente?.Close();
                        pendiente = nuevo;
                    }
                }
                catch (SocketException) { if (!activo) return; }
                catch (ObjectDisposedException) { return; }
                catch (InvalidOperationException) { return; }
            }
        }

        void Update()
        {
            TcpClient nuevo;
            lock (candado) { nuevo = pendiente; pendiente = null; }
            if (nuevo != null)
            {
                consola?.Cerrar();
                consola = new ConexionTcp(nuevo);
                ultimaSenal = Time.unscaledTime;
                Debug.Log("[VRET] Consola conectada desde " + consola.Remoto);
            }

            if (consola != null)
            {
                while (consola != null && consola.Recibir(out string linea)) Procesar(linea);
                if (consola != null && !consola.Abierta)
                {
                    Debug.Log("[VRET] Consola desconectada");
                    consola = null;
                }
            }

            ConsolaConectada = consola != null && Time.unscaledTime - ultimaSenal < Protocolo.SegundosSinSenal;

            if (Time.unscaledTime >= proximaBaliza)
            {
                proximaBaliza = Time.unscaledTime + Protocolo.SegundosEntreBalizas;
                EnviarBaliza();
            }
        }

        void Procesar(string linea)
        {
            ultimaSenal = Time.unscaledTime;
            if (Protocolo.TipoDe(linea) != Protocolo.TipoComando) return;
            Comando comando = JsonUtility.FromJson<Comando>(linea);
            if (comando == null || string.IsNullOrEmpty(comando.accion)) return;

            if (comando.accion == Accion.Ping)
            {
                consola.Enviar(JsonUtility.ToJson(new Eco { marca = comando.marca }));
                return;
            }
            alRecibirComando?.Invoke(comando);
        }

        /// <summary>Envía un mensaje (EstadoVisor, Eco…) a la consola, si hay una conectada.</summary>
        public void Enviar(object mensaje)
        {
            if (ConsolaConectada) consola.Enviar(JsonUtility.ToJson(mensaje));
        }

        void EnviarBaliza()
        {
            if (baliza == null) return;
            // Las interfaces de red pueden cambiar (otra Wi-Fi): se recalculan de vez en cuando.
            if (++balizasEnviadas % 15 == 0) destinosBaliza = DireccionesDeDifusion(Protocolo.PuertoBaliza);
            foreach (var destino in destinosBaliza)
            {
                try { baliza.Send(mensajeBaliza, mensajeBaliza.Length, destino); }
                catch (Exception) { /* red no disponible: se reintenta en la próxima baliza */ }
            }
        }

        /// <summary>
        /// Difusión general, la difusión de cada red local (p. ej. 192.168.1.255) y el propio
        /// equipo (para probar visor y consola en el mismo PC).
        /// </summary>
        static IPEndPoint[] DireccionesDeDifusion(int puerto)
        {
            var destinos = new List<IPEndPoint>
            {
                new IPEndPoint(IPAddress.Broadcast, puerto),
                new IPEndPoint(IPAddress.Loopback, puerto)
            };
            try
            {
                foreach (var red in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (red.OperationalStatus != OperationalStatus.Up || red.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (var direccion in red.GetIPProperties().UnicastAddresses)
                    {
                        if (direccion.Address.AddressFamily != AddressFamily.InterNetwork || direccion.IPv4Mask == null) continue;
                        byte[] ip = direccion.Address.GetAddressBytes();
                        byte[] mascara = direccion.IPv4Mask.GetAddressBytes();
                        if (mascara.Length != 4 || mascara[0] == 0) continue;
                        var difusion = new byte[4];
                        for (int i = 0; i < 4; i++) difusion[i] = (byte)(ip[i] | ~mascara[i]);
                        destinos.Add(new IPEndPoint(new IPAddress(difusion), puerto));
                    }
                }
            }
            catch (Exception)
            {
                // Algunas plataformas no exponen las máscaras de red; queda la difusión general.
            }
            return destinos.ToArray();
        }
    }
}
