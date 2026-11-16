using System;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;

namespace VRET
{
    /// <summary>Cómo gira el paciente mientras recorre la ruta.</summary>
    public enum ModoRotacion
    {
        /// <summary>No rota nunca; el paciente gira la cabeza (edificio, acantilado).</summary>
        SinGiro,
        /// <summary>Sigue la dirección del recorrido solo en el plano horizontal, con velocidad angular limitada.</summary>
        GiroHorizontal,
        /// <summary>Sigue tangente y pendiente de la vía sin retardo (montaña rusa).</summary>
        GiroCompleto
    }

    /// <summary>
    /// Datos del recorrido de un entorno: la spline por la que se mueve el paciente, las
    /// paradas con nombre (p. ej. "Puerta del balcón") y, opcionalmente, un vehículo
    /// (carro, polea) que acompaña al paciente.
    ///
    /// En el visor, RecorridoPaciente toma de aquí la trayectoria. En la consola se usa para
    /// listar las paradas y para ubicar el vehículo con la distancia que informa el visor.
    /// </summary>
    public class RutaEntorno : MonoBehaviour
    {
        [Serializable]
        public struct Parada
        {
            public string nombre;
            [Tooltip("Metros desde el inicio de la spline.")]
            public float metros;
        }

        [SerializeField] SplineContainer trayectoria;
        [SerializeField] Parada[] paradas = new Parada[0];
        [SerializeField] ModoRotacion modoRotacion = ModoRotacion.SinGiro;
        [Tooltip("Velocidad de crucero al cargar el entorno, en m/s.")]
        [SerializeField, Range(0.1f, 10f)] float velocidadSugerida = 1f;
        [Tooltip("Opcional: objeto que viaja con el paciente (góndola de la rueda, polea de la tirolesa).")]
        [SerializeField] Transform vehiculo;
        [Tooltip("Si es verdadero, el vehículo solo cambia de posición y conserva su orientación (la góndola de la rueda cuelga derecha).")]
        [SerializeField] bool vehiculoNivelado;

        float largo = -1f;   // la longitud no cambia al subir o bajar el entorno: se calcula una vez

        public SplineContainer Trayectoria => trayectoria;
        public ModoRotacion Modo => modoRotacion;
        public float VelocidadSugerida => velocidadSugerida;
        public int CantidadParadas => paradas != null ? paradas.Length : 0;

        public string NombreParada(int indice) =>
            indice >= 0 && indice < CantidadParadas && !string.IsNullOrEmpty(paradas[indice].nombre)
                ? paradas[indice].nombre
                : "Punto " + (indice + 1);

        public float[] ParadasMetros()
        {
            var metros = new float[CantidadParadas];
            for (int i = 0; i < metros.Length; i++) metros[i] = paradas[i].metros;
            return metros;
        }

        /// <summary>Coloca el vehículo (si hay) a la distancia indicada sobre la ruta, con el horizonte nivelado.</summary>
        public void UbicarVehiculo(float distanciaMetros)
        {
            if (vehiculo == null || trayectoria == null) return;
            if (largo < 0f) largo = trayectoria.CalculateLength();
            if (largo <= 0f) return;

            float t = trayectoria.Spline.Closed ? Mathf.Repeat(distanciaMetros, largo) / largo : Mathf.Clamp01(distanciaMetros / largo);
            if (!trayectoria.Evaluate(t, out float3 posicion, out float3 tangente, out float3 _)) return;

            Vector3 frente = (Vector3)tangente;
            vehiculo.position = (Vector3)posicion;
            if (!vehiculoNivelado && frente.sqrMagnitude > 1e-6f && Mathf.Abs(Vector3.Dot(frente.normalized, Vector3.up)) < 0.99f)
                vehiculo.rotation = Quaternion.LookRotation(frente.normalized, Vector3.up);
        }

        void OnDrawGizmosSelected()
        {
            if (trayectoria == null || paradas == null) return;
            float largoActual = trayectoria.CalculateLength();
            if (largoActual <= 0f) return;
            Gizmos.color = Color.cyan;
            foreach (var parada in paradas)
                Gizmos.DrawWireSphere((Vector3)trayectoria.EvaluatePosition(Mathf.Clamp01(parada.metros / largoActual)), 0.3f);
        }
    }
}
