using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VRET;

/// <summary>
/// La felicitación del visor aparece delante de la cámara y se apaga sola. Con la variable de
/// entorno VRET_CAPTURAS guarda dos capturas (entrando y en pleno confeti) para revisar el diseño.
/// </summary>
public class PruebaFelicitacion
{
    [UnityTest]
    public IEnumerator Aparece_delante_de_la_camara_y_se_apaga_sola()
    {
        var camara = new GameObject("Camara de prueba").AddComponent<Camera>();
        camara.clearFlags = CameraClearFlags.SolidColor;
        camara.backgroundColor = new Color(0.55f, 0.72f, 0.9f);   // cielo, como en los entornos
        camara.fieldOfView = 90f;
        try
        {
            var felicitacion = FelicitacionVisor.Crear(camara.transform);
            var lienzo = felicitacion.GetComponent<Canvas>();
            var grupo = felicitacion.GetComponent<CanvasGroup>();
            Assert.IsFalse(lienzo.enabled, "Antes de pedirla no se ve");

            felicitacion.Mostrar();
            yield return new WaitForSecondsRealtime(0.25f);
            yield return Capturar(camara, "felicitacion_entrada");
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.IsTrue(lienzo.enabled && grupo.alpha > 0.9f, "A mitad de la secuencia se ve entera");
            yield return Capturar(camara, "felicitacion");

            yield return new WaitForSecondsRealtime(3.2f);
            Assert.IsFalse(lienzo.enabled, "Se apaga sola al terminar");
        }
        finally
        {
            UnityEngine.Object.Destroy(camara.gameObject);
        }
    }

    static IEnumerator Capturar(Camera camara, string nombre)
    {
        string carpeta = Environment.GetEnvironmentVariable("VRET_CAPTURAS");
        if (string.IsNullOrEmpty(carpeta)) yield break;
        yield return null;   // WaitForEndOfFrame no llega nunca en modo batch
        var textura = new RenderTexture(1280, 800, 24);
        camara.targetTexture = textura;
        camara.Render();
        RenderTexture.active = textura;
        var imagen = new Texture2D(1280, 800, TextureFormat.RGB24, false);
        imagen.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0);
        RenderTexture.active = null;
        camara.targetTexture = null;
        File.WriteAllBytes(Path.Combine(carpeta, nombre + ".png"), imagen.EncodeToPNG());
        UnityEngine.Object.Destroy(textura);
    }
}
