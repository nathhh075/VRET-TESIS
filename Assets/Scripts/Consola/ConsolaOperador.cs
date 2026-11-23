using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using UnityEngine.XR.Management;

namespace VRET
{
    /// <summary>
    /// Punto de entrada de la consola del operador (escena Consola_Inicio).
    ///
    /// Une las piezas: el cliente de red (ClienteConsola), el cargador de entornos y la cámara
    /// réplica, y arma la interfaz con UI Toolkit (Consola.uss). Cada vez que llega telemetría
    /// del visor, carga el mismo entorno, le aplica los mismos parámetros con ParametrosEntorno
    /// y pone la cámara réplica en la pose de la cabeza del paciente.
    ///
    /// Diseño de Figma: barra superior flotante (menú hamburguesa, acciones y pausa de
    /// emergencia), estado del visor en un pop-up abajo a la izquierda, y las pantallas
    /// a pantalla completa debajo.
    /// </summary>
    [RequireComponent(typeof(UIDocument), typeof(ClienteConsola), typeof(CargadorEntornos))]
    public class ConsolaOperador : MonoBehaviour
    {
        public enum Vista { Sesion, Pacientes, Registro }

        [SerializeField] StyleSheet estilos;
        [SerializeField] CamaraReplica camaraReplica;

        VisualElement raizConsola, contenido, zonaSesion, velo, menu, estadoPopup, panelConexion, listaVisores;
        PilaAlertas alertas;
        PantallaSesion pantallaSesion;
        PantallaPacientes pantallaPacientes;
        PantallaRegistro pantallaRegistro;
        readonly Dictionary<Vista, VisualElement> itemsNav = new Dictionary<Vista, VisualElement>();
        Vista vistaActual = Vista.Sesion;
        bool menuAbierto;

        // Barra superior y estado del visor
        Label marcaSubtitulo;
        EstadoVisorUI estadoVisor;
        Label detalleVisor;
        TextField campoIp;

        string entornoPedido = "";
        int ultimaParadaVista = -1;
        bool emergenciaVista;
        int felicitacionesVistas = -1;
        readonly InterpoladorEstado interpolador = new InterpoladorEstado();
        AvatarPaciente avatar;   // el cuerpo del paciente en la réplica, igual que en el visor
        float proximoRefresco;

        public ClienteConsola Cliente { get; private set; }
        public CargadorEntornos Cargador { get; private set; }
        public CamaraReplica Camara => camaraReplica;
        public AlmacenPacientes Pacientes { get; private set; }
        public RegistroSesion Sesion { get; private set; }
        public Paciente PacienteActual { get; private set; }
        public int PeldanoActual { get; private set; } = -1;
        public HashSet<int> PeldanosVisitados { get; } = new HashSet<int>();

        public string CarpetaDatos => Path.Combine(Application.persistentDataPath, "Datos");
        public string CarpetaSesiones => Path.Combine(CarpetaDatos, "Sesiones");

        void Awake()
        {
            ApagarXR();
            Cliente = GetComponent<ClienteConsola>();
            Cargador = GetComponent<CargadorEntornos>();
            Pacientes = new AlmacenPacientes(CarpetaDatos);
            avatar = AvatarPaciente.Crear("Avatar del paciente (réplica)");

            Cliente.alRecibirEstado += AlRecibirEstado;
            Cliente.alConectar += () =>
            {
                felicitacionesVistas = -1;
                interpolador.Limpiar();
                Avisar(TipoAlerta.Exito, "Visor conectado", Cliente.DireccionVisor);
                Anotar(RegistroSesion.TipoConexion, "Visor conectado (" + Cliente.DireccionVisor + ")");
            };
            Cliente.alDesconectar += () =>
            {
                Avisar(TipoAlerta.Error, "Se perdió la conexión con el visor", "La consola intentará reconectarse sola.");
                Anotar(RegistroSesion.TipoConexion, "Conexión perdida con el visor");
                if (camaraReplica != null) camaraReplica.Activar(false);
                interpolador.Limpiar();
            };
        }

        // La interfaz se arma en Start: en OnEnable el UIDocument todavía puede no tener su raíz.
        void Start()
        {
            var raiz = GetComponent<UIDocument>().rootVisualElement;
            if (estilos != null) raiz.styleSheets.Add(estilos);
            else Debug.LogWarning("[VRET] Falta asignar Consola.uss en ConsolaOperador.");

            // Capas, de abajo hacia arriba: pantallas, estado del visor, velo del menú, barra superior, menú, alertas.
            raizConsola = Ui.Caja("consola");
            contenido = Ui.Caja("contenido");
            var barra = CrearBarraSuperior();   // antes de las pantallas: ellas agregan sus acciones
            pantallaSesion = new PantallaSesion(this);
            pantallaPacientes = new PantallaPacientes(this);
            pantallaRegistro = new PantallaRegistro(this);
            contenido.Add(pantallaSesion.Raiz);
            contenido.Add(pantallaPacientes.Raiz);
            contenido.Add(pantallaRegistro.Raiz);
            raizConsola.Add(contenido);

            raizConsola.Add(CrearEstadoVisor());
            velo = Ui.Caja("menu-velo");
            velo.RegisterCallback<ClickEvent>(_ => CerrarMenu());
            Ui.Mostrar(velo, false);
            raizConsola.Add(velo);
            raizConsola.Add(barra);
            menu = CrearMenu();
            raizConsola.Add(menu);
            alertas = new PilaAlertas();
            raizConsola.Add(alertas);

            // USS no tiene consultas de medios: el ancho disponible se traduce en una clase.
            raizConsola.RegisterCallback<GeometryChangedEvent>(e =>
                raizConsola.EnableInClassList("consola--estrecha", e.newRect.width < 1250f));

            raiz.Add(raizConsola);
            MostrarVista(Vista.Sesion);
            Refrescar();
        }

        /// <summary>Barra superior flotante: menú hamburguesa, marca, acciones de sesión y pausa de emergencia.</summary>
        VisualElement CrearBarraSuperior()
        {
            var barra = Ui.Caja("barra-superior");

            var hamburguesa = new Button(AlternarMenu) { focusable = false };
            hamburguesa.AddToClassList("hamburguesa");
            for (int i = 0; i < 3; i++) hamburguesa.Add(Ui.Caja("hamburguesa__linea"));
            barra.Add(hamburguesa);

            var marca = Ui.Caja("marca");
            marca.Add(Ui.Texto("VRET", "marca__titulo"));
            marcaSubtitulo = Ui.Texto("", "marca__subtitulo");
            marca.Add(marcaSubtitulo);
            barra.Add(marca);

            zonaSesion = Ui.Caja("barra-superior__sesion", "solo-sesion");
            barra.Add(zonaSesion);
            barra.Add(Ui.Espaciador());

            var emergencia = new Button(Emergencia) { focusable = false };
            emergencia.AddToClassList("emergencia");
            emergencia.Add(Ui.IconoPausa("emergencia__icono"));
            emergencia.Add(Ui.Texto("Pausa de emergencia", "emergencia__texto"));
            emergencia.Add(Ui.Texto("ESPACIO", "emergencia__tecla"));
            barra.Add(emergencia);
            return barra;
        }

        /// <summary>Las acciones de sesión van en la barra superior; solo se ven en la pantalla Sesión.</summary>
        public void AgregarAccionesSesion(params VisualElement[] elementos)
        {
            foreach (var elemento in elementos) zonaSesion.Add(elemento);
        }

        /// <summary>Estado del visor (botón amarillo, abajo a la izquierda) y su pop-up con la conexión.</summary>
        VisualElement CrearEstadoVisor()
        {
            var zona = Ui.Caja("estado-visor-zona");

            estadoPopup = Ui.Caja("estado-popup");
            var cabecera = Ui.Caja("estado-popup__cabecera");
            cabecera.Add(Ui.Texto("Estado del visor", "estado-popup__titulo"));
            cabecera.Add(Ui.Espaciador());
            var cerrar = new Button(() => Ui.Mostrar(estadoPopup, false)) { text = "×", focusable = false };
            cerrar.AddToClassList("estado-popup__cerrar");
            cabecera.Add(cerrar);
            estadoPopup.Add(cabecera);

            detalleVisor = Ui.Texto("", "lateral__detalle");
            estadoPopup.Add(detalleVisor);
            estadoPopup.Add(Ui.Boton("Opciones de conexión", EstiloBoton.Secundario, () =>
                Ui.Mostrar(panelConexion, panelConexion.style.display == DisplayStyle.None), pequeno: true));

            panelConexion = Ui.Caja("conexion");
            listaVisores = Ui.Caja("conexion__lista");
            panelConexion.Add(listaVisores);
            campoIp = Ui.Campo("IP del visor", panelConexion);
            var acciones = Ui.Caja("fila", "conexion__acciones");
            acciones.Add(Ui.Boton("Conectar", EstiloBoton.Primario, () => Cliente.Conectar(campoIp.value), pequeno: true));
            acciones.Add(Ui.Boton("Desconectar", EstiloBoton.Fantasma, () => Cliente.Desconectar(), pequeno: true));
            panelConexion.Add(acciones);
            Ui.Mostrar(panelConexion, false);
            estadoPopup.Add(panelConexion);

            Ui.Mostrar(estadoPopup, false);
            zona.Add(estadoPopup);

            estadoVisor = new EstadoVisorUI();
            estadoVisor.RegisterCallback<ClickEvent>(_ => Ui.Mostrar(estadoPopup, estadoPopup.style.display == DisplayStyle.None));
            zona.Add(estadoVisor);
            return zona;
        }

        /// <summary>Menú hamburguesa: Sesión, Pacientes, Registro y cerrar la aplicación.</summary>
        VisualElement CrearMenu()
        {
            var lista = Ui.Caja("menu-nav");
            lista.Add(ItemNav(Vista.Sesion, "Sesión"));
            lista.Add(ItemNav(Vista.Pacientes, "Pacientes"));
            lista.Add(ItemNav(Vista.Registro, "Registro"));
            var salir = Ui.Caja("item-nav");
            salir.Add(Ui.Texto("Cerrar aplicación", "item-nav__texto"));
            salir.RegisterCallback<ClickEvent>(_ => Salir());
            lista.Add(salir);
            Ui.Mostrar(lista, false);
            return lista;
        }

        VisualElement ItemNav(Vista vista, string texto)
        {
            var item = Ui.Caja("item-nav");
            item.Add(Ui.Texto(texto, "item-nav__texto"));
            item.RegisterCallback<ClickEvent>(_ => MostrarVista(vista));
            itemsNav[vista] = item;
            return item;
        }

        void AlternarMenu()
        {
            if (menuAbierto) CerrarMenu();
            else AbrirMenu();
        }

        void AbrirMenu()
        {
            menuAbierto = true;
            Ui.Mostrar(menu, true);
            Ui.Mostrar(velo, true);
        }

        void CerrarMenu()
        {
            menuAbierto = false;
            Ui.Mostrar(menu, false);
            Ui.Mostrar(velo, false);
        }

        public void MostrarVista(Vista vista)
        {
            vistaActual = vista;
            foreach (var par in itemsNav) par.Value.EnableInClassList("item-nav--activo", par.Key == vista);
            raizConsola.EnableInClassList("consola--sesion", vista == Vista.Sesion);
            marcaSubtitulo.text = "Consola del operador · " + NombreVista(vista);
            Ui.Mostrar(pantallaSesion.Raiz, vista == Vista.Sesion);
            Ui.Mostrar(pantallaPacientes.Raiz, vista == Vista.Pacientes);
            Ui.Mostrar(pantallaRegistro.Raiz, vista == Vista.Registro);
            if (vista == Vista.Pacientes) pantallaPacientes.Reconstruir();
            CerrarMenu();
            Refrescar();
        }

        static string NombreVista(Vista vista) => vista switch
        {
            Vista.Pacientes => "Pacientes",
            Vista.Registro => "Registro",
            _ => "Sesión"
        };

        // Acciones del operador

        /// <summary>
        /// Envía un comando al visor. Si se indica tipo y detalle, además lo anota en el registro
        /// de la sesión. Devuelve false (y avisa) si el visor no está conectado.
        /// </summary>
        public bool Ordenar(Comando comando, string tipoRegistro = null, string detalle = null)
        {
            if (!Cliente.Enviar(comando))
            {
                Avisar(TipoAlerta.Advertencia, "El visor no está conectado", "La orden no se envió.");
                return false;
            }
            if (tipoRegistro != null) Anotar(tipoRegistro, detalle);
            return true;
        }

        /// <summary>
        /// Altura de los pies del paciente sobre el suelo del entorno. Sale de la ruta, así que en la
        /// tirolesa baja con el cable; sin ruta es la altura del entorno.
        /// </summary>
        public float AlturaPaciente(EstadoVisor estado)
        {
            var ruta = Cargador.Ruta;
            return ruta != null && Cargador.EscenaActual == estado.entorno
                ? Mathf.Max(0f, ruta.AlturaEn(estado.distancia)) : estado.altura;
        }

        public void Anotar(string tipo, string detalle, int suds = -1)
        {
            if (Sesion != null && Sesion.Activa) Sesion.Anotar(tipo, detalle, suds);
        }

        public void IrAPeldano(int indice)
        {
            var peldano = JerarquiaExposicion.Peldanos[indice];
            if (!Ordenar(new Comando(Accion.CargarEntorno) { texto = peldano.entorno })) return;
            Ordenar(new Comando(Accion.Altura) { valor = peldano.altura });
            Ordenar(new Comando(Accion.Barandas) { activo = peldano.barandas });
            Ordenar(new Comando(Accion.Transparencia) { valor = peldano.transparencia });

            PeldanoActual = indice;
            PeldanosVisitados.Add(indice);
            if (Sesion != null && Sesion.Activa) Sesion.AnotarPeldano(indice + 1);
            Anotar(RegistroSesion.TipoEntorno, "Peldaño " + (indice + 1) + ": " + peldano.Nombre + " · " + peldano.Detalle.ToLowerInvariant());
        }

        /// <summary>Refuerzo positivo: el visor muestra una felicitación y suena un efecto. Se anota al confirmarlo el visor.</summary>
        public void Felicitar()
        {
            if (Ordenar(new Comando(Accion.Felicitar)))
                Avisar(TipoAlerta.Info, "Felicitación enviada", "El paciente ve el mensaje y oye el sonido de logro.", 3f);
        }

        public void Emergencia()
        {
            if (!Ordenar(new Comando(Accion.Emergencia))) return;
            PeldanoActual = -1;
            Anotar(RegistroSesion.TipoEmergencia, "Pausa de emergencia: paciente llevado a la zona de calma");
            Avisar(TipoAlerta.Advertencia, "Pausa de emergencia activa",
                "El paciente está detenido en la zona de calma. Elija un peldaño para continuar.", 8f);
        }

        public void RegistrarSuds(int valor)
        {
            if (Sesion == null || !Sesion.Activa)
            {
                Avisar(TipoAlerta.Advertencia, "No hay una sesión en curso", "Inicie una sesión para registrar el SUDS.");
                return;
            }
            var estado = Cliente.UltimoEstado;
            string lugar = estado != null
                ? CatalogoEntornos.NombreVisible(estado.entorno) + ", " + PantallaSesion.Numero(AlturaPaciente(estado), "0.#") + " m"
                : "sin visor";
            Sesion.Anotar(RegistroSesion.TipoSuds, "SUDS " + valor + " · " + EscalaSuds.Ancla(valor) + " (" + lugar + (PeldanoActual >= 0 ? ", peldaño " + (PeldanoActual + 1) : "") + ")", valor);
            Avisar(TipoAlerta.Info, "SUDS registrado", valor + " a los " + RegistroSesion.FormatoTiempo(Sesion.Segundos), 3f);
        }

        /// <summary>Empieza una sesión nueva. paciente = null para una sesión de prueba.</summary>
        public void IniciarSesion(Paciente paciente)
        {
            if (Sesion != null && Sesion.Activa) FinalizarSesion();
            PacienteActual = paciente;
            Sesion = new RegistroSesion(paciente?.codigo);
            PeldanoActual = -1;
            PeldanosVisitados.Clear();
            if (Cliente.Conectado) Anotar(RegistroSesion.TipoConexion, "Visor conectado (" + Cliente.DireccionVisor + ")");
            MostrarVista(Vista.Sesion);
            Avisar(TipoAlerta.Info, "Sesión iniciada", paciente != null ? paciente.codigo : "Sesión de prueba");
        }

        public void FinalizarSesion()
        {
            if (Sesion == null || !Sesion.Activa) return;
            Sesion.Finalizar();

            if (PacienteActual != null)
            {
                PacienteActual.sesiones++;
                PacienteActual.peldanoMaximo = Math.Max(PacienteActual.peldanoMaximo, Sesion.PeldanoMaximo);
                PacienteActual.ultimaSesion = DateTime.Now.ToString("o");
                Pacientes.Guardar();
            }
            GuardarRegistro("Sesión guardada", 8f);
            MostrarVista(Vista.Registro);
        }

        /// <summary>El paciente tiene la sesión en curso: no se puede eliminar hasta finalizarla.</summary>
        public bool TieneSesionActiva(Paciente paciente) =>
            Sesion != null && Sesion.Activa && paciente != null &&
            string.Equals(Sesion.CodigoPaciente, paciente.codigo, StringComparison.OrdinalIgnoreCase);

        /// <summary>Elimina el paciente y sus CSV; avisa del resultado, también si algún CSV no se pudo borrar.</summary>
        public void EliminarPaciente(Paciente paciente)
        {
            if (paciente == null || TieneSesionActiva(paciente)) return;
            string codigo = paciente.codigo;
            var fallidos = Pacientes.Eliminar(codigo, CarpetaSesiones);

            // Si Registro aún muestra una sesión ya finalizada de este paciente, se suelta: "Guardar CSV" la volvería a crear.
            if (Sesion != null && string.Equals(Sesion.CodigoPaciente, codigo, StringComparison.OrdinalIgnoreCase)) Sesion = null;
            if (PacienteActual == paciente) PacienteActual = null;

            if (fallidos.Count == 0)
                Avisar(TipoAlerta.Exito, "Paciente eliminado", codigo + " y sus sesiones registradas se borraron.");
            else
                Avisar(TipoAlerta.Advertencia, "Paciente eliminado, pero quedaron archivos",
                    "No se pudo borrar: " + string.Join(", ", fallidos) + ". Si están abiertos en otro programa, ciérrelos y bórrelos a mano desde la carpeta de sesiones.", 15f);
        }

        /// <summary>Guarda el CSV de la sesión y avisa del resultado, también si no se pudo escribir.</summary>
        public void GuardarRegistro(string titulo, float segundos = 5f)
        {
            if (Sesion == null) return;
            try
            {
                Avisar(TipoAlerta.Exito, titulo, Sesion.GuardarCsv(CarpetaSesiones), segundos);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // La sesión sigue en memoria: el botón Guardar de Registro permite reintentar.
                Avisar(TipoAlerta.Error, "No se pudo guardar el registro",
                    e.Message + " Si el archivo está abierto en otro programa, ciérrelo y guarde de nuevo desde Registro.", 15f);
            }
        }

        /// <summary>Cierra la consola. La sesión en curso se guarda en OnApplicationQuit.</summary>
        static void Salir()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // Cerrar la ventana con una sesión en curso no debe perder el registro.
        void OnApplicationQuit() => FinalizarSesion();

        public void Avisar(TipoAlerta tipo, string titulo, string mensaje, float segundos = 5f) =>
            alertas?.Mostrar(tipo, titulo, mensaje, segundos);

        // Telemetría

        void AlRecibirEstado(EstadoVisor estado)
        {
            string entorno = estado.entorno ?? "";
            if (entorno != entornoPedido)
            {
                entornoPedido = entorno;
                Cargador.Cargar(entorno);
                ultimaParadaVista = -1;
                interpolador.Limpiar();   // las distancias de otro entorno no se interpolan
            }

            bool mismoEntorno = !Cargador.Cargando && Cargador.EscenaActual == entorno && entorno.Length > 0;
            interpolador.Agregar(Time.unscaledTimeAsDouble, new InterpoladorEstado.Muestra
            {
                tiempo = estado.tiempo,
                cabeza = estado.cabezaPosicion,
                rotacion = estado.cabezaRotacion,
                altura = estado.altura,
                distancia = estado.distancia,
                suelo = estado.sueloAltura,
                // Un visor anterior al avatar no manda manos: su rotación llega en cero.
                izquierdaVisible = estado.manoIzquierdaVisible && Valida(estado.manoIzquierdaRotacion),
                derechaVisible = estado.manoDerechaVisible && Valida(estado.manoDerechaRotacion),
                manoIzquierda = estado.manoIzquierdaPosicion,
                giroIzquierda = estado.manoIzquierdaRotacion,
                manoDerecha = estado.manoDerechaPosicion,
                giroDerecha = estado.manoDerechaRotacion,
            });

            // Eventos del visor que quedan en el registro.
            if (estado.ultimaParada != ultimaParadaVista)
            {
                if (estado.ultimaParada >= 0 && Cargador.Ruta != null && mismoEntorno)
                    Anotar(RegistroSesion.TipoRecorrido, "Llegó a " + Cargador.Ruta.NombreParada(estado.ultimaParada)
                        + (Cliente.LatenciaMs >= 0f ? " · ida y vuelta " + Mathf.RoundToInt(Cliente.LatenciaMs) + " ms" : ""));
                ultimaParadaVista = estado.ultimaParada;
            }
            if (felicitacionesVistas >= 0 && estado.felicitaciones > felicitacionesVistas)
                Anotar(RegistroSesion.TipoRefuerzo, estado.felicitacionAutomatica && Cargador.Ruta != null && estado.ultimaParada >= 0
                    ? "Felicitación automática al llegar a " + Cargador.Ruta.NombreParada(estado.ultimaParada)
                    : "Felicitación al paciente");
            felicitacionesVistas = estado.felicitaciones;

            if (estado.emergencia != emergenciaVista)
            {
                emergenciaVista = estado.emergencia;
                if (!estado.emergencia) Anotar(RegistroSesion.TipoEmergencia, "Fin de la pausa de emergencia");
            }
        }

        // Cada fotograma

        /// <summary>
        /// La réplica se dibuja con el estado interpolado: la cabeza, la altura y el vehículo avanzan
        /// juntos en cada fotograma, en vez de saltar cada vez que llega un mensaje del visor.
        /// </summary>
        void LateUpdate()
        {
            var estado = Cliente.UltimoEstado;
            if (estado == null) return;
            string entorno = estado.entorno ?? "";
            bool mismoEntorno = !Cargador.Cargando && Cargador.EscenaActual == entorno && entorno.Length > 0;
            var ruta = Cargador.Ruta;
            float largoCerrada = ruta != null && ruta.Cerrada ? estado.longitud : 0f;
            if (!interpolador.Evaluar(Time.unscaledTimeAsDouble, largoCerrada, out var m)) { if (avatar != null) avatar.Mostrar(false); return; }
            if (mismoEntorno)
            {
                // El mismo componente que en el visor, con los valores que el visor confirma.
                if (Cargador.Parametros != null) Cargador.Parametros.Aplicar(m.altura, estado.barandas, estado.transparencia);
                if (ruta != null) ruta.UbicarVehiculo(m.distancia);
            }
            if (camaraReplica != null)
            {
                camaraReplica.FijarPose(m.cabeza, m.rotacion);
                camaraReplica.Activar(mismoEntorno);
            }
            if (avatar != null)
            {
                var polea = mismoEntorno && ruta != null && ruta.Vehiculo != null ? ruta.Vehiculo.GetComponent<PoleaTirolesa>() : null;
                avatar.Actualizar(new AvatarPaciente.Pose(m.cabeza, m.rotacion, mismoEntorno && !estado.cargando),
                    new AvatarPaciente.Pose(m.manoIzquierda, m.giroIzquierda, m.izquierdaVisible),
                    new AvatarPaciente.Pose(m.manoDerecha, m.giroDerecha, m.derechaVisible),
                    m.suelo, mismoEntorno && ruta != null ? ruta.Vehiculo : null, polea != null && polea.EnCable, Time.unscaledDeltaTime);
                if (polea != null && avatar.Visible) polea.SeguirCuerpo(avatar.Cintura, avatar.Frente);
            }
        }

        static bool Valida(Quaternion q) => q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w > 0.5f;

        void Update()
        {
            var teclado = Keyboard.current;
            if (teclado != null && teclado.spaceKey.wasPressedThisFrame && !EscribiendoTexto()) Emergencia();

            if (Time.unscaledTime >= proximoRefresco)
            {
                proximoRefresco = Time.unscaledTime + 1f / 15f;
                Refrescar();
            }
        }

        void Refrescar()
        {
            if (contenido == null) return;
            estadoVisor.Fijar(Cliente);
            var estado = Cliente.UltimoEstado;
            detalleVisor.text = Cliente.Conectado
                ? (estado != null ? estado.nombreVisor + " · " : "") + Cliente.DireccionVisor
                : !string.IsNullOrEmpty(Cliente.UltimoError) ? Cliente.UltimoError
                : "Encienda el visor en la misma red Wi-Fi.";

            if (panelConexion.style.display != DisplayStyle.None) RefrescarListaVisores();

            if (vistaActual == Vista.Sesion) pantallaSesion.Refrescar();
            else if (vistaActual == Vista.Registro) pantallaRegistro.Refrescar();
        }

        void RefrescarListaVisores()
        {
            var visores = Cliente.VisoresEncontrados();
            listaVisores.Clear();
            if (visores.Count == 0)
            {
                listaVisores.Add(Ui.Texto("No se ven visores en la red.", "lateral__detalle"));
                return;
            }
            foreach (var visor in visores)
            {
                string direccion = visor.direccion;
                listaVisores.Add(Ui.Boton(visor.nombre + " · " + direccion, EstiloBoton.Secundario,
                    () => Cliente.Conectar(direccion), pequeno: true));
            }
        }

        bool EscribiendoTexto()
        {
            var enfocado = contenido?.panel?.focusController?.focusedElement as VisualElement;
            return enfocado != null && (enfocado is TextField || enfocado.GetFirstAncestorOfType<TextField>() != null);
        }

        /// <summary>
        /// La consola nunca debe tomar el visor: si XR arrancó (porque el build de PC lo tiene
        /// activo para probar con Link), se apaga al abrir la consola.
        /// </summary>
        static void ApagarXR()
        {
            var xr = XRGeneralSettings.Instance;
            if (xr == null || xr.Manager == null || !xr.Manager.isInitializationComplete) return;
            xr.Manager.StopSubsystems();
            xr.Manager.DeinitializeLoader();
            Debug.Log("[VRET] XR apagado en la consola.");
        }
    }
}
