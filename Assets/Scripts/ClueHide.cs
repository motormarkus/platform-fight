using UnityEngine;

/// <summary>Piilottaa esineen (sprite), kun vihje <see cref="clueId"/> on otettu (esim. yöpöydällä lepäävä koru).</summary>
public class ClueHide : MonoBehaviour
{
    public string clueId;
    SpriteRenderer sr;
    void Awake() { sr = GetComponent<SpriteRenderer>(); }
    void Update() { if (sr != null && !string.IsNullOrEmpty(clueId)) sr.enabled = !Clues.Has(clueId); }
}
