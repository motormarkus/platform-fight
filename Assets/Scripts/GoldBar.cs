using UnityEngine;

/// <summary>
/// Horhen heittämä kultaharkko: lentää kovaa suoraan eteenpäin pään korkeudella pyörien, kaataa osuessaan
/// (suojaus torjuu). Osuman tai lennon jälkeen putoaa lattialle. Heittäjän kolme ensimmäistä harkkoa muuttuvat rahaksi,
/// loput vilkkuvat ja katoavat (ei rahan farmausta, käyttäjä 10.12.2026).
/// </summary>
public class GoldBar : MonoBehaviour
{
    public SpriteRenderer body, shadow;
    public float speed = 23f, maxDistance = 16f;
    public int damage = 16, value = 50;
    float dir, height, vy, travelled, rot;
    bool flying = true, falling;
    Enemy thrower;
    public const int MoneyBarsPerThrower = 3;
    static readonly System.Collections.Generic.Dictionary<Enemy, int> moneyBars = new System.Collections.Generic.Dictionary<Enemy, int>();
    bool givesMoney;
    float vanishTime = -1f;
    PlayerController pc;

    public static void Spawn(Sprite sprite, Vector3 groundPos, float height, float dir, Enemy by, int damage)
    {
        var go = new GameObject("Kultaharkko");
        go.transform.position = groundPos;
        var g = go.AddComponent<GoldBar>();
        var b = new GameObject("Visual").AddComponent<SpriteRenderer>(); b.transform.SetParent(go.transform, false);
        b.sprite = sprite; b.flipX = dir < 0f;
        var sh = new GameObject("Shadow").AddComponent<SpriteRenderer>(); sh.transform.SetParent(go.transform, false);
        sh.sprite = PlayerController.CreateShadowSprite(); sh.color = new Color(0f, 0f, 0f, 0.3f);
        g.body = b; g.shadow = sh; g.dir = dir; g.height = height; g.thrower = by; g.damage = damage;
        int n = 0; if (by != null) moneyBars.TryGetValue(by, out n);
        g.givesMoney = by == null || n < MoneyBarsPerThrower;
        if (by != null && g.givesMoney) moneyBars[by] = n + 1;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        Vector3 p = transform.position;
        if (vanishTime >= 0f)
        {   // ei rahaa: harkko vilkkuu lattialla ja katoaa
            vanishTime += dt;
            bool on = Mathf.FloorToInt(vanishTime * 14f) % 2 == 0;
            if (body != null) body.enabled = on;
            if (shadow != null) shadow.enabled = on;
            if (vanishTime > 0.8f) Destroy(gameObject);
            return;
        }
        if (flying)
        {
            float step = speed * dt;
            p.x += dir * step; travelled += step;
            rot -= dir * 900f * dt;
            transform.position = p;
            pc = Players.Nearest(transform.position);
            if (pc != null)
            {
                Vector3 q = pc.transform.position;
                if (Mathf.Abs(q.x - p.x) < 0.7f && Mathf.Abs(q.y - p.y) < 0.5f && pc.AirHeight < height + 0.6f)
                {
                    pc.TakeKnockdown(damage, p.x - dir, 6f, 4f, thrower);
                    HitSpark.Spawn(new Vector3(p.x, p.y + height, 0f), true, Mathf.RoundToInt(-p.y * 100f) + 6);
                    Drop(-dir * 2f);
                }
            }
            if (flying && travelled > maxDistance) Drop(dir * 3f);
        }
        else if (falling)
        {
            p.x += vx * dt; transform.position = p;
            vy -= 30f * dt; height += vy * dt; rot += spin * dt;
            if (height <= 0f)
            {
                height = 0f; falling = false;
                HitFx.OnHitQuiet();
                if (givesMoney) { Pickup.SpawnMoney(transform.position, value, true); Destroy(gameObject); return; }   // harkko lattialla: poimittavaa rahaa
                vanishTime = 0f;
                body.transform.localPosition = Vector3.zero; body.transform.localRotation = Quaternion.Euler(0f, 0f, 0f);
                return;
            }
        }
        if (body != null)
        {
            body.transform.localPosition = new Vector3(0f, height, 0f);
            body.transform.localRotation = Quaternion.Euler(0f, 0f, rot);
            body.sortingOrder = Mathf.RoundToInt(-transform.position.y * 100f) + 3;
        }
        if (shadow != null)
        {
            shadow.sortingOrder = Mathf.RoundToInt(-transform.position.y * 100f) - 1;
            shadow.transform.localScale = new Vector3(0.5f, 0.15f, 1f);
        }
    }
    float vx, spin;

    void Drop(float sideways)
    {
        flying = false; falling = true;
        vx = sideways; vy = 4f; spin = Random.Range(-600f, 600f);
    }
}
