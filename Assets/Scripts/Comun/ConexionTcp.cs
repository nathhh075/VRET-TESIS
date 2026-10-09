using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace VRET
{
    /// <summary>
    /// Una conexión TCP ya abierta que intercambia líneas de texto (un mensaje JSON por línea).
    /// La usan los dos lados: el servidor del visor y el cliente de la consola.
    ///
    /// Un hilo de fondo lee el socket y deja cada línea en una cola; el hilo principal de
    /// Unity las saca con <see cref="Recibir"/> en su Update. Así ningún método de Unity se
    /// llama fuera del hilo principal.
    /// </summary>
    public sealed class ConexionTcp : IDisposable
    {
        static readonly UTF8Encoding Utf8SinBom = new UTF8Encoding(false);

        readonly TcpClient cliente;
        readonly NetworkStream flujo;
        readonly StreamWriter escritor;
        readonly ConcurrentQueue<string> recibidos = new ConcurrentQueue<string>();
        readonly object candadoEscritura = new object();
        volatile bool abierta = true;

        /// <summary>IP del otro extremo.</summary>
        public string Remoto { get; }
        public bool Abierta => abierta;

        public ConexionTcp(TcpClient clienteConectado)
        {
            cliente = clienteConectado;
            cliente.NoDelay = true;          // sin agrupar paquetes: menor latencia
            cliente.SendTimeout = 2000;
            flujo = cliente.GetStream();
            escritor = new StreamWriter(flujo, Utf8SinBom) { AutoFlush = true, NewLine = "\n" };
            Remoto = (cliente.Client.RemoteEndPoint as IPEndPoint)?.Address.ToString() ?? "?";

            var hilo = new Thread(Leer) { IsBackground = true, Name = "VRET lectura TCP" };
            hilo.Start();
        }

        void Leer()
        {
            try
            {
                using (var lector = new StreamReader(flujo, Utf8SinBom))
                {
                    string linea;
                    while (abierta && (linea = lector.ReadLine()) != null)
                        if (linea.Length > 0) recibidos.Enqueue(linea);
                }
            }
            catch (Exception) { /* el otro lado cerró o se perdió la red */ }
            finally { abierta = false; }
        }

        /// <summary>Envía una línea. Devuelve false si la conexión ya no sirve.</summary>
        public bool Enviar(string linea)
        {
            if (!abierta) return false;
            try
            {
                lock (candadoEscritura) escritor.WriteLine(linea);
                return true;
            }
            catch (Exception)
            {
                Cerrar();
                return false;
            }
        }

        /// <summary>Saca la siguiente línea recibida, si hay alguna.</summary>
        public bool Recibir(out string linea) => recibidos.TryDequeue(out linea);

        public void Cerrar()
        {
            abierta = false;
            try { cliente.Close(); } catch (Exception) { }
        }

        public void Dispose() => Cerrar();
    }
}
