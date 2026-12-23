using UnityEngine;

public enum RockStep
{
    Off,
    LookAtRock,
    LookAtBond,
    Aim,
    FlyPast
}

public enum RockResult
{
    Waiting,
    Hooked,
    Hit
}

/// <summary>
/// The last danger before the parachute: a rock flies straight at Bond and time slows down. The camera shows the rock,
/// then Bond, then it turns to another rock while spy vision is on. E in time hooks that one and pulls him out of the way.
/// Too late: the rock hits him. SkydiveIntro starts it, moves it and does what follows. Every reference is assigned in the Inspector.
/// Both rocks are children of the rubble root, so they fall together with Bond. All times are in real seconds.
/// </summary>
public class RockEscape : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    [Tooltip("Bond'a çarpmaya gelen kaya.")]
    public Transform crashRock;
    [Tooltip("Kancayı atacağı kaya.")]
    public Transform hookRock;
    public PlayerController player;
    [Tooltip("Main Camera'daki Third Person Camera.")]
    public ThirdPersonCamera cameraRig;
    [Tooltip("Main Camera.")]
    public Camera viewCamera;
    [Tooltip("Main Camera'daki Spy Vision. Boşsa casus görüşü açılmaz.")]
    public SpyVision spyVision;

    [Header("When")]
    [Tooltip("Paraşüte bu kadar metre kalınca kaya gelir. Kanca menzilinden (Skydive Intro > Grapple Range) büyük olsun, yoksa oyuncu önce paraşüte kanca atar.")]
    public float startRange = 48f;

    [Header("Time (gerçek saniye)")]
    [Tooltip("Zamanın hızı. 0.1 = on kat yavaş.")]
    public float slowTime = 0.12f;
    [Tooltip("Kameranın kayayı gösterdiği süre.")]
    public float rockLookTime = 1.4f;
    [Tooltip("Kameranın Bond'u gösterdiği süre.")]
    public float bondLookTime = 1.1f;
    [Tooltip("Kameranın bir yerden öbürüne geçiş süresi.")]
    public float cameraMoveTime = 0.5f;
    [Tooltip("E'ye basmak için verilen süre. Büyük = kolay.")]
    public float pressTime = 2f;

    [Header("Rocks")]
    [Tooltip("Çarpacak kaya Bond'dan bu kadar uzakta başlar (metre).")]
    public float rockStartDistance = 70f;
    [Tooltip("Kayanın ortası Bond'a bu kadar yaklaşınca çarpmış olur (metre).")]
    public float rockHitDistance = 2.5f;
    [Tooltip("Çarpacak kayanın geldiği yön: paraşüte göre kaç derece yanda ve kaç derece yukarıda.")]
    public Vector2 rockAngle = new Vector2(-60f, 20f);
    [Tooltip("Tutunulacak kayanın uzaklığı (metre).")]
    public float hookDistance = 22f;
    [Tooltip("Tutunulacak kayanın yönü: paraşüte göre kaç derece yanda ve kaç derece yukarıda.")]
    public Vector2 hookAngle = new Vector2(35f, 10f);
    [Tooltip("Çarpan kayanın hasarı. Toplam can Player Health'te.")]
    public float damage = 40f;
    [Tooltip("Kayanın dönme hızı (derece/saniye).")]
    public float spin = 220f;
    [Tooltip("Kurtulunca kayanın uçup gittiği süre (saniye).")]
    public float flyPastTime = 2f;

    [Header("Camera")]
    [Tooltip("Kayayı gösterirken kameranın yeri (metre): x = yan, y = yukarı, z = kayanın arkasına.")]
    public Vector3 rockCamera = new Vector3(4f, 3f, 8f);
    [Tooltip("Bond'u gösterirken kameranın yeri (metre): x = yan, y = yukarı, z = Bond'un önüne.")]
    public Vector3 bondCamera = new Vector3(2.2f, 0.5f, 2.8f);

    [Header("Look")]
    public string text = "HOOK THE ROCK!";
    public int textFontSize = 34;
    [Tooltip("Tuşun yazıldığı dairenin çapı (piksel). Dışındaki halka süre bitince buna değer.")]
    public float keySize = 84f;
    [Tooltip("Halkanın başlangıç çapı (piksel).")]
    public float ringSize = 280f;
    public Color ringColor = new Color(1f, 0.85f, 0.1f, 1f);
    [Tooltip("Süre biterken halkanın rengi.")]
    public Color lateColor = new Color(1f, 0.2f, 0.1f, 1f);

    [Header("State (oyun sırasında izlemek için)")]
    public RockStep step = RockStep.Off;
    [Tooltip("Bu düşüşte kaya geldi mi.")]
    public bool wasUsed;
    [Tooltip("Tutunulacak kayaya bakış yönü (derece).")]
    public float hookYaw;
    [Tooltip("Kayanın Bond'u ittiği yön.")]
    public Vector3 hitDirection;
    [Tooltip("E için kalan sürenin payı. 1 = yeni başladı, 0 = bitti.")]
    public float timeShare;

    private float time;
    private Vector3 rockSide; // from Bond to where the rock comes from
    private Vector3 hookSide;
    private Texture2D ringTexture;
    private Texture2D discTexture;
    private GUIStyle textStyle;

    private void Awake()
    {
        if (crashRock == null || hookRock == null || player == null || cameraRig == null || viewCamera == null)
        {
            Debug.LogWarning("RockEscape: Crash Rock, Hook Rock, Player, Camera Rig ve View Camera Inspector'dan atanmalı. Kaya sahnesi oynamaz.", this);
            enabled = false;
            return;
        }
        if (spyVision == null) Debug.LogWarning("RockEscape: Spy Vision boş, sahnede casus görüşü açılmaz.", this);
        ResetRocks();
    }

    // The level was restarted in the middle of the scene: the next one must not start slow.
    private void OnDisable()
    {
        if (IsSlow()) EndSlow();
    }

    private bool IsSlow()
    {
        return step == RockStep.LookAtRock || step == RockStep.LookAtBond || step == RockStep.Aim;
    }

    /// <summary>A new fall: the rock can come again.</summary>
    public void ResetRocks()
    {
        step = RockStep.Off;
        wasUsed = false;
        crashRock.gameObject.SetActive(false);
        hookRock.gameObject.SetActive(false);
    }

    public void Begin(Vector3 middle, Vector3 parachute)
    {
        wasUsed = true;
        step = RockStep.LookAtRock;
        time = 0f;
        timeShare = 1f;

        // Both directions are measured from the way to the parachute, so the hook also brings him closer to it.
        Vector3 way = parachute - middle;
        float yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
        rockSide = Quaternion.Euler(-rockAngle.y, yaw + rockAngle.x, 0f) * Vector3.forward;
        hookSide = Quaternion.Euler(-hookAngle.y, yaw + hookAngle.x, 0f) * Vector3.forward;
        hookYaw = yaw + hookAngle.x;
        hitDirection = -rockSide;

        crashRock.position = middle + rockSide * rockStartDistance;
        hookRock.position = middle + hookSide * hookDistance;
        crashRock.gameObject.SetActive(true);
        hookRock.gameObject.SetActive(true);
    }

    /// <summary>Called every frame until it returns something else than Waiting. "pressed" = the hook key.</summary>
    public RockResult Move(Vector3 middle, bool pressed)
    {
        Time.timeScale = slowTime; // every frame, because the pause menu sets it back to 1
        time += Mathf.Min(Time.unscaledDeltaTime, 0.1f);

        float aimStart = rockLookTime + bondLookTime + cameraMoveTime;
        float wholeTime = aimStart + pressTime;
        float distance = Mathf.Lerp(rockStartDistance, rockHitDistance, time / wholeTime);
        crashRock.position = middle + rockSide * distance;
        crashRock.Rotate(new Vector3(0.6f, 1f, 0.3f), spin * Time.deltaTime, Space.World);
        MoveCamera(middle);

        if (time < rockLookTime) step = RockStep.LookAtRock;
        else if (time < rockLookTime + bondLookTime) step = RockStep.LookAtBond;
        else
        {
            step = RockStep.Aim;
            if (spyVision != null) spyVision.forceOn = true;
        }
        if (time < aimStart) return RockResult.Waiting; // the key counts from the moment it is shown

        timeShare = 1f - (time - aimStart) / Mathf.Max(0.01f, pressTime);
        if (pressed)
        {
            Finish();
            return RockResult.Hooked;
        }
        if (time >= wholeTime)
        {
            Finish();
            return RockResult.Hit;
        }
        return RockResult.Waiting;
    }

    private void Finish()
    {
        EndSlow();
        step = RockStep.FlyPast;
        time = 0f;
    }

    private void EndSlow()
    {
        Time.timeScale = player.isSlowMotion ? player.slowMotionScale : 1f;
        cameraRig.shotAmount = 0f;
        if (spyVision != null) spyVision.forceOn = false;
    }

    private void MoveCamera(Vector3 middle)
    {
        // Behind the rock, over it to Bond.
        Vector3 side = Vector3.Cross(Vector3.up, rockSide).normalized;
        Vector3 rockPlace = crashRock.position + rockSide * rockCamera.z + side * rockCamera.x + Vector3.up * rockCamera.y;
        Quaternion rockView = Quaternion.LookRotation(crashRock.position - rockSide * 6f - rockPlace);

        // In front of Bond, who is turning to the rock he can hook.
        Quaternion body = Quaternion.Euler(0f, hookYaw, 0f);
        Vector3 bondPlace = middle + body * bondCamera;
        Quaternion bondView = Quaternion.LookRotation(middle - bondPlace);

        float toBond = Blend(rockLookTime);
        cameraRig.shotPosition = Vector3.Lerp(rockPlace, bondPlace, toBond);
        cameraRig.shotRotation = Quaternion.Slerp(rockView, bondView, toBond);
        cameraRig.shotAmount = Blend(0f) * (1f - Blend(rockLookTime + bondLookTime));

        // The normal camera already waits behind Bond, turned to the rock.
        cameraRig.TurnTowards(hookYaw, -hookAngle.y, 360f);
    }

    private float Blend(float start)
    {
        return Mathf.SmoothStep(0f, 1f, (time - start) / Mathf.Max(0.01f, cameraMoveTime));
    }

    // The rock that missed (or hit) flies on.
    private void Update()
    {
        if (step != RockStep.FlyPast) return;

        time += Time.deltaTime;
        float wholeTime = rockLookTime + bondLookTime + cameraMoveTime + pressTime;
        float speed = rockStartDistance / Mathf.Max(0.01f, wholeTime * slowTime); // what looked slow is its real speed now
        crashRock.position -= rockSide * (speed * Time.deltaTime);
        crashRock.Rotate(new Vector3(0.6f, 1f, 0.3f), spin * Time.deltaTime, Space.World);
        if (time < flyPastTime) return;
        crashRock.gameObject.SetActive(false);
        step = RockStep.Off;
    }

    // ---------- On the screen ----------

    /// <summary>The key on the rock, with a ring that closes around it. SkydiveIntro calls it from OnGUI.</summary>
    public void Draw(string key)
    {
        if (step != RockStep.Aim || time < rockLookTime + bondLookTime + cameraMoveTime) return;
        if (ringTexture == null) MakeTextures();

        Vector3 screen = viewCamera.WorldToScreenPoint(hookRock.position);
        if (screen.z < 0f) return;
        Vector2 center = new Vector2(screen.x, Screen.height - screen.y);
        Color color = Color.Lerp(lateColor, ringColor, timeShare * 2f);

        DrawTexture(center, Mathf.Lerp(keySize, ringSize, timeShare), ringTexture, color);
        DrawTexture(center, keySize, discTexture, Color.black);
        DrawTexture(center, keySize, ringTexture, color);
        DrawText(new Rect(center.x - 60f, center.y - 40f, 120f, 80f), key, Mathf.RoundToInt(keySize * 0.55f), Color.white);
        DrawText(new Rect(0f, Screen.height * 0.75f, Screen.width, textFontSize * 2f), text, textFontSize, color);
        GUI.color = Color.white;
    }

    private void DrawTexture(Vector2 center, float size, Texture2D texture, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(new Rect(center.x - size * 0.5f, center.y - size * 0.5f, size, size), texture);
    }

    private void DrawText(Rect rect, string line, int size, Color color)
    {
        GUI.color = Color.white;
        textStyle.fontSize = size;
        textStyle.normal.textColor = Color.black;
        GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), line, textStyle);
        textStyle.normal.textColor = color;
        GUI.Label(rect, line, textStyle);
    }

    private void MakeTextures()
    {
        textStyle = new GUIStyle(GUI.skin.label);
        textStyle.alignment = TextAnchor.MiddleCenter;
        textStyle.fontStyle = FontStyle.Bold;

        int size = 256;
        ringTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        discTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        ringTexture.wrapMode = TextureWrapMode.Clamp;
        discTexture.wrapMode = TextureWrapMode.Clamp;
        for (int x = 0; x < size; x++)
        {
            for (int y = 0; y < size; y++)
            {
                float fromMiddle = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), Vector2.one * size * 0.5f);
                float disc = Mathf.Clamp01(size * 0.5f - 1f - fromMiddle);
                float hole = Mathf.Clamp01(size * 0.5f - 14f - fromMiddle);
                discTexture.SetPixel(x, y, new Color(1f, 1f, 1f, disc * 0.75f));
                ringTexture.SetPixel(x, y, new Color(1f, 1f, 1f, disc - hole));
            }
        }
        ringTexture.Apply();
        discTexture.Apply();
    }
}
