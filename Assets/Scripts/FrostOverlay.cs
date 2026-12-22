using UnityEngine;

/// <summary>
/// Slow motion (bullet time) look. While the game is slowed, the ComicInk screen shader turns the picture grey,
/// draws heavier ink and grows frosted glass in from the screen edges; it all melts away when time is normal again.
/// The shader settings (grey amount, frost width, blur, tint, extra ink) are on M_PostProcess_ComicInk_01a.
/// Optional: flat comic ice crystals drawn on top (Draw Ice Crystals).
/// Put it on the Main Camera and drag the Player into "Player".
/// </summary>
public class FrostOverlay : MonoBehaviour
{
    [Tooltip("Player'daki Player Controller. Yavaşlama bilgisini buradan okur.")]
    public PlayerController player;

    [Header("Look")]
    [Tooltip("Efektin en güçlü hali. 1 = tam, 0.5 = yarı.")]
    public float strength = 1f;
    [Tooltip("Açıksa buzlu camın üstüne düz çizgi roman buz kristalleri de çizilir.")]
    public bool drawIceCrystals = false;
    [Tooltip("Buzun ekranın kenarından ne kadar içeri girdiği. 0.35 = kenardan ekranın yaklaşık üçte biri.")]
    public float frostWidth = 0.35f;
    public Color iceColor = new Color(0.75f, 0.92f, 1f, 0.75f);
    public Color highlightColor = new Color(1f, 1f, 1f, 0.95f);
    [Tooltip("Buzun kenarındaki çizgi roman mürekkep çizgisi.")]
    public Color inkColor = new Color(0.05f, 0.1f, 0.18f, 0.9f);
    [Tooltip("Mürekkep çizgisinin kalınlığı.")]
    public float inkWidth = 0.04f;
    [Tooltip("Kenarın ne kadar sivri/pürüzlü olduğu.")]
    public float jaggedness = 0.6f;

    [Header("Motion")]
    [Tooltip("Buzlanma ve erime hızı (gerçek zaman, yavaşlamadan etkilenmez).")]
    public float speed = 3f;
    [Tooltip("Buzun kaç adımda büyüdüğü. Çok = daha akıcı.")]
    public int steps = 8;
    [Tooltip("Buz dokusunun çözünürlüğü.")]
    public int textureSize = 256;

    [Header("State (oyun sırasında izlemek için)")]
    public float amount;

    private Texture2D[] frames;
    private int builtSteps;
    private int builtSize;

    private void Awake()
    {
        useGUILayout = false; // OnGUI uses fixed positions only, so Unity can skip its layout step every frame.
    }

    private void Update()
    {
        bool slow = player != null && player.isSlowMotion;
        amount = Mathf.MoveTowards(amount, slow ? 1f : 0f, speed * Time.unscaledDeltaTime);

        // Tells the ComicInk screen shader how strong the grey + frosted glass should be.
        Shader.SetGlobalFloat("_POWFrost", amount * strength);
    }

    private void OnDisable()
    {
        Shader.SetGlobalFloat("_POWFrost", 0f);
    }

    private void OnGUI()
    {
        if (!drawIceCrystals || amount <= 0.001f || strength <= 0f) return;
        if (frames == null || builtSteps != steps || builtSize != textureSize) BuildFrames();

        // Pick the frame for how far the frost has grown, and fade between two frames for smoothness.
        float position = amount * (frames.Length - 1);
        int index = Mathf.Min(frames.Length - 2, Mathf.FloorToInt(position));
        float blend = position - index;
        Rect screen = new Rect(0f, 0f, Screen.width, Screen.height);

        GUI.color = new Color(1f, 1f, 1f, strength * (1f - blend));
        GUI.DrawTexture(screen, frames[index]);
        GUI.color = new Color(1f, 1f, 1f, strength * blend);
        GUI.DrawTexture(screen, frames[index + 1]);
        GUI.color = Color.white;
    }

    private void BuildFrames()
    {
        builtSteps = Mathf.Max(2, steps);
        builtSize = Mathf.Max(32, textureSize);
        int size = builtSize;

        // One "frost value" per pixel: high at the screen edge, ragged by noise. Each frame shows a bit more of it.
        float[] value = new float[size * size];
        float[] shine = new float[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size;
                float v = (y + 0.5f) / size;
                float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                float noise = Mathf.PerlinNoise(u * 7f, v * 7f) * 0.6f + Mathf.PerlinNoise(u * 23f + 5f, v * 23f + 9f) * 0.4f;
                value[y * size + x] = 1f - edge / Mathf.Max(0.01f, frostWidth * 0.5f) + (noise - 0.5f) * jaggedness;
                shine[y * size + x] = Mathf.PerlinNoise(u * 40f + 3f, v * 6f + 1f);
            }
        }

        frames = new Texture2D[builtSteps];
        for (int f = 0; f < builtSteps; f++)
        {
            float grow = (float)f / (builtSteps - 1);
            float threshold = 1f - grow;
            Color32[] pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                float depth = value[i] - threshold;
                Color c = new Color(0f, 0f, 0f, 0f);
                if (f > 0 && depth > 0f)
                {
                    if (depth < inkWidth) c = inkColor;
                    else if (shine[i] > 0.62f) c = highlightColor;
                    else c = iceColor;
                }
                pixels[i] = c;
            }

            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.SetPixels32(pixels);
            texture.Apply();
            frames[f] = texture;
        }
    }
}
