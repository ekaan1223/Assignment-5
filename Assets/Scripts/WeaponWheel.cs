using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>One circle of the menu.</summary>
[System.Serializable]
public class WheelEntry
{
    public WeaponItem item;
    [Tooltip("Dairenin içindeki yazı.")]
    public string title;
    [Tooltip("Seçilince ortada çıkan açıklama.")]
    public string description;
}

/// <summary>
/// The menu for weapons and gadgets, like in Marvel's Spider-Man: hold F, the game slows down, push the mouse toward an item, let F go.
/// It also shows the chosen item in the corner of the screen, and a small X on the crosshair when a shot hits a soldier. Every reference is assigned in the Inspector.
/// </summary>
public class WeaponWheel : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    public BondWeapons weapons;
    public PlayerController player;
    [Tooltip("Main Camera'daki Third Person Camera. Menü açıkken kamera dönmez.")]
    public ThirdPersonCamera cameraRig;

    [Header("Menu")]
    [Tooltip("Basılı tutunca menü açılır, bırakınca seçer.")]
    public Key openKey = Key.F;
    [Tooltip("Menü açıkken oyunun hızı. 1 = normal.")]
    public float slowScale = 0.15f;
    [Tooltip("Farenin bir seçeneğe geçmek için gitmesi gereken yol (piksel).")]
    public float mouseTravel = 40f;
    [Tooltip("Üstten başlayıp saat yönünde dizilir.")]
    public List<WheelEntry> entries = new List<WheelEntry>();

    [Header("Look (1080p ekrana göre piksel)")]
    public float wheelRadius = 230f;
    public float circleSize = 170f;
    public int titleFontSize = 20;
    public int descriptionFontSize = 18;
    public Color screenColor = new Color(0f, 0f, 0f, 0.45f);
    public Color circleColor = new Color(0.1f, 0.1f, 0.1f, 0.9f);
    public Color selectedColor = new Color(1f, 0.85f, 0.1f, 1f);
    public Color brokenColor = new Color(0.3f, 0.3f, 0.3f, 0.5f);
    public string brokenText = "BROKEN";
    public string cornerHint = "Hold F to choose    Left click to use";
    [Tooltip("Şarjör dolu değilken köşedeki yazıya eklenir.")]
    public string reloadHint = "R to reload";
    public string reloadingText = "RELOADING...";
    [Tooltip("Susturucunun kalan atışı. {0} = sayı.")]
    public string silencerText = "{0} quiet shots left";
    [Tooltip("Şarjör boşken köşedeki yazının rengi.")]
    public Color emptyColor = new Color(1f, 0.25f, 0.2f, 1f);

    [Header("Hit marker (mermi askere değince çıkan X)")]
    [Tooltip("X'in ekranda kalma süresi (saniye). 0 = X çıkmaz.")]
    public float markTime = 0.35f;
    [Tooltip("Çizgilerin uzunluğu, kalınlığı ve ortadaki boşluk (1080p ekrana göre piksel).")]
    public float markLength = 15f;
    public float markThickness = 3.5f;
    public float markGap = 9f;
    [Tooltip("Asker öldüyse X bununla büyür.")]
    public float markKillSize = 1.4f;
    public Color hitColor = Color.white;
    [Tooltip("Asker bu mermiyle öldüyse X'in rengi.")]
    public Color killColor = new Color(1f, 0.2f, 0.15f, 1f);

    [Header("State (oyun sırasında izlemek için)")]
    public bool isOpen;
    public int highlighted;

    private float normalFixedDeltaTime;
    private Vector2 pointer;
    private float hitLeft;
    private bool hitKilled;
    private Texture2D disc;
    private GUIStyle style;

    private void Awake()
    {
        normalFixedDeltaTime = Time.fixedDeltaTime;
        useGUILayout = false; // OnGUI uses fixed positions only, so Unity can skip its layout step every frame.
    }

    private void Start()
    {
        if (weapons != null && player != null && cameraRig != null && entries.Count > 0) return;
        Debug.LogWarning("WeaponWheel: Weapons, Player, Camera Rig ve Entries Inspector'dan atanmalı. Menü açılmaz.", this);
        enabled = false;
    }

    private void OnDisable()
    {
        Close();
    }

    /// <summary>Shows the X for a moment. BondWeapons calls it when a shot hits a soldier.</summary>
    public void ShowHit(bool killed)
    {
        hitLeft = markTime;
        hitKilled = killed;
    }

    private void Update()
    {
        hitLeft = Mathf.Max(0f, hitLeft - Time.deltaTime);
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;

        if (!isOpen)
        {
            if (keyboard[openKey].wasPressedThisFrame && weapons.CanUse()) Open();
            return;
        }

        if (!weapons.CanUse())
        {
            Close();
            return;
        }
        if (!keyboard[openKey].isPressed)
        {
            weapons.selected = entries[highlighted].item;
            Close();
            return;
        }

        SetTime(slowScale); // every frame, because Player Controller's own slow motion can end in between
        if (Mouse.current == null) return;
        pointer = Vector2.ClampMagnitude(pointer + Mouse.current.delta.ReadValue(), mouseTravel * 1.5f);
        if (pointer.magnitude < mouseTravel) return;
        int nearest = Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(pointer.x, pointer.y) / (Mathf.PI * 2f), 1f) * entries.Count) % entries.Count;
        if (weapons.IsAvailable(entries[nearest].item)) highlighted = nearest;
    }

    private void Open()
    {
        isOpen = true;
        pointer = Vector2.zero;
        cameraRig.isLookLocked = true;
        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i].item == weapons.selected) highlighted = i;
        }
        SetTime(slowScale);
    }

    private void Close()
    {
        if (!isOpen) return;
        isOpen = false;
        if (cameraRig != null) cameraRig.isLookLocked = false;
        SetTime(player != null && player.isSlowMotion ? player.slowMotionScale : 1f);
    }

    private void SetTime(float scale)
    {
        Time.timeScale = scale;
        Time.fixedDeltaTime = normalFixedDeltaTime * scale;
    }

    // ---------- Drawing ----------

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        if (hitLeft > 0f && !isOpen) DrawHit(Screen.height / 1080f);
        if (!isOpen && !weapons.CanUse()) return;

        if (disc == null) MakeDisc();
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label);
            style.fontStyle = FontStyle.Bold;
            style.wordWrap = true;
        }
        float size = Screen.height / 1080f;
        if (isOpen) DrawWheel(size);
        else DrawCorner(size);
    }

    // Four short lines around the crosshair. They start a little further out, close in and fade away.
    private void DrawHit(float size)
    {
        float left = hitLeft / markTime;
        if (hitKilled) size *= markKillSize;
        Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        float start = markGap * size * Mathf.Lerp(1f, 1.8f, left * left);
        float length = markLength * size;
        float thickness = Mathf.Max(1f, markThickness * size);
        Color color = hitKilled ? killColor : hitColor;
        color.a *= Mathf.Clamp01(left * 2f);

        Matrix4x4 normalMatrix = GUI.matrix;
        for (int i = 0; i < 4; i++)
        {
            GUI.matrix = normalMatrix;
            GUIUtility.RotateAroundPivot(45f + 90f * i, center);
            GUI.color = new Color(0f, 0f, 0f, color.a * 0.6f); // dark edge, so it can be seen on snow and sky too
            GUI.DrawTexture(new Rect(center.x + start - 1f, center.y - thickness * 0.5f - 1f, length + 2f, thickness + 2f), Texture2D.whiteTexture);
            GUI.color = color;
            GUI.DrawTexture(new Rect(center.x + start, center.y - thickness * 0.5f, length, thickness), Texture2D.whiteTexture);
        }
        GUI.matrix = normalMatrix;
        GUI.color = Color.white;
    }

    private void DrawWheel(float size)
    {
        GUI.color = screenColor;
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = Color.white;

        Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        for (int i = 0; i < entries.Count; i++)
        {
            float angle = i * Mathf.PI * 2f / entries.Count;
            Vector2 middle = center + new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle)) * wheelRadius * size;
            bool isBroken = !weapons.IsAvailable(entries[i].item);
            bool isChosen = i == highlighted && !isBroken;

            float width = circleSize * size * (isChosen ? 1.12f : 1f);
            Rect rect = new Rect(middle.x - width * 0.5f, middle.y - width * 0.5f, width, width);
            GUI.color = isBroken ? brokenColor : isChosen ? selectedColor : circleColor;
            GUI.DrawTexture(rect, disc);
            GUI.color = Color.white;
            DrawText(Shrink(rect, 0.1f), Title(entries[i]), titleFontSize * size, isChosen ? Color.black : Color.white, TextAnchor.MiddleCenter, false);
        }

        float inside = (wheelRadius * 2f - circleSize) * size;
        Rect text = new Rect(center.x - inside * 0.45f, center.y - inside * 0.4f, inside * 0.9f, inside * 0.8f);
        DrawText(text, entries[highlighted].description, descriptionFontSize * size, Color.white, TextAnchor.MiddleCenter, true);
    }

    private void DrawCorner(float size)
    {
        string title = "";
        foreach (WheelEntry entry in entries)
        {
            if (entry.item == weapons.selected) title = entry.title;
        }
        string hint = cornerHint;
        Color color = selectedColor;
        if (weapons.HasMagazine(weapons.selected))
        {
            int left = weapons.AmmoLeft(weapons.selected);
            title += "  " + (weapons.isReloading ? reloadingText : Ammo(weapons.selected));
            if (left == 0 && !weapons.isReloading) color = emptyColor;
            if (left < weapons.MagazineSize(weapons.selected)) hint = reloadHint + "    " + hint;
            if (weapons.selected == WeaponItem.SilencedBullet) hint = string.Format(silencerText, weapons.silencerLeft) + "    " + hint;
        }
        Rect rect = new Rect(Screen.width - 930f * size, Screen.height - 100f * size, 900f * size, 40f * size);
        DrawText(rect, title, 26f * size, color, TextAnchor.MiddleRight, true);
        rect.y += 38f * size;
        DrawText(rect, hint, 16f * size, Color.white, TextAnchor.MiddleRight, true);
    }

    private string Title(WheelEntry entry)
    {
        if (entry.item == WeaponItem.SilencedBullet && weapons.silencerLeft <= 0) return entry.title + "\n" + brokenText;
        return weapons.HasMagazine(entry.item) ? entry.title + "\n" + Ammo(entry.item) : entry.title;
    }

    private string Ammo(WeaponItem item)
    {
        return weapons.AmmoLeft(item) + "/" + weapons.MagazineSize(item);
    }

    private Rect Shrink(Rect rect, float part)
    {
        return new Rect(rect.x + rect.width * part, rect.y, rect.width * (1f - part * 2f), rect.height);
    }

    private void DrawText(Rect rect, string text, float fontSize, Color color, TextAnchor anchor, bool hasShadow)
    {
        style.fontSize = Mathf.Max(8, Mathf.RoundToInt(fontSize));
        style.alignment = anchor;
        if (hasShadow)
        {
            style.normal.textColor = Color.black;
            GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), text, style);
        }
        style.normal.textColor = color;
        GUI.Label(rect, text, style);
    }

    // A white circle with a soft edge.
    private void MakeDisc()
    {
        int size = 128;
        disc = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int x = 0; x < size; x++)
        {
            for (int y = 0; y < size; y++)
            {
                float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size * 0.5f, size * 0.5f));
                disc.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(size * 0.5f - 1f - distance)));
            }
        }
        disc.Apply();
    }
}
