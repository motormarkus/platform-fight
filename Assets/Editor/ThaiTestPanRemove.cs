using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Valikko 443: poistaa Thaitownin hotellin aulan lattialta testipannun ("Roccon pannu"). Komentorivi: -executeMethod BeatEmUpSetup.RunRemoveTestPanBatch (Unityn pitää olla kiinni).</summary>
public static partial class BeatEmUpSetup
{
    public static void RunRemoveTestPanBatch() { batch = true; try { Step("443 testipannu pois", RemoveTestPan); } finally { batch = false; } }

#if TF_DEV_MENUS
    [MenuItem("Beat em up/443. Thaitown: poista testipannu hotellin aulan lattialta", false, 443)]
#endif
    static void RemoveTestPan()
    {
        if (PlayModeBlocked()) return;
        var scene = EditorSceneManager.GetSceneByPath(ThaitownScenePath);
        bool openedHere = false;
        if (!scene.IsValid() || !scene.isLoaded) { scene = EditorSceneManager.OpenScene(ThaitownScenePath, OpenSceneMode.Additive); openedHere = true; }
        try
        {
            var pans = Object.FindObjectsByType<Pan>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(p => p != null && p.gameObject.scene == scene && p.name == "Roccon pannu").ToArray();
            foreach (var p in pans) Undo.DestroyObjectImmediate(p.gameObject);
            if (pans.Length > 0) { EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); }
            Info(pans.Length > 0 ? "Testipannu (Roccon pannu) poistettu Thaitownista." : "Roccon pannua ei löytynyt (jo poistettu).");
        }
        finally { if (openedHere && scene.IsValid()) EditorSceneManager.CloseScene(scene, true); }
    }
}
