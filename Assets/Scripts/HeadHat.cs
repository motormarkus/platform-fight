using System.Collections.Generic;
using UnityEngine;

/// <summary>Roska jää vihun päähän (roskapöntöstä lentävät paskaiset boksarit): osumasta lähtien kasvoilla, pysyy päässä lennon ja makaamisen ajan
/// ja putoaa, kun vihu alkaa nousta. Jos vihu ei kaadu, putoaa ajan kuluttua.
/// 10.12.2026: pään kohta haetaan joka kuvasta asennosta riippumatta: hahmon siluetin pääakseli (PCA), pää = akselin pää, joka on ylempänä / takana;
/// seuraavissa kuvissa valitaan se akselin pää, joka on lähempänä edellistä pään kohtaa (jalat ilmassa -kuvat eivät vie roskaa jalkoihin).</summary>
public class HeadHat : MonoBehaviour
{
    const float Size = 0.8f;   // 10.12.2026: 0,55 näytti pieneltä
    Enemy target; SpriteRenderer sr, targetSr; float until, tilt, born;
    Sprite loggedSprite;
    bool wasDown, hasLast; Vector2 lastPx;   // edellinen pään kohta kuvan pikseleinä (peilaamaton)

    public static void Attach(Enemy e, Sprite sprite, float seconds)
    {
        if (e == null || sprite == null) return;
        var go = new GameObject("Päähän jäänyt roska");
        var h = go.AddComponent<HeadHat>();
        h.target = e; h.targetSr = e.body != null ? e.body : e.GetComponentInChildren<SpriteRenderer>();
        h.sr = go.AddComponent<SpriteRenderer>(); h.sr.sprite = sprite;
        h.until = Time.time + seconds; h.born = Time.time; h.tilt = Random.Range(-15f, 15f);
        go.transform.localScale = Vector3.one * Size;
        Debug.Log($"[Boksarit] päähän: {e.displayName} pystyssä={e.IsUprightNow} nousee={e.IsGettingUpNow} kuollut={e.IsDead}");
        h.LateUpdate();
    }

    void LateUpdate()
    {
        if (target == null || target.IsDead || targetSr == null) { Drop("vihu poissa/kuollut"); return; }
        if (!target.IsUprightNow) wasDown = true;
        // putoaa, kun vihu nousee (tai kaatumatta ajan kuluttua); varmuusraja 15 s
        if (target.IsGettingUpNow) { Drop("vihu nousee"); return; }
        if (wasDown && target.IsUprightNow) { Drop("vihu pystyssä kaatumisen jälkeen"); return; }
        if (!wasDown && Time.time >= until) { Drop("aika (ei kaatunut)"); return; }
        if (Time.time - born > 15f) { Drop("15 s raja"); return; }

        var s = targetSr.sprite;
        if (s == null) return;
        var p = Pose(s);
        bool useB = hasLast && p.hasB && (p.b - lastPx).sqrMagnitude < (p.a - lastPx).sqrMagnitude;
        Vector2 px = useB ? p.b : p.a; float ang = useB ? p.angB : p.angA;
        if (s != loggedSprite) { loggedSprite = s; Debug.Log($"[Boksarit] kuva {s.name}: pää ({px.x:0},{px.y:0}) / {s.rect.width:0}x{s.rect.height:0}, kulma {ang:0}"); }
        lastPx = px; hasLast = true;

        float lx = (px.x - s.pivot.x) / s.pixelsPerUnit, ly = (px.y - s.pivot.y) / s.pixelsPerUnit;
        if (targetSr.flipX) { lx = -lx; ang = -ang; }
        Vector3 w = targetSr.transform.TransformPoint(new Vector3(lx, ly, 0f));
        transform.position = new Vector3(w.x, w.y, 0f);
        float side = targetSr.flipX ? -1f : 1f;
        transform.rotation = Quaternion.Euler(0f, 0f, targetSr.transform.eulerAngles.z + ang + tilt + Mathf.Sin(Time.time * 5f) * 3f * side);
        sr.sortingLayerID = targetSr.sortingLayerID;   // sama piirtokerros kuin vihulla, muuten roska jää hahmon taakse
        sr.sortingOrder = targetSr.sortingOrder + 2;
    }

    // ---- pään kohta per kuva: valmiiksi laskettu (Tools/HeadPoints/make_head_points.py -> Resources/HeadPoints.txt) ----
    // 10.12.2026: pelin GPU-luku (Blit + ReadPixels) antoi D3D12:ssa vääriä kohtia (roska naaman edessä / ilmassa), joten kohdat lasketaan kuvatiedostoista.
    struct HeadPose { public Vector2 a, b; public float angA, angB; public bool hasB; }
    static Dictionary<string, HeadPose> table;

    static HeadPose Pose(Sprite s)
    {
        if (table == null)
        {
            table = new Dictionary<string, HeadPose>();
            var ta = Resources.Load<TextAsset>("HeadPoints");
            if (ta != null)
                foreach (var line in ta.text.Split('\n'))
                {
                    var f = line.Trim().Split(' ');
                    if (f.Length < 7) continue;
                    float P(int i) => float.Parse(f[i], System.Globalization.CultureInfo.InvariantCulture);
                    table[f[0]] = new HeadPose { a = new Vector2(P(1), P(2)), angA = P(3), b = new Vector2(P(4), P(5)), angB = P(6), hasB = true };
                }
            Debug.Log($"[Boksarit] pään kohtia ladattu: {table.Count}");
        }
        if (table.TryGetValue(s.name, out var hp)) return hp;
        var rr = s.rect;   // kuvaa ei taulukossa (ajonaikainen kuva): pystyasennon arvio
        return new HeadPose { a = new Vector2(rr.width * 0.5f, rr.height * 0.85f) };
    }

    void Drop(string why)
    {
        Debug.Log($"[Boksarit] putosi {Time.time - born:0.00} s jälkeen: {why}" + (target != null ? $" ({target.displayName}, kaatui={wasDown})" : ""));
        if (sr != null && sr.sprite != null)
            JunkPiece.Spawn(sr.sprite, new Vector3(transform.position.x, target != null ? target.transform.position.y : transform.position.y - 1.5f, 0f), 2.4f,
                new Vector2(Random.Range(-1.2f, 1.2f), Random.Range(-0.4f, 0.4f)), 1.5f, sr.sortingOrder, Size);
        Destroy(gameObject);
    }
}
