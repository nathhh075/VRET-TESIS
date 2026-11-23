using System;
using System.Collections;
using System.Globalization;
using UnityEngine;

namespace VRET
{
    /// <summary>
    /// Ejecuta en el visor las órdenes de la consola y le devuelve la telemetría.
    ///
    ///   • Entornos: los carga con un fundido a negro y deja al paciente al inicio de la ruta.
    ///   • Parámetros: guarda el valor pedido y lo aplica con ParametrosEntorno (el mismo
    ///     componente que usa la réplica de la consola). La altura cambia de forma gradual,
    ///     sin saltos, para no provocar mareo.
    ///   • Recorrido: reenvía las órdenes a RecorridoPaciente.
    ///   • Emergencia: detiene al paciente y lo lleva a la zona de calma.
    ///   • Sin consola: frena al paciente, porque nadie podría detenerlo.
    ///   • Sonido: un bucle de ambiente por entorno, que solo suena en el visor.
    ///   • Refuerzo: felicita al paciente cuando lo pide el terapeuta o al llegar a la última parada.
    /// </summary>
    [RequireComponent(typeof(ServidorVisor), typeof(CargadorEntornos))]
    public class SesionVisor : MonoBehaviour
    {
        [SerializeField] RecorridoPaciente recorrido;
        [Tooltip("CenterEyeAnchor del Camera Rig. Si se deja vacío se usa la cámara principal.")]
        [SerializeField] Transform cabeza;
        [Tooltip("Entorno con el que arranca la aplicación, antes de que el operador elija un peldaño.")]
        [SerializeField] string entornoInicial = CatalogoEntornos.ZonaCalma;

        [Header("Comodidad")]
        [Tooltip("Velocidad máxima de cambio de altura, en m/s.")]
        [SerializeField, Range(0.2f, 5f)] float velocidadCambioAltura = 1.5f;
        [SerializeField, Range(0.1f, 2f)] float duracionFundido = 0.5f;
        [SerializeField, Range(0.05f, 1f)] float duracionFundidoEmergencia = 0.2f;
        [SerializeField, Range(0f, 1f)] float volumenAmbiente = 0.6f;

        // Con el segundo que tarda en notarse el silencio de la consola, el paciente queda detenido en menos de 2 s.
        const float SegundosFrenadoSinConsola = 0.8f;

        ServidorVisor servidor;
        CargadorEntornos cargador;
        VeloVisor velo;
        FelicitacionVisor felicitacion;
        AvatarPaciente avatar;
        Transform manoIzquierda, manoDerecha;   // LeftHandAnchor / RightHandAnchor del Camera Rig
        AudioSource ambiente;
        Coroutine transicion;
        bool enTransicion;
        bool emergencia;
        bool habiaConsola;
        // Prueba de desconexión (sección 3.4.2): tras perder la consola, se anota cuándo queda detenido el paciente.
        bool esperandoDetencion;
        float ultimaSenalAlPerder;
        int felicitaciones;
        bool felicitacionAutomatica, felicitadoEnEntorno;
        int paradaVista = -1;
        float proximoEstado;
        float duracionFotograma = 1f / 72f;
        readonly EstadoVisor estado = new EstadoVisor();

        // Valores pedidos por el operador. null = usar el valor inicial del entorno.
        float? alturaPedida;
        bool? barandasPedidas;
        float? transparenciaPedida;

        void Awake()
        {
            servidor = GetComponent<ServidorVisor>();
            cargador = GetComponent<CargadorEntornos>();
            if (recorrido == null) recorrido = FindAnyObjectByType<RecorridoPaciente>();
            if (cabeza == null && Camera.main != null) cabeza = Camera.main.transform;
            if (cabeza != null)
            {
                velo = VeloVisor.Crear(cabeza);
                felicitacion = FelicitacionVisor.Crear(cabeza);
            }
            avatar = AvatarPaciente.Crear("Avatar del paciente");
            manoIzquierda = BuscarAncla("LeftHandAnchor");
            manoDerecha = BuscarAncla("RightHandAnchor");
            ambiente = gameObject.AddComponent<AudioSource>();
            ambiente.loop = true;
            ambiente.volume = 0f;

            servidor.alRecibirComando += Ejecutar;
            cargador.alCambiarEntorno += AlCambiarEntorno;
        }

        void Start()
        {
            ActivarFoveacion();
            if (!string.IsNullOrEmpty(entornoInicial)) CambiarEntorno(entornoInicial, duracionFundido);
        }

        // Renderizado foveado fijo (Quest 2 no sigue la mirada): la periferia de cada ojo se dibuja con menos
        // resolución, donde casi no se nota. Requiere la función "Foveated Rendering" de OpenXR (activa para Android).
        // En el editor y en Windows no hay subsistema que lo soporte y no hace nada.
        const float NivelFoveacion = 0.5f;
        static void ActivarFoveacion()
        {
            var pantallas = new System.Collections.Generic.List<UnityEngine.XR.XRDisplaySubsystem>();
            SubsystemManager.GetSubsystems(pantallas);
            foreach (var pantalla in pantallas)
            {
                pantalla.foveatedRenderingFlags = UnityEngine.XR.XRDisplaySubsystem.FoveatedRenderingFlags.None;
                pantalla.foveatedRenderingLevel = NivelFoveacion;
            }
        }

        void OnDestroy()
        {
            if (servidor != null) servidor.alRecibirComando -= Ejecutar;
            if (cargador != null) cargador.alCambiarEntorno -= AlCambiarEntorno;
        }

        void Ejecutar(Comando comando)
        {
            switch (comando.accion)
            {
                case Accion.CargarEntorno:
                    // Un nombre desconocido dejaría al paciente en el vacío.
                    if (Array.IndexOf(CatalogoEntornos.Todos, comando.texto) < 0) break;
                    emergencia = false;
                    CambiarEntorno(comando.texto, duracionFundido);
                    break;
                case Accion.Altura: alturaPedida = comando.valor; break;
                case Accion.Barandas: barandasPedidas = comando.activo; break;
                case Accion.Transparencia: transparenciaPedida = comando.valor; break;
                case Accion.Emergencia: ActivarEmergencia(); break;
                case Accion.Felicitar: Felicitar(automatica: false); break;
                default: EjecutarRecorrido(comando); break;
            }
        }

        void EjecutarRecorrido(Comando comando)
        {
            if (recorrido == null) return;
            if (comando.accion == Accion.Velocidad) { recorrido.FijarVelocidadCrucero(comando.valor); return; }
            if (comando.accion == Accion.Calibrar) { recorrido.Calibrar(); return; }
            if (enTransicion) return;   // la ruta todavía es la del entorno anterior

            switch (comando.accion)
            {
                case Accion.Avanzar: recorrido.Avanzar(); break;
                case Accion.Pausar: recorrido.Pausar(); break;
                case Accion.Reanudar: recorrido.Reanudar(); break;
                case Accion.IrAParada: recorrido.IrAParada(comando.indice); break;
                case Accion.Regresar: recorrido.RegresarAlInicio(); break;
            }
        }

        void Felicitar(bool automatica)
        {
            felicitaciones++;
            felicitacionAutomatica = automatica;
            if (felicitacion != null) felicitacion.Mostrar();
        }

        void ActivarEmergencia()
        {
            if (recorrido != null) recorrido.DetenerEmergencia();
            emergencia = true;
            CambiarEntorno(CatalogoEntornos.ZonaCalma, duracionFundidoEmergencia);
        }

        void CambiarEntorno(string escena, float fundido)
        {
            // Cada entorno arranca con sus propios valores hasta que el operador pida otros.
            alturaPedida = null;
            barandasPedidas = null;
            transparenciaPedida = null;
            if (transicion != null) StopCoroutine(transicion);
            transicion = StartCoroutine(Transicion(escena, fundido));
        }

        IEnumerator Transicion(string escena, float fundido)
        {
            enTransicion = true;
            if (velo != null) yield return velo.Fundir(1f, fundido);
            if (recorrido != null) recorrido.DetenerEmergencia();

            bool mismaEscena = escena == cargador.EscenaActual;
            cargador.Cargar(escena);
            yield return null;
            while (cargador.Cargando) yield return null;
            // Si el entorno no cambió (otro peldaño del mismo entorno), igual se vuelve al inicio de la ruta.
            if (mismaEscena) AlCambiarEntorno(escena);

            // Con la vista todavía en negro, los valores pedidos se aplican sin transición.
            AplicarPedidos(instantaneo: true);
            if (velo != null) yield return velo.Fundir(0f, fundido);
            enTransicion = false;
            transicion = null;
        }

        void AlCambiarEntorno(string escena)
        {
            // Un bucle por entorno en Resources/Ambiente, con el nombre de la escena.
            var sonido = Resources.Load<AudioClip>("Ambiente/" + escena);
            if (sonido != ambiente.clip)
            {
                ambiente.clip = sonido;
                ambiente.Play();
            }

            felicitadoEnEntorno = false;
            paradaVista = -1;
            var ruta = cargador.Ruta;
            if (recorrido == null || ruta == null || ruta.Trayectoria == null) return;
            recorrido.CambiarTrayectoria(ruta.Trayectoria, ruta.ParadasMetros());
            recorrido.FijarVelocidadCrucero(ruta.VelocidadSugerida);
        }

        void Update()
        {
            bool hayConsola = servidor.ConsolaConectada;
            if (habiaConsola && !hayConsola)
            {
                ultimaSenalAlPerder = servidor.UltimaSenal;
                Debug.Log("[VRET] Pérdida de consola detectada " + Segundos(Time.unscaledTime - ultimaSenalAlPerder)
                          + " s después de la última recepción");
                if (recorrido != null)
                {
                    recorrido.FrenarEn(SegundosFrenadoSinConsola);
                    esperandoDetencion = true;
                }
            }
            if (hayConsola) esperandoDetencion = false;
            habiaConsola = hayConsola;
            if (esperandoDetencion && Mathf.Abs(recorrido.Velocidad) < 0.001f)
            {
                esperandoDetencion = false;
                Debug.Log("[VRET] Paciente detenido " + Segundos(Time.unscaledTime - ultimaSenalAlPerder)
                          + " s después de la última recepción");
            }

            if (!enTransicion) AplicarPedidos(instantaneo: false);
            ambiente.volume = Mathf.MoveTowards(ambiente.volume, enTransicion ? 0f : volumenAmbiente, 2f * Time.unscaledDeltaTime);

            var ruta = cargador.Ruta;
            if (ruta != null && recorrido != null)
            {
                ruta.UbicarVehiculo(recorrido.DistanciaMetros);
                if (ruta.AlturaPorRecorrido && cargador.Parametros != null)
                    cargador.Parametros.FijarAltura(ruta.AlturaEn(recorrido.DistanciaMetros));
                FelicitarAlLlegar(ruta);
            }

            duracionFotograma = Mathf.Lerp(duracionFotograma, Time.unscaledDeltaTime, 0.05f);

            if (hayConsola && Time.unscaledTime >= proximoEstado)
            {
                proximoEstado = Time.unscaledTime + 1f / Protocolo.EstadosPorSegundo;
                LlenarEstado();
                servidor.Enviar(estado);
            }
        }

        static string Segundos(float s) => s.ToString("0.000", CultureInfo.InvariantCulture);

        static Transform BuscarAncla(string nombre)
        {
            var objeto = GameObject.Find(nombre);
            return objeto != null ? objeto.transform : null;
        }

        // Después de que el Camera Rig actualizó cabeza y mandos, y de que el recorrido movió al paciente.
        void LateUpdate()
        {
            if (avatar == null || cabeza == null) return;
            var ruta = cargador.Ruta;
            var polea = ruta != null && ruta.Vehiculo != null ? ruta.Vehiculo.GetComponent<PoleaTirolesa>() : null;
            avatar.Actualizar(new AvatarPaciente.Pose(cabeza.position, cabeza.rotation, !enTransicion),
                Mano(manoIzquierda, OVRInput.Controller.LTouch), Mano(manoDerecha, OVRInput.Controller.RTouch),
                Suelo, ruta != null ? ruta.Vehiculo : null, polea != null && polea.EnCable, Time.deltaTime);
            if (polea != null && avatar.Visible) polea.SeguirCuerpo(avatar.Cintura, avatar.Frente);
        }

        float Suelo => recorrido != null ? recorrido.transform.position.y : 0f;

        static AvatarPaciente.Pose Mano(Transform ancla, OVRInput.Controller mando) =>
            new AvatarPaciente.Pose(ancla != null ? ancla.position : Vector3.zero, ancla != null ? ancla.rotation : Quaternion.identity,
                ancla != null && OVRInput.GetControllerPositionTracked(mando));

        /// <summary>Una felicitación automática por entorno, cuando el paciente llega a la última parada del recorrido.</summary>
        void FelicitarAlLlegar(RutaEntorno ruta)
        {
            int parada = recorrido.UltimaParada;
            if (parada == paradaVista) return;
            paradaVista = parada;
            if (felicitadoEnEntorno || enTransicion || emergencia || cargador.EscenaActual == CatalogoEntornos.ZonaCalma) return;
            if (ruta.CantidadParadas < 2 || parada != ruta.CantidadParadas - 1) return;
            felicitadoEnEntorno = true;
            Felicitar(automatica: true);
        }

        void AplicarPedidos(bool instantaneo)
        {
            var parametros = cargador.Parametros;
            if (parametros == null) return;

            if (barandasPedidas.HasValue && parametros.Barandas != barandasPedidas.Value)
                parametros.FijarBarandas(barandasPedidas.Value);

            if (transparenciaPedida.HasValue && !Mathf.Approximately(parametros.Transparencia, transparenciaPedida.Value))
                parametros.FijarTransparencia(transparenciaPedida.Value);

            if (alturaPedida.HasValue && parametros.PermiteAltura)
            {
                float objetivo = Mathf.Clamp(alturaPedida.Value, parametros.AlturaMinima, parametros.AlturaMaxima);
                var ruta = cargador.Ruta;
                if (ruta != null && ruta.AlturaPorRecorrido)
                {
                    // En la rueda la altura es un punto del recorrido: la cabina viaja hasta él y se detiene.
                    if (recorrido != null) recorrido.IrADistancia(ruta.DistanciaParaAltura(objetivo, recorrido.DistanciaMetros));
                    alturaPedida = null;
                }
                else if (!Mathf.Approximately(parametros.Altura, objetivo))
                {
                    float nueva = instantaneo
                        ? objetivo
                        : Mathf.MoveTowards(parametros.Altura, objetivo, velocidadCambioAltura * Time.deltaTime);
                    parametros.FijarAltura(nueva);
                }
            }
        }

        void LlenarEstado()
        {
            var parametros = cargador.Parametros;
            estado.nombreVisor = servidor.NombreVisor;
            estado.entorno = cargador.EscenaActual;
            estado.cargando = enTransicion;
            estado.tiempo = Time.realtimeSinceStartup;
            estado.felicitaciones = felicitaciones;
            estado.felicitacionAutomatica = felicitacionAutomatica;
            estado.emergencia = emergencia;

            if (cabeza != null)
            {
                estado.cabezaPosicion = cabeza.position;
                estado.cabezaRotacion = cabeza.rotation;
            }

            var izquierda = Mano(manoIzquierda, OVRInput.Controller.LTouch);
            var derecha = Mano(manoDerecha, OVRInput.Controller.RTouch);
            estado.manoIzquierdaPosicion = izquierda.posicion;
            estado.manoIzquierdaRotacion = izquierda.rotacion;
            estado.manoIzquierdaVisible = izquierda.valida;
            estado.manoDerechaPosicion = derecha.posicion;
            estado.manoDerechaRotacion = derecha.rotacion;
            estado.manoDerechaVisible = derecha.valida;
            estado.sueloAltura = Suelo;

            estado.altura = parametros != null ? parametros.Altura : 0f;
            estado.barandas = parametros != null && parametros.Barandas;
            estado.transparencia = parametros != null ? parametros.Transparencia : 0f;

            if (recorrido != null)
            {
                estado.movimiento = recorrido.Avanzando ? EstadoMovimiento.Avanzando
                    : recorrido.TieneDestinoPendiente ? EstadoMovimiento.Pausado
                    : EstadoMovimiento.Detenido;
                estado.distancia = recorrido.DistanciaMetros;
                estado.longitud = recorrido.LongitudMetros;
                estado.velocidadCrucero = recorrido.VelocidadCrucero;
                estado.ultimaParada = recorrido.UltimaParada;
                estado.paradaDestino = recorrido.ParadaDestino;
            }
            else
            {
                estado.movimiento = EstadoMovimiento.Detenido;
            }

            estado.hz = duracionFotograma > 0f ? 1f / duracionFotograma : 0f;
        }
    }
}
