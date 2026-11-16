using System.Collections.Generic;
using System.IO;
using Unity.Mathematics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.Splines;
using UnityEngine.UIElements;
using VRET;

/// <summary>
/// Menú de editor VRET → arma la estructura de escenas del proyecto:
///
///   Assets/Escenas/Entornos/  Edificio, RuedaFortuna, Acantilado, ZonaCalma
///                             (geometría greybox, ruta y ParametrosEntorno; sin cámara ni red)
///   Assets/Escenas/Visor_Inicio.unity     Camera Rig + servidor + sesión del visor
///   Assets/Escenas/Consola_Inicio.unity   cámara réplica + interfaz + cliente
///
/// Las escenas de inicio cargan los entornos de forma aditiva. Ninguna opción borra una
/// escena que ya exista: los entornos existentes se saltan y las escenas de inicio solo se
/// completan con lo que les falte.
/// </summary>
public static class ConstructorVRET
{
    const string CarpetaEscenas = "Assets/Escenas";
    const string CarpetaMateriales = "Assets/Escenas/Entornos/Materiales";
    const string EscenaVisor = "Assets/Escenas/Visor_Inicio.unity";
    const string EscenaConsola = "Assets/Escenas/Consola_Inicio.unity";
    const string EscenaOrigenVisor = "Assets/Scenes/SampleScene.unity";
    const string CarpetaInterfaz = "Assets/Scripts/Consola/Interfaz";

    // ───────────────────────── Menú ─────────────────────────

    [MenuItem("VRET/1. Crear entornos de prueba (greybox)", priority = 100)]
    static void MenuEntornos()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Informar("Entornos", CrearEntornos());
    }

    [MenuItem("VRET/2. Crear escena del visor", priority = 101)]
    static void MenuVisor()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Informar("Escena del visor", CrearEscenaVisor());
    }

    [MenuItem("VRET/3. Crear escena de la consola", priority = 102)]
    static void MenuConsola()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Informar("Escena de la consola", CrearEscenaConsola());
    }

    [MenuItem("VRET/Escenas del build/Visor (Android)", priority = 200)]
    static void MenuBuildVisor() => Informar("Escenas del build", FijarEscenasBuild(EscenaVisor));

    [MenuItem("VRET/Escenas del build/Consola (Windows)", priority = 201)]
    static void MenuBuildConsola() => Informar("Escenas del build", FijarEscenasBuild(EscenaConsola));

    /// <summary>Todo de una vez (también sirve desde la línea de comandos con -executeMethod).</summary>
    public static void CrearTodo()
    {
        Debug.Log("[VRET] " + CrearEntornos());
        Debug.Log("[VRET] " + CrearEscenaVisor());
        Debug.Log("[VRET] " + CrearEscenaConsola());
    }

    static void Informar(string titulo, string mensaje)
    {
        Debug.Log("[VRET] " + mensaje);
        if (!Application.isBatchMode) EditorUtility.DisplayDialog(titulo, mensaje, "Aceptar");
    }

    static string FijarEscenasBuild(string escenaInicio)
    {
        var escenas = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(escenaInicio, true) };
        foreach (var entorno in CatalogoEntornos.Todos)
            escenas.Add(new EditorBuildSettingsScene(CatalogoEntornos.Ruta(entorno), true));
        EditorBuildSettings.scenes = escenas.ToArray();
        return "Lista de escenas del build: " + Path.GetFileNameWithoutExtension(escenaInicio) + " + los 4 entornos.";
    }

    // ───────────────────────── Entornos ─────────────────────────

    public static string CrearEntornos()
    {
        CrearCarpeta(CatalogoEntornos.Carpeta.TrimEnd('/'));
        CrearCarpeta(CarpetaMateriales);

        var creados = new List<string>();
        CrearSiFalta(CatalogoEntornos.Edificio, ConstruirEdificio, creados);
        CrearSiFalta(CatalogoEntornos.RuedaFortuna, ConstruirRuedaFortuna, creados);
        CrearSiFalta(CatalogoEntornos.Acantilado, ConstruirAcantilado, creados);
        CrearSiFalta(CatalogoEntornos.ZonaCalma, ConstruirZonaCalma, creados);
        AssetDatabase.SaveAssets();

        return creados.Count == 0
            ? "Los cuatro entornos ya existían; no se cambió nada."
            : "Entornos creados: " + string.Join(", ", creados) + ".";
    }

    static void CrearSiFalta(string nombre, System.Action<Transform> construir, List<string> creados)
    {
        string ruta = CatalogoEntornos.Ruta(nombre);
        if (File.Exists(ruta)) return;

        Scene escena = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Iluminacion();
        var raiz = new GameObject("Entorno").transform;
        construir(raiz);
        EditorSceneManager.SaveScene(escena, ruta);
        creados.Add(nombre);
    }

    static void Iluminacion()
    {
        var luz = new GameObject("Luz direccional").AddComponent<Light>();
        luz.type = LightType.Directional;
        luz.intensity = 1.2f;
        luz.color = new Color(1f, 0.96f, 0.9f);
        luz.shadows = LightShadows.Soft;
        luz.transform.rotation = Quaternion.Euler(50f, -35f, 0f);

        RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.72f, 0.80f, 0.88f);
        RenderSettings.ambientEquatorColor = new Color(0.62f, 0.66f, 0.68f);
        RenderSettings.ambientGroundColor = new Color(0.36f, 0.38f, 0.36f);
        RenderSettings.sun = luz;
    }

    // Primer nivel: edificio con habitación, puerta y balcón. La planta sube con la altura.
    static void ConstruirEdificio(Transform raiz)
    {
        var suelo = Mat("Suelo urbano", Hex("#B9C1C9"));
        var asfalto = Mat("Asfalto", Hex("#4A535D"));
        var acera = Mat("Acera", Hex("#C9CED4"));
        var linea = Mat("Línea vial", Hex("#F4F4F0"));
        var copa = Mat("Árbol", Hex("#7FA68A"));
        var tronco = Mat("Tronco", Hex("#7A6552"));
        var edificios = Mat("Edificios", Hex("#A9B8C6"));
        var torre = Mat("Torre", Hex("#D9D4CC"));
        var pared = Mat("Pared interior", Hex("#E8DCC8"));
        var madera = Mat("Piso de madera", Hex("#CDBA9C"));
        var marco = Mat("Marco", Hex("#8B7B66"));
        var baranda = Mat("Baranda", Hex("#3C4650"));
        var vidrio = Mat("Piso balcón (transparente)", Hex("#C3CDD6"), transparente: true);
        var autoRojo = Mat("Bus", Hex("#C8372D"));
        var autoBlanco = Mat("Auto", Hex("#EEF0F2"));

        // Ciudad (no se mueve)
        var ciudad = Grupo("Ciudad", raiz, Vector3.zero);
        Plano("Suelo", ciudad, Vector3.zero, 40f, suelo);
        Bloque("Calle", ciudad, new Vector3(0f, 0.01f, 135f), new Vector3(10f, 0.02f, 250f), asfalto);
        Bloque("Acera izquierda", ciudad, new Vector3(-7f, 0.06f, 135f), new Vector3(4f, 0.12f, 250f), acera);
        Bloque("Acera derecha", ciudad, new Vector3(7f, 0.06f, 135f), new Vector3(4f, 0.12f, 250f), acera);
        for (float z = 14f; z < 255f; z += 8f)
            Bloque("Línea", ciudad, new Vector3(0f, 0.03f, z), new Vector3(0.2f, 0.02f, 2.6f), linea);
        for (float z = 16f; z < 250f; z += 20f)
            foreach (float x in new[] { -8.2f, 8.2f })
            {
                Bloque("Tronco", ciudad, new Vector3(x, 1f, z), new Vector3(0.3f, 2f, 0.3f), tronco);
                Bloque("Copa", ciudad, new Vector3(x, 2.8f, z), new Vector3(2.6f, 2.6f, 2.6f), copa, PrimitiveType.Sphere);
            }
        Bloque("Bus", ciudad, new Vector3(2.4f, 1.5f, 70f), new Vector3(2.5f, 3f, 11f), autoRojo);
        Bloque("Auto", ciudad, new Vector3(-2.4f, 0.75f, 46f), new Vector3(1.8f, 1.5f, 4.2f), autoBlanco);
        Bloque("Auto", ciudad, new Vector3(-2.4f, 0.75f, 120f), new Vector3(1.8f, 1.5f, 4.2f), autoBlanco);
        Bloque("Auto", ciudad, new Vector3(2.4f, 0.75f, 150f), new Vector3(1.8f, 1.5f, 4.2f), autoRojo);

        var azar = new System.Random(7);
        for (float z = 12f; z < 250f; z += 22f)
            foreach (float lado in new[] { -1f, 1f })
            {
                float alto = 8f + (float)azar.NextDouble() * 40f;
                float ancho = 10f + (float)azar.NextDouble() * 6f;
                Bloque("Edificio", ciudad, new Vector3(lado * (16f + ancho / 2f), alto / 2f, z), new Vector3(ancho, alto, 16f), edificios);
            }
        for (float x = -120f; x <= 120f; x += 24f)
        {
            float alto = 20f + (float)azar.NextDouble() * 60f;
            Bloque("Horizonte", ciudad, new Vector3(x, alto / 2f, 290f + (float)azar.NextDouble() * 30f), new Vector3(18f, alto, 18f), edificios);
        }
        // Vecinos a los lados de la torre
        Bloque("Vecino", ciudad, new Vector3(-14f, 9f, -4f), new Vector3(12f, 18f, 12f), edificios);
        Bloque("Vecino", ciudad, new Vector3(14f, 15f, -4f), new Vector3(12f, 30f, 12f), edificios);
        MarcarEstatico(ciudad);

        // Torre: se estira hasta la altura efectiva (pivote en la base)
        var soporteTorre = Soporte("Torre", raiz, new Vector3(0f, 0f, -4f), new Vector2(10f, 8f), torre);

        // Planta del paciente: todo lo que sube con la altura
        var planta = Grupo("Planta", raiz, new Vector3(0f, 12f, 0f));
        Bloque("Piso interior", planta, new Vector3(0f, 0.005f, -3f), new Vector3(8f, 0.01f, 6f), madera);
        Bloque("Pared fondo", planta, new Vector3(0f, 1.5f, -6.05f), new Vector3(8.2f, 3f, 0.1f), pared);
        Bloque("Pared izquierda", planta, new Vector3(-4.05f, 1.5f, -3f), new Vector3(0.1f, 3f, 6f), pared);
        Bloque("Pared derecha", planta, new Vector3(4.05f, 1.5f, -3f), new Vector3(0.1f, 3f, 6f), pared);
        Bloque("Techo", planta, new Vector3(0f, 3.05f, -3f), new Vector3(8.2f, 0.1f, 6.2f), pared);
        Bloque("Fachada izquierda", planta, new Vector3(-2.35f, 1.5f, 0.05f), new Vector3(3.5f, 3f, 0.1f), torre);
        Bloque("Fachada derecha", planta, new Vector3(2.35f, 1.5f, 0.05f), new Vector3(3.5f, 3f, 0.1f), torre);
        Bloque("Dintel", planta, new Vector3(0f, 2.6f, 0.05f), new Vector3(1.2f, 0.8f, 0.1f), marco);
        Bloque("Marco izquierdo", planta, new Vector3(-0.63f, 1.1f, 0.05f), new Vector3(0.06f, 2.2f, 0.14f), marco);
        Bloque("Marco derecho", planta, new Vector3(0.63f, 1.1f, 0.05f), new Vector3(0.06f, 2.2f, 0.14f), marco);
        var pisoBalcon = Bloque("Piso del balcón", planta, new Vector3(0f, -0.1f, 1f), new Vector3(4f, 0.2f, 2f), vidrio);

        var barandas = Grupo("Barandas", planta, Vector3.zero);
        Bloque("Pasamanos frontal", barandas, new Vector3(0f, 1.05f, 1.97f), new Vector3(4f, 0.05f, 0.05f), baranda);
        Bloque("Travesaño frontal", barandas, new Vector3(0f, 0.55f, 1.97f), new Vector3(4f, 0.03f, 0.03f), baranda);
        foreach (float x in new[] { -1.97f, 1.97f })
        {
            Bloque("Pasamanos lateral", barandas, new Vector3(x, 1.05f, 1f), new Vector3(0.05f, 0.05f, 2f), baranda);
            Bloque("Travesaño lateral", barandas, new Vector3(x, 0.55f, 1f), new Vector3(0.03f, 0.03f, 2f), baranda);
        }
        foreach (float x in new[] { -1.97f, -1f, 0f, 1f, 1.97f })
            Bloque("Poste", barandas, new Vector3(x, 0.525f, 1.97f), new Vector3(0.04f, 1.05f, 0.04f), baranda);

        var ruta = Ruta("Ruta", planta, false,
            new Vector3(0f, 0f, -4.5f), new Vector3(0f, 0f, -0.6f), new Vector3(0f, 0f, 1.5f));

        var entorno = raiz.gameObject;
        ConfigurarParametros(entorno.AddComponent<ParametrosEntorno>(), "Edificio", planta, new[] { soporteTorre },
            0f, 40f, 12f, new[] { barandas.gameObject }, new Renderer[] { pisoBalcon.GetComponent<Renderer>() });
        ConfigurarRuta(entorno.AddComponent<RutaEntorno>(), ruta, ModoRotacion.SinGiro, 0.6f, null,
            ("Interior", 0), ("Puerta del balcón", 1), ("Borde del balcón", 2));
    }
    // Segundo nivel: rueda de la fortuna en un parque. El eje sube con la altura (con la estructura y
    // la góndola del paciente); el paciente recorre el aro, sentado en una góndola que siempre cuelga derecha.
    static void ConstruirRuedaFortuna(Transform raiz)
    {
        const float radio = 12f;     // radio del aro, en metros
        const int nudos = 8;         // puntos de la ruta: uno cada 45°, el 0 abajo, sentido antihorario

        var pasto = Mat("Pasto", Hex("#9CC59A"));
        var camino = Mat("Camino", Hex("#D9CBB0"));
        var copa = Mat("Árbol", Hex("#7FA68A"));
        var tronco = Mat("Tronco", Hex("#7A6552"));
        var acero = Mat("Estructura de acero", Hex("#E2E5E8"));
        var aro = Mat("Aro de la rueda", Hex("#F2C14E"));
        var radios = Mat("Radios de la rueda", Hex("#B7BEC6"));
        var gondola = Mat("Góndolas", Hex("#E9675A"));
        var carro = Mat("Carro", Hex("#2F6FB0"));
        var baranda = Mat("Baranda", Hex("#3C4650"));
        var pisoGondola = Mat("Piso del carro (transparente)", Hex("#C3CDD6"), transparente: true);

        // Parque (no se mueve)
        var parque = Grupo("Parque", raiz, Vector3.zero);
        Plano("Suelo", parque, Vector3.zero, 40f, pasto);
        Bloque("Sendero", parque, new Vector3(0f, 0.02f, -22f), new Vector3(4f, 0.04f, 40f), camino);
        var azar = new System.Random(3);
        for (int i = 0; i < 26; i++)
        {
            float angulo = (float)(azar.NextDouble() * math.PI * 2);
            float distancia = 42f + (float)azar.NextDouble() * 50f;
            var centro = new Vector3(math.cos(angulo) * distancia, 0f, math.sin(angulo) * distancia);
            Bloque("Tronco", parque, centro + Vector3.up * 1.2f, new Vector3(0.4f, 2.4f, 0.4f), tronco);
            Bloque("Copa", parque, centro + Vector3.up * 3.6f, Vector3.one * (3f + (float)azar.NextDouble() * 2f), copa, PrimitiveType.Sphere);
        }
        MarcarEstatico(parque);

        // Soportes: eje central y dos patas. Se estiran hasta la altura del eje (ParametrosEntorno).
        var soportes = new[]
        {
            Soporte("Eje soporte", raiz, Vector3.zero, new Vector2(1.6f, 1.6f), acero),
            Soporte("Pata izquierda", raiz, new Vector3(-7f, 0f, 0f), new Vector2(1.2f, 1.2f), acero),
            Soporte("Pata derecha", raiz, new Vector3(7f, 0f, 0f), new Vector2(1.2f, 1.2f), acero)
        };

        // Rueda: todo lo que sube con la altura. El origen del grupo es el eje.
        var rueda = Grupo("Rueda", raiz, new Vector3(0f, 15f, 0f));
        var puntos = new Vector3[nudos];
        for (int i = 0; i < nudos; i++)
        {
            float angulo = i * Mathf.PI * 2f / nudos;
            puntos[i] = new Vector3(radio * Mathf.Sin(angulo), -radio * Mathf.Cos(angulo), 0f);
        }

        var aroPadre = Grupo("Aro", rueda, Vector3.zero);
        const int segmentos = 48;
        for (int i = 0; i < segmentos; i++)
        {
            float a0 = i * Mathf.PI * 2f / segmentos, a1 = (i + 1) * Mathf.PI * 2f / segmentos;
            Vector3 p0 = new Vector3(radio * Mathf.Sin(a0), -radio * Mathf.Cos(a0), 0f);
            Vector3 p1 = new Vector3(radio * Mathf.Sin(a1), -radio * Mathf.Cos(a1), 0f);
            Segmento("Aro", aroPadre, p0, p1, 0.35f, aro);
        }

        var radiosPadre = Grupo("Radios", rueda, Vector3.zero);
        foreach (var punto in puntos) Segmento("Radio", radiosPadre, Vector3.zero, punto, 0.15f, radios);
        Bloque("Eje", rueda, Vector3.zero, Vector3.one * 2.2f, acero, PrimitiveType.Sphere);

        // Góndola del paciente (se mueve sobre la ruta) y góndolas fijas en los demás puntos.
        var vehiculo = Gondola("Góndola del paciente", rueda, puntos[0], carro, pisoGondola, baranda);
        for (int i = 1; i < nudos; i++)
            Gondola("Góndola", rueda, puntos[i], gondola, gondola, baranda);

        var ruta = Ruta("Ruta", rueda, true, puntos);

        var entorno = raiz.gameObject;
        ConfigurarParametros(entorno.AddComponent<ParametrosEntorno>(), "Rueda de la fortuna", rueda, soportes,
            14f, 40f, 15f, new[] { vehiculo.Find("Barandas").gameObject }, new Renderer[] { vehiculo.Find("Piso").GetComponent<Renderer>() });
        ConfigurarRuta(entorno.AddComponent<RutaEntorno>(), ruta, ModoRotacion.SinGiro, 1.2f, vehiculo,
            ("Embarque", 0), ("Cima", 4), ("Descenso", 6));

        // La góndola no gira con la ruta: solo cambia de posición.
        var datosRuta = new SerializedObject(entorno.GetComponent<RutaEntorno>());
        datosRuta.FindProperty("vehiculoNivelado").boolValue = true;
        datosRuta.ApplyModifiedPropertiesWithoutUndo();
    }

    // Tercer nivel: tirolesa entre dos acantilados, sin estructuras de contención en el trayecto.
    static void ConstruirAcantilado(Transform raiz)
    {
        var valle = Mat("Valle", Hex("#8FB07E"));
        var rio = Mat("Río", Hex("#6FA8C9"));
        var roca = Mat("Roca", Hex("#8A8F96"));
        var montana = Mat("Montaña lejana", Hex("#9AA9B5"));
        var copa = Mat("Árbol", Hex("#7FA68A"));
        var madera = Mat("Plataforma (transparente)", Hex("#C9A27A"), transparente: true);
        var cable = Mat("Cable", Hex("#2B3138"));
        var baranda = Mat("Baranda", Hex("#3C4650"));
        var arnes = Mat("Arnés", Hex("#E07B24"));

        var paisaje = Grupo("Paisaje", raiz, Vector3.zero);
        Plano("Valle", paisaje, new Vector3(0f, 0f, 35f), 40f, valle);
        Bloque("Río", paisaje, new Vector3(0f, 0.03f, 35f), new Vector3(400f, 0.04f, 8f), rio);
        var azar = new System.Random(11);
        for (int i = 0; i < 30; i++)
        {
            var centro = new Vector3((float)(azar.NextDouble() * 160 - 80), 0f, 8f + (float)azar.NextDouble() * 54f);
            if (Mathf.Abs(centro.z - 35f) < 6f) continue;
            Bloque("Copa", paisaje, centro + Vector3.up * 2.5f, Vector3.one * (3f + (float)azar.NextDouble() * 3f), copa, PrimitiveType.Sphere);
        }
        for (int i = 0; i < 9; i++)
        {
            float alto = 60f + (float)azar.NextDouble() * 90f;
            Bloque("Montaña", paisaje, new Vector3(-200f + i * 50f, alto / 2f - 10f, 240f + (float)azar.NextDouble() * 60f),
                new Vector3(70f, alto, 60f), montana, PrimitiveType.Sphere);
        }
        MarcarEstatico(paisaje);

        var soportes = new[]
        {
            Soporte("Acantilado de salida", raiz, new Vector3(0f, 0f, -12f), new Vector2(40f, 24f), roca),
            Soporte("Acantilado de llegada", raiz, new Vector3(0f, 0f, 82f), new Vector2(40f, 24f), roca)
        };

        var cumbre = Grupo("Cumbre", raiz, new Vector3(0f, 40f, 0f));
        var plataforma = Bloque("Plataforma", cumbre, new Vector3(0f, -0.1f, 1.5f), new Vector3(3f, 0.2f, 3f), madera);
        Bloque("Plataforma de llegada", cumbre, new Vector3(0f, -0.1f, 69f), new Vector3(4f, 0.2f, 2f), madera);
        var barandas = Grupo("Barandas", cumbre, Vector3.zero);
        foreach (float x in new[] { -1.47f, 1.47f })
        {
            Bloque("Pasamanos", barandas, new Vector3(x, 1.05f, 1.5f), new Vector3(0.05f, 0.05f, 3f), baranda);
            Bloque("Poste", barandas, new Vector3(x, 0.525f, 2.97f), new Vector3(0.05f, 1.05f, 0.05f), baranda);
            Bloque("Poste", barandas, new Vector3(x, 0.525f, 0.03f), new Vector3(0.05f, 1.05f, 0.05f), baranda);
        }
        Bloque("Torre de salida", cumbre, new Vector3(0f, 2f, -0.6f), new Vector3(0.25f, 4f, 0.25f), cable);
        Bloque("Torre de llegada", cumbre, new Vector3(0f, 2f, 70.6f), new Vector3(0.25f, 4f, 0.25f), cable);
        // Cable a 2,95 m sobre la ruta: el paciente cuelga del arnés bajo la polea.
        Bloque("Cable", cumbre, new Vector3(0f, 2.95f, 35f), new Vector3(0.04f, 0.04f, 71.2f), cable);
        var ruta = Ruta("Ruta", cumbre, false,
            new Vector3(0f, 0f, 0.4f), new Vector3(0f, 0f, 2.6f), new Vector3(0f, 0f, 35f), new Vector3(0f, 0f, 69f));

        var polea = Grupo("Polea", cumbre, Vector3.zero);
        Bloque("Carro de la polea", polea, new Vector3(0f, 2.75f, 0f), new Vector3(0.12f, 0.2f, 0.3f), cable);
        Bloque("Cinta izquierda", polea, new Vector3(-0.18f, 1.95f, 0f), new Vector3(0.04f, 1.5f, 0.04f), arnes);
        Bloque("Cinta derecha", polea, new Vector3(0.18f, 1.95f, 0f), new Vector3(0.04f, 1.5f, 0.04f), arnes);

        var entorno = raiz.gameObject;
        ConfigurarParametros(entorno.AddComponent<ParametrosEntorno>(), "Acantilado", cumbre, soportes,
            15f, 80f, 40f, new[] { barandas.gameObject }, new Renderer[] { plataforma.GetComponent<Renderer>() });
        ConfigurarRuta(entorno.AddComponent<RutaEntorno>(), ruta, ModoRotacion.SinGiro, 1.2f, polea,
            ("Plataforma", 0), ("Borde del acantilado", 1), ("Mitad de la tirolesa", 2), ("Otro lado", 3));
    }

    // Zona de calma: a nivel del suelo, abierta y tranquila. Inicio de la sesión y destino de la emergencia.
    static void ConstruirZonaCalma(Transform raiz)
    {
        var pasto = Mat("Pradera", Hex("#A8D5A2"));
        var colina = Mat("Colina", Hex("#8FC48A"));
        var copa = Mat("Árbol", Hex("#7FA68A"));
        var sol = Mat("Sol", Hex("#F7D58B"), sinLuz: true);

        var paisaje = Grupo("Paisaje", raiz, Vector3.zero);
        Plano("Pradera", paisaje, Vector3.zero, 40f, pasto);
        Bloque("Colina", paisaje, new Vector3(-60f, -12f, 120f), new Vector3(160f, 50f, 90f), colina, PrimitiveType.Sphere);
        Bloque("Colina", paisaje, new Vector3(70f, -16f, 150f), new Vector3(180f, 50f, 100f), colina, PrimitiveType.Sphere);
        Bloque("Árbol", paisaje, new Vector3(-9f, 2.5f, 18f), new Vector3(3.5f, 3.5f, 3.5f), copa, PrimitiveType.Sphere);
        Bloque("Árbol", paisaje, new Vector3(-6.5f, 2f, 21f), new Vector3(2.6f, 2.6f, 2.6f), copa, PrimitiveType.Sphere);
        Bloque("Sol", paisaje, new Vector3(70f, 55f, 220f), new Vector3(30f, 30f, 30f), sol, PrimitiveType.Sphere);
        MarcarEstatico(paisaje);

        var ruta = Ruta("Ruta", raiz, false, new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 1.5f));
        var entorno = raiz.gameObject;
        ConfigurarParametros(entorno.AddComponent<ParametrosEntorno>(), "Zona de calma", null, new Transform[0],
            0f, 0f, 0f, new GameObject[0], new Renderer[0]);
        ConfigurarRuta(entorno.AddComponent<RutaEntorno>(), ruta, ModoRotacion.SinGiro, 0.5f, null, ("Zona de calma", 0));
    }

    // ───────────────────────── Escena del visor ─────────────────────────

    public static string CrearEscenaVisor()
    {
        CrearCarpeta(CarpetaEscenas);
        bool nueva = !File.Exists(EscenaVisor);
        if (nueva)
        {
            if (!File.Exists(EscenaOrigenVisor))
                return "No se encontró " + EscenaOrigenVisor + " (la escena con el Camera Rig) para copiarla.";
            AssetDatabase.CopyAsset(EscenaOrigenVisor, EscenaVisor);
        }

        Scene escena = EditorSceneManager.OpenScene(EscenaVisor, OpenSceneMode.Single);
        var notas = new List<string>();

        if (nueva)
        {
            // La ruta de prueba y la luz ahora vienen de cada entorno.
            foreach (var raiz in escena.GetRootGameObjects())
            {
                string nombre = raiz.name;
                if (nombre != "_PruebaRecorrido" && nombre != "Directional Light") continue;
                Object.DestroyImmediate(raiz);
                notas.Add("se quitó " + nombre);
            }
        }

        var recorrido = Object.FindAnyObjectByType<RecorridoPaciente>();
        if (recorrido == null)
            notas.Add("FALTA el RecorridoPaciente: use VRET → Configurar recorrido del paciente en esta escena");
        else if (nueva)
        {
            var datos = new SerializedObject(recorrido);
            datos.FindProperty("trayectoria").objectReferenceValue = null;
            datos.FindProperty("paradasMetros").arraySize = 0;
            datos.ApplyModifiedPropertiesWithoutUndo();
        }

        // (Sin '??': en el editor un componente que falta no es null de C#.)
        var objeto = GameObject.Find("SesionVisor");
        if (objeto == null) objeto = new GameObject("SesionVisor");
        var sesion = objeto.GetComponent<SesionVisor>();
        if (sesion == null) sesion = objeto.AddComponent<SesionVisor>();
        var cabeza = BuscarPorNombre(escena, "CenterEyeAnchor");
        var datosSesion = new SerializedObject(sesion);
        datosSesion.FindProperty("recorrido").objectReferenceValue = recorrido;
        datosSesion.FindProperty("cabeza").objectReferenceValue = cabeza;
        datosSesion.ApplyModifiedPropertiesWithoutUndo();

        PlayerSettings.Android.forceInternetPermission = true;
        EditorSceneManager.SaveScene(escena);
        return (nueva ? "Escena del visor creada en " : "Escena del visor actualizada: ") + EscenaVisor +
               (notas.Count > 0 ? " (" + string.Join("; ", notas) + ")" : "") + ".";
    }

    // ───────────────────────── Escena de la consola ─────────────────────────

    public static string CrearEscenaConsola()
    {
        CrearCarpeta(CarpetaEscenas);
        if (File.Exists(EscenaConsola)) return "La escena de la consola ya existe en " + EscenaConsola + "; no se cambió.";

        Scene escena = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        // Se cargan después de NewScene: al cambiar de escena Unity descarga los assets que nadie usa.
        var panel = PanelConsola();
        var estilos = AssetDatabase.LoadAssetAtPath<StyleSheet>(CarpetaInterfaz + "/Consola.uss");

        // Cámara que solo pinta el fondo de la ventana; la interfaz va encima.
        var pantalla = new GameObject("CamaraPantalla").AddComponent<Camera>();
        pantalla.clearFlags = CameraClearFlags.SolidColor;
        pantalla.backgroundColor = Hex("#F4F5F7");
        pantalla.cullingMask = 0;
        pantalla.depth = -10;

        // Cámara réplica: dibuja el entorno desde la cabeza del paciente en una RenderTexture.
        var replica = new GameObject("CamaraReplica").AddComponent<Camera>();
        replica.fieldOfView = 75f;
        replica.nearClipPlane = 0.05f;
        replica.farClipPlane = 1500f;
        var camaraReplica = replica.gameObject.AddComponent<CamaraReplica>();

        var consola = new GameObject("Consola");
        consola.AddComponent<UIDocument>().panelSettings = panel;
        var operador = consola.AddComponent<ConsolaOperador>();
        var datos = new SerializedObject(operador);
        datos.FindProperty("estilos").objectReferenceValue = estilos;
        datos.FindProperty("camaraReplica").objectReferenceValue = camaraReplica;
        datos.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(escena, EscenaConsola);
        return "Escena de la consola creada en " + EscenaConsola + ".";
    }

    static PanelSettings PanelConsola()
    {
        string ruta = CarpetaInterfaz + "/PanelConsola.asset";
        var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(ruta);
        if (panel == null)
        {
            panel = ScriptableObject.CreateInstance<PanelSettings>();
            AssetDatabase.CreateAsset(panel, ruta);
        }
        panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(CarpetaInterfaz + "/TemaConsola.tss");
        panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
        panel.referenceResolution = new Vector2Int(1440, 900);
        panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
        panel.match = 0.5f;
        EditorUtility.SetDirty(panel);
        AssetDatabase.SaveAssets();
        return panel;
    }

    // ───────────────────────── Ayudas de construcción ─────────────────────────

    static void ConfigurarParametros(ParametrosEntorno parametros, string nombre, Transform elevable, Transform[] soportes,
        float alturaMinima, float alturaMaxima, float alturaInicial, GameObject[] barandas, Renderer[] superficies)
    {
        var datos = new SerializedObject(parametros);
        datos.FindProperty("nombreVisible").stringValue = nombre;
        datos.FindProperty("elevable").objectReferenceValue = elevable;
        Lista(datos.FindProperty("soportes"), soportes);
        datos.FindProperty("alturaMinima").floatValue = alturaMinima;
        datos.FindProperty("alturaMaxima").floatValue = alturaMaxima;
        datos.FindProperty("alturaInicial").floatValue = alturaInicial;
        Lista(datos.FindProperty("barandas"), barandas);
        datos.FindProperty("barandasIniciales").boolValue = true;
        Lista(datos.FindProperty("superficies"), superficies);
        datos.ApplyModifiedPropertiesWithoutUndo();
    }

    static void ConfigurarRuta(RutaEntorno ruta, SplineContainer trayectoria, ModoRotacion modo, float velocidad,
        Transform vehiculo, params (string nombre, int nudo)[] paradas)
    {
        var datos = new SerializedObject(ruta);
        datos.FindProperty("trayectoria").objectReferenceValue = trayectoria;
        datos.FindProperty("modoRotacion").enumValueIndex = (int)modo;
        datos.FindProperty("velocidadSugerida").floatValue = velocidad;
        datos.FindProperty("vehiculo").objectReferenceValue = vehiculo;
        var lista = datos.FindProperty("paradas");
        lista.arraySize = paradas.Length;
        for (int i = 0; i < paradas.Length; i++)
        {
            var elemento = lista.GetArrayElementAtIndex(i);
            elemento.FindPropertyRelative("nombre").stringValue = paradas[i].nombre;
            elemento.FindPropertyRelative("metros").floatValue =
                trayectoria.Spline.ConvertIndexUnit(paradas[i].nudo, PathIndexUnit.Knot, PathIndexUnit.Distance);
        }
        datos.ApplyModifiedPropertiesWithoutUndo();
    }

    static void Lista(SerializedProperty propiedad, Object[] objetos)
    {
        propiedad.arraySize = objetos.Length;
        for (int i = 0; i < objetos.Length; i++) propiedad.GetArrayElementAtIndex(i).objectReferenceValue = objetos[i];
    }

    static SplineContainer Ruta(string nombre, Transform padre, bool cerrada, params Vector3[] puntos)
    {
        var objeto = new GameObject(nombre);
        objeto.transform.SetParent(padre, false);
        var contenedor = objeto.AddComponent<SplineContainer>();
        Spline spline = contenedor.Spline;
        spline.Clear();
        foreach (var punto in puntos) spline.Add(new float3(punto.x, punto.y, punto.z), TangentMode.AutoSmooth);
        spline.Closed = cerrada;
        return contenedor;
    }

    /// <summary>Rieles, durmientes y viga de la montaña rusa, combinados en una sola malla (una llamada de dibujo).</summary>
    static Mesh MallaVia(Spline spline)
    {
        var cajas = new List<Matrix4x4>();
        float largo = spline.GetLength();
        int muestras = Mathf.CeilToInt(largo);
        Vector3 anteriorIzq = default, anteriorDer = default, anteriorCentro = default;

        for (int i = 0; i <= muestras; i++)
        {
            float t = (float)i / muestras;
            Vector3 punto = (Vector3)spline.EvaluatePosition(t);
            Vector3 frente = ((Vector3)spline.EvaluateTangent(t)).normalized;
            Vector3 derecha = Vector3.Cross(Vector3.up, frente).normalized;
            Vector3 arriba = Vector3.Cross(frente, derecha);

            Vector3 izquierda = punto - derecha * 0.55f - arriba * 0.2f;
            Vector3 derechaRiel = punto + derecha * 0.55f - arriba * 0.2f;
            Vector3 centro = punto - arriba * 0.55f;

            if (i > 0)
            {
                cajas.Add(Tramo(anteriorIzq, izquierda, arriba, 0.09f));
                cajas.Add(Tramo(anteriorDer, derechaRiel, arriba, 0.09f));
                cajas.Add(Tramo(anteriorCentro, centro, arriba, 0.3f));
            }
            if (i % 2 == 0)
                cajas.Add(Matrix4x4.TRS(punto - arriba * 0.3f, Quaternion.LookRotation(frente, arriba), new Vector3(1.4f, 0.08f, 0.22f)));

            anteriorIzq = izquierda;
            anteriorDer = derechaRiel;
            anteriorCentro = centro;
        }

        var cubo = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        var partes = new CombineInstance[cajas.Count];
        for (int i = 0; i < cajas.Count; i++) partes[i] = new CombineInstance { mesh = cubo, transform = cajas[i] };
        var malla = new Mesh { name = "Vía montaña rusa", indexFormat = IndexFormat.UInt32 };
        malla.CombineMeshes(partes, true, true);
        malla.RecalculateBounds();
        AssetDatabase.CreateAsset(malla, CarpetaMateriales + "/Via montana rusa.asset");
        return malla;
    }

    static Matrix4x4 Tramo(Vector3 desde, Vector3 hasta, Vector3 arriba, float grosor)
    {
        Vector3 direccion = hasta - desde;
        return Matrix4x4.TRS((desde + hasta) / 2f, Quaternion.LookRotation(direccion.normalized, arriba),
            new Vector3(grosor, grosor, direccion.magnitude + 0.02f));
    }

    static Transform Grupo(string nombre, Transform padre, Vector3 posicion)
    {
        var grupo = new GameObject(nombre).transform;
        grupo.SetParent(padre, false);
        grupo.localPosition = posicion;
        return grupo;
    }

    static GameObject Bloque(string nombre, Transform padre, Vector3 centro, Vector3 tamano, Material material,
        PrimitiveType tipo = PrimitiveType.Cube)
    {
        var objeto = GameObject.CreatePrimitive(tipo);
        objeto.name = nombre;
        Object.DestroyImmediate(objeto.GetComponent<Collider>());
        objeto.transform.SetParent(padre, false);
        objeto.transform.localPosition = centro;
        objeto.transform.localScale = tamano;
        objeto.GetComponent<MeshRenderer>().sharedMaterial = material;
        return objeto;
    }

    static void Plano(string nombre, Transform padre, Vector3 centro, float escala, Material material)
    {
        var plano = Bloque(nombre, padre, centro, Vector3.one, material, PrimitiveType.Plane);
        plano.transform.localScale = new Vector3(escala, 1f, escala);   // un Plane mide 10 × 10 m
    }

    /// <summary>Objeto de 1 m de alto con el pivote en la base; ParametrosEntorno lo estira hasta la altura efectiva.</summary>
    static Transform Soporte(string nombre, Transform padre, Vector3 basePosicion, Vector2 huella, Material material)
    {
        var pivote = Grupo(nombre, padre, basePosicion);
        Bloque(nombre + " (malla)", pivote, new Vector3(0f, 0.5f, 0f), new Vector3(huella.x, 1f, huella.y), material);
        return pivote;
    }

    /// <summary>Segmento recto entre dos puntos (rieles, radios): un cubo alargado orientado hacia el destino.</summary>
    static GameObject Segmento(string nombre, Transform padre, Vector3 desde, Vector3 hasta, float grosor, Material material)
    {
        Vector3 direccion = hasta - desde;
        var objeto = Bloque(nombre, padre, (desde + hasta) / 2f, new Vector3(grosor, grosor, direccion.magnitude + 0.02f), material);
        objeto.transform.localRotation = Quaternion.LookRotation(direccion.normalized, Vector3.forward);
        return objeto;
    }

    /// <summary>Góndola colgada de un punto del aro: piso, paredes y techo, y un grupo "Barandas" con la barra de seguridad.</summary>
    static Transform Gondola(string nombre, Transform padre, Vector3 origen, Material pared, Material piso, Material baranda)
    {
        var g = Grupo(nombre, padre, origen);
        Bloque("Piso", g, new Vector3(0f, -1.45f, 0f), new Vector3(1.4f, 0.08f, 1.4f), piso);
        Bloque("Frente", g, new Vector3(0f, -0.95f, 0.68f), new Vector3(1.4f, 0.9f, 0.08f), pared);
        Bloque("Respaldo", g, new Vector3(0f, -0.95f, -0.68f), new Vector3(1.4f, 0.9f, 0.08f), pared);
        Bloque("Lateral izquierdo", g, new Vector3(-0.68f, -0.95f, 0f), new Vector3(0.08f, 0.9f, 1.4f), pared);
        Bloque("Lateral derecho", g, new Vector3(0.68f, -0.95f, 0f), new Vector3(0.08f, 0.9f, 1.4f), pared);
        Bloque("Techo", g, new Vector3(0f, -0.45f, 0f), new Vector3(1.6f, 0.08f, 1.6f), baranda);
        var barandas = Grupo("Barandas", g, Vector3.zero);
        Bloque("Barra de seguridad", barandas, new Vector3(0f, -0.6f, 0.62f), new Vector3(1.3f, 0.06f, 0.06f), baranda);
        return g;
    }

    static void MarcarEstatico(Transform grupo)
    {
        foreach (Transform hijo in grupo.GetComponentsInChildren<Transform>(true))
            GameObjectUtility.SetStaticEditorFlags(hijo.gameObject,
                StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
    }

    static Material Mat(string nombre, Color color, bool transparente = false, bool sinLuz = false)
    {
        // Nombre de archivo sin tildes ni eñes (evita problemas con git entre equipos).
        string archivo = nombre.Replace('á', 'a').Replace('é', 'e').Replace('í', 'i').Replace('ó', 'o')
                               .Replace('ú', 'u').Replace('ñ', 'n').Replace('Á', 'A').Replace('Í', 'I');
        string ruta = CarpetaMateriales + "/" + archivo + ".mat";
        var existente = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (existente != null) return existente;

        var material = new Material(Shader.Find(sinLuz ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit")) { name = nombre };
        material.SetColor("_BaseColor", color);
        if (!sinLuz) material.SetFloat("_Smoothness", 0.15f);
        if (transparente)
        {
            // Superficie transparente (URP): ParametrosEntorno cambia el alfa del color base.
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
        }
        AssetDatabase.CreateAsset(material, ruta);
        return material;
    }

    static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out Color color) ? color : Color.magenta;

    static Transform BuscarPorNombre(Scene escena, string nombre)
    {
        foreach (var raiz in escena.GetRootGameObjects())
            foreach (var t in raiz.GetComponentsInChildren<Transform>(true))
                if (t.name == nombre) return t;
        return null;
    }

    static void CrearCarpeta(string ruta)
    {
        if (AssetDatabase.IsValidFolder(ruta)) return;
        string padre = Path.GetDirectoryName(ruta).Replace('\\', '/');
        CrearCarpeta(padre);
        AssetDatabase.CreateFolder(padre, Path.GetFileName(ruta));
    }
}
