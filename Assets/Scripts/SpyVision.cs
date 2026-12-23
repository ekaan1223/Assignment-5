using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

/// <summary>How the objects of a group are drawn. The ComicInk screen shader uses these numbers.</summary>
public enum SpyLook
{
    Full,        // outline, web and glow, the object's own colour shows through
    OutlineOnly, // only the outline, the object itself stays grey
    FlatLine,    // one flat colour that gets weaker far away, for thin lines
    FlatGlow     // one flat colour with outline and glow, for the frames of hidden ways
}

/// <summary>One kind of highlighted object: its colour, how far it shines and the objects themselves.</summary>
[System.Serializable]
public class SpyGroup
{
    public string name = "New Group";
    [Tooltip("Konturun, ağın ve parlamanın rengi. A değeri ne kadar belirgin olduğu: 1 = tam, 0.4 = hafif.")]
    public Color color = Color.yellow;
    [Tooltip("Açıksa duvarın arkasındayken de görünür.")]
    public bool throughWalls;
    [Tooltip("En fazla kaç metreden parlar. 0 = sınırsız.")]
    public float range = 0f;
    [Tooltip("Full: kontur, ağ ve parlama. Outline Only: sadece kontur, obje gri kalır. Flat Line: ince çizgiler için düz renk, Range'in sonuna doğru kaybolur. Flat Glow: düz renk, kontur ve parlama (gizli yol çerçeveleri).")]
    public SpyLook look;
    [Tooltip("Açıksa rehine gizli geçidi anlatana kadar görünmez (yukarıdaki Alarm bilir).")]
    public bool afterSecret;
    [Tooltip("Editör bu listeyi isminde bu kelimeler geçen objelerle kendisi doldurur (virgülle ayır). Boşsa liste sana kalır, elle sürükle.")]
    public string autoFillNames = "";
    [Tooltip("Parlayacak objelerin Renderer'ları.")]
    public List<Renderer> renderers = new List<Renderer>();
}

/// <summary>
/// Spy vision: Left Alt turns the world grey and makes the objects in "Groups" shine with an outline and a web pattern.
/// It draws those objects into a hidden mask; the ComicInk screen shader reads the mask and draws the look.
/// Grey, outline, web and glow amounts are on M_PostProcess_ComicInk_01a (Spy Vision). Costs nothing while it is off.
/// Put it on the Main Camera.
/// </summary>
public class SpyVision : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    [Tooltip("Bu objedeki Camera.")]
    public Camera viewCamera;
    [Tooltip("Bu objedeki Universal Additional Camera Data.")]
    public UniversalAdditionalCameraData cameraData;
    [Tooltip("M_PostProcess_SpyMask_01a.")]
    public Material maskMaterial;
    [Tooltip("Main Camera'daki Third Person Camera. Casus görüşünde karakteri yarı saydam yapar. Boşsa karakter saydamlaşmaz.")]
    public ThirdPersonCamera cameraRig;
    [Tooltip("Mission objesindeki Alarm System: rehinenin gizli geçidi anlatıp anlatmadığını bilir. Boşsa After Secret grupları hiç görünmez.")]
    public AlarmSystem alarm;

    [Header("Key")]
    public Key spyKey = Key.LeftAlt;
    [Tooltip("Kapalı: bir kez basınca açılır, tekrar basınca kapanır. Açık: sadece basılı tutarken görünür.")]
    public bool holdToUse = false;

    [Header("Look")]
    [Tooltip("Açılıp kapanma hızı (gerçek zaman, yavaş çekimden etkilenmez).")]
    public float speed = 6f;
    [Tooltip("Casus görüşünde karakterin görünürlüğü. 1 = tam görünür, 0 = görünmez.")]
    public float playerAlpha = 0.55f;
    [Tooltip("Karakterin kontur rengi.")]
    public Color playerColor = Color.white;
    [Tooltip("Karakterin Renderer'ları.")]
    public List<Renderer> playerRenderers = new List<Renderer>();

    [Header("Highlighted objects")]
    [Tooltip("Her grup bir renk. En fazla 14 grup çizilir.")]
    public List<SpyGroup> groups = new List<SpyGroup>();

    [Header("State (oyun sırasında izlemek için)")]
    public bool isOn;
    [Tooltip("Tuşa basılmasa da açık. RockEscape ayarlar.")]
    public bool forceOn;
    public float amount;

    private const int MaxGroups = 14;
    private const int PlayerIndex = 15;

    private SpyMaskPass pass;
    private Vector4[] colors = new Vector4[16];
    private float[] looks = new float[16];
    private Plane[] planes = new Plane[6];

    private void OnEnable()
    {
        if (viewCamera == null || cameraData == null || maskMaterial == null)
        {
            Debug.LogError("SpyVision: View Camera, Camera Data ve Mask Material Inspector'dan atanmalı.", this);
            enabled = false;
            return;
        }
        if (cameraRig == null) Debug.LogWarning("SpyVision: Camera Rig boş, casus görüşünde karakter saydamlaşmaz.", this);
        if (groups.Count > MaxGroups) Debug.LogWarning("SpyVision: sadece ilk " + MaxGroups + " grup çizilir.", this);
        if (alarm == null && groups.Exists(group => group.afterSecret)) Debug.LogWarning("SpyVision: Alarm boş, rehinenin anlattığı gizli geçit hiç görünmez.", this);

        pass = new SpyMaskPass(maskMaterial);
        RenderPipelineManager.beginCameraRendering += OnBeginCamera;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
        isOn = false;
        SetAmount(0f);
        if (pass != null) pass.Release();
        pass = null;
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (holdToUse) isOn = keyboard[spyKey].isPressed;
            else if (keyboard[spyKey].wasPressedThisFrame) isOn = !isOn;
        }

        float wanted = isOn || forceOn ? 1f : 0f;
        if (amount != wanted) SetAmount(Mathf.MoveTowards(amount, wanted, speed * Time.unscaledDeltaTime));
    }

    private void SetAmount(float value)
    {
        amount = value;
        Shader.SetGlobalFloat("_POWSpy", amount);
        if (cameraRig != null) cameraRig.spyFade = amount * (1f - playerAlpha);
    }

    // Runs right before the camera draws. While spy vision is off nothing is added to the frame.
    private void OnBeginCamera(ScriptableRenderContext context, Camera renderingCamera)
    {
        if (amount <= 0f || renderingCamera != viewCamera) return;

        GeometryUtility.CalculateFrustumPlanes(viewCamera, planes);
        pass.items.Clear();
        for (int i = 0; i < groups.Count && i < MaxGroups; i++)
        {
            SpyGroup group = groups[i];
            if (group.afterSecret && (alarm == null || !alarm.IsSecretKnown)) continue;
            colors[i + 1] = group.color.linear;
            looks[i + 1] = (float)group.look;
            foreach (Renderer r in group.renderers) AddItem(r, i + 1, group.throughWalls, group.range, group.look == SpyLook.FlatLine);
        }
        colors[PlayerIndex] = playerColor.linear;
        foreach (Renderer r in playerRenderers) AddItem(r, PlayerIndex, false, 0f, false);

        Shader.SetGlobalVectorArray("_POWSpyColors", colors);
        Shader.SetGlobalFloatArray("_POWSpyLooks", looks);
        cameraData.scriptableRenderer.EnqueuePass(pass);
    }

    private void AddItem(Renderer r, int index, bool throughWalls, float range, bool fades)
    {
        // Picked up (destroyed or switched off), too far, or off screen: skip.
        if (r == null || !r.enabled || !r.gameObject.activeInHierarchy || r.shadowCastingMode == ShadowCastingMode.ShadowsOnly) return;
        Bounds bounds = r.bounds;
        if (range > 0f && bounds.SqrDistance(viewCamera.transform.position) > range * range) return;
        if (!GeometryUtility.TestPlanesAABB(planes, bounds)) return;

        SpyMaskPass.Item item = new SpyMaskPass.Item();
        item.renderer = r;
        item.index = index;
        item.throughWalls = throughWalls;
        item.fadeRange = fades ? range : 0f;
        item.subMeshes = pass.CountSubMeshes(r);
        pass.items.Add(item);
    }

    /// <summary>Draws the highlighted objects into the mask texture, just before the ComicInk pass.</summary>
    private class SpyMaskPass : ScriptableRenderPass
    {
        public struct Item
        {
            public Renderer renderer;
            public int index;
            public bool throughWalls;
            public float fadeRange; // 0 = does not get weaker far away
            public int subMeshes;
        }

        private class PassData
        {
            public List<Item> items;
            public Material material;
        }

        public List<Item> items = new List<Item>();
        private Material material;
        private RTHandle mask;
        private List<Material> materialBuffer = new List<Material>();

        public SpyMaskPass(Material maskMaterial)
        {
            material = maskMaterial;
            renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing - 1;
            ConfigureInput(ScriptableRenderPassInput.Depth);
        }

        public void Release()
        {
            if (mask != null) mask.Release();
            mask = null;
        }

        public int CountSubMeshes(Renderer r)
        {
            r.GetSharedMaterials(materialBuffer);
            return materialBuffer.Count;
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
        {
            UniversalCameraData camera = frameData.Get<UniversalCameraData>();
            UniversalResourceData resources = frameData.Get<UniversalResourceData>();

            RenderTextureDescriptor size = camera.cameraTargetDescriptor;
            RenderTextureDescriptor maskSize = new RenderTextureDescriptor(size.width, size.height, UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_UNorm, 0);
            RenderingUtils.ReAllocateHandleIfNeeded(ref mask, maskSize, FilterMode.Point, TextureWrapMode.Clamp, name: "_POWSpyMask");
            Shader.SetGlobalTexture("_POWSpyMask", mask);

            ImportResourceParams import = new ImportResourceParams();
            import.clearOnFirstUse = true;
            import.clearColor = Color.clear;
            TextureHandle maskHandle = graph.ImportTexture(mask, import);

            RenderTextureDescriptor depthSize = new RenderTextureDescriptor(size.width, size.height, UnityEngine.Experimental.Rendering.GraphicsFormat.None, UnityEngine.Experimental.Rendering.GraphicsFormat.D32_SFloat);
            TextureHandle depthHandle = UniversalRenderer.CreateRenderGraphTexture(graph, depthSize, "_POWSpyDepth", true);

            using (IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass<PassData>("Spy Vision Mask", out PassData data))
            {
                data.items = items;
                data.material = material;
                builder.SetRenderAttachment(maskHandle, 0);
                builder.SetRenderAttachmentDepth(depthHandle);
                builder.UseTexture(resources.cameraDepthTexture);
                builder.AllowGlobalStateModification(true);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc((PassData d, RasterGraphContext context) => Draw(d, context.cmd));
            }
        }

        private static void Draw(PassData data, RasterCommandBuffer cmd)
        {
            foreach (Item item in data.items)
            {
                cmd.SetGlobalFloat("_POWSpyGroup", item.index);
                cmd.SetGlobalFloat("_POWSpyThroughWalls", item.throughWalls ? 1f : 0f);
                cmd.SetGlobalFloat("_POWSpyFadeRange", item.fadeRange);
                for (int s = 0; s < item.subMeshes; s++) cmd.DrawRenderer(item.renderer, data.material, s, 0);
            }
        }
    }
}
