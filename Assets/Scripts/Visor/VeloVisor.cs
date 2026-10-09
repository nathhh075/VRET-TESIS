using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace VRET
{
    /// <summary>
    /// Velo negro pegado a la cabeza del paciente para los fundidos (cambio de entorno,
    /// pausa de emergencia). Es un Canvas en espacio de mundo porque los Canvas en espacio de
    /// pantalla no se ven en el visor.
    /// </summary>
    public class VeloVisor : MonoBehaviour
    {
        Canvas lienzo;
        CanvasGroup grupo;

        public float Opacidad => grupo != null ? grupo.alpha : 0f;

        /// <summary>Crea el velo como hijo de la cámara del paciente.</summary>
        public static VeloVisor Crear(Transform cabeza)
        {
            var objeto = new GameObject("VeloVisor", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            objeto.transform.SetParent(cabeza, false);
            objeto.transform.localPosition = new Vector3(0f, 0f, 0.15f);
            objeto.transform.localRotation = Quaternion.identity;
            objeto.transform.localScale = Vector3.one * 0.01f;       // 100 × 100 unidades → 1 × 1 m
            ((RectTransform)objeto.transform).sizeDelta = new Vector2(100f, 100f);

            var lienzo = objeto.GetComponent<Canvas>();
            lienzo.renderMode = RenderMode.WorldSpace;
            lienzo.sortingOrder = short.MaxValue;

            var negro = new GameObject("Negro", typeof(RectTransform), typeof(Image));
            negro.transform.SetParent(objeto.transform, false);
            var rect = (RectTransform)negro.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var imagen = negro.GetComponent<Image>();
            imagen.color = Color.black;
            imagen.raycastTarget = false;

            var velo = objeto.AddComponent<VeloVisor>();
            velo.lienzo = lienzo;
            velo.grupo = objeto.GetComponent<CanvasGroup>();
            velo.grupo.blocksRaycasts = false;
            velo.Fijar(0f);
            return velo;
        }

        public void Fijar(float opacidad)
        {
            grupo.alpha = Mathf.Clamp01(opacidad);
            lienzo.enabled = grupo.alpha > 0.001f;
        }

        /// <summary>Lleva la opacidad hasta el valor indicado en 'duracion' segundos.</summary>
        public IEnumerator Fundir(float hasta, float duracion)
        {
            float desde = grupo.alpha;
            for (float t = 0f; t < duracion; t += Time.unscaledDeltaTime)
            {
                Fijar(Mathf.Lerp(desde, hasta, t / duracion));
                yield return null;
            }
            Fijar(hasta);
        }
    }
}
