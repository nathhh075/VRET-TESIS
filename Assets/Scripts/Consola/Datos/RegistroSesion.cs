using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace VRET
{
    /// <summary>
    /// Registro temporal de una sesión: cada orden del operador, cada evento del visor y cada
    /// puntuación SUDS, con el tiempo transcurrido desde el inicio. Se exporta a CSV.
    /// </summary>
    public class RegistroSesion
    {
        public struct Evento
        {
            public float segundos;
            public string tipo;
            public string detalle;
            public int suds;          // -1 si el evento no es una puntuación SUDS
        }

        public const string TipoSesion = "Sesión";
        public const string TipoEntorno = "Entorno";
        public const string TipoAjuste = "Ajuste";
        public const string TipoRecorrido = "Recorrido";
        public const string TipoSuds = "SUDS";
        public const string TipoEmergencia = "Emergencia";
        public const string TipoConexion = "Conexión";
        public const string TipoRefuerzo = "Refuerzo";
        public const string TipoObservacion = "Observación";

        readonly List<Evento> eventos = new List<Evento>();

        public string CodigoPaciente { get; }
        public DateTime Inicio { get; }
        public DateTime? Fin { get; private set; }
        public IReadOnlyList<Evento> Eventos => eventos;
        public int SudsInicial { get; private set; } = -1;
        public int SudsMaximo { get; private set; } = -1;
        public int SudsUltimo { get; private set; } = -1;
        public int PeldanoMaximo { get; private set; }
        public bool Activa => !Fin.HasValue;

        public float Segundos => (float)((Fin ?? DateTime.Now) - Inicio).TotalSeconds;

        public RegistroSesion(string codigoPaciente)
        {
            CodigoPaciente = string.IsNullOrEmpty(codigoPaciente) ? "PRUEBA" : codigoPaciente;
            Inicio = DateTime.Now;
            Anotar(TipoSesion, "Inicio de la sesión con " + CodigoPaciente);
        }

        public void Anotar(string tipo, string detalle, int suds = -1)
        {
            if (!Activa) return;
            eventos.Add(new Evento { segundos = Segundos, tipo = tipo, detalle = detalle, suds = suds });

            if (suds >= 0)
            {
                if (SudsInicial < 0) SudsInicial = suds;
                SudsMaximo = Math.Max(SudsMaximo, suds);
                SudsUltimo = suds;
            }
        }

        /// <summary>Anota que se alcanzó un peldaño (1…7).</summary>
        public void AnotarPeldano(int numero) => PeldanoMaximo = Math.Max(PeldanoMaximo, numero);

        public void Finalizar()
        {
            if (!Activa) return;
            Anotar(TipoSesion, "Fin de la sesión");
            Fin = DateTime.Now;
        }

        /// <summary>Guarda la sesión como CSV (separado por ';', abre bien en Excel en español). Devuelve la ruta.</summary>
        public string GuardarCsv(string carpeta)
        {
            Directory.CreateDirectory(carpeta);
            // El código lo escribe el operador: puede traer caracteres que un nombre de archivo o el CSV no admiten.
            string codigo = string.Join("_", CodigoPaciente.Split(Path.GetInvalidFileNameChars())).Replace(';', '_');
            string ruta = Path.Combine(carpeta, codigo + "_" + Inicio.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture) + ".csv");

            var texto = new StringBuilder();
            texto.AppendLine("paciente;fecha;tiempo_s;tiempo;tipo;detalle;suds");
            foreach (var evento in eventos)
            {
                texto.Append(codigo).Append(';')
                     .Append(Inicio.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append(';')
                     .Append(evento.segundos.ToString("0.0", CultureInfo.InvariantCulture)).Append(';')
                     .Append(FormatoTiempo(evento.segundos)).Append(';')
                     .Append(evento.tipo).Append(';')
                     // Las observaciones son texto libre: sin ';' ni saltos de línea, que romperían el CSV.
                     .Append((evento.detalle ?? "").Replace(';', ',').Replace('\r', ' ').Replace('\n', ' ')).Append(';')
                     .Append(evento.suds >= 0 ? evento.suds.ToString(CultureInfo.InvariantCulture) : "")
                     .AppendLine();
            }
            File.WriteAllText(ruta, texto.ToString(), new UTF8Encoding(true));
            return ruta;
        }

        /// <summary>mm:ss (o h:mm:ss si pasa de una hora).</summary>
        public static string FormatoTiempo(float segundos)
        {
            var t = TimeSpan.FromSeconds(Math.Max(0, segundos));
            return t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"mm\:ss");
        }
    }
}
