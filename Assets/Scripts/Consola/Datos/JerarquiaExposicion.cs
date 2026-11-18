namespace VRET
{
    /// <summary>
    /// Un peldaño de la jerarquía de exposición: un entorno con valores concretos de altura,
    /// contención y transparencia. El operador puede ajustarlos después con los controles finos.
    /// </summary>
    public class Peldano
    {
        public readonly string entorno;
        public readonly string titulo;
        public readonly float altura;
        public readonly bool barandas;
        public readonly float transparencia;

        public Peldano(string entorno, string titulo, float altura, bool barandas, float transparencia)
        {
            this.entorno = entorno;
            this.titulo = titulo;
            this.altura = altura;
            this.barandas = barandas;
            this.transparencia = transparencia;
        }

        /// <summary>Texto corto para la lista, p. ej. "Sin barandas · piso opaco".</summary>
        public string Detalle =>
            (barandas ? "Con barandas" : "Sin barandas") + " · " + DescribirPiso(transparencia);

        /// <summary>Título que dice el entorno: "Edificio · Piso 4 · 12 m", "Rueda de la fortuna · 15 m".</summary>
        public string Nombre => TituloIncluyeEntorno ? titulo : CatalogoEntornos.NombreVisible(entorno) + " · " + titulo;

        /// <summary>Segunda línea en la lista: el entorno (si el título no lo dice) y el detalle.</summary>
        public string Subtitulo =>
            (TituloIncluyeEntorno ? "" : CatalogoEntornos.NombreVisible(entorno) + " · ") + Detalle.ToLowerInvariant();

        bool TituloIncluyeEntorno => titulo.StartsWith(CatalogoEntornos.NombreVisible(entorno));

        public static string DescribirPiso(float transparencia) =>
            transparencia >= 0.66f ? "piso de vidrio" : transparencia > 0.01f ? "piso translúcido" : "piso opaco";
    }

    /// <summary>
    /// Jerarquía de 7 peldaños, de menor a mayor intensidad, construida con los tres entornos
    /// (edificio → rueda de la fortuna → acantilado). Los valores son un punto de partida para la
    /// calibración con profesionales; se cambian aquí.
    /// </summary>
    public static class JerarquiaExposicion
    {
        public static readonly Peldano[] Peldanos =
        {
            new Peldano(CatalogoEntornos.Edificio,    "Piso 2 · 6 m",          6f,  true,  0f),
            new Peldano(CatalogoEntornos.Edificio,    "Piso 4 · 12 m",         12f, true,  0f),
            new Peldano(CatalogoEntornos.Edificio,    "Piso 4 · 12 m",         12f, false, 0f),
            new Peldano(CatalogoEntornos.Edificio,    "Piso 8 · 24 m",         24f, false, 0.8f),
            new Peldano(CatalogoEntornos.RuedaFortuna, "Rueda de la fortuna · 15 m", 15f, true,  0f),
            new Peldano(CatalogoEntornos.RuedaFortuna, "Rueda de la fortuna · 30 m", 30f, false, 0f),
            new Peldano(CatalogoEntornos.Acantilado,  "Acantilado · 40 m",     40f, false, 0f),
        };
    }
}
