using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Menú de editor: VRET → Configurar recorrido del paciente.
/// Arma la jerarquía PortadorPaciente / AjusteCalibracion / Camera Rig y asigna las
/// referencias. La ruta la pone cada entorno al cargarse. Todo queda registrado en Deshacer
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

        var recorrido = Undo.AddComponent<RecorridoPaciente>(portador);
        var serializado = new SerializedObject(recorrido);
        serializado.FindProperty("ajusteCalibracion").objectReferenceValue = ajuste.transform;
        serializado.FindProperty("ojoCentral").objectReferenceValue = ojoCentral;
        serializado.ApplyModifiedProperties();

        Undo.CollapseUndoOperations(grupoDeshacer);
        EditorSceneManager.MarkSceneDirty(portador.scene);
        Selection.activeGameObject = portador;

        Debug.Log("[VRET] Recorrido configurado. Ojo central: " + (ojoCentral != null ? ojoCentral.name : "NO ENCONTRADO"));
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
