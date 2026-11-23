using System.IO;
using NUnit.Framework;
using UnityEngine.TestTools;
using VRET;

public class PruebaDatosConsola
{
    [TestCase("M-014", true)]
    [TestCase("niño_2", true)]
    [TestCase("", false)]
    [TestCase("M/014", false)]
    [TestCase("M;014", false)]
    [TestCase("M 014", false)]
    [TestCase("ABCDEFGHIJKLMNOPQRSTU", false)]
    public void El_codigo_del_paciente_solo_admite_lo_que_cabe_en_un_nombre_de_archivo(string codigo, bool valido) =>
        Assert.AreEqual(valido, AlmacenPacientes.CodigoValido(codigo));

    [Test]
    public void Una_observacion_con_saltos_de_linea_y_punto_y_coma_ocupa_una_sola_fila()
    {
        string carpeta = Path.Combine(Path.GetTempPath(), "vret-prueba-" + Path.GetRandomFileName());
        try
        {
            var sesion = new RegistroSesion("M-1");
            sesion.Anotar(RegistroSesion.TipoObservacion, "Mira hacia abajo;\r\nrespira hondo");
            sesion.Finalizar();
            var lineas = File.ReadAllLines(sesion.GuardarCsv(carpeta));
            Assert.AreEqual(4, lineas.Length, "Cabecera, inicio, observación y fin");
            StringAssert.Contains(";Observación;Mira hacia abajo,  respira hondo;", lineas[2]);
        }
        finally
        {
            if (Directory.Exists(carpeta)) Directory.Delete(carpeta, true);
        }
    }

    [Test]
    public void Si_pacientes_json_estaba_bloqueado_no_se_pierde_su_contenido()
    {
        string carpeta = Path.Combine(Path.GetTempPath(), "vret-prueba-" + Path.GetRandomFileName());
        try
        {
            new AlmacenPacientes(carpeta).Agregar("A-1", 30);
            string ruta = Path.Combine(carpeta, "pacientes.json");
            AlmacenPacientes almacen;
            using (new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                LogAssert.ignoreFailingMessages = true;   // el aviso y el error de lectura son lo esperado
                almacen = new AlmacenPacientes(carpeta);
                almacen.Agregar("B-2", 40);
            }
            almacen.Agregar("C-3", 50);
            LogAssert.ignoreFailingMessages = false;

            var leido = new AlmacenPacientes(carpeta);
            CollectionAssert.AreEquivalent(new[] { "A-1", "B-2", "C-3" }, leido.Todos.ConvertAll(p => p.codigo));
        }
        finally
        {
            LogAssert.ignoreFailingMessages = false;
            if (Directory.Exists(carpeta)) Directory.Delete(carpeta, true);
        }
    }

    [Test]
    public void Eliminar_un_paciente_borra_su_registro_y_sus_csv_y_deja_intacto_a_otro()
    {
        string carpeta = Path.Combine(Path.GetTempPath(), "vret-prueba-" + Path.GetRandomFileName());
        string sesiones = Path.Combine(carpeta, "Sesiones");
        try
        {
            var almacen = new AlmacenPacientes(carpeta);
            almacen.Agregar("A-1", 30);
            almacen.Agregar("A-1_2", 31);   // su código empieza igual que el de A-1
            Directory.CreateDirectory(sesiones);
            string a1 = Path.Combine(sesiones, "A-1_2026-11-23_10-00-00.csv");
            string a2 = Path.Combine(sesiones, "A-1_2026-11-24_10-00-00.csv");
            string otro = Path.Combine(sesiones, "A-1_2_2026-11-23_10-00-00.csv");
            foreach (string ruta in new[] { a1, a2, otro }) File.WriteAllText(ruta, "x");

            Assert.AreEqual(2, almacen.ContarSesiones(sesiones, "A-1"));
            Assert.IsEmpty(almacen.Eliminar("A-1", sesiones));

            Assert.IsFalse(File.Exists(a1));
            Assert.IsFalse(File.Exists(a2));
            Assert.IsTrue(File.Exists(otro), "El CSV de otro paciente no se toca");
            var leido = new AlmacenPacientes(carpeta);
            CollectionAssert.AreEqual(new[] { "A-1_2" }, leido.Todos.ConvertAll(p => p.codigo));
        }
        finally
        {
            if (Directory.Exists(carpeta)) Directory.Delete(carpeta, true);
        }
    }

    [Test]
    public void Si_el_csv_esta_abierto_en_otro_programa_falla_con_IOException()
    {
        // ConsolaOperador.GuardarRegistro atrapa IOException para avisar al operador y dejar reintentar.
        string carpeta = Path.Combine(Path.GetTempPath(), "vret-prueba-" + Path.GetRandomFileName());
        try
        {
            var sesion = new RegistroSesion("M-1");
            string ruta = sesion.GuardarCsv(carpeta);
            using (new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.None))
                Assert.Throws<IOException>(() => sesion.GuardarCsv(carpeta));
            Assert.DoesNotThrow(() => sesion.GuardarCsv(carpeta), "Al cerrarlo se puede guardar de nuevo");
        }
        finally
        {
            if (Directory.Exists(carpeta)) Directory.Delete(carpeta, true);
        }
    }

    [Test]
    public void Un_codigo_antiguo_con_caracteres_invalidos_igual_se_guarda()
    {
        string carpeta = Path.Combine(Path.GetTempPath(), "vret-prueba-" + Path.GetRandomFileName());
        try
        {
            var sesion = new RegistroSesion("M/01;4");
            sesion.Finalizar();
            string ruta = sesion.GuardarCsv(carpeta);
            Assert.IsTrue(File.Exists(ruta));
            StringAssert.StartsWith("M_01_4_", Path.GetFileName(ruta));
        }
        finally
        {
            if (Directory.Exists(carpeta)) Directory.Delete(carpeta, true);
        }
    }
}
