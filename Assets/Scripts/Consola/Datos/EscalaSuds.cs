using System;

namespace VRET
{
    /// <summary>
    /// Anclas descriptivas de la escala SUDs (0 a 100, de 10 en 10), para que distintos terapeutas
    /// puntúen con el mismo criterio.
    /// </summary>
    public static class EscalaSuds
    {
        static readonly string[] Anclas =
        {
            "Calma total, sin ansiedad",
            "Alerta mínima, apenas perceptible",
            "Ansiedad leve, no interfiere",
            "Ansiedad leve a moderada, se nota pero se tolera",
            "Ansiedad moderada, incomodidad clara",
            "Ansiedad moderada, malestar evidente pero manejable",
            "Ansiedad moderada a alta, cuesta concentrarse",
            "Ansiedad alta, deseo de escapar",
            "Ansiedad muy alta, dificultad para pensar con claridad",
            "Ansiedad extrema, cerca del límite",
            "La peor ansiedad imaginable",
        };

        public static string Ancla(int valor) => Anclas[Math.Max(0, Math.Min(10, (valor + 5) / 10))];
    }
}
