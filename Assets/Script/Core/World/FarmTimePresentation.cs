// ============================================================================
// [CHỨC NĂNG]: Hiệu ứng Ánh sáng Ngày/Đêm
// [MODULE]:    Assets/Script/Core/World/
// [MÔ TẢ]:     Nội suy màu bầu trời theo giờ trong ngày và bật đèn cửa sổ nhà vào ban đêm.
// ============================================================================
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

/// <summary>Pixel-preserving world lighting below the HUD; also presents the clock.</summary>
public sealed class FarmTimePresentation : MonoBehaviour
{
    public TMP_Text timeText, periodText, dayText, growthText;
    public Image worldTint;
    public RectTransform safeArea, hourHand, minuteHand;
    private Rect lastSafe;
    private Vector2 lastScreen;
    private FarmGameTime labelClock;
    [Header("Pixel lighting")]
    [Range(0, 1)] public float lightingStrength = 1;
    public bool warmWindowLights = true;
    private Material lightingMaterial;
    private Material originalMaterial;
    private readonly Vector4[] lightPositions = new Vector4[8];
    private readonly Vector4[] lightColors = new Vector4[8];

    // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
    private void OnEnable()
    {
        BindLabels();
        SceneManager.sceneLoaded += OnSceneLoaded;
        for (int i = 0; i < SceneManager.sceneCount; i++)
            FarmNightLight.AddFarmhouseWindows(SceneManager.GetSceneAt(i));
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => FarmNightLight.AddFarmhouseWindows(scene);

    public void RefreshLighting()
    {
        if (worldTint == null) return;
        if (lightingMaterial == null)
        {
            var template = Resources.Load<Material>("DayNightMultiply");
            // Missing shader must never fall back to the old fog-like alpha overlay.
            if (template == null || template.shader == null || !template.shader.isSupported)
            { worldTint.enabled = false; return; }
            originalMaterial = worldTint.material;
            lightingMaterial = new Material(template) { name = "Day/night lighting (runtime)" };
            worldTint.material = lightingMaterial;
        }
        var clock = FarmGameTime.Instance;
        var camera = Camera.main;
        if (clock == null || camera == null || !camera.orthographic)
        { worldTint.enabled = false; return; }
        worldTint.enabled = lightingStrength > 0;
        worldTint.raycastTarget = false;
        worldTint.maskable = false;
        worldTint.color = Color.white;
        float hour = (float)clock.Hour;
        Color ambient = Color.Lerp(Color.white, FarmDayNightPalette.Evaluate(hour), lightingStrength);
        lightingMaterial.SetColor("_AmbientColor", ambient);
        float depth = -camera.transform.position.z;
        Vector3 bottomLeft = camera.ViewportToWorldPoint(new Vector3(0, 0, depth));
        lightingMaterial.SetVector("_WorldBottomLeft", bottomLeft);
        lightingMaterial.SetVector("_WorldRight", camera.ViewportToWorldPoint(new Vector3(1, 0, depth)) - bottomLeft);
        lightingMaterial.SetVector("_WorldUp", camera.ViewportToWorldPoint(new Vector3(0, 1, depth)) - bottomLeft);
        Rect viewport = camera.rect;
        lightingMaterial.SetVector("_ViewportRect", new Vector4(viewport.x, viewport.y, viewport.width, viewport.height));
        float night = warmWindowLights ? FarmDayNightPalette.WindowStrength(hour) * lightingStrength : 0;
        int count = 0;
        foreach (var light in FarmNightLight.Active)
        {
            if (light == null || !light.isActiveAndEnabled || count >= lightPositions.Length) continue;
            Vector3 point = camera.WorldToViewportPoint(light.transform.position);
            float margin = light.radius / Mathf.Max(.1f, camera.orthographicSize * 2);
            if (point.z <= 0 || point.x < -margin || point.x > 1 + margin || point.y < -margin || point.y > 1 + margin) continue;
            Vector3 position = light.transform.position;
            lightPositions[count] = new Vector4(position.x, position.y, light.radius, light.strength);
            lightColors[count] = light.color;
            count++;
        }
        lightingMaterial.SetInt("_NightLightCount", count);
        lightingMaterial.SetVectorArray("_NightLightPositions", lightPositions);
        lightingMaterial.SetVectorArray("_NightLightColors", lightColors);
        lightingMaterial.SetFloat("_WindowStrength", night);
    }

    // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
    private void OnDisable()
    {
        if (labelClock != null) labelClock.MinuteChanged -= RefreshLabels;
        labelClock = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (worldTint != null) { worldTint.material = originalMaterial; worldTint.enabled = false; }
        if (lightingMaterial != null) Destroy(lightingMaterial);
        lightingMaterial = null;
    }

    // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
    private void Start() => BindLabels();

    private void BindLabels()
    {
        if (labelClock != null || FarmGameTime.Instance == null) return;
        labelClock = FarmGameTime.Instance;
        labelClock.MinuteChanged += RefreshLabels;
        RefreshLabels();
    }

    private void RefreshLabels()
    {
        var clock = labelClock;
        if (timeText != null) timeText.text = clock.ClockText;
        if (periodText != null) periodText.text = clock.Period;
        if (dayText != null) dayText.text = "Ngày " + clock.Day;
        if (growthText != null && growthText.isActiveAndEnabled)
        {
            growthText.text = clock.IsNight ? "Cây lớn nhanh +20%" : "Tăng trưởng bình thường";
            growthText.color = clock.IsNight ? new Color(.67f,.88f,.69f) : new Color(.83f,.73f,.57f);
        }
    }

    // [Cập nhật cuối khung] Đồng bộ hiển thị, camera hoặc vị trí sau Update
    private void LateUpdate()
    {
        bool onMenu = FarmGame.MenuSystem.UIStateManager.IsMainMenuScene;
        var canvas = GetComponentInChildren<Canvas>(true);
        if (canvas != null && canvas.enabled == onMenu) canvas.enabled = !onMenu;
        if (onMenu)
        {
            if (worldTint != null) worldTint.enabled = false;
            return;
        }
        var clock = FarmGameTime.Instance;
        if (clock == null) return;
        float hour = (float)clock.Hour;
        if (hourHand != null) hourHand.localEulerAngles = new Vector3(0,0, 90 - hour * 30);
        if (minuteHand != null) minuteHand.localEulerAngles = new Vector3(0,0, -hour * 360);
        RefreshLighting();
        if (safeArea != null && (lastSafe != Screen.safeArea || lastScreen != new Vector2(Screen.width,Screen.height)))
        {
            lastSafe = Screen.safeArea; lastScreen = new Vector2(Screen.width,Screen.height);
            if (Screen.width > 0 && Screen.height > 0)
            {
                safeArea.anchorMin = lastSafe.min / lastScreen;
                safeArea.anchorMax = lastSafe.max / lastScreen;
                safeArea.offsetMin = safeArea.offsetMax = Vector2.zero;
            }
        }
    }
}
