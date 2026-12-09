using UnityEngine;

/// <summary>Roskapöntöstä lentävä roska: kaari lattiaan, lepää hetken ja häipyy. Pelkkä koriste (ei osu eikä tartu).</summary>
public class JunkPiece : MonoBehaviour
{
    SpriteRenderer sr;
    Vector2 vel;       // x, y (syvyys) maailmassa
    float height, vUp, spin, rest, age, floorY;
    const float Gravity = 22f;

    public static void Spawn(Sprite sprite, Vector3 from, float startHeight, Vector2 vel, float up, int order, float scale = 0f)
    {
        if (sprite == null) return;
        var go = new GameObject("Roska");
        go.transform.position = from;
        var j = go.AddComponent<JunkPiece>();
        j.sr = go.AddComponent<SpriteRenderer>();
        j.sr.sprite = sprite; j.sr.sortingOrder = order;
        float sc = scale > 0f ? scale : Random.Range(0.55f, 0.85f) * 0.5f;   // kuvat ~220 px, 200 px/yksikkö: noin 0,5–0,9 yksikköä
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
            if (height <= 0f) { height = 0f; vUp = 0f; vel = Vector2.zero; spin = 0f; age = 0f; }
        }
        else if (age > rest)
        {
            var c = sr.color; c.a -= dt * 1.5f; sr.color = c;
            if (c.a <= 0f) Destroy(gameObject);
        }
    }
}
