using UnityEngine;

namespace VRET
{
    /// <summary>
    /// Vista espejo del paciente. La consola carga el mismo entorno que el visor y coloca esta
    /// cámara en la pose de la cabeza del paciente que llega por telemetría. No se transmite
    /// video: solo pose y parámetros, y la consola dibuja la escena por su cuenta.
    /// Renderiza a una RenderTexture que la interfaz muestra en el panel "Vista del paciente".
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CamaraReplica : MonoBehaviour
    {
        [SerializeField] Vector2Int resolucion = new Vector2Int(1280, 720);
        [Tooltip("Qué tan rápido alcanza la pose recibida. Más alto = más fiel pero con más saltos.")]
        [SerializeField, Range(1f, 40f)] float suavizado = 18f;

        Camera camara;
        Vector3 posicionObjetivo;
        Quaternion rotacionObjetivo = Quaternion.identity;
        bool tienePose;

        public RenderTexture Textura { get; private set; }

        void Awake()
        {
            camara = GetComponent<Camera>();
            Textura = new RenderTexture(resolucion.x, resolucion.y, 24) { name = "VistaEspejo", antiAliasing = 2 };
            Textura.Create();
            camara.targetTexture = Textura;
            camara.enabled = false;
        }

        void OnDestroy()
        {
            if (Textura == null) return;
            Textura.Release();
            Destroy(Textura);
        }

        public void FijarPose(Vector3 posicion, Quaternion rotacion)
        {
            // Un cuaternión vacío (0,0,0,0) significa que todavía no llegó una pose válida.
            if (rotacion.x * rotacion.x + rotacion.y * rotacion.y + rotacion.z * rotacion.z + rotacion.w * rotacion.w < 0.5f) return;
            posicionObjetivo = posicion;
            rotacionObjetivo = rotacion;
            if (!tienePose)
            {
                transform.SetPositionAndRotation(posicion, rotacion);
                tienePose = true;
            }
        }

        /// <summary>Enciende o apaga la cámara. Apagada no consume GPU.</summary>
        public void Activar(bool activa)
        {
            camara.enabled = activa && tienePose;
            if (!activa) tienePose = false;
        }

        void LateUpdate()
        {
            if (!tienePose) return;
            float k = 1f - Mathf.Exp(-suavizado * Time.unscaledDeltaTime);
            transform.SetPositionAndRotation(
                Vector3.Lerp(transform.position, posicionObjetivo, k),
                Quaternion.Slerp(transform.rotation, rotacionObjetivo, k));
        }
    }
}
