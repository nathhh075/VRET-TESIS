using System;
using UnityEngine;
using UnityEngine.Splines;

namespace VRET
{
    /// <summary>
    /// Datos del recorrido de un entorno: la spline por la que se mueve el paciente, las
    /// paradas con nombre (p. ej. "Puerta del balcón") y, opcionalmente, un vehículo
    /// (cabina, polea) que acompaña al paciente.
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
        [Tooltip("Velocidad de crucero al cargar el entorno, en m/s.")]
        [SerializeField, Range(0.1f, 10f)] float velocidadSugerida = 1f;
        [Tooltip("Opcional: objeto que viaja con el paciente (cabina de la rueda, polea de la tirolesa). Solo cambia de posición.")]
        [SerializeField] Transform vehiculo;
        [Tooltip("La altura del entorno se alcanza recorriendo la ruta (la cabina de la rueda sube), no elevando el piso.")]
        [SerializeField] bool alturaPorRecorrido;
        [Tooltip("Opcional: parte que gira sobre el eje Z, alrededor del origen de la trayectoria, siguiendo al vehículo (la rueda).")]
        [SerializeField] Transform rotor;
        [Tooltip("Hijos del rotor que no giran con él (las demás cabinas cuelgan derechas).")]
        [SerializeField] Transform[] colgantes = new Transform[0];

        float largo = -1f;   // la longitud no cambia al subir o bajar el entorno: se calcula una vez

        public SplineContainer Trayectoria => trayectoria;
        public float VelocidadSugerida => velocidadSugerida;
        public bool AlturaPorRecorrido => alturaPorRecorrido;
        /// <summary>La ruta da la vuelta (la rueda): su distancia vuelve a cero al completar el giro.</summary>
        public bool Cerrada => trayectoria != null && trayectoria.Spline.Closed;
        /// <summary>Lo que lleva al paciente (cabina, polea), o null si el paciente camina (edificio).</summary>
        public Transform Vehiculo => vehiculo;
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

        float Largo
        {
            get
            {
                if (largo < 0f && trayectoria != null) largo = trayectoria.CalculateLength();
                return largo;
            }
        }

        Vector3 Posicion(float distanciaMetros)
        {
            float t = trayectoria.Spline.Closed ? Mathf.Repeat(distanciaMetros, Largo) / Largo : Mathf.Clamp01(distanciaMetros / Largo);
            return trayectoria.EvaluatePosition(t);
        }

        /// <summary>Altura del paciente sobre el suelo del entorno a esa distancia de la ruta.</summary>
        public float AlturaEn(float distanciaMetros) =>
            trayectoria != null && Largo > 0f ? Posicion(distanciaMetros).y - transform.position.y : 0f;

        /// <summary>
        /// Distancia de la ruta donde el paciente queda a esa altura. La ruta debe subir sin
        /// bajar hasta su final (o hasta media vuelta si es cerrada, y entonces se responde
        /// con el punto del lado en que ya está el paciente).
        /// </summary>
        public float DistanciaParaAltura(float altura, float distanciaActual)
        {
            if (trayectoria == null || Largo <= 0f) return 0f;
            bool cerrada = trayectoria.Spline.Closed;
            float cima = cerrada ? Largo / 2f : Largo;
            float bajo = 0f, alto = cima;
            for (int i = 0; i < 20; i++)
            {
                float medio = (bajo + alto) / 2f;
                if (AlturaEn(medio) < altura) bajo = medio;
                else alto = medio;
            }
            return cerrada && Mathf.Repeat(distanciaActual, Largo) > cima ? Largo - bajo : bajo;
        }

        /// <summary>Coloca el vehículo (si hay) a la distancia indicada sobre la ruta y gira el rotor con él.</summary>
        public void UbicarVehiculo(float distanciaMetros)
        {
            if (vehiculo == null || trayectoria == null || Largo <= 0f) return;
            vehiculo.position = Posicion(distanciaMetros);
            if (rotor == null) return;

            // El ángulo sale de la posición del vehículo, no de la distancia: así el aro nunca se separa de la cabina.
            Vector3 local = trayectoria.transform.InverseTransformPoint(vehiculo.position);
            rotor.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(local.x, -local.y) * Mathf.Rad2Deg);
            foreach (var colgante in colgantes)
                if (colgante != null) colgante.rotation = rotor.parent.rotation;
        }

        void OnDrawGizmosSelected()
        {
            if (trayectoria == null || paradas == null || Largo <= 0f) return;
            Gizmos.color = Color.cyan;
            foreach (var parada in paradas) Gizmos.DrawWireSphere(Posicion(parada.metros), 0.3f);
        }
    }
}
