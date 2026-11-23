using System;
using System.Globalization;
using UnityEngine.UIElements;

namespace VRET
{
    /// <summary>Lista de pacientes (Fila de paciente) y formulario para crear uno nuevo.</summary>
    public class PantallaPacientes
    {
        readonly ConsolaOperador consola;
        public readonly VisualElement Raiz;

        Label subtitulo;
        VisualElement formulario, filas, vacio;
        TextField campoCodigo, campoEdad;
        Label errorFormulario;
        VisualElement confirmacion;

        public PantallaPacientes(ConsolaOperador consola)
        {
            this.consola = consola;
            Raiz = Ui.Caja("pantalla", "pantalla--pacientes");

            var encabezado = Ui.Caja("encabezado");
            var textos = Ui.Caja("encabezado__textos");
            textos.Add(Ui.Texto("Pacientes", "encabezado__titulo"));
            subtitulo = Ui.Texto("", "encabezado__subtitulo");
            textos.Add(subtitulo);
            encabezado.Add(textos);
            encabezado.Add(Ui.Espaciador());
            encabezado.Add(Ui.Boton("Nuevo paciente", EstiloBoton.Primario, () => MostrarFormulario(true)));
            Raiz.Add(encabezado);

            Raiz.Add(CrearFormulario());

            confirmacion = Ui.Caja("confirmacion");
            Raiz.Add(confirmacion);

            var tabla = Ui.Tarjeta();
            tabla.AddToClassList("tabla");
            var cabecera = Ui.Caja("tabla__cabecera");
            foreach (var columna in new[] { "Código", "Edad", "Sesiones", "Peldaño máx.", "Última sesión", "", "" })
                cabecera.Add(Ui.Texto(columna, "celda"));
            tabla.Add(cabecera);
            var desplazable = new ScrollView(ScrollViewMode.Vertical);
            desplazable.AddToClassList("tabla__cuerpo");
            filas = desplazable.contentContainer;
            tabla.Add(desplazable);
            vacio = Ui.Texto("Aún no hay pacientes. Cree el primero con «Nuevo paciente».", "tabla__vacio");
            tabla.Add(vacio);
            Raiz.Add(tabla);

            Ui.Mostrar(formulario, false);
            Ui.Mostrar(confirmacion, false);
            Reconstruir();
        }

        VisualElement CrearFormulario()
        {
            formulario = Ui.Tarjeta("Nuevo paciente", "Use un código, no el nombre: la consola no guarda datos personales.");
            var campos = Ui.Caja("fila", "formulario__campos");
            campoCodigo = Ui.Campo("Código", campos);
            campoEdad = Ui.Campo("Edad", campos);
            formulario.Add(campos);

            errorFormulario = Ui.Texto("", "formulario__error");
            formulario.Add(errorFormulario);

            var acciones = Ui.Caja("fila", "formulario__acciones");
            acciones.Add(Ui.Boton("Guardar", EstiloBoton.Primario, Guardar));
            acciones.Add(Ui.Boton("Cancelar", EstiloBoton.Fantasma, () => MostrarFormulario(false)));
            formulario.Add(acciones);
            return formulario;
        }

        void MostrarFormulario(bool visible)
        {
            campoCodigo.value = "";
            campoEdad.value = "";
            errorFormulario.text = "";
            Ui.Mostrar(formulario, visible);
            if (visible) campoCodigo.Focus();
        }

        void Guardar()
        {
            string codigo = campoCodigo.value.Trim();
            if (codigo.Length == 0) { errorFormulario.text = "Escriba un código para el paciente (p. ej. M-014)."; return; }
            if (!AlmacenPacientes.CodigoValido(codigo))
            {
                errorFormulario.text = "El código solo admite letras, números, guion y guion bajo (máximo 20 caracteres).";
                return;
            }
            if (!int.TryParse(campoEdad.value.Trim(), out int edad) || edad < 5 || edad > 99)
            {
                errorFormulario.text = "La edad debe ser un número entre 5 y 99.";
                return;
            }
            var paciente = consola.Pacientes.Agregar(codigo, edad);
            if (paciente == null) { errorFormulario.text = "Ya existe un paciente con el código " + codigo.ToUpperInvariant() + "."; return; }

            MostrarFormulario(false);
            Reconstruir();
            consola.Avisar(TipoAlerta.Exito, "Paciente creado", paciente.codigo + " · " + paciente.edad + " años");
        }

        void PedirConfirmacion(Paciente p)
        {
            if (consola.TieneSesionActiva(p)) return;
            int sesiones = consola.Pacientes.ContarSesiones(consola.CarpetaSesiones, p.codigo);
            confirmacion.Clear();
            confirmacion.Add(new Alerta(TipoAlerta.Error, "¿Eliminar al paciente " + p.codigo + "?",
                "Se borrarán el paciente y " + (sesiones == 1 ? "su sesión registrada (1 archivo CSV)" : "sus " + sesiones + " sesiones registradas (archivos CSV)") +
                ". Esta acción no se puede deshacer."));
            var acciones = Ui.Caja("fila", "formulario__acciones");
            acciones.Add(Ui.Boton("Eliminar definitivamente", EstiloBoton.Peligro, () =>
            {
                Ui.Mostrar(confirmacion, false);
                consola.EliminarPaciente(p);
                Reconstruir();
            }));
            acciones.Add(Ui.Boton("Cancelar", EstiloBoton.Fantasma, () => Ui.Mostrar(confirmacion, false)));
            confirmacion.Add(acciones);
            Ui.Mostrar(confirmacion, true);
        }

        public void Reconstruir()
        {
            Ui.Mostrar(confirmacion, false);
            filas.Clear();
            var pacientes = consola.Pacientes.Todos;
            subtitulo.text = pacientes.Count == 1 ? "1 paciente registrado" : pacientes.Count + " pacientes registrados";
            Ui.Mostrar(vacio, pacientes.Count == 0);

            foreach (var paciente in pacientes)
            {
                var p = paciente;
                var fila = Ui.Caja("fila-paciente");
                fila.Add(Ui.Texto(p.codigo, "celda", "celda--codigo"));
                fila.Add(Ui.Texto(p.edad + " años", "celda"));
                fila.Add(Ui.Texto(p.sesiones == 1 ? "1 sesión" : p.sesiones + " sesiones", "celda"));
                fila.Add(Ui.Texto(p.peldanoMaximo > 0 ? "Peldaño máx. " + p.peldanoMaximo + " de " + JerarquiaExposicion.Peldanos.Length : "—", "celda"));
                fila.Add(Ui.Texto(Hace(p.ultimaSesion), "celda", "texto-suave"));
                var accion = Ui.Boton("Iniciar sesión →", EstiloBoton.Fantasma, () => consola.IniciarSesion(p), pequeno: true);
                accion.AddToClassList("celda");
                fila.Add(accion);
                var eliminar = Ui.Boton("Eliminar", EstiloBoton.Fantasma, () => PedirConfirmacion(p), pequeno: true);
                eliminar.AddToClassList("celda");
                bool enCurso = consola.TieneSesionActiva(p);
                eliminar.SetEnabled(!enCurso);
                if (enCurso) eliminar.tooltip = "Finalice la sesión en curso para poder eliminar a este paciente.";
                fila.Add(eliminar);
                filas.Add(fila);
            }
        }

        /// <summary>"Hoy", "Hace 6 días"… a partir de una fecha ISO.</summary>
        static string Hace(string fechaIso)
        {
            if (string.IsNullOrEmpty(fechaIso) ||
                !DateTime.TryParse(fechaIso, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime fecha))
                return "Sin sesiones";
            int dias = (int)(DateTime.Now.Date - fecha.ToLocalTime().Date).TotalDays;
            return dias <= 0 ? "Hoy" : dias == 1 ? "Ayer" : "Hace " + dias + " días";
        }
    }
}
