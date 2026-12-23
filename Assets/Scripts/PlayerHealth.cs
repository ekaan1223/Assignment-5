using UnityEngine;

/// <summary>
/// The player's health. Other scripts call TakeDamage and Heal and look at "isDead"; what happens then is up to them.
/// A hit turns the screen edges red for a moment, and the bar is always at the top left.
/// </summary>
public class PlayerHealth : MonoBehaviour
{
    public float maxHealth = 100f;
    [Tooltip("Bir hasardan sonra yeni hasar alınmayan süre (saniye).")]
    public float safeTime = 0.8f;
    [Tooltip("Bond bu yükseklikten (dünya Y, metre) aşağı düşerse ölür: haritanın dışına düşünce sonsuza kadar düşmesin.")]
    public float lowestHeight = -80f;

    [Header("Look")]
    public Vector2 barSize = new Vector2(260f, 18f);
    [Tooltip("Can çubuğunun ekranın sol üstünden uzaklığı (piksel).")]
    public Vector2 barPosition = new Vector2(30f, 30f);
    public Color barColor = new Color(0.9f, 0.1f, 0.1f, 1f);
    public Color backColor = new Color(0.15f, 0.15f, 0.18f, 1f);
    public Color frameColor = Color.black;
    [Tooltip("Hasar alınca ekranın kenarında çıkan renk.")]
    public Color hitColor = new Color(0.9f, 0f, 0f, 0.6f);
    [Tooltip("Kırmızılığın geçme süresi (saniye).")]
    public float hitTime = 0.7f;

    [Header("State (oyun sırasında izlemek için)")]
    public float health = 100f;
    public bool isDead;
    [Tooltip("1 = şimdi vuruldu, 0 = geçti.")]
    public float hitAmount;
    [Tooltip("Hasar alınmayan sürenin kalanı (saniye).")]
    public float safeTimeLeft;

    private Texture2D edgeTexture;

    private void Start()
    {
        useGUILayout = false; // OnGUI uses fixed positions only, so Unity can skip its layout step every frame.
        Heal();
    }

    /// <summary>Returns true when it really hurt: not right after another hit and not when he is already dead.</summary>
    public bool TakeDamage(float damage)
    {
        if (isDead || safeTimeLeft > 0f) return false;

        health = Mathf.Max(0f, health - damage);
        isDead = health <= 0f;
        hitAmount = 1f;
        safeTimeLeft = safeTime;
        return true;
    }

    public void Heal()
    {
        health = maxHealth;
        isDead = false;
    }

    private void Update()
    {
        safeTimeLeft = Mathf.Max(0f, safeTimeLeft - Time.deltaTime);
        if (!isDead && transform.position.y < lowestHeight)
        {
            safeTimeLeft = 0f;
            TakeDamage(maxHealth); // the mission fails and starts again from the restart point
        }
        hitAmount = Mathf.MoveTowards(hitAmount, 0f, Time.deltaTime / Mathf.Max(0.01f, hitTime));
    }

    private void OnGUI()
    {
        if (hitAmount > 0f)
        {
            if (edgeTexture == null) MakeEdgeTexture();
            GUI.color = new Color(hitColor.r, hitColor.g, hitColor.b, hitColor.a * hitAmount);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), edgeTexture);
        }

        // Ink frame, dark back, the health, and a light line on top of it.
        Rect bar = new Rect(barPosition.x, barPosition.y, barSize.x, barSize.y);
        float filled = maxHealth > 0f ? bar.width * Mathf.Clamp01(health / maxHealth) : 0f;
        DrawBox(new Rect(bar.x - 3f, bar.y - 3f, bar.width + 6f, bar.height + 6f), frameColor);
        DrawBox(bar, backColor);
        DrawBox(new Rect(bar.x, bar.y, filled, bar.height), Color.Lerp(barColor, Color.white, hitAmount));
        DrawBox(new Rect(bar.x, bar.y + 2f, filled, bar.height * 0.2f), new Color(1f, 1f, 1f, 0.35f));
        GUI.color = Color.white;
    }

    private void DrawBox(Rect rect, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
    }

    // White at the edges, clear in the middle.
    private void MakeEdgeTexture()
    {
        int size = 64;
        edgeTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        edgeTexture.wrapMode = TextureWrapMode.Clamp;
        for (int x = 0; x < size; x++)
        {
            for (int y = 0; y < size; y++)
            {
                Vector2 fromMiddle = new Vector2((x + 0.5f) / size - 0.5f, (y + 0.5f) / size - 0.5f) * 2f;
                edgeTexture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.InverseLerp(0.6f, 1.3f, fromMiddle.magnitude)));
            }
        }
        edgeTexture.Apply();
    }
}
