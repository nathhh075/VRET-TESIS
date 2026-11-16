namespace VRET
{
    /// <summary>
    /// Escenas de entorno del prototipo. Viven en Assets/Escenas/Entornos y las cargan,
    /// de forma aditiva, tanto el visor como la consola.
    /// </summary>
    public static class CatalogoEntornos
    {
        public const string Carpeta = "Assets/Escenas/Entornos/";

        public const string Edificio = "Edificio";
        public const string RuedaFortuna = "RuedaFortuna";
        public const string Acantilado = "Acantilado";
        /// <summary>Entorno a nivel del suelo; es el inicio de la sesión y el destino de la pausa de emergencia.</summary>
        public const string ZonaCalma = "ZonaCalma";

        /// <summary>Los tres entornos de exposición, de menor a mayor intensidad.</summary>
        public static readonly string[] Exposicion = { Edificio, RuedaFortuna, Acantilado };

        public static readonly string[] Todos = { Edificio, RuedaFortuna, Acantilado, ZonaCalma };

        public static string NombreVisible(string escena)
        {
            switch (escena)
            {
                case Edificio: return "Edificio";
                case RuedaFortuna: return "Rueda de la fortuna";
                case Acantilado: return "Acantilado";
                case ZonaCalma: return "Zona de calma";
                case null:
                case "": return "Sin entorno";
                default: return escena;
            }
        }

        public static string Ruta(string escena) => Carpeta + escena + ".unity";
    }
}
