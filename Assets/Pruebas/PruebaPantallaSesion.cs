using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

/// <summary>
/// Pantalla de sesión de la consola: las tres tarjetas de la derecha son un acordeón.
/// Con la variable de entorno VRET_CAPTURAS (una carpeta) guarda además capturas de la
/// consola en varios tamaños de pantalla, para revisar el diseño sin abrir el editor.
/// </summary>
public class PruebaPantallaSesion
{
    [UnityTest]
    public IEnumerator Abrir_una_tarjeta_cierra_la_otra()
    {
#if UNITY_EDITOR
        yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
            "Assets/Escenas/Consola_Inicio.unity", new LoadSceneParameters(LoadSceneMode.Single));
#endif
        yield return null;
        yield return null;   // la consola arma su interfaz en Start

        var documento = UnityEngine.Object.FindAnyObjectByType<UIDocument>();
        Assert.NotNull(documento, "La escena de la consola no tiene UIDocument");
        var raiz = documento.rootVisualElement;
        var recorrido = raiz.Q(className: "panel-control");
        var malestar = raiz.Q(className: "suds-card");
        var observaciones = raiz.Q(className: "observaciones-card");
        Assert.NotNull(recorrido);
        Assert.NotNull(malestar);
        Assert.NotNull(observaciones);
        Func<VisualElement, bool> abierta = tarjeta => tarjeta.ClassListContains("colapsable--abierto");

        Assert.IsTrue(abierta(recorrido) && !abierta(malestar) && !abierta(observaciones), "Al empezar solo está abierto Recorrido");

        yield return Clic(malestar.Q(className: "colapsable__cabecera"));
        Assert.IsTrue(abierta(malestar) && !abierta(recorrido), "Abrir Malestar debe cerrar Recorrido");
        yield return Capturar(documento, "consola_malestar", 1440, 900);

        yield return Clic(observaciones.Q(className: "colapsable__cabecera"));
        Assert.IsTrue(abierta(observaciones) && !abierta(malestar) && !abierta(recorrido), "Abrir Observaciones debe cerrar las otras dos");
        yield return Capturar(documento, "consola_observaciones", 1440, 900);

        yield return Clic(recorrido.Q(className: "colapsable__cabecera"));
        Assert.IsTrue(abierta(recorrido) && !abierta(malestar) && !abierta(observaciones), "Abrir Recorrido debe cerrar las otras dos");

        yield return Clic(recorrido.Q(className: "colapsable__cabecera"));
        Assert.IsTrue(!abierta(recorrido) && !abierta(malestar) && !abierta(observaciones), "Se pueden cerrar todas para ver solo al paciente");
        yield return Clic(recorrido.Q(className: "colapsable__cabecera"));

        yield return Capturar(documento, "consola_peldanos", 1440, 900);
        var pestanas = raiz.Query<Button>(className: "pestana").ToList();
        Assert.AreEqual(3, pestanas.Count);
        for (int i = 1; i < pestanas.Count; i++)
        {
            using (var pulsar = NavigationSubmitEvent.GetPooled())
            {
                pulsar.target = pestanas[i];
                pestanas[i].SendEvent(pulsar);
            }
            yield return null;
            Assert.IsTrue(pestanas[i].ClassListContains("pestana--activa"), "La pestaña " + pestanas[i].text + " no se activó");
            yield return Capturar(documento, "consola_pestana_" + i, 1440, 900);
        }

        yield return Capturar(documento, "consola_1920x1080", 1920, 1080);
        yield return Capturar(documento, "consola_1024x768", 1024, 768);
        yield return Capturar(documento, "consola_900x900", 900, 900);
        Assert.IsTrue(raiz.Q(className: "consola").ClassListContains("consola--estrecha") || !Capturando,
            "En una ventana cuadrada la consola debe pasar a su disposición angosta");
        yield return Capturar(documento, "consola_2560x1080", 2560, 1080);
    }

    static IEnumerator Clic(VisualElement elemento)
    {
        using (var clic = ClickEvent.GetPooled())
        {
            clic.target = elemento;
            elemento.SendEvent(clic);
        }
        yield return null;
    }

    static string Carpeta => Environment.GetEnvironmentVariable("VRET_CAPTURAS");
    static bool Capturando => !string.IsNullOrEmpty(Carpeta);

    static IEnumerator Capturar(UIDocument documento, string nombre, int ancho, int alto)
    {
        if (!Capturando) yield break;
        var textura = new RenderTexture(ancho, alto, 24);
        documento.panelSettings.targetTexture = textura;
        try
        {
            yield return new WaitForSecondsRealtime(0.4f);   // deja terminar las transiciones de color
            RenderTexture.active = textura;
            var imagen = new Texture2D(ancho, alto, TextureFormat.RGB24, false);
            imagen.ReadPixels(new Rect(0, 0, ancho, alto), 0, 0);
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(Carpeta, nombre + ".png"), imagen.EncodeToPNG());
        }
        finally
        {
            documento.panelSettings.targetTexture = null;   // es un asset: no debe quedar apuntando a la textura
        }
    }
}
