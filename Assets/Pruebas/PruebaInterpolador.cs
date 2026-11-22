using NUnit.Framework;
using UnityEngine;
using VRET;

/// <summary>La vista réplica de la consola no debe saltar aunque la telemetría llegue en ráfagas.</summary>
public class PruebaInterpolador
{
    static InterpoladorEstado.Muestra Muestra(double tiempo, float distancia) =>
        new InterpoladorEstado.Muestra { tiempo = tiempo, rotacion = Quaternion.identity, distancia = distancia, altura = distancia };

    [Test]
    public void Con_mensajes_en_rafagas_la_distancia_avanza_pareja()
    {
        var interpolador = new InterpoladorEstado();
        const float velocidad = 2f;
        double Enviado(int i) => i * 0.05;
        double Llegada(int i) => System.Math.Floor(Enviado(i) / 0.1 + 1e-9) * 0.1 + 0.13;   // llegan de a dos, con retraso
        int siguiente = 0;
        float anterior = -1f;
        float pasoEsperado = velocidad / 72f;
        for (double ahora = 0.6; ahora < 1.8; ahora += 1.0 / 72.0)
        {
            // Solo lo que ya llegó a esta hora, como en la consola real.
            for (; siguiente <= 40 && Llegada(siguiente) <= ahora; siguiente++)
                interpolador.Agregar(Llegada(siguiente), Muestra(Enviado(siguiente), velocidad * (float)Enviado(siguiente)));
            Assert.IsTrue(interpolador.Evaluar(ahora, 0f, out var m));
            if (anterior >= 0f)
            {
                float paso = m.distancia - anterior;
                Assert.GreaterOrEqual(paso, -1e-5f, "la distancia retrocedió");
                Assert.LessOrEqual(paso, pasoEsperado * 1.05f + 1e-4f, "la distancia dio un salto");
            }
            anterior = m.distancia;
            Assert.AreEqual(m.distancia, m.altura, 1e-4f, "altura y distancia deben moverse juntas");
        }
    }

    [Test]
    public void En_una_ruta_cerrada_interpola_por_el_lado_corto()
    {
        var interpolador = new InterpoladorEstado();
        interpolador.Agregar(10.0, Muestra(0.0, 9.8f));
        interpolador.Agregar(10.05, Muestra(0.05, 0.2f));
        Assert.IsTrue(interpolador.Evaluar(10.0 + InterpoladorEstado.Retraso + 0.025, 10f, out var m));
        float distanciaAlCero = Mathf.Min(m.distancia, 10f - m.distancia);
        Assert.Less(distanciaAlCero, 0.05f, "pasó por la mitad de la vuelta en vez de cruzar el inicio");
    }

    [Test]
    public void Si_el_visor_se_reinicia_descarta_lo_anterior()
    {
        var interpolador = new InterpoladorEstado();
        interpolador.Agregar(100.0, Muestra(50.0, 1f));
        interpolador.Agregar(100.05, Muestra(50.05, 1.1f));
        interpolador.Agregar(101.0, Muestra(0.2, 0f));
        Assert.AreEqual(1, interpolador.Cantidad);
    }
}
