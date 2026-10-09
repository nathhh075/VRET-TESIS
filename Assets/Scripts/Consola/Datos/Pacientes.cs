using System;
using System.Collections.Generic;
using System.IO;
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

        public List<Paciente> Todos { get; private set; } = new List<Paciente>();
        public string Ruta => ruta;

        public AlmacenPacientes(string carpeta)
        {
            ruta = Path.Combine(carpeta, "pacientes.json");
            Cargar();
        }

        public void Cargar()
        {
            try
            {
                if (!File.Exists(ruta)) return;
                var archivo = JsonUtility.FromJson<Archivo>(File.ReadAllText(ruta));
                Todos = archivo?.pacientes ?? new List<Paciente>();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[VRET] No se pudo leer " + ruta + ": " + e.Message);
            }
        }

        public void Guardar()
        {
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

        /// <summary>Crea y guarda un paciente. Devuelve null si el código ya existe o está vacío.</summary>
        public Paciente Agregar(string codigo, int edad)
        {
            codigo = (codigo ?? "").Trim().ToUpperInvariant();
            if (codigo.Length == 0 || Buscar(codigo) != null) return null;
            var paciente = new Paciente { codigo = codigo, edad = edad };
            Todos.Add(paciente);
            Guardar();
            return paciente;
        }
    }
}
