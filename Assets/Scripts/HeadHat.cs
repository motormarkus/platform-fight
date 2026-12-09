using UnityEngine;

/// <summary>Roska jää vihun päähän hetkeksi (esim. roskapöntöstä lentävät paskaiset boksarit) ja putoaa sitten maahan.</summary>
public class HeadHat : MonoBehaviour
{
    Enemy target; SpriteRenderer sr, targetSr; float until, tilt;
    public static void Attach(Enemy e, Sprite sprite, float seconds)
    {
        if (e == null || sprite == null) return;
        var go = new GameObject("Päähän jäänyt roska");
        var h = go.AddComponent<HeadHat>();
        h.target = e; h.targetSr = e.GetComponentInChildren<SpriteRenderer>();
        h.sr = go.AddComponent<SpriteRenderer>(); h.sr.sprite = sprite;
        h.until = Time.time + seconds; h.tilt = Random.Range(-15f, 15f);
        go.transform.localScale = Vector3.one * 0.55f;
    }

    void LateUpdate()
    {
        if (target == null || target.IsDead || targetSr == null || Time.time >= until) { Drop(); return; }
        var b = targetSr.bounds;
        float side = targetSr.flipX ? -1f : 1f;
        transform.position = new Vector3(b.center.x, b.max.y - 0.15f, 0f);
        transform.rotation = Quaternion.Euler(0f, 0f, tilt + Mathf.Sin(Time.time * 5f) * 3f * side);
        sr.sortingOrder = targetSr.sortingOrder + 2;
    }

    void Drop()
    {
        if (sr != null && sr.sprite != null)
            JunkPiece.Spawn(sr.sprite, new Vector3(transform.position.x, target != null ? target.transform.position.y : transform.position.y - 1.5f, 0f), 2.4f,
                new Vector2(Random.Range(-1.2f, 1.2f), Random.Range(-0.4f, 0.4f)), 1.5f, sr.sortingOrder, 0.55f);
        Destroy(gameObject);
    }
}
