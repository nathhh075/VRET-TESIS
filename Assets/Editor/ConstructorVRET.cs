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
///                             (geometría, ruta y ParametrosEntorno; sin cámara ni red). La rueda y
///                             la tirolesa usan los modelos de Assets/Modelos.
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
    const string CarpetaModelos = "Assets/Modelos";
    const string EscenaVisor = "Assets/Escenas/Visor_Inicio.unity";
    const string EscenaConsola = "Assets/Escenas/Consola_Inicio.unity";
    const string EscenaOrigenVisor = "Assets/Scenes/SampleScene.unity";
    const string CarpetaInterfaz = "Assets/Scripts/Consola/Interfaz";

    // Menú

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

    [MenuItem("VRET/4. Hornear iluminación de los entornos", priority = 103)]
    static void MenuHornear()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Informar("Iluminación", HornearIluminacion());
    }

    [MenuItem("VRET/5. Colocar ciudad (Ciudad.fbx) en el entorno Edificio", priority = 104)]
    static void MenuCiudad()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Informar("Ciudad", ColocarCiudadEnEdificio());
    }

    [MenuItem("VRET/6. Amueblar la habitación del edificio", priority = 105)]
    static void MenuMobiliario()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Informar("Mobiliario", AmueblarEdificio());
    }

    [MenuItem("VRET/7. Nubes en movimiento", priority = 106)]
    static void MenuNubes()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Informar("Nubes", MoverNubes());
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

    // Entornos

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
        luz.lightmapBakeType = LightmapBakeType.Mixed;   // lista para VRET → 4. Hornear iluminación
        luz.transform.rotation = Quaternion.Euler(50f, -35f, 0f);

        RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.72f, 0.80f, 0.88f);
        RenderSettings.ambientEquatorColor = new Color(0.62f, 0.66f, 0.68f);
        RenderSettings.ambientGroundColor = new Color(0.36f, 0.38f, 0.36f);
        RenderSettings.sun = luz;
    }

    /// <summary>
    /// Hornea la luz de lo que no se mueve (suelo, ciudad, parque, paisaje). Lo que sube, gira o
    /// viaja con el paciente sigue con luz en tiempo real, porque su sombra cambia con la altura.
    /// Hay que repetirlo después de regenerar un entorno.
    /// </summary>
    public static string HornearIluminacion() => HornearIluminacion(CatalogoEntornos.Todos);

    /// <summary>Hornea solo los entornos indicados (los demás conservan su iluminación).</summary>
    public static string HornearIluminacion(params string[] entornos)
    {
        // Las piezas fijas de estos modelos necesitan un segundo canal UV para el mapa de luz.
        // Solo los modelos de los entornos que se hornean: así no se reimporta lo que pertenece a otros.
        var modelos = new List<string>();
        if (System.Array.IndexOf(entornos, CatalogoEntornos.RuedaFortuna) >= 0) { modelos.Add("RuedaFortuna"); modelos.Add("Feria"); }
        if (System.Array.IndexOf(entornos, CatalogoEntornos.Acantilado) >= 0) modelos.Add("Paisaje");
        if (System.Array.IndexOf(entornos, CatalogoEntornos.ZonaCalma) >= 0) modelos.Add("ZonaCalma");
        if (System.Array.IndexOf(entornos, CatalogoEntornos.Edificio) >= 0) modelos.Add("Ciudad");
        foreach (var modelo in modelos)
        {
            var importador = (ModelImporter)AssetImporter.GetAtPath(CarpetaModelos + "/" + modelo + ".fbx");
            if (importador.generateSecondaryUV) continue;
            importador.generateSecondaryUV = true;
            importador.SaveAndReimport();
        }

        const string rutaAjustes = "Assets/Escenas/Entornos/Iluminacion.lighting";
        var ajustes = AssetDatabase.LoadAssetAtPath<LightingSettings>(rutaAjustes);
        if (ajustes == null)
        {
            ajustes = new LightingSettings
            {
                bakedGI = true,
                realtimeGI = false,
                // Sustractivo es el modo más barato en el visor: lo fijo no gasta luz ni sombra en tiempo real.
                mixedBakeMode = MixedLightingMode.Subtractive,
                lightmapper = LightingSettings.Lightmapper.ProgressiveGPU,
                lightmapResolution = 2f,
                lightmapMaxSize = 2048,
                directionalityMode = LightmapsMode.NonDirectional,
                ao = true,
                aoMaxDistance = 2f,
                directSampleCount = 32,
                indirectSampleCount = 256,
                environmentSampleCount = 128,
                maxBounces = 2
            };
            AssetDatabase.CreateAsset(ajustes, rutaAjustes);
        }

        foreach (var entorno in entornos)
        {
            Scene escena = EditorSceneManager.OpenScene(CatalogoEntornos.Ruta(entorno), OpenSceneMode.Single);
            foreach (var luz in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (luz.type == LightType.Directional) luz.lightmapBakeType = LightmapBakeType.Mixed;
            Lightmapping.lightingSettings = ajustes;
            if (!Lightmapping.Bake()) return "No se pudo hornear la iluminación de " + entorno + ".";
            EditorSceneManager.SaveScene(escena);
        }
        return "Iluminación horneada en: " + string.Join(", ", entornos) + ".";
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
        ColocarCiudad(ciudad);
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
        // Los marcos entran 3 cm en el vano: si su cara coincide con el canto de la fachada (x = ±0,60), parpadean.
        Bloque("Marco izquierdo", planta, MarcoPosicion(-1f), MarcoTamano, marco);
        Bloque("Marco derecho", planta, MarcoPosicion(1f), MarcoTamano, marco);
        var pisoBalcon = Bloque("Piso del balcón", planta, new Vector3(0f, -0.1f, 1f), new Vector3(4f, 0.2f, 2f), vidrio);

        var barandas = Grupo("Barandas", planta, Vector3.zero);
        Bloque("Pasamanos frontal", barandas, new Vector3(0f, 1.05f, 1.97f), new Vector3(4f, 0.05f, 0.05f), baranda);
        Bloque("Travesaño frontal", barandas, new Vector3(0f, 0.55f, 1.97f), new Vector3(4f, 0.03f, 0.03f), baranda);
        foreach (float x in new[] { -1.97f, 1.97f })
        {
            Bloque("Pasamanos lateral", barandas, BarandaLateralPosicion(x, 1.05f), BarandaLateralTamano(0.05f), baranda);
            Bloque("Travesaño lateral", barandas, BarandaLateralPosicion(x, 0.55f), BarandaLateralTamano(0.03f), baranda);
        }
        foreach (float x in new[] { -1.97f, -1f, 0f, 1f, 1.97f })
            Bloque("Poste", barandas, new Vector3(x, 0.525f, 1.97f), new Vector3(0.04f, 1.05f, 0.04f), baranda);

        Amueblar(planta);
        var ruta = Ruta("Ruta", planta, false,
            new Vector3(0f, 0f, -4.5f), new Vector3(0f, 0f, -0.6f), new Vector3(0f, 0f, 1.5f));

        var entorno = raiz.gameObject;
        ConfigurarParametros(entorno.AddComponent<ParametrosEntorno>(), planta, new[] { soporteTorre },
            0f, 40f, 12f, new[] { barandas.gameObject }, new Renderer[] { pisoBalcon.GetComponent<Renderer>() });
        ConfigurarRuta(entorno.AddComponent<RutaEntorno>(), ruta, 0.6f, null,
            ("Interior", 0), ("Puerta del balcón", 1), ("Borde del balcón", 2));
    }

    /// <summary>
    /// Agrega los muebles de la habitación inicial (Mobiliario.fbx) y una luz de techo a la escena Edificio
    /// que ya existe, sin regenerarla (la escena la trabaja también la ciudad de Nathalia). Si ya estaban, los cambia.
    /// </summary>
    public static string AmueblarEdificio()
    {
        Scene escena = EditorSceneManager.OpenScene(CatalogoEntornos.Ruta(CatalogoEntornos.Edificio), OpenSceneMode.Single);
        var planta = BuscarPorNombre(escena, "Planta");
        if (planta == null) return "No se encontró el grupo Planta en la escena Edificio.";
        // Corrige los marcos de la puerta de escenas creadas antes del arreglo (parpadeaban con la fachada).
        foreach (var (nombre, lado) in new[] { ("Marco izquierdo", -1f), ("Marco derecho", 1f) })
        {
            var marco = planta.Find(nombre);
            if (marco == null) continue;
            marco.localPosition = MarcoPosicion(lado);
            marco.localScale = MarcoTamano;
        }
        // Las barandas laterales entraban en la fachada hasta su cara interior y se veían desde la habitación.
        var barandas = planta.Find("Barandas");
        if (barandas != null)
            foreach (Transform t in barandas)
                if (t.name == "Pasamanos lateral" || t.name == "Travesaño lateral")
                {
                    t.localPosition = BarandaLateralPosicion(t.localPosition.x, t.localPosition.y);
                    t.localScale = BarandaLateralTamano(t.localScale.x);
                }
        foreach (var anterior in new[] { "Mobiliario", "Luz del techo" })
        {
            var objeto = planta.Find(anterior);
            if (objeto != null) Object.DestroyImmediate(objeto.gameObject);
        }
        Amueblar(planta);
        EditorSceneManager.SaveScene(escena);
        return "Habitación del edificio amueblada (Mobiliario y luz de techo) y barandas laterales corregidas.";
    }

    static Vector3 MarcoPosicion(float lado) => new Vector3(lado * 0.615f, 1.1f, 0.05f);
    static readonly Vector3 MarcoTamano = new Vector3(0.09f, 2.2f, 0.14f);
    // Barandas laterales del balcón: de la cara exterior de la fachada (z = 0,10) al borde (z = 2).
    static Vector3 BarandaLateralPosicion(float x, float y) => new Vector3(x, y, 1.05f);
    static Vector3 BarandaLateralTamano(float grosor) => new Vector3(grosor, grosor, 1.9f);

    /// <summary>
    /// Los muebles suben con la planta, así que no se hornean: los ilumina una luz de techo en tiempo
    /// real, sin sombras (lo más barato en el visor), además del sol.
    /// </summary>
    static void Amueblar(Transform planta)
    {
        Mat("Bombilla", Hex("#FFE6A0"), sinLuz: true);
        Mat("Madera", Hex("#CDBA9C"), textura: "Madera");
        Mat("Madera oscura", Hex("#9A7A60"), textura: "Madera", tenir: true);
        Pieza("Mobiliario", "Mobiliario", planta, Vector3.zero, crearMateriales: true);
        var luz = new GameObject("Luz del techo").AddComponent<Light>();
        luz.transform.SetParent(planta, false);
        luz.transform.localPosition = new Vector3(0f, 2.6f, -3f);
        luz.type = LightType.Point;
        luz.range = 7f;
        luz.intensity = 1.6f;
        luz.color = new Color(1f, 0.9f, 0.75f);
        luz.shadows = LightShadows.None;
        luz.lightmapBakeType = LightmapBakeType.Realtime;
    }

    // Ciudad modelada en Blender (Assets/Modelos/Ciudad.fbx), a la derecha de la calle y frente al balcón.
    // En Unity el modelo ocupa x -40..25, z -15..32; este desplazamiento deja su borde en x = 10 (tras la acera).
    const string ModeloCiudad = CarpetaModelos + "/Ciudad.fbx";
    const string CarpetaMeshy = CarpetaModelos + "/MODELOS EDIFICIOS/";
    static readonly Vector3 PosicionCiudad = new Vector3(49.8f, 0f, 30.2f);

    /// <summary>Agrega la ciudad a la escena Edificio que ya existe (la escena no se regenera).</summary>
    public static string ColocarCiudadEnEdificio()
    {
        Scene escena = EditorSceneManager.OpenScene(CatalogoEntornos.Ruta(CatalogoEntornos.Edificio), OpenSceneMode.Single);
        var ciudad = BuscarPorNombre(escena, "Ciudad");
        if (ciudad == null) return "No se encontró el grupo Ciudad en la escena Edificio.";
        if (ciudad.Find("Ciudad modelo") != null) return "La ciudad ya estaba en la escena Edificio; no se cambió nada.";
        int quitados = ColocarCiudad(ciudad);
        MarcarEstatico(ciudad);
        EditorSceneManager.SaveScene(escena);
        return "Ciudad colocada en la escena Edificio (se quitaron " + quitados + " bloques greybox que quedaban debajo).";
    }

    /// <summary>Copia Ciudad.fbx dentro de 'ciudad' con materiales URP y quita los bloques que tapa. Devuelve cuántos quitó.</summary>
    static int ColocarCiudad(Transform ciudad)
    {
        var importador = (ModelImporter)AssetImporter.GetAtPath(ModeloCiudad);
        if (importador.importCameras || importador.importLights)
        {
            importador.importCameras = false;   // la cámara y el sol de Blender no se usan aquí
            importador.importLights = false;
            importador.SaveAndReimport();
        }

        var materiales = new Dictionary<string, Material>
        {
            { "Material.002", MatCiudad("Ciudad torres", "Texturas/Ciudad/edificios_albedo.png",
                CarpetaMeshy + "Meshy_AI_Isometric_Cityscape_1117165137_texture_fbx/Meshy_AI_Isometric_Cityscape_1117165137_texture_fbx/Meshy_AI_Isometric_Cityscape_1117165137_texture_normal.png",
                "Texturas/Ciudad/edificios_metallic_smoothness.png") },
            { "Material.001", MatCiudad("Ciudad calle", CarpetaMeshy + "Meshy_AI_Isometric_Cityscape_20261117_texture_fbx/Meshy_AI_Isometric_Cityscape_20261117_texture_fbx/Meshy_AI_Isometric_Cityscape_20261117_texture.png",
                CarpetaMeshy + "Meshy_AI_Isometric_Cityscape_20261117_texture_fbx/Meshy_AI_Isometric_Cityscape_20261117_texture_fbx/Meshy_AI_Isometric_Cityscape_20261117_texture_normal.png") },
            { "Material.003", MatCiudad("Ciudad torres gemelas", CarpetaMeshy + "Meshy_AI_Twin_Urban_Towers_20261117_texture_fbx/Meshy_AI_Twin_Urban_Towers_20261117_texture_fbx/Meshy_AI_Twin_Urban_Towers_20261117_texture.png",
                CarpetaMeshy + "Meshy_AI_Twin_Urban_Towers_20261117_texture_fbx/Meshy_AI_Twin_Urban_Towers_20261117_texture_fbx/Meshy_AI_Twin_Urban_Towers_20261117_texture_normal.png") },
            { "Carretera", MatCiudad("Ciudad asfalto", "Texturas/Ciudad/asfalto_albedo.png", "Texturas/Ciudad/asfalto_normal.png") },
            { "Pintura_vial", Mat("Pintura vial", Hex("#E0A81E")) },
        };

        var modelo = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(ModeloCiudad), ciudad);
        modelo.name = "Ciudad modelo";
        modelo.transform.localPosition = PosicionCiudad;
        var suelo = modelo.transform.Find("Suelo");   // el suelo de 1 km de Blender taparía la calle del entorno
        if (suelo != null) Object.DestroyImmediate(suelo.gameObject);

        var zona = new Bounds(modelo.transform.position, Vector3.zero);
        foreach (var dibujo in modelo.GetComponentsInChildren<MeshRenderer>())
        {
            var lista = dibujo.sharedMaterials;
            for (int i = 0; i < lista.Length; i++)
                if (lista[i] != null && materiales.TryGetValue(lista[i].name, out var propio)) lista[i] = propio;
            dibujo.sharedMaterials = lista;
            zona.Encapsulate(dibujo.bounds);
        }

        int quitados = 0;
        foreach (var dibujo in ciudad.GetComponentsInChildren<MeshRenderer>())
        {
            if (dibujo.transform.IsChildOf(modelo.transform) || dibujo.transform.parent != ciudad) continue;
            string n = dibujo.name;
            if (n != "Edificio" && n != "Tronco" && n != "Copa" && n != "Auto" && n != "Bus") continue;
            if (!zona.Intersects(dibujo.bounds)) continue;
            Object.DestroyImmediate(dibujo.gameObject);
            quitados++;
        }
        return quitados;
    }

    /// <summary>Material URP con mapas de Assets/Modelos ('metalSuave': R = metálico, A = suavidad, como lo pide URP).</summary>
    static Material MatCiudad(string nombre, string baseMap, string normalMap, string metalSuave = null)
    {
        var material = Mat(nombre, Color.white);
        material.SetTexture("_BaseMap", Textura(baseMap, TextureImporterType.Default, true));
        material.SetColor("_BaseColor", Color.white);
        material.SetTexture("_BumpMap", Textura(normalMap, TextureImporterType.NormalMap, false));
        material.EnableKeyword("_NORMALMAP");
        if (metalSuave != null)
        {
            material.SetTexture("_MetallicGlossMap", Textura(metalSuave, TextureImporterType.Default, false));
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.SetFloat("_Smoothness", 1f);   // con mapa, la suavidad final = alfa del mapa × este valor
        }
        else material.SetFloat("_Smoothness", 0.25f);
        EditorUtility.SetDirty(material);
        return material;
    }

    static Texture2D Textura(string ruta, TextureImporterType tipo, bool srgb)
    {
        if (!ruta.StartsWith("Assets/")) ruta = CarpetaModelos + "/" + ruta;
        var importador = (TextureImporter)AssetImporter.GetAtPath(ruta);
        if (importador == null) { Debug.LogError("[VRET] Falta la textura " + ruta); return null; }
        if (importador.textureType != tipo || importador.sRGBTexture != srgb)
        {
            importador.textureType = tipo;
            importador.sRGBTexture = srgb;
            importador.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(ruta);
    }

    // Segundo nivel: rueda de la fortuna en un parque. La rueda no cambia de tamaño: la altura es
    // el punto del giro donde se detiene la cabina del paciente (RutaEntorno.AlturaPorRecorrido).
    static void ConstruirRuedaFortuna(Transform raiz)
    {
        // Las mismas medidas están en Assets/Modelos/Fuente~/generar_modelos.py.
        const float radio = 20f, colgado = 2.5f, alturaEje = 23.5f;
        const int cabinas = 16;

        var pasto = Mat("Pasto", Hex("#9CC59A"));
        var camino = Mat("Camino", Hex("#D9CBB0"));
        var acero = Mat("Estructura de acero", Hex("#E2E5E8"));
        var colores = new[] { Mat("Góndolas", Hex("#E9675A")), Mat("Carro", Hex("#2F6FB0")), Mat("Aro de la rueda", Hex("#F2C14E"), textura: "AceroAmarillo") };
        // Los modelos los toman por nombre (Pieza): tienen que existir antes de copiar las piezas.
        Mat("Acero", Hex("#E8EAEC"), textura: "AceroBlanco");
        Mat("Madera", Hex("#CDBA9C"), textura: "Madera");
        Mat("Acera", Hex("#C9CED4"), textura: "Hormigon");
        Mat("Bombilla", Hex("#FFE6A0"), sinLuz: true);

        // Parque (no se mueve)
        var parque = Grupo("Parque", raiz, Vector3.zero);
        Plano("Suelo", parque, Vector3.zero, 40f, pasto);
        // Más allá del suelo horneado, pasto sin mapa de luz hasta el horizonte (desde la cima se veía el borde).
        var horizonte = Grupo("Horizonte", raiz, Vector3.zero);
        Plano("Pasto lejano", horizonte, new Vector3(0f, -0.05f, 0f), 300f, pasto);
        MarcarEstatico(horizonte, horneado: false);
        // Fondo lejano barato: una banda con la silueta de colinas, bosques y un pueblo (textura sin luz)
        // y arboledas sueltas más cerca. Una sola pieza cada una, sin mapa de luz.
        var importadorPanorama = (TextureImporter)AssetImporter.GetAtPath(CarpetaModelos + "/Texturas/Panorama.png");
        if (importadorPanorama != null && importadorPanorama.wrapModeV != TextureWrapMode.Clamp)
        {
            importadorPanorama.wrapModeV = TextureWrapMode.Clamp;   // da la vuelta en horizontal, no en vertical
            importadorPanorama.SaveAndReimport();
        }
        // Un poco más oscuro y alto que el modelo: con la bruma pintada casi no se distinguía del cielo.
        Mat("Panorama", Hex("#C9D3CC"), sinLuz: true, textura: "Panorama", tenir: true);
        Pieza("Fondo", "Panorama", horizonte, Vector3.zero, crearMateriales: true).transform.localScale = PanoramaEscala;
        Pieza("Fondo", "Bosque", horizonte, Vector3.zero, crearMateriales: true);
        MarcarEstatico(horizonte, horneado: false);
        Bloque("Sendero", parque, new Vector3(0f, 0.02f, -22f), new Vector3(4f, 0.04f, 40f), camino);
        // Árboles del parque (Feria.fbx), ya colocados lejos de los juegos y del sendero.
        Mat("Follaje", Hex("#7FA68A"), textura: "Follaje");
        Mat("Corteza", Hex("#7A6552"), textura: "Corteza");
        Pieza("Feria", "ParqueArboles", parque, Vector3.zero, crearMateriales: true);
        Pieza("RuedaFortuna", "Soporte", parque, Vector3.zero);
        // Juegos de feria alrededor, modelados en su sitio (Feria.fbx), y faroles a los lados del sendero.
        Mat("Lona roja", Hex("#D9453F"), textura: "Lona", tenir: true);
        Mat("Lona blanca", Hex("#F4F0E6"), textura: "Lona", tenir: true);
        Mat("Madera oscura", Hex("#9A7A60"), textura: "Madera", tenir: true);
        foreach (var juego in new[] { "FeriaCarrusel", "FeriaAtracciones", "FeriaPuestos" })
            Pieza("Feria", juego, parque, Vector3.zero, crearMateriales: true);
        var faroles = new List<Vector3>();
        for (float z = -40f; z <= -10f; z += 10f)
        {
            faroles.Add(new Vector3(-3.4f, 0f, z));
            faroles.Add(new Vector3(3.4f, 0f, z + 5f));
        }
        Faroles(parque, faroles);
        MarcarEstatico(parque);
        Cielo(raiz);

        // Origen en el eje. La ruta pasa por el piso de las cabinas, que cuelgan 'colgado' metros bajo el aro.
        var rueda = Grupo("Rueda", raiz, new Vector3(0f, alturaEje, 0f));
        var rotor = Grupo("Rotor", rueda, Vector3.zero);
        Pieza("RuedaFortuna", "Rotor", rotor, Vector3.zero);
        rotor.gameObject.AddComponent<SonidoRueda>();   // motor y crujidos mientras gira
        var puntos = new Vector3[cabinas];
        for (int i = 0; i < cabinas; i++)
        {
            float angulo = i * Mathf.PI * 2f / cabinas;   // el 0 abajo
            puntos[i] = new Vector3(radio * Mathf.Sin(angulo), -radio * Mathf.Cos(angulo), 0f);
        }
        var ruta = Ruta("Ruta", rueda, true, puntos);
        ruta.transform.localPosition = Vector3.down * colgado;

        // La cabina del paciente sigue la ruta; las demás van en el rotor, con el pivote en el eje del que cuelgan.
        var vehiculo = Cabina("Cabina del paciente", rueda, puntos[0] + Vector3.down * colgado, Vector3.zero, colores[0]);
        var colgantes = new Transform[cabinas - 1];
        for (int i = 1; i < cabinas; i++)
        {
            colgantes[i - 1] = Cabina("Cabina", rotor, puntos[i], Vector3.down * colgado, colores[i % colores.Length]);
            colgantes[i - 1].Find("CabinaPiso").GetComponent<MeshRenderer>().sharedMaterial = acero;
        }

        var entorno = raiz.gameObject;
        float alturaMinima = alturaEje - colgado - radio;
        ConfigurarParametros(entorno.AddComponent<ParametrosEntorno>(), null, new Transform[0],
            alturaMinima, alturaMinima + 2f * radio, alturaMinima,
            new[] { vehiculo.Find("CabinaBarandas").gameObject }, new Renderer[] { vehiculo.Find("CabinaPiso").GetComponent<Renderer>() });
        var rutaEntorno = entorno.AddComponent<RutaEntorno>();
        ConfigurarRuta(rutaEntorno, ruta, 1.2f, vehiculo, ("Embarque", 0), ("Cima", cabinas / 2), ("Descenso", 3 * cabinas / 4));

        var datosRuta = new SerializedObject(rutaEntorno);
        datosRuta.FindProperty("alturaPorRecorrido").boolValue = true;
        datosRuta.FindProperty("rotor").objectReferenceValue = rotor;
        Lista(datosRuta.FindProperty("colgantes"), colgantes);
        datosRuta.ApplyModifiedPropertiesWithoutUndo();

        // Autocomprobación: pedir 30 m debe dejar la cabina a 30 m.
        float alcanzada = rutaEntorno.AlturaEn(rutaEntorno.DistanciaParaAltura(30f, 0f));
        if (Mathf.Abs(alcanzada - 30f) > 0.05f) Debug.LogError("[VRET] Rueda: se pidieron 30 m y la ruta da " + alcanzada + " m.");
    }

    /// <summary>Cabina de la rueda. 'interior' es dónde queda el piso respecto al pivote del grupo.</summary>
    static Transform Cabina(string nombre, Transform padre, Vector3 pivote, Vector3 interior, Material color)
    {
        var cabina = Grupo(nombre, padre, pivote);
        var cuerpo = Pieza("RuedaFortuna", "Cabina", cabina, interior).GetComponent<MeshRenderer>();
        var materiales = cuerpo.sharedMaterials;
        for (int i = 0; i < materiales.Length; i++)
            if (materiales[i].name == "Gondolas") materiales[i] = color;
        cuerpo.sharedMaterials = materiales;
        Pieza("RuedaFortuna", "CabinaPiso", cabina, interior);
        Pieza("RuedaFortuna", "CabinaBarandas", cabina, interior);
        return cabina;
    }

    // Cable de la tirolesa: altura sobre la cumbre según Z, con caída y flecha. Las mismas medidas están en generar_modelos.py.
    static float AlturaCable(float z)
    {
        float s = (z + 0.6f) / 71.2f;
        return 3.35f - 3f * s - 6f * s * (1f - s);
    }

    /// <summary>
    /// El cable de Tirolesa.fbx sale de generar_modelos.py y la ruta de AlturaCable: si alguien cambia
    /// las medidas en un solo lado, la polea deja de colgar del cable. Compara alto, bajo y largo.
    /// </summary>
    static bool ComprobarCable(Renderer cable, Vector3 origen)
    {
        const float inicio = -0.6f, fin = 70.6f, tolerancia = 0.05f;   // tolerancia > radio del cable (1,6 cm)
        float alto = float.MinValue, bajo = float.MaxValue;
        for (int i = 0; i <= 400; i++)
        {
            float y = AlturaCable(Mathf.Lerp(inicio, fin, i / 400f));
            alto = Mathf.Max(alto, y);
            bajo = Mathf.Min(bajo, y);
        }
        var caja = cable.bounds;
        bool coincide = Mathf.Abs(caja.max.y - origen.y - alto) < tolerancia && Mathf.Abs(caja.min.y - origen.y - bajo) < tolerancia
                        && Mathf.Abs(caja.min.z - origen.z - inicio) < tolerancia && Mathf.Abs(caja.max.z - origen.z - fin) < tolerancia;
        if (!coincide)
            Debug.LogError("[VRET] El cable de Tirolesa.fbx no coincide con ConstructorVRET.AlturaCable (alto " + (caja.max.y - origen.y) + " / " + alto
                           + ", bajo " + (caja.min.y - origen.y) + " / " + bajo + "). Use las mismas medidas en generar_modelos.py y en AlturaCable.");
        return coincide;
    }

    static readonly Vector3 PanoramaEscala = new Vector3(1f, 1.7f, 1f);

    // Textura de roca con estratos si el generador de modelos la creó; si no, la de piedra.
    static string TexturaRoca => File.Exists(CarpetaModelos + "/Texturas/RocaEstratos.png") ? "RocaEstratos" : "Piedra";

    /// <summary>Nubes lejanas (Cielo.fbx). Sin hornear y sin sombras; derivan con NubesEnMovimiento, así que no son estáticas.</summary>
    static void Cielo(Transform raiz)
    {
        PrepararNubes(Grupo("Cielo", raiz, Vector3.zero), true);
    }

    /// <summary>Deja el grupo Cielo listo: con la pieza Nubes si falta, no estático, sin sombras y con NubesEnMovimiento.</summary>
    static void PrepararNubes(Transform cielo, bool crearPieza)
    {
        if (crearPieza && cielo.Find("Nubes") == null)
            Pieza("Cielo", "Nubes", cielo, Vector3.zero, crearMateriales: true);
        foreach (Transform t in cielo.GetComponentsInChildren<Transform>(true))
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
        foreach (var dibujo in cielo.GetComponentsInChildren<Renderer>(true))
        {
            dibujo.shadowCastingMode = ShadowCastingMode.Off;
            dibujo.receiveShadows = false;
        }
        if (cielo.GetComponent<NubesEnMovimiento>() == null) cielo.gameObject.AddComponent<NubesEnMovimiento>();
    }

    /// <summary>
    /// Hace que las nubes deriven en los cuatro entornos sin regenerarlos: quita lo estático al grupo Cielo,
    /// le pone NubesEnMovimiento y, si el entorno no tenía nubes (Edificio, ZonaCalma), se las agrega
    /// (a 110-170 m de altura, sobre la planta más alta del edificio, 40 m). No hornea; es idempotente.
    /// </summary>
    public static string MoverNubes()
    {
        foreach (var entorno in CatalogoEntornos.Todos)
        {
            Scene escena = EditorSceneManager.OpenScene(CatalogoEntornos.Ruta(entorno), OpenSceneMode.Single);
            var cielo = BuscarPorNombre(escena, "Cielo");
            bool nuevo = cielo == null;
            if (nuevo)
            {
                var raiz = BuscarPorNombre(escena, "Entorno");
                if (raiz == null) return "No se encontró el objeto Entorno en la escena " + entorno + ".";
                cielo = Grupo("Cielo", raiz, Vector3.zero);
            }
            PrepararNubes(cielo, nuevo);
            EditorSceneManager.MarkSceneDirty(escena);
            EditorSceneManager.SaveScene(escena);
        }
        return "Nubes en movimiento en los cuatro entornos (las que faltaban se agregaron). No hace falta hornear.";
    }

    /// <summary>
    /// Faroles de la feria con una luz horneada cálida en la bombilla. Son fijos, así que su luz no
    /// cuesta nada en el visor: queda pintada en el mapa de luz del suelo y los puestos.
    /// </summary>
    static void Faroles(Transform padre, List<Vector3> posiciones)
    {
        Mat("Bombilla", Hex("#FFE6A0"), sinLuz: true);
        foreach (var posicion in posiciones)
        {
            var farol = Pieza("Feria", "Farol", padre, posicion, crearMateriales: true);
            var luz = new GameObject("Luz del farol").AddComponent<Light>();
            luz.transform.SetParent(farol.transform, false);
            luz.transform.position = new Vector3(posicion.x, farol.GetComponent<Renderer>().bounds.max.y - 0.3f, posicion.z);
            luz.type = LightType.Point;
            luz.range = 8f;
            luz.intensity = 2.5f;
            luz.color = new Color(1f, 0.82f, 0.55f);
            luz.lightmapBakeType = LightmapBakeType.Baked;
        }
    }

    // Tercer nivel: tirolesa entre dos acantilados, sin contención en el trayecto. Los acantilados
    // suben y bajan enteros con la cumbre; lo que sobra queda bajo el suelo del valle.
    static void ConstruirAcantilado(Transform raiz)
    {
        const float salida = 2.6f, llegada = 69f, otroLado = 70f;
        float colgado = AlturaCable(salida);               // del cable a los pies del paciente
        float desnivel = AlturaCable(llegada) - colgado;   // la plataforma de llegada queda más abajo

        var valle = Mat("Valle", Hex("#8FB07E"));
        var rio = Mat("Río", Hex("#6FA8C9"));
        Mat("Bombilla", Hex("#FFE6A0"), sinLuz: true);
        Mat("Acero", Hex("#E8EAEC"), textura: "AceroBlanco");
        Mat("Madera", Hex("#CDBA9C"), textura: "Madera");
        Mat("Acera", Hex("#C9CED4"), textura: "Hormigon");
        Mat("Roca", Hex("#8A8F96"), textura: TexturaRoca);
        Mat("Pradera", Hex("#A8D5A2"), textura: "Pasto");
        Mat("Plataforma (transparente)", Hex("#C9A27A"), transparente: true, textura: "Madera");

        var paisaje = Grupo("Paisaje", raiz, Vector3.zero);
        Plano("Valle", paisaje, new Vector3(0f, 0f, 35f), 40f, valle);
        Bloque("Río", paisaje, new Vector3(0f, 0.03f, 35f), new Vector3(400f, 0.04f, 8f), rio);
        // Árboles, arbustos, rocas, puente, cabaña y montañas del valle (Paisaje.fbx, modelados en su sitio).
        Pieza("Paisaje", "ValleArboles", paisaje, Vector3.zero, crearMateriales: true);
        Pieza("Paisaje", "ValleDetalles", paisaje, Vector3.zero, crearMateriales: true);
        MarcarEstatico(paisaje);
        // Las montañas quedan lejos y son enormes: hornearlas gastaría el mapa de luz sin que se note.
        var lejos = Grupo("Montañas", raiz, Vector3.zero);
        Mat("Roca montana", Hex("#8C8F94"), textura: TexturaRoca);
        Pieza("Paisaje", "Montanas", lejos, Vector3.zero, crearMateriales: true);
        MarcarEstatico(lejos, horneado: false);
        Cielo(raiz);

        var cumbre = Grupo("Cumbre", raiz, new Vector3(0f, 40f, 0f));
        var barandas = new GameObject[2];
        var pisos = new Renderer[2];
        for (int i = 0; i < 2; i++)
        {
            // El lado de llegada es el mismo modelo, girado media vuelta.
            var borde = i == 0 ? Vector3.zero : new Vector3(0f, desnivel, otroLado);
            float giro = i * 180f;
            Pieza("Tirolesa", "Roca", cumbre, borde, giro);
            Pieza("Tirolesa", "PlataformaEstructura", cumbre, borde, giro);
            pisos[i] = Pieza("Tirolesa", "PlataformaPiso", cumbre, borde, giro).GetComponent<Renderer>();
            barandas[i] = Pieza("Tirolesa", "PlataformaBarandas", cumbre, borde, giro);
            Pieza("Paisaje", "CumbreDetalles", cumbre, borde, giro, crearMateriales: true);   // árboles, banca, letrero, faroles
        }
        Pieza("Tirolesa", "Torre", cumbre, new Vector3(0f, 0f, -0.6f));
        Pieza("Tirolesa", "Torre", cumbre, new Vector3(0f, AlturaCable(otroLado + 0.6f) - AlturaCable(-0.6f), otroLado + 0.6f), 180f);
        ComprobarCable(Pieza("Tirolesa", "Cable", cumbre, Vector3.zero).GetComponent<Renderer>(), cumbre.position);

        // El paciente camina por la plataforma y luego cuelga del cable, 'colgado' metros por debajo.
        var puntos = new List<Vector3> { new Vector3(0f, 0f, 0.4f), new Vector3(0f, 0f, salida) };
        for (int i = 1; i <= 8; i++)
        {
            float z = Mathf.Lerp(salida, llegada, i / 8f);
            puntos.Add(new Vector3(0f, AlturaCable(z) - colgado, z));
        }
        var ruta = Ruta("Ruta", cumbre, false, puntos.ToArray());
        var polea = Pieza("Tirolesa", "Polea", cumbre, puntos[0]).transform;
        // Ruedas y arnés aparte, con el pivote en su eje y en el gancho, para que PoleaTirolesa los anime.
        var ruedas = new[]
        {
            Pieza("Tirolesa", "PoleaRueda", polea, new Vector3(0f, colgado + 0.066f, -0.09f)).transform,
            Pieza("Tirolesa", "PoleaRueda", polea, new Vector3(0f, colgado + 0.066f, 0.09f)).transform
        };
        var arnes = Pieza("Tirolesa", "PoleaArnes", polea, new Vector3(0f, colgado - 0.17f, 0f)).transform;
        var animacion = new SerializedObject(polea.gameObject.AddComponent<PoleaTirolesa>());
        Lista(animacion.FindProperty("ruedas"), ruedas);
        animacion.FindProperty("arnes").objectReferenceValue = arnes;
        animacion.FindProperty("finPlataforma").floatValue = salida;
        animacion.ApplyModifiedPropertiesWithoutUndo();

        var entorno = raiz.gameObject;
        ConfigurarParametros(entorno.AddComponent<ParametrosEntorno>(), cumbre, new Transform[0], 15f, 80f, 40f, barandas, pisos);
        ConfigurarRuta(entorno.AddComponent<RutaEntorno>(), ruta, 1.2f, polea,
            ("Plataforma", 0), ("Borde del acantilado", 1), ("Mitad de la tirolesa", 5), ("Otro lado", 9));
    }

    // Zona de calma: pradera a nivel del suelo, abierta y tranquila. Inicio de la sesión y destino de la emergencia.
    // Todo el paisaje viene ya colocado en ZonaCalma.fbx (el terreno es plano alrededor del paciente).
    static void ConstruirZonaCalma(Transform raiz)
    {
        Mat("Pradera", Hex("#A8D5A2"), textura: "Pasto");
        Mat("Follaje", Hex("#7FA68A"), textura: "Follaje");
        Mat("Corteza", Hex("#7A6552"), textura: "Corteza");
        Mat("Piedra", Hex("#8F949B"), textura: "Piedra");
        Mat("Madera", Hex("#CDBA9C"), textura: "Madera");

        var paisaje = Grupo("Paisaje", raiz, Vector3.zero);
        foreach (var pieza in new[] { "Terreno", "Arboles", "Rocas", "Banco", "Lago" })
            Pieza("ZonaCalma", pieza, paisaje, Vector3.zero);
        MarcarEstatico(paisaje);

        var ruta = Ruta("Ruta", raiz, false, new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 1.5f));
        var entorno = raiz.gameObject;
        ConfigurarParametros(entorno.AddComponent<ParametrosEntorno>(), null, new Transform[0],
            0f, 0f, 0f, new GameObject[0], new Renderer[0]);
        ConfigurarRuta(entorno.AddComponent<RutaEntorno>(), ruta, 0.5f, null, ("Zona de calma", 0));
    }

    // Escena del visor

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

    // Escena de la consola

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

    // Ayudas de construcción

    static void ConfigurarParametros(ParametrosEntorno parametros, Transform elevable, Transform[] soportes,
        float alturaMinima, float alturaMaxima, float alturaInicial, GameObject[] barandas, Renderer[] superficies)
    {
        var datos = new SerializedObject(parametros);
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

    static void ConfigurarRuta(RutaEntorno ruta, SplineContainer trayectoria, float velocidad,
        Transform vehiculo, params (string nombre, int nudo)[] paradas)
    {
        var datos = new SerializedObject(ruta);
        datos.FindProperty("trayectoria").objectReferenceValue = trayectoria;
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

    /// <summary>Copia una pieza de un FBX de Assets/Modelos y le pone los materiales del proyecto que se llaman igual.</summary>
    // Materiales sin textura de los modelos nuevos (Feria, Cielo, Paisaje, Mobiliario) y su color.
    static readonly Dictionary<string, string> ColoresModelosNuevos = new Dictionary<string, string>
    {
        { "Pintura azul", "#3F7FD0" }, { "Pintura verde", "#4FB36B" }, { "Pintura rosa", "#EF8FB0" },
        { "Tela", "#7E9CC0" }, { "Tela verde", "#7BA383" }, { "Alfombra", "#B5655A" },
        { "Nube", "#F8FAFF" }, { "Pantalla", "#1E2430" }, { "Ceramica", "#D98E6B" },
    };

    /// <param name="crearMateriales">Crea o colorea los materiales de ColoresModelosNuevos (modelos nuevos).</param>
    static GameObject Pieza(string modelo, string nombre, Transform padre, Vector3 posicion, float giroY = 0f, bool crearMateriales = false)
    {
        string archivo = CarpetaModelos + "/" + modelo + ".fbx";
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(archivo);
        var origen = fbx != null ? fbx.transform.Find(nombre) : null;
        // Un FBX con una sola malla (Cielo, Mobiliario) se importa con la malla en la raíz.
        if (origen == null && fbx != null && fbx.transform.childCount == 0 && fbx.GetComponent<MeshRenderer>() != null) origen = fbx.transform;
        if (origen == null)
            throw new System.InvalidOperationException(fbx == null
                ? "No se encontró " + archivo + ". Genérelo con Assets/Modelos/Fuente~/generar_modelos.py."
                : archivo + " no tiene la pieza '" + nombre + "'. Regenere los modelos con generar_modelos.py.");
        var pieza = Object.Instantiate(origen.gameObject, padre);
        pieza.name = nombre;
        pieza.transform.localPosition = posicion;
        pieza.transform.localRotation = Quaternion.Euler(0f, giroY, 0f) * origen.localRotation;

        var dibujo = pieza.GetComponent<MeshRenderer>();
        var materiales = dibujo.sharedMaterials;
        for (int i = 0; i < materiales.Length; i++)
        {
            var propio = AssetDatabase.LoadAssetAtPath<Material>(CarpetaMateriales + "/" + materiales[i].name + ".mat");
            if (crearMateriales && ColoresModelosNuevos.TryGetValue(materiales[i].name, out string hex))
            {
                // El FBX de Blender no trae el color: sale de esta tabla (la misma que COLORES en generar_modelos.py).
                propio = Mat(materiales[i].name, Hex(hex));
                propio.SetColor("_BaseColor", Hex(hex));
                EditorUtility.SetDirty(propio);
            }
            else if (propio == null && crearMateriales)
                Debug.LogWarning("[VRET] " + archivo + " usa el material '" + materiales[i].name + "', que no está en ColoresModelosNuevos.");
            if (propio != null) materiales[i] = propio;
        }
        dibujo.sharedMaterials = materiales;
        return pieza;
    }

    /// <param name="horneado">false: fijo para agrupar al dibujar, pero sin mapa de luz (objetos lejanos y enormes).</param>
    static void MarcarEstatico(Transform grupo, bool horneado = true)
    {
        var banderas = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic;
        if (horneado) banderas |= StaticEditorFlags.ContributeGI;
        foreach (Transform hijo in grupo.GetComponentsInChildren<Transform>(true))
            GameObjectUtility.SetStaticEditorFlags(hijo.gameObject, banderas);
    }

    /// <summary>Material del proyecto con ese nombre; lo crea si falta. 'textura' es un PNG de Assets/Modelos/Texturas.</summary>
    /// <param name="tenir">Con textura, conserva el color como tinte (texturas claras como Lona); si no, el color lo da la textura.</param>
    static Material Mat(string nombre, Color color, bool transparente = false, bool sinLuz = false, string textura = null, bool tenir = false)
    {
        // Nombre de archivo sin tildes ni eñes (evita problemas con git entre equipos).
        string archivo = nombre.Replace('á', 'a').Replace('é', 'e').Replace('í', 'i').Replace('ó', 'o')
                               .Replace('ú', 'u').Replace('ñ', 'n').Replace('Á', 'A').Replace('Í', 'I');
        string ruta = CarpetaMateriales + "/" + archivo + ".mat";
        var existente = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (existente != null) return Texturizar(existente, textura, tenir ? color : Color.white);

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
        return Texturizar(material, textura, tenir ? color : Color.white);
    }

    static Material Texturizar(Material material, string textura, Color tinte)
    {
        if (textura == null) return material;
        material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CarpetaModelos + "/Texturas/" + textura + ".png"));
        material.SetColor("_BaseColor", tinte);
        EditorUtility.SetDirty(material);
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
