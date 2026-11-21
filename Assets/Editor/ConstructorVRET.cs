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
    public static string HornearIluminacion()
    {
        // Las piezas fijas de estos modelos necesitan un segundo canal UV para el mapa de luz.
        foreach (var modelo in new[] { "RuedaFortuna", "ZonaCalma", "Ciudad" })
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

        foreach (var entorno in CatalogoEntornos.Todos)
        {
            Scene escena = EditorSceneManager.OpenScene(CatalogoEntornos.Ruta(entorno), OpenSceneMode.Single);
            foreach (var luz in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (luz.type == LightType.Directional) luz.lightmapBakeType = LightmapBakeType.Mixed;
            Lightmapping.lightingSettings = ajustes;
            if (!Lightmapping.Bake()) return "No se pudo hornear la iluminación de " + entorno + ".";
            EditorSceneManager.SaveScene(escena);
        }
        return "Iluminación horneada en los " + CatalogoEntornos.Todos.Length + " entornos.";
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
        ConfigurarParametros(entorno.AddComponent<ParametrosEntorno>(), planta, new[] { soporteTorre },
            0f, 40f, 12f, new[] { barandas.gameObject }, new Renderer[] { pisoBalcon.GetComponent<Renderer>() });
        ConfigurarRuta(entorno.AddComponent<RutaEntorno>(), ruta, 0.6f, null,
            ("Interior", 0), ("Puerta del balcón", 1), ("Borde del balcón", 2));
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
        var copa = Mat("Árbol", Hex("#7FA68A"));
        var tronco = Mat("Tronco", Hex("#7A6552"));
        var acero = Mat("Estructura de acero", Hex("#E2E5E8"));
        var colores = new[] { Mat("Góndolas", Hex("#E9675A")), Mat("Carro", Hex("#2F6FB0")), Mat("Aro de la rueda", Hex("#F2C14E")) };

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
        Pieza("RuedaFortuna", "Soporte", parque, Vector3.zero);
        MarcarEstatico(parque);

        // Origen en el eje. La ruta pasa por el piso de las cabinas, que cuelgan 'colgado' metros bajo el aro.
        var rueda = Grupo("Rueda", raiz, new Vector3(0f, alturaEje, 0f));
        var rotor = Grupo("Rotor", rueda, Vector3.zero);
        Pieza("RuedaFortuna", "Rotor", rotor, Vector3.zero);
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

    // Tercer nivel: tirolesa entre dos acantilados, sin contención en el trayecto. Los acantilados
    // suben y bajan enteros con la cumbre; lo que sobra queda bajo el suelo del valle.
    static void ConstruirAcantilado(Transform raiz)
    {
        const float salida = 2.6f, llegada = 69f, otroLado = 70f;
        float colgado = AlturaCable(salida);               // del cable a los pies del paciente
        float desnivel = AlturaCable(llegada) - colgado;   // la plataforma de llegada queda más abajo

        var valle = Mat("Valle", Hex("#8FB07E"));
        var rio = Mat("Río", Hex("#6FA8C9"));
        var montana = Mat("Montaña lejana", Hex("#9AA9B5"));
        var copa = Mat("Árbol", Hex("#7FA68A"));

        var paisaje = Grupo("Paisaje", raiz, Vector3.zero);
        Plano("Valle", paisaje, new Vector3(0f, 0f, 35f), 40f, valle);
        Bloque("Río", paisaje, new Vector3(0f, 0.03f, 35f), new Vector3(400f, 0.04f, 8f), rio);
        var azar = new System.Random(11);
        for (int i = 0; i < 30; i++)
        {
            var centro = new Vector3((float)(azar.NextDouble() * 160 - 80), 0f, 12f + (float)azar.NextDouble() * 46f);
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
        }
        Pieza("Tirolesa", "Torre", cumbre, new Vector3(0f, 0f, -0.6f));
        Pieza("Tirolesa", "Torre", cumbre, new Vector3(0f, AlturaCable(otroLado + 0.6f) - AlturaCable(-0.6f), otroLado + 0.6f), 180f);
        Pieza("Tirolesa", "Cable", cumbre, Vector3.zero);

        // El paciente camina por la plataforma y luego cuelga del cable, 'colgado' metros por debajo.
        var puntos = new List<Vector3> { new Vector3(0f, 0f, 0.4f), new Vector3(0f, 0f, salida) };
        for (int i = 1; i <= 8; i++)
        {
            float z = Mathf.Lerp(salida, llegada, i / 8f);
            puntos.Add(new Vector3(0f, AlturaCable(z) - colgado, z));
        }
        var ruta = Ruta("Ruta", cumbre, false, puntos.ToArray());
        var polea = Pieza("Tirolesa", "Polea", cumbre, puntos[0]).transform;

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
    static GameObject Pieza(string modelo, string nombre, Transform padre, Vector3 posicion, float giroY = 0f)
    {
        var origen = AssetDatabase.LoadAssetAtPath<GameObject>(CarpetaModelos + "/" + modelo + ".fbx").transform.Find(nombre);
        var pieza = Object.Instantiate(origen.gameObject, padre);
        pieza.name = nombre;
        pieza.transform.localPosition = posicion;
        pieza.transform.localRotation = Quaternion.Euler(0f, giroY, 0f) * origen.localRotation;

        var dibujo = pieza.GetComponent<MeshRenderer>();
        var materiales = dibujo.sharedMaterials;
        for (int i = 0; i < materiales.Length; i++)
        {
            var propio = AssetDatabase.LoadAssetAtPath<Material>(CarpetaMateriales + "/" + materiales[i].name + ".mat");
            if (propio != null) materiales[i] = propio;
        }
        dibujo.sharedMaterials = materiales;
        return pieza;
    }

    static void MarcarEstatico(Transform grupo)
    {
        foreach (Transform hijo in grupo.GetComponentsInChildren<Transform>(true))
            GameObjectUtility.SetStaticEditorFlags(hijo.gameObject,
                StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
    }

    /// <summary>Material del proyecto con ese nombre; lo crea si falta. 'textura' es un PNG de Assets/Modelos/Texturas.</summary>
    static Material Mat(string nombre, Color color, bool transparente = false, bool sinLuz = false, string textura = null)
    {
        // Nombre de archivo sin tildes ni eñes (evita problemas con git entre equipos).
        string archivo = nombre.Replace('á', 'a').Replace('é', 'e').Replace('í', 'i').Replace('ó', 'o')
                               .Replace('ú', 'u').Replace('ñ', 'n').Replace('Á', 'A').Replace('Í', 'I');
        string ruta = CarpetaMateriales + "/" + archivo + ".mat";
        var existente = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (existente != null) return Texturizar(existente, textura);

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
        return Texturizar(material, textura);
    }

    static Material Texturizar(Material material, string textura)
    {
        if (textura == null) return material;
        // El color lo da la textura: el color base queda en blanco para no teñirla.
        material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CarpetaModelos + "/Texturas/" + textura + ".png"));
        material.SetColor("_BaseColor", Color.white);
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
