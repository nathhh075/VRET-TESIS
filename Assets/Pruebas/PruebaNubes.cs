using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VRET;

/// <summary>Las nubes derivan: el grupo con NubesEnMovimiento gira con los fotogramas.</summary>
public class PruebaNubes
{
    [UnityTest]
    public IEnumerator El_grupo_gira_con_los_fotogramas()
    {
        var nubes = new GameObject("Nubes de prueba");
        nubes.AddComponent<NubesEnMovimiento>();
        try
        {
            yield return null;
            var antes = nubes.transform.rotation;
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.Greater(Quaternion.Angle(antes, nubes.transform.rotation), 0f, "Las nubes no giraron");
        }
        finally
        {
            Object.Destroy(nubes);
        }
    }
}
