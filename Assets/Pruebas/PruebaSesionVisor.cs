using System;
using System.Collections;
using System.Net.Sockets;
using System.Threading;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using VRET;

/// <summary>
/// Prueba de extremo a extremo del visor: hace de consola por TCP contra la escena Visor_Inicio.
/// Se ejecuta en Window → General → Test Runner → PlayMode (no necesita el visor puesto).
/// </summary>
public class PruebaSesionVisor
{
    ConexionTcp consola;
    EstadoVisor estado;

    void Enviar(Comando comando) => consola.Enviar(JsonUtility.ToJson(comando));

    /// <summary>Atiende la conexión hasta que se cumpla la condición; falla si pasan los segundos.</summary>
    IEnumerator Hasta(Func<bool> listo, float segundos, string que, bool conPings = true)
    {
        float limite = Time.realtimeSinceStartup + segundos;
        while (Time.realtimeSinceStartup < limite)
        {
            if (conPings) Enviar(new Comando(Accion.Ping));
            while (consola.Recibir(out string linea))
                if (Protocolo.TipoDe(linea) == Protocolo.TipoEstado) estado = JsonUtility.FromJson<EstadoVisor>(linea);
            if (listo()) yield break;
            yield return null;
        }
        Assert.Fail("No ocurrió a tiempo: " + que + ". Último estado: " + (estado != null ? JsonUtility.ToJson(estado) : "ninguno"));
    }

    static IEnumerator Esperar(Func<bool> listo, float segundos, string que)
    {
        float limite = Time.realtimeSinceStartup + segundos;
        while (!listo())
        {
            if (Time.realtimeSinceStartup > limite) Assert.Fail("No ocurrió a tiempo: " + que);
            yield return null;
        }
    }

    [UnityTest]
    public IEnumerator La_cabina_sube_a_la_altura_pedida_y_el_visor_frena_si_calla_la_consola()
    {
#if UNITY_EDITOR
        yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
            "Assets/Escenas/Visor_Inicio.unity", new LoadSceneParameters(LoadSceneMode.Single));
#endif
        var cargador = UnityEngine.Object.FindAnyObjectByType<CargadorEntornos>();
        var recorrido = UnityEngine.Object.FindAnyObjectByType<RecorridoPaciente>();
        Assert.NotNull(cargador, "La escena del visor no tiene CargadorEntornos");
        Assert.NotNull(recorrido, "La escena del visor no tiene RecorridoPaciente");

        var cliente = new TcpClient();
        cliente.Connect("127.0.0.1", Protocolo.PuertoTcp);
        consola = new ConexionTcp(cliente);
        try
        {
            yield return Hasta(() => estado != null && estado.entorno == CatalogoEntornos.ZonaCalma && !estado.cargando, 30f, "arrancar en la zona de calma");

            Enviar(new Comando(Accion.CargarEntorno) { texto = CatalogoEntornos.RuedaFortuna });
            Enviar(new Comando(Accion.Altura) { valor = 15f });
            Enviar(new Comando(Accion.Velocidad) { valor = 3f });
            yield return Hasta(() => estado.entorno == CatalogoEntornos.RuedaFortuna && !estado.cargando &&
                                     estado.movimiento == EstadoMovimiento.Detenido && Mathf.Abs(estado.altura - 15f) < 0.1f,
                60f, "la cabina se detiene a 15 m");
            Assert.AreEqual(15f, recorrido.transform.position.y, 0.1f, "El paciente no quedó a 15 m del suelo");
            var sonido = cargador.GetComponent<AudioSource>().clip;
            Assert.AreEqual(CatalogoEntornos.RuedaFortuna, sonido != null ? sonido.name : null, "No se cargó el ambiente de la rueda");

            Enviar(new Comando(Accion.Avanzar));
            float hasta = Time.realtimeSinceStartup + 3f;
            yield return Hasta(() => Time.realtimeSinceStartup > hasta, 5f, "avanzar 3 s");
            Assert.AreEqual(EstadoMovimiento.Avanzando, estado.movimiento);

            // La consola calla: en menos de 2 s el paciente debe estar quieto, con el destino guardado.
            hasta = Time.realtimeSinceStartup + 2f;
            yield return Hasta(() => Time.realtimeSinceStartup > hasta, 4f, "2 s de silencio", conPings: false);
            Vector3 quieto = recorrido.transform.position;
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(0f, Vector3.Distance(quieto, recorrido.transform.position), 0.001f, "El paciente sigue moviéndose sin consola");
            Assert.IsFalse(recorrido.Avanzando);
            Assert.IsTrue(recorrido.TieneDestinoPendiente, "Debe poder reanudarse al volver la consola");

            Enviar(new Comando(Accion.CargarEntorno) { texto = "NoExiste" });
            hasta = Time.realtimeSinceStartup + 1.5f;
            yield return Hasta(() => Time.realtimeSinceStartup > hasta, 3f, "ignorar un entorno desconocido");
            Assert.AreEqual(CatalogoEntornos.RuedaFortuna, cargador.EscenaActual);
            Assert.IsFalse(estado.cargando, "Un entorno desconocido no debe iniciar una transición");
        }
        finally
        {
            consola.Cerrar();
        }

        // Con la consola real: un congelamiento de 1,5 s del programa no es una consola perdida,
        // porque los pings siguen saliendo y el visor los encuentra en la cola al despertar.
        var real = new GameObject("ConsolaDePrueba").AddComponent<ClienteConsola>();
        // Un objeto nuevo nace en la escena activa, que es el entorno: se iría con él al cambiar de entorno.
        UnityEngine.Object.DontDestroyOnLoad(real.gameObject);
        try
        {
            real.Conectar("127.0.0.1");
            yield return Esperar(() => real.Conectado && real.UltimoEstado != null, 10f, "conectar la consola real");
            real.Enviar(new Comando(Accion.Avanzar));
            yield return new WaitForSeconds(1f);
            Assert.IsTrue(recorrido.Avanzando);
            Thread.Sleep(1500);
            yield return null;
            yield return null;
            Assert.IsTrue(recorrido.Avanzando, "Un congelamiento breve frenó al paciente");

            real.Enviar(new Comando(Accion.Emergencia));
            yield return Esperar(() => real.UltimoEstado != null && real.UltimoEstado.emergencia &&
                                       real.UltimoEstado.entorno == CatalogoEntornos.ZonaCalma && !real.UltimoEstado.cargando,
                20f, "emergencia a la zona de calma");

            // Refuerzo: a pedido del terapeuta y, una vez por entorno, al llegar a la última parada.
            int antes = real.UltimoEstado.felicitaciones;
            real.Enviar(new Comando(Accion.Felicitar));
            yield return Esperar(() => real.UltimoEstado.felicitaciones == antes + 1 && !real.UltimoEstado.felicitacionAutomatica,
                5f, "felicitación pedida por el terapeuta");
            real.Enviar(new Comando(Accion.CargarEntorno) { texto = CatalogoEntornos.Edificio });
            yield return Esperar(() => real.UltimoEstado.entorno == CatalogoEntornos.Edificio && !real.UltimoEstado.cargando, 30f, "cargar el edificio");
            real.Enviar(new Comando(Accion.Velocidad) { valor = 3f });
            real.Enviar(new Comando(Accion.IrAParada) { indice = 2 });
            yield return Esperar(() => real.UltimoEstado.ultimaParada == 2 && real.UltimoEstado.felicitaciones == antes + 2 &&
                                       real.UltimoEstado.felicitacionAutomatica, 30f, "felicitación automática en la última parada");
        }
        finally
        {
            UnityEngine.Object.Destroy(real.gameObject);
        }
    }
}
