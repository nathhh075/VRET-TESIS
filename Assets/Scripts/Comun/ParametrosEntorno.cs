using UnityEngine;
using UnityEngine.SceneManagement;

namespace VRET
{
    /// <summary>
    /// Aplica los tres parámetros de exposición de un entorno: altura efectiva, elementos de
    /// contención (barandas) y transparencia de la superficie de apoyo.
    ///
    /// Va en la raíz de cada escena de entorno. El MISMO componente se ejecuta en el visor
    /// (lo que ve el paciente) y en la réplica de la consola (lo que ve el operador); por eso
    /// los dos muestran exactamente el mismo resultado para los mismos valores.
    /// No sabe nada de red ni de cámaras.
    /// </summary>
    [DisallowMultipleComponent]
    public class ParametrosEntorno : MonoBehaviour
    {
        [SerializeField] string nombreVisible = "Entorno";

        [Header("Altura efectiva")]
        [Tooltip("Parte del entorno donde está el paciente (piso, balcón, ruta). Su posición local Y es la altura efectiva.")]
        [SerializeField] Transform elevable;
        [Tooltip("Objetos de 1 m de alto con el pivote en la base (torre, columnas, acantilados). Se estiran hasta la altura efectiva.")]
        [SerializeField] Transform[] soportes = new Transform[0];
        [SerializeField] float alturaMinima = 0f;
        [SerializeField] float alturaMaxima = 40f;
        [Tooltip("Altura al cargar la escena. Si no hay 'elevable', es la altura fija del entorno.")]
        [SerializeField] float alturaInicial = 12f;

        [Header("Elementos de contención")]
        [SerializeField] GameObject[] barandas = new GameObject[0];
        [SerializeField] bool barandasIniciales = true;

        [Header("Superficie de apoyo")]
        [Tooltip("Piso bajo el paciente. Su material debe ser URP/Lit con Surface Type = Transparent.")]
        [SerializeField] Renderer[] superficies = new Renderer[0];
        [SerializeField, Range(0f, 1f)] float transparenciaInicial = 0f;
        [Tooltip("Opacidad que conserva el piso con transparencia al 100 % (vidrio apenas visible).")]
        [SerializeField, Range(0f, 1f)] float opacidadMinima = 0.15f;

        static readonly int IdColorBase = Shader.PropertyToID("_BaseColor");

        MaterialPropertyBlock bloque;
        Color[] coloresBase;
        bool preparado;

        public string NombreVisible => nombreVisible;
        public float AlturaMinima => alturaMinima;
        public float AlturaMaxima => alturaMaxima;
        public bool PermiteAltura => elevable != null;
        public bool PermiteBarandas => barandas != null && barandas.Length > 0;
        public bool PermiteTransparencia => superficies != null && superficies.Length > 0;

        public float Altura { get; private set; }
        public bool Barandas { get; private set; }
        public float Transparencia { get; private set; }

        void Awake() => Preparar();

        void Preparar()
        {
            if (preparado) return;
            preparado = true;

            bloque = new MaterialPropertyBlock();
            coloresBase = new Color[superficies.Length];
            for (int i = 0; i < superficies.Length; i++)
            {
                var material = superficies[i] != null ? superficies[i].sharedMaterial : null;
                coloresBase[i] = material != null && material.HasProperty(IdColorBase) ? material.GetColor(IdColorBase) : Color.white;
            }

            Altura = alturaInicial;
            FijarAltura(alturaInicial);
            FijarBarandas(barandasIniciales);
            FijarTransparencia(transparenciaInicial);
        }

        /// <summary>Aplica los tres parámetros de una vez.</summary>
        public void Aplicar(float altura, bool conBarandas, float transparencia)
        {
            FijarAltura(altura);
            FijarBarandas(conBarandas);
            FijarTransparencia(transparencia);
        }

        /// <summary>Altura del piso del paciente sobre el suelo, en metros. Se aplica al instante.</summary>
        public void FijarAltura(float metros)
        {
            Preparar();
            if (!PermiteAltura) return;

            Altura = Mathf.Clamp(metros, alturaMinima, alturaMaxima);
            Vector3 posicion = elevable.localPosition;
            posicion.y = Altura;
            elevable.localPosition = posicion;

            foreach (var soporte in soportes)
            {
                if (soporte == null) continue;
                Vector3 escala = soporte.localScale;
                escala.y = Mathf.Max(Altura, 0.01f);
                soporte.localScale = escala;
            }
        }

        public void FijarBarandas(bool activas)
        {
            Preparar();
            Barandas = activas && PermiteBarandas;
            foreach (var baranda in barandas)
                if (baranda != null) baranda.SetActive(activas);
        }

        /// <summary>0 = piso opaco, 1 = piso casi invisible (vidrio).</summary>
        public void FijarTransparencia(float valor)
        {
            Preparar();
            Transparencia = PermiteTransparencia ? Mathf.Clamp01(valor) : 0f;
            float opacidad = Mathf.Lerp(1f, opacidadMinima, Transparencia);

            for (int i = 0; i < superficies.Length; i++)
            {
                var superficie = superficies[i];
                if (superficie == null) continue;
                Color color = coloresBase[i];
                color.a *= opacidad;
                superficie.GetPropertyBlock(bloque);
                bloque.SetColor(IdColorBase, color);
                superficie.SetPropertyBlock(bloque);
            }
        }

        /// <summary>Busca el componente en una escena cargada.</summary>
        public static ParametrosEntorno EnEscena(Scene escena) => CargadorEntornos.Buscar<ParametrosEntorno>(escena);
    }
}
