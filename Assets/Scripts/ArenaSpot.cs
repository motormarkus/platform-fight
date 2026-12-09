using UnityEngine;

/// <summary>Pehmeä valokeila (säteittäinen häivytys), jolla kehä valaistaan, kun muu areena on himmennetty. Tekstuuri luodaan ajonaikaisesti.</summary>
public class ArenaSpot : MonoBehaviour
{
    public Vector2 size = new Vector2(20f, 8f);
    public Color color = new Color(1f, 0.9f, 0.7f, 0.4f);
    public int sortingOrder = -9000;
    static Sprite sprite;

    void Awake()
    {
        if (sprite == null)
        {
            const int W = 256, H = 128;
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float dx = (x + 0.5f) / W * 2f - 1f, dy = (y + 0.5f) / H * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d); a = a * a * (3f - 2f * a);
                    px[y * W + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            t.SetPixels32(px); t.Apply();
            sprite = Sprite.Create(t, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }
        if (!TryGetComponent(out SpriteRenderer sr)) sr = gameObject.AddComponent<SpriteRenderer>();   // ei "??": editorissa GetComponent palauttaa puuttuessa MissingComponentException-olion
        sr.sprite = sprite; sr.color = color; sr.sortingOrder = sortingOrder;
        transform.localScale = new Vector3(size.x * 100f / 256f, size.y * 100f / 128f, 1f);
    }
}
