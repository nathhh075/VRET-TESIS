using UnityEngine;
using UnityEngine.UIElements;

namespace VRET
{
    /// <summary>Registro temporal de la sesión: resumen, lista de eventos y exportación a CSV.</summary>
    public class PantallaRegistro
    {
        readonly ConsolaOperador consola;
        public readonly VisualElement Raiz;

        Label subtitulo, duracion, sudsInicial, sudsMaximo, sudsUltimo, peldanoMaximo;
        VisualElement filas, vacio, resumen, tabla;
        Button guardar;
        RegistroSesion mostrada;
        int eventosMostrados;

        public PantallaRegistro(ConsolaOperador consola)
        {
            this.consola = consola;
            Raiz = Ui.Caja("pantalla", "pantalla--registro");

            var encabezado = Ui.Caja("encabezado");
            var textos = Ui.Caja("encabezado__textos");
            textos.Add(Ui.Texto("Registro de la sesión", "encabezado__titulo"));
            subtitulo = Ui.Texto("", "encabezado__subtitulo");
            textos.Add(subtitulo);
            encabezado.Add(textos);
            encabezado.Add(Ui.Espaciador());
            encabezado.Add(Ui.Boton("Abrir carpeta", EstiloBoton.Fantasma, AbrirCarpeta));
            guardar = Ui.Boton("Guardar CSV", EstiloBoton.Secundario, Guardar);
            encabezado.Add(guardar);
            Raiz.Add(encabezado);

            resumen = Ui.Caja("resumen");
            duracion = Dato("Duración");
            sudsInicial = Dato("SUDS inicial");
            sudsMaximo = Dato("SUDS máximo");
            sudsUltimo = Dato("SUDS último");
            peldanoMaximo = Dato("Peldaño máximo");
            Raiz.Add(resumen);

            tabla = Ui.Tarjeta();
            tabla.AddToClassList("tabla");
            var cabecera = Ui.Caja("tabla__cabecera");
            cabecera.Add(Ui.Texto("Tiempo", "celda", "celda--tiempo"));
            cabecera.Add(Ui.Texto("Tipo", "celda", "celda--tipo"));
            cabecera.Add(Ui.Texto("Detalle", "celda", "celda--detalle"));
            cabecera.Add(Ui.Texto("SUDS", "celda", "celda--suds"));
            tabla.Add(cabecera);
            var desplazable = new ScrollView(ScrollViewMode.Vertical);
            desplazable.AddToClassList("tabla__cuerpo");
            filas = desplazable.contentContainer;
            tabla.Add(desplazable);
            Raiz.Add(tabla);

            vacio = new Alerta(TipoAlerta.Info, "Todavía no hay una sesión",
                "Inicie una sesión desde Pacientes o desde la pantalla Sesión; aquí verá cada acción con su tiempo.");
            Raiz.Add(vacio);
        }

        Label Dato(string titulo)
        {
            var caja = Ui.Caja("dato");
            caja.Add(Ui.Texto(titulo, "dato__titulo"));
            var valor = Ui.Texto("—", "dato__valor");
            caja.Add(valor);
            resumen.Add(caja);
            return valor;
        }

        public void Refrescar()
        {
            var sesion = consola.Sesion;
            Ui.Mostrar(vacio, sesion == null);
            Ui.Mostrar(resumen, sesion != null);
            Ui.Mostrar(tabla, sesion != null);
            guardar.SetEnabled(sesion != null);
            if (sesion == null) { subtitulo.text = "Sin sesión"; return; }

            subtitulo.text = sesion.CodigoPaciente + " · " + sesion.Inicio.ToString("dd/MM/yyyy HH:mm") +
                             (sesion.Activa ? " · en curso" : " · finalizada");
            duracion.text = RegistroSesion.FormatoTiempo(sesion.Segundos);
            sudsInicial.text = sesion.SudsInicial >= 0 ? sesion.SudsInicial.ToString() : "—";
            sudsMaximo.text = sesion.SudsMaximo >= 0 ? sesion.SudsMaximo.ToString() : "—";
            sudsUltimo.text = sesion.SudsUltimo >= 0 ? sesion.SudsUltimo.ToString() : "—";
            peldanoMaximo.text = sesion.PeldanoMaximo > 0 ? sesion.PeldanoMaximo + " de " + JerarquiaExposicion.Peldanos.Length : "—";

            // Solo se agregan las filas nuevas.
            if (mostrada != sesion)
            {
                mostrada = sesion;
                eventosMostrados = 0;
                filas.Clear();
            }
            for (; eventosMostrados < sesion.Eventos.Count; eventosMostrados++)
            {
                var evento = sesion.Eventos[eventosMostrados];
                var fila = Ui.Caja("fila-evento");
                if (evento.tipo == RegistroSesion.TipoEmergencia) fila.AddToClassList("fila-evento--emergencia");
                fila.Add(Ui.Texto(RegistroSesion.FormatoTiempo(evento.segundos), "celda", "celda--tiempo"));
                fila.Add(Ui.Texto(evento.tipo, "celda", "celda--tipo"));
                fila.Add(Ui.Texto(evento.detalle, "celda", "celda--detalle"));
                fila.Add(Ui.Texto(evento.suds >= 0 ? evento.suds.ToString() : "", "celda", "celda--suds"));
                filas.Insert(0, fila);   // lo más reciente arriba
            }
        }

        void Guardar()
        {
            var sesion = consola.Sesion;
            if (sesion == null) return;
            string ruta = sesion.GuardarCsv(consola.CarpetaSesiones);
            consola.Avisar(TipoAlerta.Exito, "Registro guardado", ruta);
        }

        void AbrirCarpeta()
        {
            System.IO.Directory.CreateDirectory(consola.CarpetaSesiones);
            Application.OpenURL("file:///" + consola.CarpetaSesiones.Replace('\\', '/'));
        }
    }
}
