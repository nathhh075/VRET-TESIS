using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using VRET;

/// <summary>
/// Prueba de estrés del cuerpo del paciente: recorre movimientos difíciles (manos sobre la cabeza, tras la
/// espalda, cruzadas o fuera de alcance, giros rápidos, agacharse, mirar arriba y abajo, mandos que se pierden,
/// caminar y viajar en un vehículo que gira) y comprueba que los huesos no salten de un fotograma a otro, que
/// los codos no se metan en el pecho, que las rodillas no se doblen hacia atrás y que no aparezcan valores NaN.
/// </summary>
public class PruebaAvatarEstres
{
    const float Dt = 1f / 72f;

    class Medida
    {
        public string escenario;
        public int fotogramas, nan, saltosCodo, saltosRodilla, codoEnPecho, rodillaAtras, manoLejos, giroMuneca, pieHundido;
        public float peorSaltoCodo, peorSaltoRodilla, peorManoLejos, peorGiroMuneca;
        public bool Falla => nan > 0 || saltosCodo > 0 || saltosRodilla > 0 || codoEnPecho > 0 || rodillaAtras > 0 || manoLejos > 0 || giroMuneca > 0 || pieHundido > 0;
        public override string ToString() =>
            $"{escenario}: NaN {nan}, saltos de codo {saltosCodo} (peor {peorSaltoCodo:F3} m), saltos de rodilla {saltosRodilla} (peor {peorSaltoRodilla:F3} m), " +
            $"codo en el pecho {codoEnPecho}, rodilla hacia atrás {rodillaAtras}, mano lejos del mando {manoLejos} (peor {peorManoLejos:F3} m), " +
            $"muñeca torcida {giroMuneca} (peor {peorGiroMuneca:F0}°), pie bajo el piso {pieHundido}, de {fotogramas} fotogramas";
    }

    delegate void Paso(int i, float t, ref AvatarPaciente.Pose cabeza, ref AvatarPaciente.Pose izq, ref AvatarPaciente.Pose der, ref float suelo);

    [Test]
    public void El_cuerpo_no_se_rompe_en_movimientos_dificiles()
    {
        var avatar = AvatarPaciente.Crear("Avatar de estrés");
        Assert.NotNull(avatar);
        // Relación mano-antebrazo en reposo (antes de mover nada), para medir cuánto se retuerce la muñeca.
        foreach (var lado in new[] { "Left", "Right" })
        {
            Transform antebrazo = Hijo(avatar.transform, lado + "ForeArm"), mano = Hijo(avatar.transform, lado + "Hand");
            reposo[mano] = (Quaternion.Inverse(antebrazo.rotation) * mano.rotation,
                            antebrazo.InverseTransformDirection(mano.position - antebrazo.position).normalized);
        }
        var informe = new StringBuilder();
        bool falla = false;
        try
        {
            var escenarios = new List<(string, int, Paso, Transform)>
            {
                ("Manos por todo el alcance", 1400, ManosAlrededor, null),
                ("Manos sobre la cabeza y tras la espalda", 900, ManosExtremas, null),
                ("Manos cruzadas frente al pecho", 700, ManosCruzadas, null),
                ("Giro rápido de 180° con las manos al frente", 600, GiroRapido, null),
                ("Agacharse y levantarse", 800, Agacharse, null),
                ("Mirar arriba, abajo e inclinar la cabeza", 700, MirarExtremos, null),
                ("Mandos que se pierden y vuelven", 900, MandosIntermitentes, null),
                ("Mando fuera de alcance", 500, ManoLejana, null),
                ("Muñecas giradas al máximo", 700, MunecasGiradas, null),
                ("Caminar y girar", 900, Caminar, null),
            };
            var vehiculo = new GameObject("Vehículo de prueba").transform;
            escenarios.Add(("En un vehículo que avanza y gira", 900, EnVehiculo(vehiculo), vehiculo));
            foreach (var (nombre, n, paso, espacio) in escenarios)
            {
                var m = Recorrer(avatar, nombre, n, paso, espacio);
                informe.AppendLine(m.ToString());
                falla |= m.Falla;
            }
            Object.Destroy(vehiculo.gameObject);
        }
        finally { Object.Destroy(avatar.gameObject); }
        Debug.Log("[Estrés del avatar]\n" + informe);
        Assert.IsFalse(falla, informe.ToString());
    }

    static Medida Recorrer(AvatarPaciente avatar, string nombre, int fotogramas, Paso paso, Transform vehiculo)
    {
        var m = new Medida { escenario = nombre, fotogramas = fotogramas };
        var t = avatar.transform;
        Transform caderas = Hijo(t, "Hips"), cuello = Hijo(t, "Neck");
        Transform[] codos = { Hijo(t, "LeftForeArm"), Hijo(t, "RightForeArm") };
        Transform[] manos = { Hijo(t, "LeftHand"), Hijo(t, "RightHand") };
        Transform[] muslos = { Hijo(t, "LeftUpLeg"), Hijo(t, "RightUpLeg") };
        Transform[] rodillas = { Hijo(t, "LeftLeg"), Hijo(t, "RightLeg") };
        Transform[] pies = { Hijo(t, "LeftFoot"), Hijo(t, "RightFoot") };
        var codoAntes = new Vector3[2];
        var rodillaAntes = new Vector3[2];
        var manoAntes = new Vector3[2];
        var tobilloAntes = new Vector3[2];
        var cambioMando = new int[] { -999, -999 };
        var validoAntes = new[] { true, true };
        // Se empieza de pie con las manos al frente, como al ponerse el visor.
        for (int i = 0; i < 40; i++)
            avatar.Actualizar(new AvatarPaciente.Pose(new Vector3(0f, 1.6f, 0f), Quaternion.identity),
                new AvatarPaciente.Pose(new Vector3(-0.2f, 1.1f, 0.3f), Quaternion.Euler(30f, 0f, 0f)),
                new AvatarPaciente.Pose(new Vector3(0.2f, 1.1f, 0.3f), Quaternion.Euler(30f, 0f, 0f)), 0f, vehiculo, false, Dt);

        for (int i = 0; i < fotogramas; i++)
        {
            float tiempo = i * Dt;
            var cabeza = new AvatarPaciente.Pose(new Vector3(0f, 1.6f, 0f), Quaternion.identity);
            var izq = new AvatarPaciente.Pose(new Vector3(-0.2f, 1.1f, 0.3f), Quaternion.Euler(30f, 0f, 0f));
            var der = new AvatarPaciente.Pose(new Vector3(0.2f, 1.1f, 0.3f), Quaternion.Euler(30f, 0f, 0f));
            float suelo = 0f;
            paso(i, tiempo, ref cabeza, ref izq, ref der, ref suelo);
            avatar.Actualizar(cabeza, izq, der, suelo, vehiculo, false, Dt);

            Vector3 eje = (cuello.position - caderas.position).normalized;
            for (int lado = 0; lado < 2; lado++)
            {
                var mando = lado == 0 ? izq : der;
                Vector3 codo = codos[lado].position, mano = manos[lado].position;
                foreach (var p in new[] { codo, mano, rodillas[lado].position, pies[lado].position })
                    if (float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z)) m.nan++;
                if (i > 0)
                {
                    // Un codo que salta mucho más que la mano es un codo que se dio la vuelta.
                    float saltoCodo = Vector3.Distance(codo, codoAntes[lado]) - Vector3.Distance(mano, manoAntes[lado]);
                    if (saltoCodo > 0.06f)
                    {
                        m.saltosCodo++; m.peorSaltoCodo = Mathf.Max(m.peorSaltoCodo, saltoCodo);
                        var hombro = Hijo(t, lado == 0 ? "LeftArm" : "RightArm").position;
                        Debug.Log($"[Estrés] salto de codo en '{nombre}' f{i} lado {lado}: {saltoCodo:F3} m, mano a {Vector3.Distance(hombro, mano):F3} m del hombro, mano {mano}");
                    }
                    float saltoRodilla = Vector3.Distance(rodillas[lado].position, rodillaAntes[lado]) - Vector3.Distance(pies[lado].position, tobilloAntes[lado]);
                    if (saltoRodilla > 0.06f) { m.saltosRodilla++; m.peorSaltoRodilla = Mathf.Max(m.peorSaltoRodilla, saltoRodilla); }
                }
                codoAntes[lado] = codo; manoAntes[lado] = mano;
                rodillaAntes[lado] = rodillas[lado].position; tobilloAntes[lado] = pies[lado].position;

                // Codo dentro del pecho: a menos de 9 cm del eje del tronco, entre la cadera y el cuello.
                Vector3 rel = codo - caderas.position;
                float h = Vector3.Dot(rel, eje);
                // Solo cuenta si la mano está fuera del tronco (con la mano dentro del cuerpo, la postura es imposible).
                Vector3 relMano = mano - caderas.position;
                bool manoFuera = (relMano - eje * Vector3.Dot(relMano, eje)).magnitude > 0.17f;
                if (manoFuera && h > 0.1f && h < Vector3.Distance(cuello.position, caderas.position) && (rel - eje * h).magnitude < 0.09f) m.codoEnPecho++;

                // Rodilla hacia atrás respecto de la punta del pie.
                Vector3 medio = (muslos[lado].position + pies[lado].position) / 2f;
                Vector3 frentePie = Vector3.ProjectOnPlane(pies[lado].position - Hijo(pies[lado], lado == 0 ? "LeftToeBase" : "RightToeBase").position, Vector3.up);
                Vector3 dobla = Vector3.ProjectOnPlane(rodillas[lado].position - medio, Vector3.up);
                if (dobla.magnitude > 0.02f && Vector3.Dot(dobla, -frentePie.normalized) < -0.02f) m.rodillaAtras++;

                if (mando.valida != validoAntes[lado]) { cambioMando[lado] = i; validoAntes[lado] = mando.valida; }
                // Tras perder o recuperar el mando, la mano viaja a propósito durante la transición.
                if (mando.valida && i - cambioMando[lado] > 45)
                {
                    Vector3 objetivo = mando.posicion - mando.rotacion * Vector3.forward * 0.07f;
                    float lejos = Vector3.Distance(mano, objetivo);
                    float alcance = Vector3.Distance(Hijo(t, lado == 0 ? "LeftArm" : "RightArm").position, objetivo);
                    if (alcance > 0.19f && alcance < 0.62f && lejos > 0.04f) { m.manoLejos++; m.peorManoLejos = Mathf.Max(m.peorManoLejos, lejos); }
                    // Giro de la mano respecto del antebrazo, alrededor del antebrazo (lo que retuerce la manga).
                    float giro = Mathf.Abs(Torsion(codos[lado], manos[lado]));
                    if (giro > 100f) { m.giroMuneca++; m.peorGiroMuneca = Mathf.Max(m.peorGiroMuneca, giro); }
                }
                if (pies[lado].position.y < suelo - 0.02f) m.pieHundido++;
            }
        }
        return m;
    }

    // Torsión (grados) de la mano respecto del antebrazo, alrededor del antebrazo, comparada con el reposo.
    static readonly Dictionary<Transform, (Quaternion relativo, Vector3 eje)> reposo = new Dictionary<Transform, (Quaternion, Vector3)>();
    static float Torsion(Transform antebrazo, Transform mano)
    {
        var (r, eje) = reposo[mano];
        Quaternion desvio = Quaternion.Inverse(antebrazo.rotation) * mano.rotation * Quaternion.Inverse(r);
        return AvatarPaciente.Torsion(desvio, eje);
    }

    static float Onda(float t, float f, float fase) => Mathf.Sin(t * f + fase);

    static void ManosAlrededor(int i, float t, ref AvatarPaciente.Pose c, ref AvatarPaciente.Pose iz, ref AvatarPaciente.Pose de, ref float s)
    {
        iz.posicion = new Vector3(-0.25f + 0.35f * Onda(t, 0.9f, 0f), 1.15f + 0.45f * Onda(t, 0.7f, 1f), 0.25f + 0.3f * Onda(t, 0.5f, 2f));
        de.posicion = new Vector3(0.25f + 0.35f * Onda(t, 0.8f, 3f), 1.15f + 0.45f * Onda(t, 0.6f, 4f), 0.25f + 0.3f * Onda(t, 0.55f, 5f));
        iz.rotacion = Quaternion.Euler(40f * Onda(t, 1.1f, 0f), 50f * Onda(t, 0.9f, 1f), 40f * Onda(t, 0.7f, 2f));
        de.rotacion = Quaternion.Euler(40f * Onda(t, 1.0f, 3f), 50f * Onda(t, 0.8f, 4f), 40f * Onda(t, 0.6f, 5f));
    }

    static void ManosExtremas(int i, float t, ref AvatarPaciente.Pose c, ref AvatarPaciente.Pose iz, ref AvatarPaciente.Pose de, ref float s)
    {
        float k = Mathf.PingPong(t * 0.4f, 1f);   // de sobre la cabeza a detrás de la espalda
        iz.posicion = Vector3.Lerp(new Vector3(-0.15f, 2.05f, 0.05f), new Vector3(-0.15f, 0.95f, -0.25f), k);
        de.posicion = Vector3.Lerp(new Vector3(0.15f, 0.95f, -0.25f), new Vector3(0.15f, 2.05f, 0.05f), k);
        iz.rotacion = Quaternion.Euler(Mathf.Lerp(-80f, 60f, k), 0f, 0f);
        de.rotacion = Quaternion.Euler(Mathf.Lerp(60f, -80f, k), 0f, 0f);
    }

    static void ManosCruzadas(int i, float t, ref AvatarPaciente.Pose c, ref AvatarPaciente.Pose iz, ref AvatarPaciente.Pose de, ref float s)
    {
        float k = 0.5f + 0.5f * Onda(t, 1.2f, 0f);
        iz.posicion = new Vector3(Mathf.Lerp(-0.3f, 0.25f, k), 1.25f, Mathf.Lerp(0.35f, 0.12f, k));
        de.posicion = new Vector3(Mathf.Lerp(0.3f, -0.25f, k), 1.2f, Mathf.Lerp(0.35f, 0.14f, k));
        iz.rotacion = Quaternion.Euler(10f, Mathf.Lerp(0f, 70f, k), 0f);
        de.rotacion = Quaternion.Euler(10f, Mathf.Lerp(0f, -70f, k), 0f);
    }

    static void GiroRapido(int i, float t, ref AvatarPaciente.Pose c, ref AvatarPaciente.Pose iz, ref AvatarPaciente.Pose de, ref float s)
    {
        float giro = Mathf.PingPong(t * 240f, 180f);   // 180° en 0,75 s, ida y vuelta
        var q = Quaternion.Euler(0f, giro, 0f);
        c.rotacion = q;
        iz.posicion = c.posicion + q * new Vector3(-0.2f, -0.5f, 0.3f);
        de.posicion = c.posicion + q * new Vector3(0.2f, -0.5f, 0.3f);
        iz.rotacion = de.rotacion = q * Quaternion.Euler(30f, 0f, 0f);
    }

    static void Agacharse(int i, float t, ref AvatarPaciente.Pose c, ref AvatarPaciente.Pose iz, ref AvatarPaciente.Pose de, ref float s)
    {
        float y = Mathf.Lerp(1.6f, 0.85f, 0.5f - 0.5f * Mathf.Cos(t * 1.2f));
        c.posicion = new Vector3(0f, y, 0.1f * (1.6f - y));
        c.rotacion = Quaternion.Euler(Mathf.Lerp(0f, 40f, (1.6f - y) / 0.75f), 0f, 0f);
        iz.posicion = new Vector3(-0.22f, y - 0.45f, 0.3f);
        de.posicion = new Vector3(0.22f, y - 0.45f, 0.3f);
    }

    static void MirarExtremos(int i, float t, ref AvatarPaciente.Pose c, ref AvatarPaciente.Pose iz, ref AvatarPaciente.Pose de, ref float s)
    {
        c.rotacion = Quaternion.Euler(85f * Onda(t, 0.9f, 0f), 60f * Onda(t, 0.5f, 1f), 35f * Onda(t, 1.3f, 2f));
    }

    static readonly System.Random azar = new System.Random(5);
    static bool izqVisible = true, derVisible = true;
    static void MandosIntermitentes(int i, float t, ref AvatarPaciente.Pose c, ref AvatarPaciente.Pose iz, ref AvatarPaciente.Pose de, ref float s)
    {
        ManosAlrededor(i, t, ref c, ref iz, ref de, ref s);
        if (i % 9 == 0) { izqVisible = azar.NextDouble() > 0.3; derVisible = azar.NextDouble() > 0.3; }
        iz.valida = izqVisible;
        de.valida = derVisible;
    }

    static void ManoLejana(int i, float t, ref AvatarPaciente.Pose c, ref AvatarPaciente.Pose iz, ref AvatarPaciente.Pose de, ref float s)
    {
        float k = Mathf.PingPong(t * 0.5f, 1f);
        de.posicion = Vector3.Lerp(new Vector3(0.25f, 1.1f, 0.3f), new Vector3(0.6f, 1.3f, 1.8f), k);   // el mando se dejó lejos
    }

    static void MunecasGiradas(int i, float t, ref AvatarPaciente.Pose c, ref AvatarPaciente.Pose iz, ref AvatarPaciente.Pose de, ref float s)
    {
        iz.rotacion = Quaternion.Euler(30f, 0f, 170f * Onda(t, 1.0f, 0f));
        de.rotacion = Quaternion.Euler(30f + 60f * Onda(t, 0.7f, 1f), 0f, 170f * Onda(t, 0.9f, 2f));
    }

    static void Caminar(int i, float t, ref AvatarPaciente.Pose c, ref AvatarPaciente.Pose iz, ref AvatarPaciente.Pose de, ref float s)
    {
        float giro = 90f * Onda(t, 0.25f, 0f);
        var q = Quaternion.Euler(0f, giro, 0f);
        c.posicion = new Vector3(0.6f * Onda(t, 0.3f, 0f), 1.6f + 0.02f * Onda(t, 9f, 0f), 0.5f * t);
        c.rotacion = q;
        iz.posicion = c.posicion + q * new Vector3(-0.2f, -0.55f, 0.15f);
        de.posicion = c.posicion + q * new Vector3(0.2f, -0.55f, 0.15f);
        iz.rotacion = de.rotacion = q * Quaternion.Euler(60f, 0f, 0f);
    }

    static Paso EnVehiculo(Transform vehiculo) => (int i, float t, ref AvatarPaciente.Pose c, ref AvatarPaciente.Pose iz, ref AvatarPaciente.Pose de, ref float s) =>
    {
        // Como la cabina: avanza en arco y sube, con el paciente quieto dentro.
        vehiculo.position = new Vector3(20f * Mathf.Sin(t * 0.2f), 20f * (1f - Mathf.Cos(t * 0.2f)), 0f);
        s = 0f;
        c.posicion = vehiculo.position + new Vector3(0f, 1.6f, 0f);
        c.rotacion = Quaternion.Euler(30f * Onda(t, 0.6f, 0f), 70f * Onda(t, 0.4f, 1f), 0f);
        iz.posicion = vehiculo.position + new Vector3(-0.25f, 1.05f, 0.35f);
        de.posicion = vehiculo.position + new Vector3(0.25f, 1.05f, 0.35f);
        s = vehiculo.position.y;
    };

    static Transform Hijo(Transform raiz, string nombre)
    {
        foreach (var t in raiz.GetComponentsInChildren<Transform>(true))
            if (t.name == nombre || t.name.EndsWith(":" + nombre)) return t;
        return null;
    }
}
