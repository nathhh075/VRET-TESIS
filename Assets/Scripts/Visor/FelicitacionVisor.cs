using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace VRET
{
    /// <summary>
    /// Refuerzo positivo en el visor: una tarjeta de felicitación delante del paciente, con tres
    /// estrellas, un halo dorado, confeti y un sonido. Lo pide el terapeuta desde la consola, o la
    /// sesión cuando el paciente llega a la última parada.
    /// Es un Canvas en espacio de mundo porque los Canvas en espacio de pantalla no se ven en el visor.
    /// Las imágenes se dibujan por código (no hay sprites en el proyecto) y todo se anima sin
    /// destellos ni movimientos bruscos: el paciente puede estar ansioso.
    /// </summary>
    public class FelicitacionVisor : MonoBehaviour
    {
        const float Entrada = 0.45f, Visible = 2.4f, Salida = 0.6f;
        const int Confetis = 60;

        static readonly Color Crema = new Color(0.98f, 0.96f, 0.92f);
        static readonly Color Oro = new Color(1f, 0.80f, 0.33f);
        static readonly Color[] ColoresConfeti =
        {
            new Color(1f, 0.80f, 0.33f), new Color(0.95f, 0.45f, 0.40f), new Color(0.40f, 0.75f, 0.95f),
            new Color(0.55f, 0.85f, 0.55f), new Color(0.98f, 0.96f, 0.92f), new Color(0.80f, 0.55f, 0.95f),
        };

        static Sprite tarjetaSprite, estrellaSprite, haloSprite;

        Canvas lienzo;
        CanvasGroup grupo;
        RectTransform tarjeta, halo;
        readonly RectTransform[] estrellas = new RectTransform[3];
        RectTransform[] confeti;
        Vector2[] velocidad;
        float[] giro;
        AudioSource sonido;
        Coroutine mostrando;

        /// <summary>Crea la felicitación como hija de la cámara del paciente, 1,2 m al frente.</summary>
        public static FelicitacionVisor Crear(Transform cabeza)
        {
            var objeto = new GameObject("FelicitacionVisor", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            objeto.transform.SetParent(cabeza, false);
            objeto.transform.localPosition = new Vector3(0f, -0.06f, 1.2f);
            objeto.transform.localRotation = Quaternion.identity;
            objeto.transform.localScale = Vector3.one * 0.0013f;     // 1 unidad = 1,3 mm: la tarjeta mide unos 80 cm a 1,2 m
            ((RectTransform)objeto.transform).sizeDelta = new Vector2(1400f, 1000f);

            var f = objeto.AddComponent<FelicitacionVisor>();
            f.lienzo = objeto.GetComponent<Canvas>();
            f.lienzo.renderMode = RenderMode.WorldSpace;
            f.lienzo.sortingOrder = short.MaxValue - 1;              // debajo del velo de los fundidos
            f.lienzo.enabled = false;
            f.grupo = objeto.GetComponent<CanvasGroup>();
            f.grupo.alpha = 0f;
            f.grupo.blocksRaycasts = false;
            f.Armar(objeto.transform);

            f.sonido = objeto.AddComponent<AudioSource>();
            f.sonido.playOnAwake = false;
            f.sonido.spatialBlend = 0f;
            f.sonido.volume = 0.8f;
            f.sonido.clip = Resources.Load<AudioClip>("Efectos/Felicitaciones");
            return f;
        }

        void Armar(Transform raiz)
        {
            CrearSprites();
            halo = Imagen(raiz, "Halo", haloSprite, new Color(Oro.r, Oro.g, Oro.b, 0.55f), new Vector2(820f, 520f), Vector2.zero);
            // El confeti va detrás de la tarjeta (se crea antes) para no tapar el texto.
            confeti = new RectTransform[Confetis];
            velocidad = new Vector2[Confetis];
            giro = new float[Confetis];
            for (int i = 0; i < Confetis; i++)
                confeti[i] = Imagen(raiz, "Confeti", null, ColoresConfeti[i % ColoresConfeti.Length], new Vector2(14f, 24f), Vector2.zero);
            tarjeta = Imagen(raiz, "Tarjeta", tarjetaSprite, Color.white, new Vector2(620f, 260f), Vector2.zero);

            Texto(tarjeta, "Titulo", "¡Felicitaciones!", 66, Crema, new Vector2(0f, 22f));
            Texto(tarjeta, "Subtitulo", "Lo lograste", 36, Oro, new Vector2(0f, -58f));

            float[] xs = { -92f, 0f, 92f };
            for (int i = 0; i < estrellas.Length; i++)
                estrellas[i] = Imagen(raiz, "Estrella", estrellaSprite, Oro,
                    Vector2.one * (i == 1 ? 96f : 74f), new Vector2(xs[i], i == 1 ? 182f : 166f));

        }

        public void Mostrar()
        {
            if (mostrando != null) StopCoroutine(mostrando);
            mostrando = StartCoroutine(Secuencia());
        }

        IEnumerator Secuencia()
        {
            lienzo.enabled = true;
            if (sonido.clip != null) sonido.Play();
            LanzarConfeti();

            float total = Entrada + Visible + Salida;
            for (float t = 0f; t < total; t += Time.unscaledDeltaTime)
            {
                float salida = Mathf.Clamp01((t - Entrada - Visible) / Salida);
                grupo.alpha = Mathf.Clamp01(t / (Entrada * 0.6f)) * (1f - salida);

                // La tarjeta crece con un pequeño rebote y luego flota apenas.
                float escala = SalirConRebote(Mathf.Clamp01(t / Entrada)) * (1f + 0.04f * salida);
                tarjeta.localScale = Vector3.one * escala;
                tarjeta.anchoredPosition = new Vector2(0f, 4f * Mathf.Sin(t * 2.2f));
                halo.localScale = Vector3.one * (escala * (0.96f + 0.04f * Mathf.Sin(t * 3f)));

                // Las estrellas aparecen una tras otra y giran despacio.
                for (int i = 0; i < estrellas.Length; i++)
                {
                    float e = SalirConRebote(Mathf.Clamp01((t - 0.18f - 0.12f * i) / 0.4f));
                    estrellas[i].localScale = Vector3.one * e;
                    estrellas[i].localRotation = Quaternion.Euler(0f, 0f, 8f * Mathf.Sin(t * 1.6f + i));
                }

                MoverConfeti(Time.unscaledDeltaTime, t / total);
                yield return null;
            }
            grupo.alpha = 0f;
            lienzo.enabled = false;
            mostrando = null;
        }

        void LanzarConfeti()
        {
            for (int i = 0; i < confeti.Length; i++)
            {
                // Sale de detrás de la tarjeta hacia arriba y a los lados, y cae despacio.
                float angulo = Mathf.Lerp(20f, 160f, Random.value) * Mathf.Deg2Rad;
                float fuerza = Random.Range(900f, 1500f);
                velocidad[i] = new Vector2(Mathf.Cos(angulo), Mathf.Sin(angulo)) * fuerza;
                giro[i] = Random.Range(-240f, 240f);
                confeti[i].anchoredPosition = new Vector2(Random.Range(-260f, 260f), Random.Range(0f, 90f));
                confeti[i].localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            }
        }

        void MoverConfeti(float dt, float avance)
        {
            for (int i = 0; i < confeti.Length; i++)
            {
                velocidad[i] += new Vector2(0f, -900f) * dt;           // gravedad, en unidades del lienzo/s²
                velocidad[i] *= 1f - 1.2f * dt;                        // el aire lo frena
                var pieza = confeti[i];
                pieza.anchoredPosition += velocidad[i] * dt;
                pieza.localRotation *= Quaternion.Euler(0f, 0f, giro[i] * dt);
                // Aleteo: el papel parece dar vueltas al estrecharse y ensancharse.
                pieza.localScale = new Vector3(Mathf.Cos(Time.unscaledTime * 7f + i), 1f, 1f);
                var imagen = pieza.GetComponent<Image>();
                var color = imagen.color;
                color.a = 1f - Mathf.Clamp01((avance - 0.55f) / 0.35f);
                imagen.color = color;
            }
        }

        static float SalirConRebote(float x)
        {
            const float c = 1.70158f;
            x -= 1f;
            return 1f + (c + 1f) * x * x * x + c * x * x;
        }

        static RectTransform Imagen(Transform padre, string nombre, Sprite sprite, Color color, Vector2 tamano, Vector2 posicion)
        {
            var objeto = new GameObject(nombre, typeof(RectTransform), typeof(Image));
            objeto.transform.SetParent(padre, false);
            var imagen = objeto.GetComponent<Image>();
            imagen.sprite = sprite;
            imagen.color = color;
            imagen.raycastTarget = false;
            var rect = (RectTransform)objeto.transform;
            rect.sizeDelta = tamano;
            rect.anchoredPosition = posicion;
            return rect;
        }

        static void Texto(Transform padre, string nombre, string contenido, int tamano, Color color, Vector2 posicion)
        {
            var objeto = new GameObject(nombre, typeof(RectTransform), typeof(Text), typeof(Shadow));
            objeto.transform.SetParent(padre, false);
            var texto = objeto.GetComponent<Text>();
            texto.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            texto.fontSize = tamano;
            texto.fontStyle = FontStyle.Bold;
            texto.text = contenido;
            texto.alignment = TextAnchor.MiddleCenter;
            texto.horizontalOverflow = HorizontalWrapMode.Overflow;
            texto.color = color;
            texto.raycastTarget = false;
            var sombra = objeto.GetComponent<Shadow>();
            sombra.effectColor = new Color(0f, 0f, 0f, 0.35f);
            sombra.effectDistance = new Vector2(0f, -4f);
            var rect = (RectTransform)objeto.transform;
            rect.sizeDelta = new Vector2(600f, 90f);
            rect.anchoredPosition = posicion;
        }

        // Imágenes generadas una sola vez: tarjeta redondeada con degradado y borde dorado, estrella y halo.
        static void CrearSprites()
        {
            if (tarjetaSprite != null) return;
            tarjetaSprite = Dibujar(620, 260, (x, y, w, h) =>
            {
                const float radio = 52f, borde = 4f;
                float d = DistanciaRectanguloRedondeado(x - w / 2f, y - h / 2f, w / 2f - 2f, h / 2f - 2f, radio);
                float dentro = Mathf.Clamp01(0.5f - d);
                float t = y / h;
                var fondo = Color.Lerp(new Color(0.07f, 0.31f, 0.30f), new Color(0.13f, 0.50f, 0.47f), t);
                float linea = Mathf.Clamp01(1f - Mathf.Abs(d + borde * 1.5f) / borde) * 0.9f;
                var color = Color.Lerp(fondo, Oro, linea);
                color.a = dentro * 0.96f;
                return color;
            });
            estrellaSprite = Dibujar(128, 128, (x, y, w, h) =>
            {
                float dx = x - w / 2f, dy = y - h / 2f;
                float r = Mathf.Sqrt(dx * dx + dy * dy) / (w / 2f);
                float a = Mathf.Atan2(dy, dx) - Mathf.PI / 2f;
                // Cinco puntas: el radio del contorno va de 0,45 a 0,95 según el ángulo.
                float puntas = Mathf.Pow(Mathf.Abs(Mathf.Cos(2.5f * a)), 4f);
                float contorno = Mathf.Lerp(0.45f, 0.95f, puntas);
                float alfa = Mathf.Clamp01((contorno - r) * 40f);
                float brillo = Mathf.Lerp(1f, 0.8f, r);
                return new Color(brillo, brillo, brillo, alfa);
            });
            haloSprite = Dibujar(128, 128, (x, y, w, h) =>
            {
                float dx = (x - w / 2f) / (w / 2f), dy = (y - h / 2f) / (h / 2f);
                float r = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                return new Color(1f, 1f, 1f, (1f - r) * (1f - r));
            });
        }

        static float DistanciaRectanguloRedondeado(float x, float y, float mitadAncho, float mitadAlto, float radio)
        {
            float qx = Mathf.Abs(x) - mitadAncho + radio, qy = Mathf.Abs(y) - mitadAlto + radio;
            float fuera = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
            return fuera + Mathf.Min(Mathf.Max(qx, qy), 0f) - radio;
        }

        static Sprite Dibujar(int ancho, int alto, System.Func<float, float, float, float, Color> pixel)
        {
            var textura = new Texture2D(ancho, alto, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var colores = new Color[ancho * alto];
            for (int y = 0; y < alto; y++)
                for (int x = 0; x < ancho; x++)
                    colores[y * ancho + x] = pixel(x + 0.5f, y + 0.5f, ancho, alto);
            textura.SetPixels(colores);
            textura.Apply(false, true);
            return Sprite.Create(textura, new Rect(0, 0, ancho, alto), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
