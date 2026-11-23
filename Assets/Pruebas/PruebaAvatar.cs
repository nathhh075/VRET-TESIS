using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VRET;

/// <summary>
/// Cuerpo del paciente: la cinemática inversa respeta el largo de los huesos, las manos quedan en los
/// mandos, los pies se apoyan en el piso y dan pasos cuando el cuerpo se desplaza. Con VRET_CAPTURAS
/// guarda una captura del avatar visto de frente y otra en primera persona, mirando hacia abajo.
/// </summary>
public class PruebaAvatar
{
    [Test]
    public void Dos_huesos_respeta_el_largo_de_cada_hueso()
    {
        var raiz = new Vector3(0.2f, 1.4f, 0f);
        var objetivo = new Vector3(0.35f, 1.0f, 0.3f);
        var codo = AvatarPaciente.DosHuesos(raiz, objetivo, 0.29f, 0.25f, Vector3.back);
        Assert.AreEqual(0.29f, Vector3.Distance(raiz, codo), 1e-3f);
        Assert.AreEqual(0.25f, Vector3.Distance(codo, objetivo), 1e-3f);
        Assert.Greater(Vector3.Dot(codo - (raiz + objetivo) / 2f, Vector3.back), 0f, "El codo se dobla hacia el polo");
    }

    [UnityTest]
    public IEnumerator Manos_en_los_mandos_pies_en_el_piso_y_pasos_al_moverse()
    {
        var avatar = AvatarPaciente.Crear("Avatar de prueba");
        Assert.NotNull(avatar, "Falta Resources/Avatar/Personaje.fbx o AvatarBase.mat");
        try
        {
            var cabeza = new Vector3(0f, 1.58f, 0f);
            var manoI = new Vector3(-0.25f, 1.15f, 0.35f);
            var manoD = new Vector3(0.25f, 1.15f, 0.35f);
            var giroMano = Quaternion.Euler(30f, 0f, 0f);
            for (int i = 0; i < 10; i++)
            {
                avatar.Actualizar(new AvatarPaciente.Pose(cabeza, Quaternion.identity),
                    new AvatarPaciente.Pose(manoI, giroMano), new AvatarPaciente.Pose(manoD, giroMano), 0f, null, false, 1f / 72f);
                yield return null;
            }
            var mano = Hijo(avatar.transform, "RightHand");
            Vector3 munecaEsperada = manoD - giroMano * Vector3.forward * 0.07f;
            Assert.Less(Vector3.Distance(mano.position, munecaEsperada), 0.03f, "La mano sigue al mando");

            var pie = Hijo(avatar.transform, "LeftFoot");
            Assert.That(pie.position.y, Is.InRange(0.02f, 0.2f), "El tobillo queda sobre el piso");
            yield return Capturar(avatar, "avatar_frente", new Vector3(1.3f, 1.35f, 1.5f), new Vector3(0f, 0.95f, 0.1f));
            yield return Capturar(avatar, "avatar_lado", new Vector3(1.9f, 1.1f, 0.2f), new Vector3(0f, 0.95f, 0.15f));
            yield return Capturar(avatar, "avatar_primera_persona", cabeza, cabeza + new Vector3(0f, -1.2f, 0.7f));

            // Caminar 1 m hacia adelante: los pies deben llegar cerca del cuerpo dando pasos.
            Vector3 inicioPie = pie.position;
            for (int i = 0; i < 144; i++)
            {
                cabeza += Vector3.forward * (1f / 144f);
                manoI += Vector3.forward * (1f / 144f);
                manoD += Vector3.forward * (1f / 144f);
                avatar.Actualizar(new AvatarPaciente.Pose(cabeza, Quaternion.identity),
                    new AvatarPaciente.Pose(manoI, giroMano), new AvatarPaciente.Pose(manoD, giroMano), 0f, null, false, 1f / 72f);
                yield return null;
            }
            for (int i = 0; i < 40; i++)
            {
                avatar.Actualizar(new AvatarPaciente.Pose(cabeza, Quaternion.identity),
                    new AvatarPaciente.Pose(manoI, giroMano), new AvatarPaciente.Pose(manoD, giroMano), 0f, null, false, 1f / 72f);
                yield return null;
            }
            Assert.Greater(pie.position.z - inicioPie.z, 0.6f, "El pie avanzó con el cuerpo");
            Assert.That(pie.position.y, Is.InRange(0.02f, 0.2f), "Al terminar el paso vuelve al piso");
        }
        finally
        {
            UnityEngine.Object.Destroy(avatar.gameObject);
        }
    }

    [Test]
    public void El_arnes_lleva_el_cinturon_a_la_cintura_del_avatar()
    {
        var polea = new GameObject("Polea de prueba");
        try
        {
            var arnes = new GameObject("PoleaArnes").transform;
            arnes.SetParent(polea.transform, false);
            arnes.localPosition = new Vector3(0f, 2.79f, 0f);   // el gancho, como en la escena
            var componente = polea.AddComponent<PoleaTirolesa>();
            typeof(PoleaTirolesa).GetField("arnes", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .SetValue(componente, arnes);

            var cintura = new Vector3(0.25f, 1.05f, -0.2f);   // el paciente se corrió a un lado y atrás
            var frente = Quaternion.Euler(0f, 30f, 0f) * Vector3.forward;
            componente.SeguirCuerpo(cintura, frente);

            Assert.Less(Vector3.Distance(arnes.TransformPoint(new Vector3(0f, -1.79f, 0f)), cintura), 0.01f, "El cinturón queda en la cintura");
            Assert.Greater(Vector3.Dot(Vector3.ProjectOnPlane(arnes.forward, Vector3.up).normalized, frente), 0.95f, "El arnés mira hacia donde mira el cuerpo");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(polea);
        }
    }

    static Transform Hijo(Transform raiz, string nombre)
    {
        foreach (var t in raiz.GetComponentsInChildren<Transform>(true))
            if (t.name == nombre || t.name.EndsWith(":" + nombre)) return t;
        Assert.Fail("Falta la pieza " + nombre);
        return null;
    }

    static IEnumerator Capturar(AvatarPaciente avatar, string nombre, Vector3 ojo, Vector3 mira)
    {
        string carpeta = Environment.GetEnvironmentVariable("VRET_CAPTURAS");
        if (string.IsNullOrEmpty(carpeta)) yield break;
        yield return null;
        var camara = new GameObject("Camara captura").AddComponent<Camera>();
        camara.clearFlags = CameraClearFlags.SolidColor;
        camara.backgroundColor = new Color(0.55f, 0.72f, 0.9f);
        camara.nearClipPlane = 0.05f;
        camara.fieldOfView = 90f;
        var luz = new GameObject("Luz captura").AddComponent<Light>();
        luz.type = LightType.Directional;
        luz.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        camara.transform.position = ojo;
        camara.transform.LookAt(mira);
        var textura = new RenderTexture(1280, 800, 24);
        camara.targetTexture = textura;
        camara.Render();
        RenderTexture.active = textura;
        var imagen = new Texture2D(1280, 800, TextureFormat.RGB24, false);
        imagen.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0);
        RenderTexture.active = null;
        File.WriteAllBytes(Path.Combine(carpeta, nombre + ".png"), imagen.EncodeToPNG());
        UnityEngine.Object.Destroy(camara.gameObject);
        UnityEngine.Object.Destroy(luz.gameObject);
        UnityEngine.Object.Destroy(textura);
    }
}
