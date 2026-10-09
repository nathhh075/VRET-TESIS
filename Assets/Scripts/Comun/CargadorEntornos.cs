using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace VRET
{
    /// <summary>
    /// Carga las escenas de entorno de forma aditiva sobre la escena de inicio (Visor_Inicio o
    /// Consola_Inicio) y descarga la anterior. Solo hay un entorno cargado a la vez.
    /// Si llegan varios pedidos mientras carga, se atiende solo el último.
    /// </summary>
    public class CargadorEntornos : MonoBehaviour
    {
        string pedido;

        /// <summary>Nombre de la escena de entorno cargada ("" si no hay ninguna).</summary>
        public string EscenaActual { get; private set; } = "";
        public bool Cargando { get; private set; }
        public ParametrosEntorno Parametros { get; private set; }
        public RutaEntorno Ruta { get; private set; }

        /// <summary>Se dispara cuando termina un cambio de entorno, con el nombre de la escena nueva.</summary>
        public event Action<string> alCambiarEntorno;

        public void Cargar(string escena)
        {
            pedido = escena ?? "";
            if (!Cargando) StartCoroutine(Procesar());
        }

        IEnumerator Procesar()
        {
            Cargando = true;
            while (pedido != null)
            {
                string objetivo = pedido;
                pedido = null;
                if (objetivo == EscenaActual) continue;

                if (!string.IsNullOrEmpty(EscenaActual))
                {
                    Scene anterior = SceneManager.GetSceneByName(EscenaActual);
                    EscenaActual = "";
                    Parametros = null;
                    Ruta = null;
                    if (anterior.isLoaded) yield return SceneManager.UnloadSceneAsync(anterior);
                }

                if (!string.IsNullOrEmpty(objetivo))
                {
                    AsyncOperation carga = IniciarCarga(objetivo);
                    if (carga == null)
                    {
                        Debug.LogError("[VRET] No se encontró la escena de entorno '" + objetivo +
                                       "'. Revise que exista en " + CatalogoEntornos.Carpeta + " y que esté en la lista de escenas del build.");
                    }
                    else
                    {
                        yield return carga;
                        Scene escena = SceneManager.GetSceneByName(objetivo);
                        if (escena.IsValid() && escena.isLoaded)
                        {
                            // La escena activa define el cielo y la luz ambiental: deben ser las del entorno.
                            SceneManager.SetActiveScene(escena);
                            EscenaActual = objetivo;
                            Parametros = Buscar<ParametrosEntorno>(escena);
                            Ruta = Buscar<RutaEntorno>(escena);
                        }
                    }
                }

                alCambiarEntorno?.Invoke(EscenaActual);
            }
            Cargando = false;
        }

        static AsyncOperation IniciarCarga(string escena)
        {
#if UNITY_EDITOR
            // En el editor se puede probar sin agregar los entornos a la lista de escenas del build.
            string ruta = CatalogoEntornos.Ruta(escena);
            if (SceneUtility.GetBuildIndexByScenePath(ruta) < 0)
                return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                    ruta, new LoadSceneParameters(LoadSceneMode.Additive));
#endif
            if (!Application.CanStreamedLevelBeLoaded(escena)) return null;
            return SceneManager.LoadSceneAsync(escena, LoadSceneMode.Additive);
        }

        /// <summary>Busca un componente en los objetos de una escena cargada.</summary>
        public static T Buscar<T>(Scene escena) where T : Component
        {
            if (!escena.IsValid() || !escena.isLoaded) return null;
            foreach (var raiz in escena.GetRootGameObjects())
            {
                var componente = raiz.GetComponentInChildren<T>(true);
                if (componente != null) return componente;
            }
            return null;
        }
    }
}
