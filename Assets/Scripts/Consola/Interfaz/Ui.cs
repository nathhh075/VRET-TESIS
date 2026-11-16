using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace VRET
{
    public enum EstiloBoton { Primario, Secundario, Peligro, Fantasma }
    public enum TipoAlerta { Info, Exito, Advertencia, Error }

    /// <summary>
    /// Fábrica de elementos con las clases de Consola.uss. Cada componente del sistema de
    /// diseño de Figma (Botón, Interruptor, Ajuste, Ficha SUDS, Estado del visor, Alerta…)
    /// tiene aquí su equivalente.
    /// </summary>
    public static class Ui
    {
        public static VisualElement Caja(params string[] clases)
        {
            var caja = new VisualElement();
            foreach (var clase in clases) caja.AddToClassList(clase);
            return caja;
        }

        public static Label Texto(string texto, params string[] clases)
        {
            var etiqueta = new Label(texto);
            foreach (var clase in clases) etiqueta.AddToClassList(clase);
            return etiqueta;
        }

        /// <summary>Botón · 4 estilos. No toma el foco, para que la barra espaciadora quede libre para la emergencia.</summary>
        public static Button Boton(string texto, EstiloBoton estilo, Action alClic, bool pequeno = false)
        {
            var boton = new Button(alClic) { text = texto, focusable = false };
            boton.AddToClassList("boton");
            boton.AddToClassList(estilo switch
            {
                EstiloBoton.Primario => "boton--primario",
                EstiloBoton.Peligro => "boton--peligro",
                EstiloBoton.Fantasma => "boton--fantasma",
                _ => "boton--secundario"
            });
            if (pequeno) boton.AddToClassList("boton--pequeno");
            return boton;
        }

        /// <summary>Tarjeta blanca con título opcional. Devuelve la tarjeta; el contenido se agrega con Add.</summary>
        public static VisualElement Tarjeta(string titulo = null, string subtitulo = null)
        {
            var tarjeta = Caja("tarjeta");
            if (!string.IsNullOrEmpty(titulo))
            {
                var cabecera = Caja("tarjeta__cabecera");
                cabecera.Add(Texto(titulo, "tarjeta__titulo"));
                if (!string.IsNullOrEmpty(subtitulo)) cabecera.Add(Texto(subtitulo, "tarjeta__subtitulo"));
                tarjeta.Add(cabecera);
            }
            return tarjeta;
        }

        public static VisualElement Espaciador() => Caja("espaciador");

        public static void Mostrar(VisualElement elemento, bool visible) =>
            elemento.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;

        /// <summary>Campo de texto con etiqueta encima.</summary>
        public static TextField Campo(string etiqueta, VisualElement contenedor)
        {
            var grupo = Caja("campo");
            grupo.Add(Texto(etiqueta, "campo__etiqueta"));
            var campo = new TextField();
            campo.AddToClassList("campo__entrada");
            grupo.Add(campo);
            contenedor.Add(grupo);
            return campo;
        }

        /// <summary>Ícono de pausa (dos barras) hecho con elementos, sin depender de la fuente.</summary>
        public static VisualElement IconoPausa(string clase)
        {
            var icono = Caja(clase);
            icono.Add(Caja(clase + "-barra"));
            icono.Add(Caja(clase + "-barra"));
            return icono;
        }
    }

    /// <summary>Interruptor · clic alterna el estado ("Barandas — Activado ●").</summary>
    public class Interruptor : VisualElement
    {
        readonly Label estado;
        bool valor;
        bool habilitado = true;

        public event Action<bool> alCambiar;
        public bool Valor => valor;

        public Interruptor(string etiqueta)
        {
            AddToClassList("interruptor");
            Add(Ui.Texto(etiqueta, "interruptor__etiqueta"));
            Add(Ui.Espaciador());
            estado = Ui.Texto("", "interruptor__estado");
            Add(estado);
            var pista = Ui.Caja("interruptor__pista");
            pista.Add(Ui.Caja("interruptor__perilla"));
            Add(pista);

            RegisterCallback<ClickEvent>(_ =>
            {
                if (!habilitado) return;
                Fijar(!valor);
                alCambiar?.Invoke(valor);
            });
            Fijar(false);
        }

        /// <summary>Cambia el valor mostrado sin avisar a nadie (p. ej. al llegar la telemetría).</summary>
        public void Fijar(bool nuevo)
        {
            valor = nuevo;
            EnableInClassList("interruptor--activo", valor);
            estado.text = valor ? "Activado" : "Desactivado";
        }

        public void Habilitar(bool si)
        {
            habilitado = si;
            EnableInClassList("interruptor--deshabilitado", !si);
        }
    }

    /// <summary>
    /// Ajuste fino: etiqueta, valor, pista con relleno y perilla, y el rango debajo.
    /// alCambiar se dispara mientras se arrastra; alSoltar, una vez al soltar (para el registro).
    /// </summary>
    public class Deslizante : VisualElement
    {
        readonly Label valorTexto;
        readonly Label rangoTexto;
        readonly VisualElement area;
        readonly VisualElement relleno;
        readonly VisualElement perilla;
        readonly Func<float, string> formato;
        float minimo, maximo, paso;
        float valor;
        bool arrastrando;
        bool habilitado = true;

        public event Action<float> alCambiar;
        public event Action<float> alSoltar;
        public float Valor => valor;
        public bool Arrastrando => arrastrando;

        public Deslizante(string etiqueta, float minimo, float maximo, float paso, Func<float, string> formato)
        {
            this.formato = formato;
            AddToClassList("ajuste");

            var cabecera = Ui.Caja("ajuste__cabecera");
            cabecera.Add(Ui.Texto(etiqueta, "ajuste__etiqueta"));
            cabecera.Add(Ui.Espaciador());
            valorTexto = Ui.Texto("", "ajuste__valor");
            cabecera.Add(valorTexto);
            Add(cabecera);

            area = Ui.Caja("ajuste__area");
            var pista = Ui.Caja("ajuste__pista");
            relleno = Ui.Caja("ajuste__relleno");
            pista.Add(relleno);
            area.Add(pista);
            perilla = Ui.Caja("ajuste__perilla");
            area.Add(perilla);
            Add(area);

            rangoTexto = Ui.Texto("", "ajuste__rango");
            Add(rangoTexto);

            area.RegisterCallback<PointerDownEvent>(AlPresionar);
            area.RegisterCallback<PointerMoveEvent>(AlMover);
            area.RegisterCallback<PointerUpEvent>(AlLevantar);
            area.RegisterCallback<PointerCaptureOutEvent>(_ => arrastrando = false);
            area.RegisterCallback<GeometryChangedEvent>(_ => Dibujar());

            CambiarRango(minimo, maximo, paso);
        }

        public void CambiarRango(float nuevoMinimo, float nuevoMaximo, float nuevoPaso)
        {
            minimo = nuevoMinimo;
            maximo = Mathf.Max(nuevoMaximo, nuevoMinimo + 0.0001f);
            paso = nuevoPaso;
            rangoTexto.text = "Rango " + formato(minimo) + " – " + formato(maximo);
            Fijar(valor);
        }

        /// <summary>Muestra un valor sin disparar eventos. Se ignora mientras el operador arrastra.</summary>
        public void Fijar(float nuevo)
        {
            if (arrastrando) return;
            valor = Mathf.Clamp(nuevo, minimo, maximo);
            Dibujar();
        }

        public void Habilitar(bool si)
        {
            habilitado = si;
            EnableInClassList("ajuste--deshabilitado", !si);
        }

        void Dibujar()
        {
            float t = Mathf.InverseLerp(minimo, maximo, valor);
            relleno.style.width = Length.Percent(t * 100f);
            perilla.style.left = Length.Percent(t * 100f);
            valorTexto.text = formato(valor);
        }

        void AlPresionar(PointerDownEvent evento)
        {
            if (!habilitado || evento.button != 0) return;
            arrastrando = true;
            area.CapturePointer(evento.pointerId);
            Mover(evento.position);
            evento.StopPropagation();
        }

        void AlMover(PointerMoveEvent evento)
        {
            if (arrastrando && area.HasPointerCapture(evento.pointerId)) Mover(evento.position);
        }

        void AlLevantar(PointerUpEvent evento)
        {
            if (!arrastrando) return;
            arrastrando = false;
            if (area.HasPointerCapture(evento.pointerId)) area.ReleasePointer(evento.pointerId);
            alSoltar?.Invoke(valor);
        }

        void Mover(Vector2 posicionPanel)
        {
            float ancho = area.layout.width;
            if (ancho <= 0f) return;
            float t = Mathf.Clamp01(area.WorldToLocal(posicionPanel).x / ancho);
            float nuevo = Mathf.Lerp(minimo, maximo, t);
            if (paso > 0f) nuevo = Mathf.Clamp(Mathf.Round((nuevo - minimo) / paso) * paso + minimo, minimo, maximo);
            if (Mathf.Approximately(nuevo, valor)) return;
            valor = nuevo;
            Dibujar();
            alCambiar?.Invoke(valor);
        }
    }

    /// <summary>Estado del visor · Conectado / Buscando / Desconectado.</summary>
    public class EstadoVisorUI : VisualElement
    {
        readonly Label texto;

        public EstadoVisorUI()
        {
            AddToClassList("estado-visor");
            Add(Ui.Caja("estado-visor__punto"));
            texto = Ui.Texto("", "estado-visor__texto");
            Add(texto);
        }

        public void Fijar(ClienteConsola cliente)
        {
            bool conectado = cliente.Estado == ClienteConsola.Fase.Conectado;
            // Rojo si se perdió la conexión o el operador desconectó; ámbar mientras busca o conecta.
            bool desconectado = cliente.Estado == ClienteConsola.Fase.Buscando &&
                                (!cliente.AutoConectar || !string.IsNullOrEmpty(cliente.UltimoError));

            EnableInClassList("estado-visor--conectado", conectado);
            EnableInClassList("estado-visor--desconectado", desconectado);

            if (conectado)
                texto.text = "Visor conectado" + (cliente.LatenciaMs >= 0f ? " · " + Mathf.RoundToInt(cliente.LatenciaMs) + " ms" : "");
            else if (cliente.Estado == ClienteConsola.Fase.Conectando)
                texto.text = "Conectando…";
            else
                texto.text = desconectado ? "Visor desconectado" : "Buscando visor…";
        }
    }

    /// <summary>Alerta · Info / Éxito / Advertencia / Error.</summary>
    public class Alerta : VisualElement
    {
        public Alerta(TipoAlerta tipo, string titulo, string mensaje, Action alCerrar = null)
        {
            AddToClassList("alerta");
            AddToClassList(tipo switch
            {
                TipoAlerta.Exito => "alerta--exito",
                TipoAlerta.Advertencia => "alerta--advertencia",
                TipoAlerta.Error => "alerta--error",
                _ => "alerta--info"
            });

            var icono = Ui.Caja("alerta__icono");
            icono.Add(Ui.Texto(tipo switch
            {
                TipoAlerta.Exito => "✓",
                TipoAlerta.Advertencia => "!",
                TipoAlerta.Error => "×",
                _ => "i"
            }, "alerta__simbolo"));
            Add(icono);

            var textos = Ui.Caja("alerta__textos");
            textos.Add(Ui.Texto(titulo, "alerta__titulo"));
            if (!string.IsNullOrEmpty(mensaje)) textos.Add(Ui.Texto(mensaje, "alerta__mensaje"));
            Add(textos);

            if (alCerrar != null)
            {
                var cerrar = Ui.Boton("Cerrar", EstiloBoton.Fantasma, alCerrar, pequeno: true);
                cerrar.AddToClassList("alerta__cerrar");
                Add(cerrar);
            }
        }
    }

    /// <summary>
    /// Sección plegable: cabecera con título, subtítulo y botón +/−. Un clic en la cabecera
    /// la abre o la cierra. El contenido se agrega a Cuerpo.
    /// </summary>
    public class Colapsable : VisualElement
    {
        readonly Label titulo;
        readonly Label alternar;
        public readonly VisualElement Cuerpo;

        public bool Abierto { get; private set; }

        public Colapsable(string tituloTexto, string subtitulo, bool abierto, params string[] clases)
        {
            AddToClassList("colapsable");
            foreach (var clase in clases) AddToClassList(clase);

            var cabecera = Ui.Caja("colapsable__cabecera");
            var textos = Ui.Caja("colapsable__textos");
            titulo = Ui.Texto(tituloTexto, "colapsable__titulo");
            textos.Add(titulo);
            if (!string.IsNullOrEmpty(subtitulo)) textos.Add(Ui.Texto(subtitulo, "colapsable__subtitulo"));
            cabecera.Add(textos);
            cabecera.Add(Ui.Espaciador());
            alternar = Ui.Texto("", "colapsable__alternar");
            cabecera.Add(alternar);
            cabecera.RegisterCallback<ClickEvent>(_ => Fijar(!Abierto));
            Add(cabecera);

            Cuerpo = Ui.Caja("colapsable__cuerpo");
            Add(Cuerpo);
            Fijar(abierto);
        }

        public void Fijar(bool abierto)
        {
            Abierto = abierto;
            EnableInClassList("colapsable--abierto", abierto);
            EnableInClassList("colapsable--cerrado", !abierto);
            alternar.text = abierto ? "−" : "+";
        }

        public void CambiarTitulo(string texto) => titulo.text = texto;
    }

    /// <summary>Alertas flotantes, debajo de la barra superior, que desaparecen solas.</summary>
    public class PilaAlertas : VisualElement
    {
        public PilaAlertas()
        {
            AddToClassList("alertas");
            pickingMode = PickingMode.Ignore;
        }

        public void Mostrar(TipoAlerta tipo, string titulo, string mensaje, float segundos = 5f)
        {
            Alerta alerta = null;
            alerta = new Alerta(tipo, titulo, mensaje, () => alerta.RemoveFromHierarchy());
            Insert(0, alerta);
            while (childCount > 4) RemoveAt(childCount - 1);
            alerta.schedule.Execute(() => alerta.RemoveFromHierarchy()).StartingIn((long)(segundos * 1000));
        }
    }
}
