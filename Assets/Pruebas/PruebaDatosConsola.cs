using System.IO;
using NUnit.Framework;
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
