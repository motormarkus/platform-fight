using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Vegasin ovien kehotteen etäisyys normaaliksi (1,2 / 1,0): kasinon, aulan ja baarin ovet ottivat liian kaukaa. Ajo: -executeMethod BeatEmUpSetup.RunVegasDoorReachBatch.</summary>
public static partial class BeatEmUpSetup
{
    public static void RunVegasDoorReachBatch()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Areas/Vegas.unity", OpenSceneMode.Additive);
        int n = 0;
        foreach (var d in Object.FindObjectsByType<Door>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(d => d != null && d.gameObject.scene == scene))
        {
            if (!d.onGround || d.halfWidth <= 1.2f && d.groundHalfDepth <= 1.0f) continue;
            if (d.halfWidth > 2.5f) continue;   // tarkoituksella leveät ovet (lavan portti ym.) ennalleen
            Undo.RecordObject(d, "Oven ulottuvuus");
            d.halfWidth = Mathf.Min(d.halfWidth, 1.2f); d.groundHalfDepth = Mathf.Min(d.groundHalfDepth, 1.0f);
            EditorUtility.SetDirty(d); n++;
        }
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        Debug.Log("[OviReach] muutettu " + n + " ovea");
        EditorSceneManager.CloseScene(scene, true);
    }
}
