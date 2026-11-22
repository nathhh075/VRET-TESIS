using System;
using System.Collections.Generic;
using UnityEngine;

namespace VRET
{
    /// <summary>
    /// Suaviza en la consola lo que informa el visor, que llega 20 veces por segundo y a veces en ráfagas.
    /// Muestra el estado con un retraso fijo y lo interpola entre las dos muestras que lo rodean, con el
    /// reloj del visor: así la cabeza, la altura y el vehículo avanzan juntos y sin saltos en la vista réplica.
    /// </summary>
    public class InterpoladorEstado
    {
        public struct Muestra
        {
            public double tiempo;        // reloj del visor, en segundos
            public Vector3 cabeza;
            public Quaternion rotacion;
            public float altura;
            public float distancia;
            // Avatar: manos (si el visor las informa) y piso bajo los pies.
            public Vector3 manoIzquierda, manoDerecha;
            public Quaternion giroIzquierda, giroDerecha;
            public bool izquierdaVisible, derechaVisible;
            public float suelo;
        }

        /// <summary>Dos períodos de telemetría: casi siempre hay una muestra posterior con la que interpolar.</summary>
        public const double Retraso = 0.1;

        readonly List<Muestra> muestras = new List<Muestra>();
        double desfase = double.MaxValue;   // reloj local menos reloj del visor: el menor visto (latencia mínima)

        public int Cantidad => muestras.Count;

        public void Limpiar()
        {
            muestras.Clear();
            desfase = double.MaxValue;
        }

        /// <summary>'llegada' es el reloj local cuando llegó el mensaje.</summary>
        public void Agregar(double llegada, Muestra m)
        {
            var q = m.rotacion;
            if (q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w < 0.5f) return;   // pose todavía no válida
            if (muestras.Count > 0)
            {
                double ultima = muestras[muestras.Count - 1].tiempo;
                if (m.tiempo < ultima - 1.0) Limpiar();   // el visor se reinició: su reloj volvió a cero
                else if (m.tiempo <= ultima) return;      // repetida o fuera de orden
            }
            desfase = Math.Min(desfase, llegada - m.tiempo);
            muestras.Add(m);
            while (muestras.Count > 2 && muestras[1].tiempo < m.tiempo - 1.0) muestras.RemoveAt(0);
        }

        /// <summary>
        /// Estado a mostrar en el instante local 'ahora'. 'largoCerrada' es el largo de la ruta si es
        /// cerrada (la distancia da la vuelta, como en la rueda), o 0.
        /// </summary>
        public bool Evaluar(double ahora, float largoCerrada, out Muestra r)
        {
            r = default;
            if (muestras.Count == 0) return false;
            double t = ahora - desfase - Retraso;
            int i = muestras.Count - 1;
            if (t >= muestras[i].tiempo) { r = muestras[i]; return true; }   // sin datos nuevos: se mantiene, no se extrapola
            while (i > 0 && muestras[i - 1].tiempo > t) i--;
            if (i == 0) { r = muestras[0]; return true; }

            var a = muestras[i - 1];
            var b = muestras[i];
            float k = (float)((t - a.tiempo) / (b.tiempo - a.tiempo));
            float delta = b.distancia - a.distancia;
            if (largoCerrada > 0f) delta = Mathf.Repeat(delta + largoCerrada / 2f, largoCerrada) - largoCerrada / 2f;

            r.tiempo = t;
            r.cabeza = Vector3.Lerp(a.cabeza, b.cabeza, k);
            r.rotacion = Quaternion.Slerp(a.rotacion, b.rotacion, k);
            r.altura = Mathf.Lerp(a.altura, b.altura, k);
            r.distancia = a.distancia + delta * k;
            if (largoCerrada > 0f) r.distancia = Mathf.Repeat(r.distancia, largoCerrada);
            r.suelo = Mathf.Lerp(a.suelo, b.suelo, k);
            r.izquierdaVisible = a.izquierdaVisible && b.izquierdaVisible;
            r.derechaVisible = a.derechaVisible && b.derechaVisible;
            if (r.izquierdaVisible) { r.manoIzquierda = Vector3.Lerp(a.manoIzquierda, b.manoIzquierda, k); r.giroIzquierda = Quaternion.Slerp(a.giroIzquierda, b.giroIzquierda, k); }
            if (r.derechaVisible) { r.manoDerecha = Vector3.Lerp(a.manoDerecha, b.manoDerecha, k); r.giroDerecha = Quaternion.Slerp(a.giroDerecha, b.giroDerecha, k); }
            return true;
        }
    }
}
