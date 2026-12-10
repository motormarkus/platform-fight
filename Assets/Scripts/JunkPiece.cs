using UnityEngine;

/// <summary>Roskapöntöstä lentävä roska: kaari lattiaan, lepää hetken ja häipyy. Pelkkä koriste (ei osu eikä tartu).</summary>
public class JunkPiece : MonoBehaviour
{
    SpriteRenderer sr;
    Vector2 vel;       // x, y (syvyys) maailmassa
    float height, vUp, spin, rest, age, floorY;
    const float Gravity = 22f;

    Sprite restSprite; float restScale;   // jää maahan tällä kuvalla (roskapöntön kansi lappeellaan), ei häivy

    public static void Spawn(Sprite sprite, Vector3 from, float startHeight, Vector2 vel, float up, int order, float scale = 0f, Sprite restSprite = null, float restScale = 1f)
    {
        if (sprite == null) return;
        var go = new GameObject("Roska");
        go.transform.position = from;
        var j = go.AddComponent<JunkPiece>();
        j.restSprite = restSprite; j.restScale = restScale;
        j.sr = go.AddComponent<SpriteRenderer>();
        j.sr.sprite = sprite; j.sr.sortingOrder = order;
        float sc = scale > 0f ? scale : Random.Range(0.55f, 0.85f) * 0.8f;   // kuvat ~220 px, 200 px/yksikkö; 10.12.2026 isommiksi (0,5 -> 0,8: noin 0,5–0,8 yksikköä)
        go.transform.localScale = Vector3.one * sc;
        j.vel = vel; j.height = startHeight; j.vUp = up; j.floorY = from.y;
        j.spin = Random.Range(-540f, 540f);
        j.rest = Random.Range(2.2f, 3.5f);
    }

    void Update()
    {
        float dt = Time.deltaTime; age += dt;
        if (height > 0f || vUp > 0f)
        {
            vUp -= Gravity * dt; height += vUp * dt;
            floorY += vel.y * dt;
            var p = transform.position; p.x += vel.x * dt; transform.position = new Vector3(p.x, floorY + Mathf.Max(0f, height) * 0.5f, 0f);
            transform.Rotate(0f, 0f, spin * dt);
            if (height <= 0f)
            {
                height = 0f; vUp = 0f; vel = Vector2.zero; spin = 0f; age = 0f;
                if (restSprite != null)
                {
                    sr.sprite = restSprite; sr.flipX = Random.value < 0.5f;
                    transform.rotation = Quaternion.identity; transform.localScale = Vector3.one * restScale;
                    transform.position = new Vector3(transform.position.x, floorY, 0f);
                    sr.sortingOrder = Mathf.RoundToInt(-floorY * 100f);
                }
            }
        }
        else if (age > (restSprite != null ? 3.5f : rest))   // kansi lepää maassa lappeellaan pöntön verran ja häipyy sen kanssa
        {
            var c = sr.color; c.a -= dt * 1.5f; sr.color = c;
            if (c.a <= 0f) Destroy(gameObject);
        }
    }
}
