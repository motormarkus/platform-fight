using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Nyrkkeilysäkki Roccon kämppään (tyhjä seinäpaikka sängyn oikealla puolella, vasemman kuvan oikea reuna).</summary>
public static partial class BeatEmUpSetup
{
    const float PunchingBagPx = 2250f;   // x kämpän kuvassa (px), vasen kuva 0–2600

#if TF_DEV_MENUS
    [MenuItem("Beat em up/344. Nyrkkeilysäkki Roccon kämppään (treenaus pelin alussa)", false, 344)]
#endif
    public static void AddPunchingBag()
    {
        if (PlayModeBlocked()) return;
        var area = Object.FindObjectsByType<Area>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(a => a.areaName == "Roccon kämppä");
        if (area == null) { Info("Roccon kämppää ei löytynyt: aja ensin valikko 341 (SampleScene auki)."); return; }
        var scene = area.gameObject.scene;
        foreach (var o in scene.GetRootGameObjects().Where(g => g.name == "Nyrkkeilysäkki").ToArray()) Undo.DestroyObjectImmediate(o);
        float ppu = 1000f / (2f * CamHalf) / ArcadeScale / RoccoFlatZoom;
        var go = new GameObject("Nyrkkeilysäkki");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
        Undo.RegisterCreatedObjectUndo(go, "Nyrkkeilysäkki");
        go.transform.position = new Vector3(RoccoFlatX0 + PunchingBagPx / ppu, Mathf.Lerp(area.maxDepthY, area.minDepthY, 0.4f), 0f);
        go.AddComponent<PunchingBag>();
        EditorSceneManager.MarkSceneDirty(scene);
        Info("Nyrkkeilysäkki lisätty Roccon kämppään (x " + go.transform.position.x.ToString("0.0") + ").\n\nTallenna scene (Ctrl+S).");
    }
}
