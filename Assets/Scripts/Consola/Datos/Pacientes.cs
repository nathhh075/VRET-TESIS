using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

namespace VRET
{
    /// <summary>
    /// Paciente identificado solo por un código (p. ej. "M-014") y su edad: la consola no
    /// guarda nombres ni otros datos personales.
    /// </summary>
    [Serializable]
    public class Paciente
    {
        public string codigo;
        public int edad;
        public int sesiones;
        /// <summary>Peldaño más alto alcanzado (1…7); 0 si aún no tiene sesiones.</summary>
        public int peldanoMaximo;
        /// <summary>Fecha de la última sesión en formato ISO 8601 ("" si nunca).</summary>
        public string ultimaSesion = "";
    }

    /// <summary>Lista de pacientes guardada en un archivo JSON local.</summary>
    public class AlmacenPacientes
    {
        [Serializable]
        class Archivo { public List<Paciente> pacientes = new List<Paciente>(); }

        readonly string ruta;
        bool lecturaFallida, respaldado;

        public List<Paciente> Todos { get; private set; } = new List<Paciente>();

        public AlmacenPacientes(string carpeta)
        {
            ruta = Path.Combine(carpeta, "pacientes.json");
            Cargar();
        }

        public void Cargar()
        {
            try
            {
                lecturaFallida = false;
                if (!File.Exists(ruta)) return;
                var archivo = JsonUtility.FromJson<Archivo>(File.ReadAllText(ruta));
                Todos = archivo?.pacientes ?? new List<Paciente>();
            }
            catch (Exception e)
            {
                lecturaFallida = true;
                Debug.LogWarning("[VRET] No se pudo leer " + ruta + ": " + e.Message);
                // El próximo Guardar() lo sobrescribiría: se deja una copia para recuperarlo a mano.
                try { File.Copy(ruta, ruta + ".ilegible", true); respaldado = true; } catch (Exception) { }
            }
        }

        public void Guardar()
        {
            if (lecturaFallida && !respaldado)
            {
                // Estaba bloqueado (p. ej. abierto en otro programa): se relee y se suman los pacientes creados desde entonces.
                var creados = Todos;
                Cargar();
                if (lecturaFallida && !respaldado)
                {
                    Debug.LogError("[VRET] No se guardó " + ruta + " para no borrar su contenido: sigue sin poder leerse. Cierre el programa que lo tiene abierto.");
                    return;
                }
                if (!lecturaFallida)
                    foreach (var paciente in creados)
                        if (Buscar(paciente.codigo) == null) Todos.Add(paciente);
            }
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ruta));
                File.WriteAllText(ruta, JsonUtility.ToJson(new Archivo { pacientes = Todos }, true));
            }
            catch (Exception e)
            {
                Debug.LogError("[VRET] No se pudo guardar " + ruta + ": " + e.Message);
            }
        }

        public Paciente Buscar(string codigo) =>
            Todos.Find(p => string.Equals(p.codigo, codigo, StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// El código nombra el CSV de cada sesión: solo letras, números, guion y guion bajo, para
        /// que el archivo se llame igual que el paciente.
        /// </summary>
        public static bool CodigoValido(string codigo) => codigo != null && Regex.IsMatch(codigo.Trim(), @"^[\w-]{1,20}$");

        /// <summary>Crea y guarda un paciente. Devuelve null si el código ya existe o no es válido.</summary>
        public Paciente Agregar(string codigo, int edad)
        {
            codigo = (codigo ?? "").Trim().ToUpperInvariant();
            if (!CodigoValido(codigo) || Buscar(codigo) != null) return null;
            var paciente = new Paciente { codigo = codigo, edad = edad };
            Todos.Add(paciente);
            Guardar();
            return paciente;
        }

        /// <summary>Patrón de los CSV de un paciente: RegistroSesion.GuardarCsv los nombra "&lt;código&gt;_aaaa-MM-dd_HH-mm-ss.csv".</summary>
        static string[] CsvDe(string carpetaSesiones, string codigo)
        {
            if (!Directory.Exists(carpetaSesiones)) return new string[0];
            // La fecha de ancho fijo evita confundir "M-1" con "M-1_2" (los códigos admiten guion bajo).
            return Directory.GetFiles(carpetaSesiones, codigo + "_????-??-??_??-??-??.csv");
        }

        public int ContarSesiones(string carpetaSesiones, string codigo) => CsvDe(carpetaSesiones, codigo).Length;

        /// <summary>
        /// Elimina el paciente y los CSV de sus sesiones. Devuelve los CSV que no se pudieron borrar
        /// (p. ej. abiertos en Excel); el paciente se elimina de todos modos.
        /// </summary>
        public List<string> Eliminar(string codigo, string carpetaSesiones)
        {
            var fallidos = new List<string>();
            var paciente = Buscar(codigo);
            if (paciente == null) return fallidos;
            foreach (string csv in CsvDe(carpetaSesiones, paciente.codigo))
            {
                try { File.Delete(csv); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    fallidos.Add(Path.GetFileName(csv));
                }
            }
            Todos.Remove(paciente);
            Guardar();
            return fallidos;
        }
    }
}
