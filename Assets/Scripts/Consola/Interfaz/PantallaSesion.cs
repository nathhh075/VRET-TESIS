using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace VRET
{
    /// <summary>
    /// Pantalla principal del operador durante la sesión (diseño de Figma):
    ///   · el visor del paciente ocupa toda la pantalla;
    ///   · la barra superior (ConsolaOperador) lleva las acciones de sesión;
    ///   · a la derecha, tres tarjetas plegables apiladas, de las que solo una está abierta:
    ///     Recorrido (pestañas Peldaños, Movimiento y Ajuste fino), Malestar (SUDS) y Observaciones.
    /// </summary>
    public class PantallaSesion
    {
        const float SegundosMaxPendiente = 15f;

        readonly ConsolaOperador consola;
        public readonly VisualElement Raiz;

        // Barra superior (acciones de la sesión)
        Label cronometro;
        Button elegirPaciente, sesionPrueba, finalizar;
        VisualElement avisoSinSesion;

        // Vista espejo
        Image imagen;
        VisualElement sinSenal, pastillaVivo;
        Label pastillaDerecha, pastillaCarga;

        // Panel de control: peldaños, movimiento y ajuste fino, uno a la vez
        Colapsable panel;
        static readonly string[] NombresPestanas = { "Peldaños", "Movimiento", "Ajuste fino" };
        readonly Button[] pestanas = new Button[3];
        readonly VisualElement[] hojas = new VisualElement[3];
        Label distanciaTexto, notaRecorrido;
        VisualElement progresoRelleno, puntos;
        Button botonAvanzar, botonPausa, botonRegresar, botonFelicitar;
        Deslizante velocidad;
        readonly List<VisualElement> tarjetasPunto = new List<VisualElement>();
        float[] metrosParadas = new float[0];

        readonly List<VisualElement> filasPeldano = new List<VisualElement>();
        Deslizante altura, transparencia;
        Interruptor barandas;
        Label notaAjustes;
        ParametrosEntorno rangoDe;   // entorno cuyo rango de altura muestra el deslizante

        // Malestar (SUDS)
        Colapsable suds;
        readonly List<Button> fichasSuds = new List<Button>();
        int sudsSeleccionado = -1;
        Label ultimoSuds, anclaSuds;
        Button registrar;

        // Observaciones del terapeuta durante la sesión
        Colapsable observaciones;
        TextField campoObservacion;
        Button anotar;
        ScrollView listaObservaciones;
        Label sinObservaciones;
        RegistroSesion observacionesDe;
        int eventosRevisados;

        // Valores que pidió el operador y que el visor todavía no confirma (la altura cambia de a poco).
        float? alturaPendiente, transparenciaPendiente, velocidadPendiente;
        bool? barandasPendientes;
        float pendienteDesde;

        public PantallaSesion(ConsolaOperador consola)
        {
            this.consola = consola;
            Raiz = Ui.Caja("pantalla", "pantalla--sesion");

            CrearAccionesSesion();
            Raiz.Add(CrearVistaEspejo());

            avisoSinSesion = CrearAvisoSinSesion();
            Raiz.Add(avisoSinSesion);

            var lateral = Ui.Caja("lateral");
            lateral.pickingMode = PickingMode.Ignore;   // el hueco bajo las tarjetas no tapa nada

            panel = new Colapsable("Recorrido · Sin entorno", true, "panel-control");
            panel.Cuerpo.Add(CrearPestanas());
            var cuerpo = new ScrollView(ScrollViewMode.Vertical);
            cuerpo.AddToClassList("panel-control__cuerpo");
            hojas[0] = CrearSeccionJerarquia();
            hojas[1] = CrearSeccionRecorrido();
            hojas[2] = CrearSeccionAjustes();
            foreach (var hoja in hojas) cuerpo.Add(hoja);
            panel.Cuerpo.Add(cuerpo);
            lateral.Add(panel);

            suds = new Colapsable("Malestar (SUDS)", false, "suds-card");
            suds.Cuerpo.Add(CrearContenidoSuds());
            lateral.Add(suds);

            observaciones = new Colapsable("Observaciones", false, "observaciones-card");
            observaciones.Cuerpo.Add(CrearContenidoObservaciones());
            lateral.Add(observaciones);
            Raiz.Add(lateral);

            // Acordeón: abrir una tarjeta cierra las otras, así nunca se tapan.
            var tarjetas = new[] { panel, suds, observaciones };
            foreach (var tarjeta in tarjetas)
            {
                var abierta = tarjeta;
                tarjeta.alAbrir += () => { foreach (var otra in tarjetas) if (otra != abierta) otra.Fijar(false); };
            }
            MostrarPestana(0);

            consola.Cargador.alCambiarEntorno += _ => ReconstruirPuntos();
        }

        // Construcción

        /// <summary>Cronómetro y botones de sesión: van en la barra superior, solo en esta pantalla.</summary>
        void CrearAccionesSesion()
        {
            cronometro = Ui.Texto("", "cronometro");
            elegirPaciente = Ui.Boton("Elegir paciente", EstiloBoton.Primario, () => consola.MostrarVista(ConsolaOperador.Vista.Pacientes));
            sesionPrueba = Ui.Boton("Sesión de prueba", EstiloBoton.Secundario, () => consola.IniciarSesion(null));
            finalizar = Ui.Boton("Finalizar sesión", EstiloBoton.Secundario, consola.FinalizarSesion);
            consola.AgregarAccionesSesion(cronometro, elegirPaciente, sesionPrueba, finalizar);
        }

        VisualElement CrearAvisoSinSesion()
        {
            var aviso = new Alerta(TipoAlerta.Info, "No hay una sesión en curso",
                "Puede controlar el visor, pero las acciones no quedan registradas hasta que inicie una sesión.");
            aviso.AddToClassList("sesion__aviso");
            return aviso;
        }

        VisualElement CrearVistaEspejo()
        {
            var vista = Ui.Caja("vista");
            imagen = new Image { scaleMode = ScaleMode.ScaleAndCrop, image = consola.Camara != null ? consola.Camara.Textura : null };
            imagen.AddToClassList("vista__imagen");
            vista.Add(imagen);

            sinSenal = Ui.Caja("vista__sin-senal");
            sinSenal.Add(Ui.Caja("vista__icono-sin-senal"));
            sinSenal.Add(Ui.Texto("Sin señal del visor", "vista__sin-senal-titulo"));
            sinSenal.Add(Ui.Texto("Encienda el visor en la misma red Wi-Fi. La consola lo encuentra sola.", "vista__sin-senal-texto"));
            vista.Add(sinSenal);

            var pie = Ui.Caja("vista__pie");
            pastillaVivo = Ui.Caja("vista__pastilla-vivo");
            pastillaVivo.Add(Ui.Texto("Vista del paciente · en vivo", "vista__texto"));
            pastillaDerecha = Ui.Texto("— Hz", "vista__texto", "vista__texto--suave");
            pastillaVivo.Add(pastillaDerecha);
            pie.Add(pastillaVivo);
            pastillaCarga = Ui.Texto("Cambiando de entorno…", "vista__pastilla-carga");
            pie.Add(pastillaCarga);
            vista.Add(pie);
            return vista;
        }

        VisualElement CrearPestanas()
        {
            var fila = Ui.Caja("pestanas");
            for (int i = 0; i < pestanas.Length; i++)
            {
                int indice = i;
                pestanas[i] = new Button(() => MostrarPestana(indice)) { text = NombresPestanas[i], focusable = false };
                pestanas[i].AddToClassList("pestana");
                fila.Add(pestanas[i]);
            }
            return fila;
        }

        void MostrarPestana(int indice)
        {
            for (int i = 0; i < hojas.Length; i++)
            {
                Ui.Mostrar(hojas[i], i == indice);
                pestanas[i].EnableInClassList("pestana--activa", i == indice);
            }
        }

        VisualElement CrearSeccionRecorrido()
        {
            var seccion = Ui.Caja("seccion");
            var cabecera = Ui.Caja("fila", "recorrido__cabecera");
            distanciaTexto = Ui.Texto("", "texto-suave");
            cabecera.Add(distanciaTexto);
            cabecera.Add(Ui.Espaciador());
            cabecera.Add(Ui.Boton("Recalibrar", EstiloBoton.Fantasma, () =>
                consola.Ordenar(new Comando(Accion.Calibrar), RegistroSesion.TipoRecorrido, "Recalibrar posición del paciente"), pequeno: true));
            seccion.Add(cabecera);

            var progreso = Ui.Caja("progreso");
            progresoRelleno = Ui.Caja("progreso__relleno");
            progreso.Add(progresoRelleno);
            seccion.Add(progreso);

            puntos = Ui.Caja("puntos");
            seccion.Add(puntos);
            notaRecorrido = Ui.Texto("", "texto-suave", "recorrido__nota");
            seccion.Add(notaRecorrido);

            var controles = Ui.Caja("fila", "recorrido__controles");
            botonAvanzar = Ui.Boton("Avanzar", EstiloBoton.Primario, () =>
                consola.Ordenar(new Comando(Accion.Avanzar), RegistroSesion.TipoRecorrido, "Avanzar"));
            botonPausa = Ui.Boton("Pausar", EstiloBoton.Secundario, AlternarPausa);
            botonRegresar = Ui.Boton("Regresar", EstiloBoton.Secundario, () =>
                consola.Ordenar(new Comando(Accion.Regresar), RegistroSesion.TipoRecorrido, "Regresar al inicio de la ruta"));
            controles.Add(botonAvanzar);
            controles.Add(botonPausa);
            controles.Add(botonRegresar);
            seccion.Add(controles);

            velocidad = new Deslizante("Velocidad", 0.2f, 3f, 0.1f, v => Numero(v, "0.0") + " m/s");
            velocidad.AddToClassList("recorrido__velocidad");
            velocidad.alCambiar += v => { velocidadPendiente = v; MarcarPendiente(); consola.Ordenar(new Comando(Accion.Velocidad) { valor = v }); };
            velocidad.alSoltar += v => consola.Anotar(RegistroSesion.TipoAjuste, "Velocidad " + Numero(v, "0.0") + " m/s");
            velocidad.Fijar(1f);
            seccion.Add(velocidad);

            botonFelicitar = Ui.Boton("Felicitar al paciente", EstiloBoton.Secundario, consola.Felicitar);
            botonFelicitar.AddToClassList("recorrido__felicitar");
            seccion.Add(botonFelicitar);
            return seccion;
        }

        VisualElement CrearSeccionJerarquia()
        {
            var jerarquia = Ui.Caja("seccion");
            for (int i = 0; i < JerarquiaExposicion.Peldanos.Length; i++)
            {
                int indice = i;
                var peldano = JerarquiaExposicion.Peldanos[i];
                var fila = Ui.Caja("peldano");
                fila.Add(Ui.Texto((i + 1).ToString(), "peldano__numero"));
                var textos = Ui.Caja("peldano__textos");
                textos.Add(Ui.Texto(peldano.titulo, "peldano__titulo"));
                textos.Add(Ui.Texto(peldano.Subtitulo, "peldano__detalle"));
                fila.Add(textos);
                fila.Add(Ui.Texto("Hecho", "insignia", "insignia--hecho"));
                fila.Add(Ui.Texto("Actual", "insignia", "insignia--actual"));
                fila.Add(Ui.Texto("Ir", "peldano__ir"));
                fila.RegisterCallback<ClickEvent>(_ => consola.IrAPeldano(indice));
                filasPeldano.Add(fila);
                jerarquia.Add(fila);
            }
            return jerarquia;
        }

        VisualElement CrearSeccionAjustes()
        {
            var seccion = Ui.Caja("seccion");
            seccion.Add(Ui.Texto("Cambia el peldaño actual sin cambiar de entorno", "seccion__nota"));

            altura = new Deslizante("Altura", 0f, 40f, 0.5f, v => Numero(v, "0.#") + " m");
            altura.alCambiar += v =>
            {
                alturaPendiente = v;
                MarcarPendiente();
                consola.Ordenar(new Comando(Accion.Altura) { valor = v });
            };
            altura.alSoltar += v => consola.Anotar(RegistroSesion.TipoAjuste, "Altura " + Numero(v, "0.#") + " m");
            seccion.Add(altura);

            barandas = new Interruptor("Barandas");
            barandas.alCambiar += activas =>
            {
                barandasPendientes = activas;
                MarcarPendiente();
                consola.Ordenar(new Comando(Accion.Barandas) { activo = activas }, RegistroSesion.TipoAjuste,
                    activas ? "Barandas activadas" : "Barandas retiradas");
            };
            seccion.Add(barandas);

            transparencia = new Deslizante("Transparencia del piso", 0f, 1f, 0.05f, v => Mathf.RoundToInt(v * 100f) + " %");
            transparencia.alCambiar += v =>
            {
                transparenciaPendiente = v;
                MarcarPendiente();
                consola.Ordenar(new Comando(Accion.Transparencia) { valor = v });
            };
            transparencia.alSoltar += v => consola.Anotar(RegistroSesion.TipoAjuste,
                "Transparencia " + Mathf.RoundToInt(v * 100f) + " % (" + Peldano.DescribirPiso(v) + ")");
            seccion.Add(transparencia);

            notaAjustes = Ui.Texto("", "texto-suave", "ajustes__nota");
            seccion.Add(notaAjustes);
            return seccion;
        }

        VisualElement CrearContenidoSuds()
        {
            var contenido = Ui.Caja("suds__contenido");
            contenido.Add(Ui.Texto("Lo que reporta el paciente, de 0 a 100", "seccion__nota"));
            var fichas = Ui.Caja("fichas");
            for (int valor = 0; valor <= 100; valor += 10)
            {
                int v = valor;
                var ficha = new Button(() => SeleccionarSuds(v)) { text = v.ToString(), focusable = false };
                ficha.AddToClassList("ficha-suds");
                // Al pasar el puntero se lee el ancla de ese valor; al salir vuelve la del valor elegido.
                ficha.RegisterCallback<PointerEnterEvent>(_ => MostrarAncla(v));
                ficha.RegisterCallback<PointerLeaveEvent>(_ => MostrarAncla(sudsSeleccionado));
                fichasSuds.Add(ficha);
                fichas.Add(ficha);
            }
            contenido.Add(fichas);
            anclaSuds = Ui.Texto("", "suds__ancla");
            contenido.Add(anclaSuds);
            MostrarAncla(-1);

            var pie = Ui.Caja("fila", "suds__pie");
            ultimoSuds = Ui.Texto("Sin registros en esta sesión", "texto-suave");
            pie.Add(ultimoSuds);
            pie.Add(Ui.Espaciador());
            registrar = Ui.Boton("Registrar", EstiloBoton.Primario, RegistrarSuds);
            registrar.SetEnabled(false);
            pie.Add(registrar);
            contenido.Add(pie);
            return contenido;
        }

        VisualElement CrearContenidoObservaciones()
        {
            var contenido = Ui.Caja("observaciones__contenido");
            contenido.Add(Ui.Texto("Lo que observa en el paciente. Cada nota queda en el registro con su tiempo.", "seccion__nota"));
            campoObservacion = new TextField { multiline = true };
            campoObservacion.AddToClassList("observacion__campo");
            contenido.Add(campoObservacion);

            var pie = Ui.Caja("fila", "suds__pie");
            pie.Add(Ui.Espaciador());
            anotar = Ui.Boton("Anotar", EstiloBoton.Primario, AnotarObservacion);
            pie.Add(anotar);
            contenido.Add(pie);

            sinObservaciones = Ui.Texto("", "texto-suave");
            contenido.Add(sinObservaciones);
            listaObservaciones = new ScrollView(ScrollViewMode.Vertical);
            listaObservaciones.AddToClassList("observaciones__lista");
            contenido.Add(listaObservaciones);
            return contenido;
        }

        // Acciones

        void AlternarPausa()
        {
            var estado = consola.Cliente.UltimoEstado;
            if (estado != null && estado.movimiento == EstadoMovimiento.Pausado)
                consola.Ordenar(new Comando(Accion.Reanudar), RegistroSesion.TipoRecorrido, "Reanudar");
            else
                consola.Ordenar(new Comando(Accion.Pausar), RegistroSesion.TipoRecorrido, "Pausar");
        }

        void SeleccionarSuds(int valor)
        {
            sudsSeleccionado = valor;
            for (int i = 0; i < fichasSuds.Count; i++)
                fichasSuds[i].EnableInClassList("ficha-suds--seleccionada", i * 10 == valor);
            // El botón dice el valor que va a registrar; sin valor elegido no se puede pulsar.
            registrar.text = valor >= 0 ? "Registrar " + valor : "Registrar";
            registrar.SetEnabled(valor >= 0);
            MostrarAncla(valor);
        }

        void MostrarAncla(int valor) =>
            anclaSuds.text = valor >= 0 ? valor + " · " + EscalaSuds.Ancla(valor) : "Elija el valor que mejor describe lo que reporta el paciente.";

        void RegistrarSuds()
        {
            if (sudsSeleccionado < 0) return;
            consola.RegistrarSuds(sudsSeleccionado);
            // Sin sesión en curso no se registró nada: la ficha elegida se conserva y la tarjeta sigue abierta.
            if (consola.Sesion == null || !consola.Sesion.Activa) return;
            SeleccionarSuds(-1);
            suds.Fijar(false);
            panel.Fijar(true);
        }

        void AnotarObservacion()
        {
            string texto = campoObservacion.value.Trim();
            if (texto.Length == 0 || consola.Sesion == null || !consola.Sesion.Activa) return;
            consola.Anotar(RegistroSesion.TipoObservacion, texto);
            campoObservacion.value = "";
        }

        /// <summary>Lista las observaciones de la sesión, la más reciente arriba. Solo agrega las nuevas.</summary>
        void RefrescarObservaciones(RegistroSesion sesion, bool haySesion)
        {
            campoObservacion.SetEnabled(haySesion);
            anotar.SetEnabled(haySesion && campoObservacion.value.Trim().Length > 0);

            if (observacionesDe != sesion)
            {
                observacionesDe = sesion;
                eventosRevisados = 0;
                listaObservaciones.Clear();
            }
            if (sesion != null)
            {
                for (; eventosRevisados < sesion.Eventos.Count; eventosRevisados++)
                {
                    var evento = sesion.Eventos[eventosRevisados];
                    if (evento.tipo != RegistroSesion.TipoObservacion) continue;
                    var fila = Ui.Caja("observacion__fila");
                    fila.Add(Ui.Texto(RegistroSesion.FormatoTiempo(evento.segundos), "observacion__tiempo"));
                    fila.Add(Ui.Texto(evento.detalle, "observacion__texto"));
                    listaObservaciones.Insert(0, fila);
                }
            }
            bool vacia = listaObservaciones.childCount == 0;
            sinObservaciones.text = haySesion ? "Sin observaciones en esta sesión." : "Inicie una sesión para anotar observaciones.";
            Ui.Mostrar(sinObservaciones, vacia || !haySesion);
            Ui.Mostrar(listaObservaciones, !vacia);
        }

        void MarcarPendiente() => pendienteDesde = Time.unscaledTime;

        void ReconstruirPuntos()
        {
            puntos.Clear();
            tarjetasPunto.Clear();
            var ruta = consola.Cargador.Ruta;
            metrosParadas = ruta != null ? ruta.ParadasMetros() : new float[0];
            if (ruta == null) return;
            for (int i = 0; i < ruta.CantidadParadas; i++)
            {
                int indice = i;
                var tarjeta = Ui.Caja("punto");
                tarjeta.Add(Ui.Texto((i + 1).ToString(), "peldano__numero"));
                tarjeta.Add(Ui.Texto(ruta.NombreParada(i), "punto__nombre"));
                var estado = Ui.Caja("punto__estado");
                estado.Add(Ui.Caja("punto__marca"));
                estado.Add(Ui.Texto("", "punto__estado-texto"));
                tarjeta.Add(estado);
                tarjeta.RegisterCallback<ClickEvent>(_ =>
                {
                    if (tarjeta.ClassListContains("punto--actual")) return;
                    consola.Ordenar(new Comando(Accion.IrAParada) { indice = indice }, RegistroSesion.TipoRecorrido,
                        "Mover a " + consola.Cargador.Ruta.NombreParada(indice));
                });
                tarjetasPunto.Add(tarjeta);
                puntos.Add(tarjeta);
            }
        }

        // Actualización (unas 15 veces por segundo)

        public void Refrescar()
        {
            var cliente = consola.Cliente;
            var estado = cliente.UltimoEstado;
            var sesion = consola.Sesion;
            bool conectado = cliente.Conectado && estado != null;

            // Barra superior: solo las acciones de la sesión (el estado del visor lo muestra ConsolaOperador)
            bool haySesion = sesion != null && sesion.Activa;
            cronometro.text = haySesion
                ? (string.IsNullOrEmpty(sesion.CodigoPaciente) ? "Prueba" : sesion.CodigoPaciente) + " · " + RegistroSesion.FormatoTiempo(sesion.Segundos)
                : "";
            Ui.Mostrar(cronometro, haySesion);
            Ui.Mostrar(finalizar, haySesion);
            Ui.Mostrar(elegirPaciente, !haySesion);
            Ui.Mostrar(sesionPrueba, !haySesion);
            Ui.Mostrar(avisoSinSesion, !haySesion);

            // Vista espejo
            bool hayImagen = conectado && !string.IsNullOrEmpty(estado.entorno) && consola.Cargador.EscenaActual == estado.entorno;
            Ui.Mostrar(sinSenal, !conectado);
            Ui.Mostrar(imagen, hayImagen);
            bool cargando = conectado && (estado.cargando || consola.Cargador.Cargando);
            Ui.Mostrar(pastillaVivo, !cargando);
            Ui.Mostrar(pastillaCarga, cargando);
            pastillaDerecha.text = conectado
                ? LugarActual(estado) + " · " + Numero(consola.AlturaPaciente(estado), "0.#") + " m · " + Mathf.RoundToInt(estado.hz) + " Hz"
                : "— Hz";

            RefrescarRecorrido(estado, conectado);
            RefrescarPeldanos();
            RefrescarAjustes(estado, conectado);
            RefrescarObservaciones(sesion, haySesion);

            ultimoSuds.text = sesion != null && sesion.SudsUltimo >= 0
                ? "Último: " + sesion.SudsUltimo + " · máximo " + sesion.SudsMaximo
                : "Sin registros en esta sesión";
        }

        void RefrescarRecorrido(EstadoVisor estado, bool conectado)
        {
            var ruta = consola.Cargador.Ruta;
            panel.CambiarTitulo("Recorrido · " + CatalogoEntornos.NombreVisible(consola.Cargador.EscenaActual));

            float distancia = conectado ? estado.distancia : 0f;
            float longitud = conectado ? estado.longitud : 0f;
            distanciaTexto.text = longitud > 0f ? Numero(distancia, "0.0") + " / " + Numero(longitud, "0.0") + " m" : "";
            progresoRelleno.style.width = Length.Percent(longitud > 0f ? Mathf.Clamp01(distancia / longitud) * 100f : 0f);
            Ui.Mostrar(progresoRelleno.parent, longitud > 0f);

            bool pausado = conectado && estado.movimiento == EstadoMovimiento.Pausado;
            botonPausa.text = pausado ? "Reanudar" : "Pausar";
            botonAvanzar.SetEnabled(conectado);
            botonPausa.SetEnabled(conectado && estado.movimiento != EstadoMovimiento.Detenido);
            botonRegresar.SetEnabled(conectado);
            botonFelicitar.SetEnabled(conectado);
            velocidad.Habilitar(conectado);
            if (conectado && Resolver(ref velocidadPendiente, estado.velocidadCrucero, 0.05f)) velocidad.Fijar(estado.velocidadCrucero);

            notaRecorrido.text = !conectado ? "Conecte el visor para mover al paciente."
                : tarjetasPunto.Count < 2 ? "Este entorno no tiene recorrido. Elija un peldaño en la pestaña Peldaños."
                : "";
            Ui.Mostrar(notaRecorrido, notaRecorrido.text.Length > 0);

            if (ruta == null || !conectado) return;
            int actual = ParadaActual(estado, metrosParadas);
            for (int i = 0; i < tarjetasPunto.Count && i < metrosParadas.Length; i++)
            {
                float metros = metrosParadas[i];
                bool esActual = i == actual;
                bool esDestino = estado.paradaDestino == i && estado.movimiento != EstadoMovimiento.Detenido;
                bool visitado = !esActual && distancia > metros + 0.3f;
                var tarjeta = tarjetasPunto[i];
                tarjeta.EnableInClassList("punto--actual", esActual);
                tarjeta.EnableInClassList("punto--visitado", visitado);
                tarjeta.EnableInClassList("punto--siguiente", !esActual && !visitado);
                tarjeta.Q<Label>(className: "punto__estado-texto").text =
                    esActual ? "Paciente aquí" : esDestino ? "En camino…" : visitado ? "Visitado" : "Mover aquí";
            }
        }

        void RefrescarPeldanos()
        {
            for (int i = 0; i < filasPeldano.Count; i++)
            {
                bool actual = consola.PeldanoActual == i;
                filasPeldano[i].EnableInClassList("peldano--actual", actual);
                filasPeldano[i].EnableInClassList("peldano--hecho", !actual && consola.PeldanosVisitados.Contains(i));
            }
        }

        void RefrescarAjustes(EstadoVisor estado, bool conectado)
        {
            var parametros = consola.Cargador.Parametros;
            bool hayEntorno = conectado && parametros != null && !estado.cargando;

            altura.Habilitar(hayEntorno && parametros.PermiteAltura);
            barandas.Habilitar(hayEntorno && parametros.PermiteBarandas);
            transparencia.Habilitar(hayEntorno && parametros.PermiteTransparencia);

            // Un cambio de entorno o de peldaño descarta en el visor lo que se había pedido antes.
            if ((conectado && estado.cargando) || Time.unscaledTime - pendienteDesde > SegundosMaxPendiente)
            {
                alturaPendiente = transparenciaPendiente = velocidadPendiente = null;
                barandasPendientes = null;
            }

            if (hayEntorno)
            {
                if (parametros != rangoDe)
                {
                    rangoDe = parametros;
                    altura.CambiarRango(parametros.AlturaMinima, parametros.AlturaMaxima, 0.5f);
                }
                if (Resolver(ref alturaPendiente, estado.altura, 0.05f)) altura.Fijar(estado.altura);
                if (Resolver(ref transparenciaPendiente, estado.transparencia, 0.01f)) transparencia.Fijar(estado.transparencia);
                if (barandasPendientes.HasValue && barandasPendientes.Value == estado.barandas) barandasPendientes = null;
                if (!barandasPendientes.HasValue) barandas.Fijar(estado.barandas);
            }

            notaAjustes.text = !conectado ? "Conecte el visor para ajustar los parámetros."
                : estado.emergencia ? "Pausa de emergencia activa: el paciente está en la zona de calma. Elija un peldaño para continuar."
                : parametros == null ? "Cargando entorno…"
                : alturaPendiente.HasValue ? "La altura cambia de forma gradual (actual " + Numero(estado.altura, "0.#") + " m)."
                : "";
        }

        /// <summary>
        /// true si el control debe mostrar el valor del visor. Mientras haya un pedido sin
        /// confirmar, el control sigue mostrando lo que pidió el operador.
        /// </summary>
        static bool Resolver(ref float? pendiente, float delVisor, float tolerancia)
        {
            if (pendiente.HasValue && Mathf.Abs(pendiente.Value - delVisor) <= tolerancia) pendiente = null;
            return !pendiente.HasValue;
        }

        string LugarActual(EstadoVisor estado)
        {
            var ruta = consola.Cargador.Ruta;
            int actual = ruta != null ? ParadaActual(estado, metrosParadas) : -1;
            return actual >= 0 ? ruta.NombreParada(actual) : CatalogoEntornos.NombreVisible(estado.entorno);
        }

        /// <summary>Parada donde está el paciente (a menos de 35 cm), o -1 si está entre paradas.</summary>
        static int ParadaActual(EstadoVisor estado, float[] metros)
        {
            for (int i = 0; i < metros.Length; i++)
                if (Mathf.Abs(estado.distancia - metros[i]) < 0.35f) return i;
            return -1;
        }

        public static string Numero(float valor, string formato) =>
            valor.ToString(formato, CultureInfo.InvariantCulture).Replace('.', ',');
    }
}
