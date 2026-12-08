/// <summary>Rullalaudan kunto: 100 pistettä. Vihuun osuva syöksy tai potku -4, hyppy -2, laudalta putoaminen iskusta -12. Nollassa lauta hajoaa.
/// Uusi lauta (Helvin panttilainaamo) palauttaa kunnon täyteen ja nostaa seuraavan laudan hintaa 20 mk.</summary>
public static class BoardCondition
{
    public const float Max = 100f;
    public const int PriceStep = 20;
    public static float Health = Max;
    public static int Bought;
    public static int Percent => UnityEngine.Mathf.Clamp(UnityEngine.Mathf.RoundToInt(Health), 0, 100);
    public static void OnBought() { Health = Max; Bought++; }
}
