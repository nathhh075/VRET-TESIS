using UnityEngine;

namespace VRET
{
    /// <summary>
    /// Hace derivar las nubes: gira el grupo alrededor del eje vertical de su origen (el centro del
    /// entorno) y lo sube y baja un poco. Las nubes están a 150-350 m, así que 0,4 °/s son unos
    /// 1-2,5 m/s de deriva lineal. Un Update sin asignaciones y sin física; por eso las nubes no
    /// pueden ser estáticas (un objeto con Batching Static no se mueve).
    /// </summary>
    public class NubesEnMovimiento : MonoBehaviour
    {
        [Tooltip("Giro alrededor del eje vertical, en grados por segundo.")]
        [SerializeField] float gradosPorSegundo = 0.4f;
        [Tooltip("Amplitud de la oscilación vertical, en metros (0 la desactiva).")]
        [SerializeField] float amplitudVertical = 2f;
        [Tooltip("Segundos que tarda una oscilación vertical completa.")]
        [SerializeField] float periodoVertical = 60f;

        float alturaBase;

        void Awake() => alturaBase = transform.localPosition.y;

        void Update()
        {
            transform.Rotate(0f, gradosPorSegundo * Time.deltaTime, 0f, Space.Self);
            if (amplitudVertical <= 0f || periodoVertical <= 0f) return;
            var p = transform.localPosition;
            p.y = alturaBase + amplitudVertical * Mathf.Sin(Time.time * 2f * Mathf.PI / periodoVertical);
            transform.localPosition = p;
        }
    }
}
