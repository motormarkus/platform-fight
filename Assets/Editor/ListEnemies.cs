using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ListEnemies
{
    public static void Run()
    {
        var sb = new StringBuilder();
        foreach (var f in new[] { "Assets/Scenes/SampleScene.unity" }.Concat(Directory.GetFiles("Assets/Scenes/Areas", "*.unity").Select(p => p.Replace("\\", "/"))))
        {
            var sc = EditorSceneManager.OpenScene(f, OpenSceneMode.Single);
            sb.AppendLine("== " + f);
            foreach (var e in Object.FindObjectsByType<Enemy>(FindObjectsInactive.Include, FindObjectsSortMode.None).OrderBy(x => x.gameObject.name))
                sb.AppendLine("  E " + e.gameObject.name + (e.gameObject.activeSelf ? "" : " (pois)") + " @" + e.transform.position.x.ToString("0"));
            foreach (var n in new[] { "pöytä", "poyta", "pullo", "sohvi", "tiski" })
                foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t.name.ToLower().Contains(n)).Take(6))
                    sb.AppendLine("  P " + t.name + " [" + string.Join(",", t.GetComponents<Component>().Select(c => c.GetType().Name)) + "] @" + t.position.x.ToString("0"));
        }
        File.WriteAllText("output/enemies_list.txt", sb.ToString());
    }
}
