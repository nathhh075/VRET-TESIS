using Unity.Mathematics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Splines;

/// <summary>
/// Menú de editor: VRET → Configurar recorrido del paciente.
/// Arma la jerarquía PortadorPaciente / AjusteCalibracion / Camera Rig, crea una ruta de
/// prueba con paradas y asigna todas las referencias. Todo queda registrado en Deshacer
/// (Ctrl+Z lo revierte en un solo paso).
/// </summary>
public static class ConfiguradorRecorrido
{
    const string RutaMenu = "VRET/Configurar recorrido del paciente";

    [MenuItem(RutaMenu)]
    static void Configurar()
    {
        if (Object.FindAnyObjectByType<RecorridoPaciente>() != null)
        {
            EditorUtility.DisplayDialog("Recorrido del paciente",
                "La escena ya tiene un RecorridoPaciente. No se hizo ningún cambio.", "Aceptar");
            return;
        }

        var componenteRig = Object.FindAnyObjectByType<OVRCameraRig>();
        if (componenteRig == null)
        {
            EditorUtility.DisplayDialog("Recorrido del paciente",
                "No se encontró un OVRCameraRig ([BuildingBlock] Camera Rig) en la escena activa.", "Aceptar");
            return;
        }

        // TrackingSpace y CenterEyeAnchor conservan su nombre: el SDK de Meta los busca así.
        Transform rig = componenteRig.transform;
        Transform ojoCentral = rig.Find("TrackingSpace/CenterEyeAnchor") ?? BuscarEnHijos(rig, "CenterEyeAnchor");

        Undo.SetCurrentGroupName("Configurar recorrido del paciente");
        int grupoDeshacer = Undo.GetCurrentGroup();

        Vector3 origen = rig.position;
        Quaternion orientacion = Quaternion.Euler(0f, rig.eulerAngles.y, 0f);

        // ── Jerarquía del paciente ──
        var portador = new GameObject("PortadorPaciente");
        Undo.RegisterCreatedObjectUndo(portador, "Crear PortadorPaciente");
        portador.transform.SetPositionAndRotation(origen, orientacion);

        var ajuste = new GameObject("AjusteCalibracion");
        Undo.RegisterCreatedObjectUndo(ajuste, "Crear AjusteCalibracion");
        Undo.SetTransformParent(ajuste.transform, portador.transform, "Anidar AjusteCalibracion");
        ajuste.transform.localPosition = Vector3.zero;
        ajuste.transform.localRotation = Quaternion.identity;

        Undo.SetTransformParent(rig, ajuste.transform, "Anidar Camera Rig");
        Undo.RecordObject(rig, "Centrar Camera Rig");
        rig.localPosition = Vector3.zero;
        rig.localRotation = Quaternion.identity;

        // ── Ruta de prueba: 8 m rectos y una curva suave a la derecha ──
        var raizPrueba = new GameObject("_PruebaRecorrido");
        Undo.RegisterCreatedObjectUndo(raizPrueba, "Crear _PruebaRecorrido");
        raizPrueba.transform.SetPositionAndRotation(origen, orientacion);

        var objetoRuta = new GameObject("Ruta_Prueba");
        Undo.RegisterCreatedObjectUndo(objetoRuta, "Crear Ruta_Prueba");
        Undo.SetTransformParent(objetoRuta.transform, raizPrueba.transform, "Anidar Ruta_Prueba");
        objetoRuta.transform.localPosition = Vector3.zero;
        objetoRuta.transform.localRotation = Quaternion.identity;

        var contenedor = Undo.AddComponent<SplineContainer>(objetoRuta);
        Spline spline = contenedor.Spline;
        spline.Clear();
        spline.Add(new float3(0f, 0f, 0f), TangentMode.AutoSmooth);
        spline.Add(new float3(0f, 0f, 4f), TangentMode.AutoSmooth);
        spline.Add(new float3(0f, 0f, 8f), TangentMode.AutoSmooth);
        spline.Add(new float3(1.5f, 0f, 12f), TangentMode.AutoSmooth);
        spline.Add(new float3(4.5f, 0f, 14.5f), TangentMode.AutoSmooth);

        // Paradas en los nudos 0, 2 y 4 (inicio, fin del tramo recto, final).
        int[] nudosParada = { 0, 2, 4 };
        var paradas = new float[nudosParada.Length];
        for (int i = 0; i < nudosParada.Length; i++)
            paradas[i] = spline.ConvertIndexUnit(nudosParada[i], PathIndexUnit.Knot, PathIndexUnit.Distance);

        // ── Referencias visuales de prueba (sin colisionadores) ──
        var suelo = GameObject.CreatePrimitive(PrimitiveType.Plane);
        Undo.RegisterCreatedObjectUndo(suelo, "Crear suelo de prueba");
        suelo.name = "Suelo_Prueba";
        Object.DestroyImmediate(suelo.GetComponent<Collider>());
        Undo.SetTransformParent(suelo.transform, raizPrueba.transform, "Anidar suelo");
        suelo.transform.localPosition = new Vector3(0f, 0f, 7f);
        suelo.transform.localRotation = Quaternion.identity;
        suelo.transform.localScale = new Vector3(3f, 1f, 3f); // 30 × 30 m

        for (int i = 0; i < nudosParada.Length; i++)
        {
            var marcador = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Undo.RegisterCreatedObjectUndo(marcador, "Crear marcador de parada");
            marcador.name = "Parada_" + (i + 1);
            Object.DestroyImmediate(marcador.GetComponent<Collider>());
            Undo.SetTransformParent(marcador.transform, raizPrueba.transform, "Anidar marcador");
            Vector3 nudo = (Vector3)spline[nudosParada[i]].Position;
            marcador.transform.localPosition = nudo + new Vector3(-1f, 0.5f, 0f); // 1 m a la izquierda de la ruta
            marcador.transform.localRotation = Quaternion.identity;
            marcador.transform.localScale = new Vector3(0.2f, 0.5f, 0.2f);
        }

        // ── Componentes del portador ──
        var recorrido = Undo.AddComponent<RecorridoPaciente>(portador);
        var serializado = new SerializedObject(recorrido);
        serializado.FindProperty("trayectoria").objectReferenceValue = contenedor;
        serializado.FindProperty("ajusteCalibracion").objectReferenceValue = ajuste.transform;
        serializado.FindProperty("ojoCentral").objectReferenceValue = ojoCentral;
        var propParadas = serializado.FindProperty("paradasMetros");
        propParadas.arraySize = paradas.Length;
        for (int i = 0; i < paradas.Length; i++)
            propParadas.GetArrayElementAtIndex(i).floatValue = paradas[i];
        serializado.ApplyModifiedProperties();

        Undo.AddComponent<ControlTecladoPrueba>(portador);

        Undo.CollapseUndoOperations(grupoDeshacer);
        EditorSceneManager.MarkSceneDirty(portador.scene);
        Selection.activeGameObject = portador;

        Debug.Log(string.Format(
            "[VRET] Recorrido configurado. Ruta de prueba: {0:0.0} m, paradas en {1}. Ojo central: {2}",
            contenedor.CalculateLength(),
            string.Join(", ", System.Array.ConvertAll(paradas, p => p.ToString("0.0") + " m")),
            ojoCentral != null ? ojoCentral.name : "NO ENCONTRADO"));
    }

    static Transform BuscarEnHijos(Transform raiz, string nombre)
    {
        foreach (Transform hijo in raiz)
        {
            if (hijo.name == nombre) return hijo;
            var encontrado = BuscarEnHijos(hijo, nombre);
            if (encontrado != null) return encontrado;
        }
        return null;
    }
}
