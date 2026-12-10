using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Batch-ajo (Unity kiinni): bändin kuvat Kalapudakseen ja roskisten korkeus Bricktowniin (SampleScene).
/// Käyttö: Unity.exe -batchmode -projectPath ... -executeMethod BatchMenus.RunBandAndTrash -quit</summary>
public static class BatchMenus
{
    static void Call(System.Type t, string m) => t.GetMethod(m, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public).Invoke(null, null);

    public static void RunBandAndTrash()
    {
        // Roskisten korkeus jätetty pois 9.12.: TrashCanFixin kaava nosti Bricktownin pöntöt -1,05 -> -0,59 (leijumaan), palautettu.
        Call(typeof(BandRefresh), "Run");
        AssetDatabase.SaveAssets();
        Debug.Log("[Batch] valmis");
    }
}
