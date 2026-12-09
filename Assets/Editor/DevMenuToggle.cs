using UnityEditor;
using UnityEditor.Build;

/// <summary>
/// Piilottaa kaikki "Beat em up" -kehittäjävalikot (yli 400), jotta vääriä ei aja vahingossa.
/// Oletuksena piilossa; näkyviin: Total Fist / Kehittäjävalikot (Beat em up) päälle–pois (Unity kääntää koodin uudelleen).
/// Komentoriviajo (-executeMethod ...Batch) toimii aina, ja ★ Aja odottavat valikot toimii aina.
/// </summary>
public static class DevMenuToggle
{
    const string Sym = "TF_DEV_MENUS";

    [MenuItem("Total Fist/Kehittäjävalikot (Beat em up) päälle–pois", false, 1)]
    static void Toggle()
    {
        var t = NamedBuildTarget.Standalone;
        string d = PlayerSettings.GetScriptingDefineSymbols(t);
        var list = new System.Collections.Generic.List<string>(d.Split(new[] { ';' }, System.StringSplitOptions.RemoveEmptyEntries));
        if (list.Contains(Sym)) list.Remove(Sym); else list.Add(Sym);
        PlayerSettings.SetScriptingDefineSymbols(t, string.Join(";", list));
    }

    [MenuItem("Total Fist/Kehittäjävalikot (Beat em up) päälle–pois", true)]
    static bool ToggleCheck()
    {
        Menu.SetChecked("Total Fist/Kehittäjävalikot (Beat em up) päälle–pois", PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Standalone).Contains(Sym));
        return true;
    }
}
