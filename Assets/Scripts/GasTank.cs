using UnityEngine;

/// <summary>
/// The gas of the grappling gun. Every hook uses some, and it fills up slowly while no hook is in use.
/// PlayerInteraction and SkydiveIntro ask "HasGas", call "Use" for every shot and "Refill" while the hook is not out.
/// It is drawn as a gas can under the health bar: the lines on the can show how many hooks are left.
/// </summary>
public class GasTank : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    [Tooltip("Player'daki Player Interaction. Bidon sadece grappling gun alındıktan sonra görünür.")]
    public PlayerInteraction interaction;

    [Header("Gas")]
    [Tooltip("Dolu bidondaki gaz.")]
    public float maxGas = 100f;
    [Tooltip("Bir kancanın harcadığı gaz. 100 gaz / 20 = tam dolu bidonla 5 kanca.")]
    public float gasPerHook = 20f;
    [Tooltip("Kanca kullanılmazken bir saniyede dolan gaz. 4 = beş saniyede bir kanca, 25 saniyede tam dolu.")]
    public float refillPerSecond = 4f;

    [Header("Sound (boş bırakılabilir, klip sürükle)")]
    [Tooltip("Bidonda bir kancalık gaz daha dolunca çalar (her çizgide bir kez). Sesi Player Interaction > Sounds çalar.")]
    public SoundSet chargeSounds = new SoundSet();

    [Header("Look")]
    [Tooltip("Bidonun ekranın sol üstünden uzaklığı (piksel).")]
    public Vector2 canPosition = new Vector2(27f, 64f);
    public Vector2 canSize = new Vector2(80f, 100f);
    public Color gasColor = new Color(1f, 0.6f, 0.1f, 1f);
    [Tooltip("Bir kancaya bile yetmeyince gazın rengi.")]
    public Color lowColor = new Color(0.9f, 0.1f, 0.1f, 1f);
    public Color emptyColor = new Color(0.15f, 0.15f, 0.18f, 1f);
    [Tooltip("Kapak ve sap.")]
    public Color metalColor = new Color(0.75f, 0.12f, 0.1f, 1f);
    public Color inkColor = Color.black;
    [Tooltip("Gaz yetmeyince bidonun titreyip yanıp söndüğü süre (saniye).")]
    public float warningTime = 0.6f;
    [Tooltip("Gaz yetmeyince bidonun yanında çıkan yazı.")]
    public string noGasText = "NO GAS!";
    public int noGasFontSize = 26;

    [Header("State (oyun sırasında izlemek için)")]
    public float gas = 100f;
    public float warningLeft;

    // The can is made on a small canvas of 64 x 80 pixels. The body, where the gas is, goes from BodyBottom to BodyTop.
    private const int CanvasWidth = 64;
    private const int CanvasHeight = 80;
    private const float BodyBottom = 5f;
    private const float BodyTop = 56f;

    private Texture2D inkTexture;
    private Texture2D bodyTexture;
    private Texture2D metalTexture;
    private GUIStyle textStyle;

    private void Start()
    {
        useGUILayout = false; // OnGUI uses fixed positions only, so Unity can skip its layout step every frame.
        if (interaction == null) Debug.LogWarning("GasTank: Interaction Inspector'dan atanmalı. Gaz göstergesi görünmez.", this);
        if (chargeSounds.clips.Count == 0) Debug.LogWarning("GasTank: Charge Sounds boş, kanca şarjı dolunca ses çalmaz.", this);
        Fill();
    }

    public bool HasGas()
    {
        return HasGas(gasPerHook);
    }

    public bool HasGas(float amount)
    {
        return gas >= amount;
    }

    public void Use()
    {
        Use(gasPerHook);
    }

    /// <summary>IntelHook uses its own amount.</summary>
    public void Use(float amount)
    {
        gas = Mathf.Max(0f, gas - amount);
    }

    public void Refill()
    {
        int before = FullHooks();
        gas = Mathf.Min(maxGas, gas + refillPerSecond * Time.deltaTime);
        if (FullHooks() > before && interaction != null && interaction.sounds != null) interaction.sounds.PlayStep(chargeSounds, 1f);
    }

    // How many hooks the gas is enough for.
    private int FullHooks()
    {
        return gasPerHook > 0f ? Mathf.FloorToInt(gas / gasPerHook + 0.001f) : 0;
    }

    public void Fill()
    {
        gas = maxGas;
    }

    /// <summary>E was pressed without enough gas: the can shakes and blinks.</summary>
    public void ShowNoGas()
    {
        warningLeft = warningTime;
    }

    private void Update()
    {
        warningLeft = Mathf.Max(0f, warningLeft - Time.deltaTime);
    }

    private void OnGUI()
    {
        if (interaction == null || !interaction.hasGrappleGun || Event.current.type != EventType.Repaint) return;

        if (inkTexture == null) MakeCan();

        bool warning = warningLeft > 0f;
        Rect can = new Rect(canPosition.x, canPosition.y, canSize.x, canSize.y);
        if (warning) can.x += Mathf.Sin(warningLeft * 70f) * 5f;
        bool blink = warning && Mathf.Repeat(warningLeft, 0.2f) > 0.1f;

        Draw(can, inkTexture, blink ? Color.white : inkColor);
        Draw(can, metalTexture, metalColor);
        Draw(can, bodyTexture, emptyColor);

        // The gas: only the lower part of the body is drawn.
        float level = maxGas > 0f ? Mathf.Clamp01(gas / maxGas) : 0f;
        float top = LevelToCan(level);
        GUI.color = HasGas() ? gasColor : lowColor;
        GUI.DrawTextureWithTexCoords(new Rect(can.x, can.y + can.height * (1f - top), can.width, can.height * top), bodyTexture, new Rect(0f, 0f, 1f, top));

        // One line for every hook.
        int hooks = gasPerHook > 0f ? Mathf.FloorToInt(maxGas / gasPerHook + 0.001f) : 0;
        for (int i = 1; i <= hooks && hooks <= 20; i++)
        {
            float share = i * gasPerHook / maxGas;
            if (share > 0.99f) break;
            Rect line = new Rect(can.x + can.width * 0.1f, can.y + can.height * (1f - LevelToCan(share)) - 1f, can.width * 0.8f, 2f);
            Draw(line, Texture2D.whiteTexture, inkColor);
        }

        if (warning) DrawNoGas(new Rect(can.xMax + 12f, can.y, 300f, can.height));
        GUI.color = Color.white;
    }

    private void DrawNoGas(Rect rect)
    {
        if (textStyle == null)
        {
            textStyle = new GUIStyle(GUI.skin.label);
            textStyle.alignment = TextAnchor.MiddleLeft;
            textStyle.fontStyle = FontStyle.Bold;
        }
        textStyle.fontSize = noGasFontSize;
        GUI.color = Color.white;
        textStyle.normal.textColor = Color.black;
        GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), noGasText, textStyle);
        textStyle.normal.textColor = gasColor;
        GUI.Label(rect, noGasText, textStyle);
    }

    private void Draw(Rect rect, Texture2D texture, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(rect, texture);
    }

    // 0 = bottom of the body, 1 = its top; the result is a share of the whole picture.
    private float LevelToCan(float level)
    {
        return Mathf.Lerp(BodyBottom, BodyTop, level) / CanvasHeight;
    }

    // ---------- The shape of the can ----------

    // Three white pictures, coloured while drawing: everything with an ink edge, the body, and the metal parts.
    private void MakeCan()
    {
        inkTexture = NewTexture();
        bodyTexture = NewTexture();
        metalTexture = NewTexture();
        for (int x = 0; x < CanvasWidth; x++)
        {
            for (int y = 0; y < CanvasHeight; y++)
            {
                Vector2 point = new Vector2(x + 0.5f, y + 0.5f);
                float body = Box(point, 5f, BodyBottom, 59f, BodyTop, 7f);
                float neck = Box(point, 41f, 58f, 53f, 66f, 0f);
                float cap = Box(point, 38f, 66f, 56f, 73f, 2f);
                float handle = Mathf.Max(Box(point, 7f, 58f, 34f, 73f, 5f), -Box(point, 13f, 58f, 28f, 67f, 2f));
                float metal = Mathf.Min(neck, Mathf.Min(cap, handle));
                Paint(bodyTexture, x, y, body);
                Paint(metalTexture, x, y, metal);
                Paint(inkTexture, x, y, Mathf.Min(body, metal) - 3f);
            }
        }
        inkTexture.Apply();
        bodyTexture.Apply();
        metalTexture.Apply();
    }

    private Texture2D NewTexture()
    {
        Texture2D texture = new Texture2D(CanvasWidth, CanvasHeight, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        return texture;
    }

    // Distance to a box with round corners. Below 0 = inside.
    private float Box(Vector2 point, float left, float bottom, float right, float top, float corner)
    {
        Vector2 middle = new Vector2((left + right) * 0.5f, (bottom + top) * 0.5f);
        float x = Mathf.Abs(point.x - middle.x) - (right - left) * 0.5f + corner;
        float y = Mathf.Abs(point.y - middle.y) - (top - bottom) * 0.5f + corner;
        return new Vector2(Mathf.Max(x, 0f), Mathf.Max(y, 0f)).magnitude + Mathf.Min(Mathf.Max(x, y), 0f) - corner;
    }

    private void Paint(Texture2D texture, int x, int y, float distance)
    {
        texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - distance)));
    }
}
