using UnityEngine;

/// <summary>
/// The player's health. Other scripts call TakeDamage and Heal and look at "isDead"; what happens then is up to them.
/// A hit turns the screen edges red for a moment, and the bar is visible while some health is missing.
/// </summary>
public class PlayerHealth : MonoBehaviour
{
    public float maxHealth = 100f;

    [Header("Look")]
    public Vector2 barSize = new Vector2(260f, 18f);
    [Tooltip("Can çubuğunun ekranın sol altından uzaklığı (piksel).")]
    public Vector2 barPosition = new Vector2(30f, 30f);
    public Color barColor = new Color(0.9f, 0.1f, 0.1f, 1f);
    public Color backColor = new Color(0f, 0f, 0f, 0.7f);
    [Tooltip("Hasar alınca ekranın kenarında çıkan renk.")]
    public Color hitColor = new Color(0.9f, 0f, 0f, 0.6f);
    [Tooltip("Kırmızılığın geçme süresi (saniye).")]
    public float hitTime = 0.7f;

    [Header("State (oyun sırasında izlemek için)")]
    public float health = 100f;
    public bool isDead;
    [Tooltip("1 = şimdi vuruldu, 0 = geçti.")]
    public float hitAmount;

    private Texture2D edgeTexture;

    private void Start()
    {
        useGUILayout = false; // OnGUI uses fixed positions only, so Unity can skip its layout step every frame.
        Heal();
    }

    public void TakeDamage(float damage)
    {
        if (isDead) return;

        health = Mathf.Max(0f, health - damage);
        isDead = health <= 0f;
        hitAmount = 1f;
    }

    public void Heal()
    {
        health = maxHealth;
        isDead = false;
    }

    private void Update()
    {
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
        if (health < maxHealth)
        {
            Rect bar = new Rect(barPosition.x, Screen.height - barPosition.y - barSize.y, barSize.x, barSize.y);
            GUI.color = backColor;
            GUI.DrawTexture(new Rect(bar.x - 3f, bar.y - 3f, bar.width + 6f, bar.height + 6f), Texture2D.whiteTexture);
            GUI.color = barColor;
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * health / maxHealth, bar.height), Texture2D.whiteTexture);
        }
        GUI.color = Color.white;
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
