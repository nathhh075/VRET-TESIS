using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace VRET
{
    /// <summary>
    /// Pantalla principal del operador durante la sesión:
    ///   izquierda — vista espejo del paciente y recorrido (puntos, avanzar/pausar, velocidad);
    ///   derecha   — jerarquía de exposición (peldaños), ajuste fino de parámetros y SUDS.
    /// </summary>
    public class PantallaSesion
    {
        const float SegundosMaxPendiente = 15f;

        readonly ConsolaOperador consola;
        public readonly VisualElement Raiz;

        // Encabezado
        Label titulo, subtitulo, cronometro;
        EstadoVisorUI estadoVisor;
        Button finalizar;
        VisualElement avisoSinSesion;

        // Vista espejo
        Image imagen;
        VisualElement sinSenal;
        Label pastillaDerecha, pastillaCarga;

        // Recorrido
        Label tituloRecorrido, distanciaTexto;
        VisualElement progresoRelleno, puntos;
        Button botonAvanzar, botonPausa, botonRegresar;
        Deslizante velocidad;
        readonly List<VisualElement> tarjetasPunto = new List<VisualElement>();
        float[] metrosParadas = new float[0];

        // Jerarquía y ajustes
        readonly List<VisualElement> filasPeldano = new List<VisualElement>();
        Deslizante altura, transparencia;
        Interruptor barandas;
        Label notaAjustes;
        ParametrosEntorno rangoDe;   // entorno cuyo rango de altura muestra el deslizante

        // SUDS
        readonly List<Button> fichasSuds = new List<Button>();
        int sudsSeleccionado = -1;
        Label ultimoSuds;

        // Valores que pidió el operador y que el visor todavía no confirma (la altura cambia de a poco).
        float? alturaPendiente, transparenciaPendiente, velocidadPendiente;
        bool? barandasPendientes;
        float pendienteDesde;

        public PantallaSesion(ConsolaOperador consola)
        {
            this.consola = consola;
            Raiz = Ui.Caja("pantalla", "pantalla--sesion");
            Raiz.Add(CrearEncabezado());

            avisoSinSesion = CrearAvisoSinSesion();
            Raiz.Add(avisoSinSesion);

            // Izquierda: lo que se observa (vista espejo) y, debajo, recorrido y SUDS.
            // Derecha: lo que se decide (peldaño y ajuste fino).
            var cuerpo = Ui.Caja("sesion__cuerpo");
            var izquierda = Ui.Caja("sesion__izquierda");
            izquierda.Add(CrearVistaEspejo());
            var inferior = Ui.Caja("sesion__inferior");
            inferior.Add(CrearRecorrido());
            inferior.Add(CrearSuds());
            izquierda.Add(inferior);
            cuerpo.Add(izquierda);

            var derecha = new ScrollView(ScrollViewMode.Vertical);
            derecha.AddToClassList("sesion__derecha");
            derecha.Add(CrearJerarquia());
            derecha.Add(CrearAjustes());
            cuerpo.Add(derecha);
            Raiz.Add(cuerpo);

            consola.Cargador.alCambiarEntorno += _ => ReconstruirPuntos();
        }

        // ─────────────── Construcción ───────────────

        VisualElement CrearEncabezado()
        {
            var encabezado = Ui.Caja("encabezado");
            var textos = Ui.Caja("encabezado__textos");
            titulo = Ui.Texto("Sesión", "encabezado__titulo");
            subtitulo = Ui.Texto("", "encabezado__subtitulo");
            textos.Add(titulo);
            textos.Add(subtitulo);
            encabezado.Add(textos);

            cronometro = Ui.Texto("00:00", "cronometro");
            encabezado.Add(cronometro);
            encabezado.Add(Ui.Espaciador());

            estadoVisor = new EstadoVisorUI();
            encabezado.Add(estadoVisor);

            finalizar = Ui.Boton("Finalizar sesión", EstiloBoton.Secundario, consola.FinalizarSesion);
            encabezado.Add(finalizar);

            var emergencia = new Button(consola.Emergencia) { focusable = false };
            emergencia.AddToClassList("emergencia");
            emergencia.Add(Ui.IconoPausa("emergencia__icono"));
            emergencia.Add(Ui.Texto("Pausa de emergencia", "emergencia__texto"));
            emergencia.Add(Ui.Texto("ESPACIO", "emergencia__tecla"));
            encabezado.Add(emergencia);
            return encabezado;
        }

        VisualElement CrearAvisoSinSesion()
        {
            var aviso = new Alerta(TipoAlerta.Info, "No hay una sesión en curso",
                "Puede controlar el visor, pero las acciones no quedan registradas hasta que inicie una sesión.");
            aviso.AddToClassList("sesion__aviso");
            var acciones = Ui.Caja("alerta__acciones");
            acciones.Add(Ui.Boton("Elegir paciente", EstiloBoton.Primario, () => consola.MostrarVista(ConsolaOperador.Vista.Pacientes), pequeno: true));
            acciones.Add(Ui.Boton("Sesión de prueba", EstiloBoton.Secundario, () => consola.IniciarSesion(null), pequeno: true));
            aviso.Add(acciones);
            return aviso;
        }

        VisualElement CrearVistaEspejo()
        {
            var vista = Ui.Caja("vista");
            imagen = new Image { scaleMode = ScaleMode.ScaleAndCrop, image = consola.Camara != null ? consola.Camara.Textura : null };
            imagen.AddToClassList("vista__imagen");
            vista.Add(imagen);

            sinSenal = Ui.Caja("vista__sin-senal");
            var icono = Ui.Caja("vista__icono-sin-senal");
            icono.Add(Ui.Caja("vista__icono-tachado"));
            sinSenal.Add(icono);
            sinSenal.Add(Ui.Texto("Sin señal del visor", "vista__sin-senal-titulo"));
            sinSenal.Add(Ui.Texto("Encienda el visor en la misma red Wi-Fi. La consola lo encuentra sola.", "vista__sin-senal-texto"));
            vista.Add(sinSenal);

            var izquierda = Ui.Texto("Vista del paciente · en vivo", "vista__pastilla", "vista__pastilla--izquierda");
            pastillaDerecha = Ui.Texto("— Hz", "vista__pastilla", "vista__pastilla--derecha");
            pastillaCarga = Ui.Texto("Cambiando de entorno…", "vista__pastilla", "vista__pastilla--centro");
            vista.Add(izquierda);
            vista.Add(pastillaDerecha);
            vista.Add(pastillaCarga);
            return vista;
        }

        VisualElement CrearRecorrido()
        {
            var tarjeta = Ui.Tarjeta();
            tarjeta.AddToClassList("recorrido");

            var cabecera = Ui.Caja("tarjeta__cabecera", "fila");
            tituloRecorrido = Ui.Texto("Recorrido", "tarjeta__titulo");
            cabecera.Add(tituloRecorrido);
            cabecera.Add(Ui.Espaciador());
            distanciaTexto = Ui.Texto("", "texto-suave");
            cabecera.Add(distanciaTexto);
            tarjeta.Add(cabecera);

            var progreso = Ui.Caja("progreso");
            progresoRelleno = Ui.Caja("progreso__relleno");
            progreso.Add(progresoRelleno);
            tarjeta.Add(progreso);

            puntos = Ui.Caja("puntos");
            tarjeta.Add(puntos);

            var controles = Ui.Caja("fila", "recorrido__controles");
            botonAvanzar = Ui.Boton("Avanzar", EstiloBoton.Primario, () =>
                consola.Ordenar(new Comando(Accion.Avanzar), RegistroSesion.TipoRecorrido, "Avanzar"));
            botonPausa = Ui.Boton("Pausar", EstiloBoton.Secundario, AlternarPausa);
            botonRegresar = Ui.Boton("Regresar", EstiloBoton.Secundario, () =>
                consola.Ordenar(new Comando(Accion.Regresar), RegistroSesion.TipoRecorrido, "Regresar al inicio de la ruta"));
            controles.Add(botonAvanzar);
            controles.Add(botonPausa);
            controles.Add(botonRegresar);
            controles.Add(Ui.Espaciador());
            controles.Add(Ui.Boton("Recalibrar", EstiloBoton.Fantasma, () =>
                consola.Ordenar(new Comando(Accion.Calibrar), RegistroSesion.TipoRecorrido, "Recalibrar posición del paciente")));
            tarjeta.Add(controles);

            velocidad = new Deslizante("Velocidad", 0.2f, 3f, 0.1f, v => Numero(v, "0.0") + " m/s");
            velocidad.AddToClassList("recorrido__velocidad");
            velocidad.alCambiar += v => { velocidadPendiente = v; MarcarPendiente(); consola.Ordenar(new Comando(Accion.Velocidad) { valor = v }); };
            velocidad.alSoltar += v => consola.Anotar(RegistroSesion.TipoAjuste, "Velocidad " + Numero(v, "0.0") + " m/s");
            velocidad.Fijar(1f);
            tarjeta.Add(velocidad);
            return tarjeta;
        }

        VisualElement CrearJerarquia()
        {
            var tarjeta = Ui.Tarjeta("Jerarquía de exposición", "Elija el peldaño que verá el paciente");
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
                fila.Add(Ui.Espaciador());
                fila.Add(Ui.Texto("Hecho", "insignia", "insignia--hecho"));
                fila.Add(Ui.Texto("Actual", "insignia", "insignia--actual"));
                fila.Add(Ui.Texto("Ir a este peldaño", "peldano__ir"));
                fila.RegisterCallback<ClickEvent>(_ => consola.IrAPeldano(indice));
                filasPeldano.Add(fila);
                tarjeta.Add(fila);
            }
            return tarjeta;
        }

        VisualElement CrearAjustes()
        {
            var tarjeta = Ui.Tarjeta("Ajuste fino", "Cambia el peldaño actual sin cambiar de entorno");

            altura = new Deslizante("Altura", 0f, 40f, 0.5f, v => Numero(v, "0.#") + " m");
            altura.alCambiar += v =>
            {
                alturaPendiente = v;
                MarcarPendiente();
                consola.Ordenar(new Comando(Accion.Altura) { valor = v });
            };
            altura.alSoltar += v => consola.Anotar(RegistroSesion.TipoAjuste, "Altura " + Numero(v, "0.#") + " m");
            tarjeta.Add(altura);

            barandas = new Interruptor("Barandas");
            barandas.alCambiar += activas =>
            {
                barandasPendientes = activas;
                MarcarPendiente();
                consola.Ordenar(new Comando(Accion.Barandas) { activo = activas }, RegistroSesion.TipoAjuste,
                    activas ? "Barandas activadas" : "Barandas retiradas");
            };
            tarjeta.Add(barandas);

            transparencia = new Deslizante("Transparencia del piso", 0f, 1f, 0.05f, v => Mathf.RoundToInt(v * 100f) + " %");
            transparencia.alCambiar += v =>
            {
                transparenciaPendiente = v;
                MarcarPendiente();
                consola.Ordenar(new Comando(Accion.Transparencia) { valor = v });
            };
            transparencia.alSoltar += v => consola.Anotar(RegistroSesion.TipoAjuste,
                "Transparencia " + Mathf.RoundToInt(v * 100f) + " % (" + Peldano.DescribirPiso(v) + ")");
            tarjeta.Add(transparencia);

            notaAjustes = Ui.Texto("", "texto-suave", "ajustes__nota");
            tarjeta.Add(notaAjustes);
            return tarjeta;
        }

        VisualElement CrearSuds()
        {
            var tarjeta = Ui.Tarjeta("Malestar (SUDS)", "Lo que reporta el paciente, de 0 a 100");
            tarjeta.AddToClassList("suds");
            var fichas = Ui.Caja("fichas");
            for (int valor = 0; valor <= 100; valor += 10)
            {
                int v = valor;
                var ficha = new Button(() => SeleccionarSuds(v)) { text = v.ToString(), focusable = false };
                ficha.AddToClassList("ficha-suds");
                fichasSuds.Add(ficha);
                fichas.Add(ficha);
            }
            tarjeta.Add(fichas);

            var pie = Ui.Caja("fila", "suds__pie");
            ultimoSuds = Ui.Texto("Sin registros en esta sesión", "texto-suave");
            pie.Add(ultimoSuds);
            pie.Add(Ui.Espaciador());
            pie.Add(Ui.Boton("Registrar", EstiloBoton.Primario, RegistrarSuds, pequeno: true));
            tarjeta.Add(pie);
            return tarjeta;
        }

        // ─────────────── Acciones ───────────────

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
        }

        void RegistrarSuds()
        {
            if (sudsSeleccionado < 0)
            {
                consola.Avisar(TipoAlerta.Advertencia, "Elija un valor SUDS", "Toque una de las fichas de 0 a 100 y luego Registrar.");
                return;
            }
            consola.RegistrarSuds(sudsSeleccionado);
            SeleccionarSuds(-1);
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
                tarjeta.Add(Ui.Texto("PUNTO " + (i + 1), "punto__etiqueta"));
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

        // ─────────────── Actualización (unas 15 veces por segundo) ───────────────

        public void Refrescar()
        {
            var cliente = consola.Cliente;
            var estado = cliente.UltimoEstado;
            var sesion = consola.Sesion;
            bool conectado = cliente.Conectado && estado != null;

            // Encabezado
            bool haySesion = sesion != null && sesion.Activa;
            titulo.text = haySesion ? "Sesión · " + sesion.CodigoPaciente : "Sesión";
            subtitulo.text = haySesion
                ? (consola.PacienteActual != null ? consola.PacienteActual.edad + " años · sesión " + (consola.PacienteActual.sesiones + 1) : "Sesión de prueba (sin paciente)")
                : "Sin sesión activa";
            cronometro.text = haySesion ? RegistroSesion.FormatoTiempo(sesion.Segundos) : "--:--";
            Ui.Mostrar(cronometro, haySesion);
            Ui.Mostrar(finalizar, haySesion);
            Ui.Mostrar(avisoSinSesion, !haySesion);
            estadoVisor.Fijar(cliente);

            // Vista espejo
            bool hayImagen = conectado && !string.IsNullOrEmpty(estado.entorno) && consola.Cargador.EscenaActual == estado.entorno;
            Ui.Mostrar(sinSenal, !conectado);
            Ui.Mostrar(imagen, hayImagen);
            Ui.Mostrar(pastillaCarga, conectado && (estado.cargando || consola.Cargador.Cargando));
            pastillaDerecha.text = conectado
                ? LugarActual(estado) + " · " + Numero(estado.altura, "0.#") + " m · " + Mathf.RoundToInt(estado.hz) + " Hz"
                : "— Hz";

            RefrescarRecorrido(estado, conectado);
            RefrescarPeldanos();
            RefrescarAjustes(estado, conectado);

            ultimoSuds.text = sesion != null && sesion.SudsUltimo >= 0
                ? "Último: " + sesion.SudsUltimo + " · máximo " + sesion.SudsMaximo
                : "Sin registros en esta sesión";
        }

        void RefrescarRecorrido(EstadoVisor estado, bool conectado)
        {
            var ruta = consola.Cargador.Ruta;
            tituloRecorrido.text = "Recorrido · " + CatalogoEntornos.NombreVisible(consola.Cargador.EscenaActual);

            float distancia = conectado ? estado.distancia : 0f;
            float longitud = conectado ? estado.longitud : 0f;
            distanciaTexto.text = longitud > 0f ? Numero(distancia, "0.0") + " / " + Numero(longitud, "0.0") + " m" : "";
            progresoRelleno.style.width = Length.Percent(longitud > 0f ? Mathf.Clamp01(distancia / longitud) * 100f : 0f);

            bool pausado = conectado && estado.movimiento == EstadoMovimiento.Pausado;
            botonPausa.text = pausado ? "Reanudar" : "Pausar";
            botonAvanzar.SetEnabled(conectado);
            botonPausa.SetEnabled(conectado && estado.movimiento != EstadoMovimiento.Detenido);
            botonRegresar.SetEnabled(conectado);
            velocidad.Habilitar(conectado);
            if (conectado && Resolver(ref velocidadPendiente, estado.velocidadCrucero, 0.05f)) velocidad.Fijar(estado.velocidadCrucero);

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
                    esActual ? "Paciente aquí" : esDestino ? "En camino…" : visitado ? "Visitado" : "Mover aquí →";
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

            if (Time.unscaledTime - pendienteDesde > SegundosMaxPendiente)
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
