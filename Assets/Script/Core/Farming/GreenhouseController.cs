// ============================================================================
// [CHỨC NĂNG]: Điều khiển Nhà Kính (Greenhouse)
// [MODULE]:    Assets/Script/Core/Farming/
// [MÔ TẢ]:     Quản lý ra/vào Nhà kính và bảo vệ cây trồng sinh trưởng 4 mùa quanh năm kể cả mùa Đông.
// ============================================================================
using System.Collections;
using FarmDungeon;
using FarmGame.Farmhouse;
using FarmGame.MenuSystem;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Controls the Stardew-style Greenhouse (Exterior door <-> Year-round Interior in Vung1.unity).
/// Reuses the shared fade transition and handles Cinemachine confiner switching, indoor environment
/// registration, and automatic indoor restoration on Save/Load.
/// </summary>
[DefaultExecutionOrder(-90)]
public sealed class GreenhouseController : MonoBehaviour
{
    public static GreenhouseController Instance { get; private set; }

    [Header("Door & Spawn Points")]
    public Transform exteriorDoorPoint;
    public Transform exteriorExitSpawn;
    public Transform interiorDoorPoint;
    public Transform interiorEntrySpawn;
    [Min(0.5f)] public float doorInteractRadius = 1.9f;

    [Header("Zone & Camera")]
    public FarmZoneArea greenhouseZone;
    public PolygonCollider2D interiorCameraBounds;
    [Tooltip("Fill the entire screen edge-to-edge using interiorCameraBounds with zero black bars.")]
    public bool fillScreenInterior = true;
    public bool matchOutdoorZoom = false;
    public float interiorCameraZoom = 5.62f;

    public bool IsPlayerInside { get; private set; }
    public bool IsTransitioningDoor { get; private set; }

    private Collider2D savedOutdoorBounds;
    private Transform savedOutdoorFollow;
    private bool savedConfinerEnabled = true;
    private float savedOutdoorZoom = 6.8f;
    private int savedOutdoorPriority = 20;
    private bool hasCapturedOutdoorState;
    private CinemachineCamera activeCamera;
    private float lastAppliedAspect = -1f;
    private float nextInteractAllowedAt;

    private Canvas promptCanvas;
    private GameObject promptPanel;
    private TMP_Text promptLabel;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic() => Instance = null;

    // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
    private void Awake() => Instance = this;
    // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
    private void OnEnable() => Instance = this;

    // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
    private void OnDisable()
    {
        GameplayEnvironment.SetIndoor(this, false);
        SetPrompt(null);
        if (Instance == this) Instance = null;
    }

    // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
    private IEnumerator Start()
    {
        CaptureOutdoorCameraState();
        while (DungeonPlayer.Instance == null || !DungeonPlayer.Instance.Ready)
            yield return null;

        // Automatically restore Greenhouse indoor state if the player saved while inside.
        var player = DungeonPlayer.Instance;
        if (player != null && IsPointInsideGreenhouse(player.transform.position))
        {
            ApplyIndoorState(true);
        }
    }

    public bool IsPointInsideGreenhouse(Vector3 worldPos)
    {
        if (greenhouseZone != null && greenhouseZone.ContainsWorldPoint(worldPos))
            return true;
        if (interiorCameraBounds != null && interiorCameraBounds.OverlapPoint(worldPos))
            return true;
        return false;
    }

    // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
    private void Update()
    {
        var player = DungeonPlayer.Instance;
        if (player == null || !player.Ready || IsTransitioningDoor || DayAdvanceController.IsAdvancing ||
            DungeonPlayer.ControlBlocked || UIStateManager.IsMainMenuScene)
        {
            SetPrompt(null);
            return;
        }

        if (FarmhouseController.Instance != null && FarmhouseController.Instance.IsTransitioningDoor)
        {
            SetPrompt(null);
            return;
        }

        Vector3 pPos = player.transform.position;
        if (!IsPlayerInside && exteriorDoorPoint != null &&
            Vector2.Distance(pPos, exteriorDoorPoint.position) <= doorInteractRadius)
        {
            SetPrompt("[E] Vào Nhà Kính");
            if (Time.unscaledTime >= nextInteractAllowedAt &&
                Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            {
                nextInteractAllowedAt = Time.unscaledTime + 0.35f;
                EnterGreenhouse();
            }
            return;
        }

        if (IsPlayerInside && interiorDoorPoint != null &&
            Vector2.Distance(pPos, interiorDoorPoint.position) <= doorInteractRadius)
        {
            SetPrompt("[E] Ra Nông Trại");
            if (Time.unscaledTime >= nextInteractAllowedAt &&
                Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            {
                nextInteractAllowedAt = Time.unscaledTime + 0.35f;
                ExitGreenhouse();
            }
            return;
        }

        SetPrompt(null);
    }

    public void EnterGreenhouse()
    {
        if (IsTransitioningDoor || IsPlayerInside || interiorEntrySpawn == null) return;
        StartCoroutine(DoorTransitionRoutine(entering: true));
    }

    public void ExitGreenhouse()
    {
        if (IsTransitioningDoor || !IsPlayerInside || exteriorExitSpawn == null) return;
        StartCoroutine(DoorTransitionRoutine(entering: false));
    }

    /// <summary>Immediate helper for automated gameplay verification or scripted teleport.</summary>
    public void TeleportInsideImmediate(Transform playerTransform)
    {
        if (playerTransform == null || interiorEntrySpawn == null) return;
        CaptureOutdoorCameraState();
        ApplyIndoorState(true);
        WarpPlayerImmediate(playerTransform, interiorEntrySpawn.position, Vector2.up);
    }

    public void TeleportOutsideImmediate(Transform playerTransform)
    {
        if (playerTransform == null || exteriorExitSpawn == null) return;
        CaptureOutdoorCameraState();
        ApplyIndoorState(false);
        WarpPlayerImmediate(playerTransform, exteriorExitSpawn.position, Vector2.down);
    }

    private IEnumerator DoorTransitionRoutine(bool entering)
    {
        var player = DungeonPlayer.Instance;
        if (player == null) yield break;

        IsTransitioningDoor = true;
        SetPrompt(null);

        player.Tools?.Cancel();
        player.Combat?.CancelAttack();
        player.GetComponent<PlayerFarmActions>()?.CancelAction();

        var movement = player.GetComponent<PlayerMovement>();
        if (movement != null) movement.enabled = false;
        var rb = player.GetComponent<Rigidbody2D>();
        if (rb != null) rb.linearVelocity = Vector2.zero;

        UIAudioController.PlayOpen();
        var ui = FarmhouseInteractionUI.EnsureInstance();
        yield return ui.QuickFadeTo(1f, 0.16f);

        CaptureOutdoorCameraState();
        ApplyIndoorState(entering);

        Transform dest = entering ? interiorEntrySpawn : exteriorExitSpawn;
        Vector2 face = entering ? Vector2.up : Vector2.down;
        WarpPlayerImmediate(player.transform, dest.position, face);

        yield return null;
        yield return ui.QuickFadeTo(0f, 0.18f);

        if (movement != null) movement.enabled = true;
        IsTransitioningDoor = false;
        player.MarkDirty();
    }

    private void CaptureOutdoorCameraState()
    {
        if (activeCamera == null)
        {
            foreach (var cam in FindObjectsByType<CinemachineCamera>(FindObjectsSortMode.None))
            {
                if (cam != null && cam.name == "Area1")
                {
                    activeCamera = cam;
                    break;
                }
            }
            if (activeCamera == null)
                activeCamera = FindFirstObjectByType<CinemachineCamera>();
        }

        if (activeCamera != null && !hasCapturedOutdoorState)
        {
            var conf = activeCamera.GetComponent<CinemachineConfiner2D>();
            if (conf != null && conf.BoundingShape2D != null && conf.BoundingShape2D != interiorCameraBounds)
            {
                savedOutdoorBounds = conf.BoundingShape2D;
                savedConfinerEnabled = conf.enabled;
                savedOutdoorFollow = activeCamera.Follow;
                savedOutdoorZoom = activeCamera.Lens.OrthographicSize;
                savedOutdoorPriority = activeCamera.Priority.Value > 0 ? activeCamera.Priority.Value : 20;
                hasCapturedOutdoorState = true;
            }
        }
    }

    private float ComputeFillOrthoSize()
    {
        var mainCam = Camera.main;
        float aspect = (mainCam != null && mainCam.aspect > 0.2f) ? mainCam.aspect : (16f / 9f);
        lastAppliedAspect = aspect;
        float desired = matchOutdoorZoom ? savedOutdoorZoom : interiorCameraZoom;
        if (interiorCameraBounds == null) return desired;

        var b = interiorCameraBounds.bounds;
        // Clamp ortho size strictly inside interiorCameraBounds so zero black bars appear on any aspect ratio
        float maxOrthoW = Mathf.Max(1f, (b.size.x * 0.5f) / aspect - 0.02f);
        float maxOrthoH = Mathf.Max(1f, (b.size.y * 0.5f) - 0.02f);
        return Mathf.Min(desired, maxOrthoW, maxOrthoH);
    }

    private CinemachineCamera lastConfinerCam;
    private CinemachineConfiner2D cachedConfiner;

    private CinemachineConfiner2D GetCachedConfiner()
    {
        if (activeCamera != lastConfinerCam)
        {
            lastConfinerCam = activeCamera;
            cachedConfiner = activeCamera != null ? activeCamera.GetComponent<CinemachineConfiner2D>() : null;
        }
        return cachedConfiner;
    }

    // [Cập nhật cuối khung] Đồng bộ hiển thị, camera hoặc vị trí sau Update
    private void LateUpdate()
    {
        if (!IsPlayerInside || !fillScreenInterior || activeCamera == null) return;
        var mainCam = Camera.main;
        if (mainCam != null && Mathf.Abs(mainCam.aspect - lastAppliedAspect) > 0.01f)
        {
            var lens = activeCamera.Lens;
            lens.OrthographicSize = ComputeFillOrthoSize();
            activeCamera.Lens = lens;
            var conf = GetCachedConfiner();
            if (conf != null) conf.InvalidateBoundingShapeCache();
        }
    }

    private void ApplyIndoorState(bool indoors)
    {
        IsPlayerInside = indoors;
        GameplayEnvironment.SetIndoor(this, indoors);
        ApplyCameraBounds(indoors);
    }

    private void ApplyCameraBounds(bool indoors)
    {
        CaptureOutdoorCameraState();
        if (activeCamera == null) return;

        var conf = GetCachedConfiner();
        if (indoors && interiorCameraBounds != null)
        {
            activeCamera.Priority = 55;
            if (savedOutdoorFollow != null)
                activeCamera.Follow = savedOutdoorFollow;
            else if (DungeonPlayer.Instance != null)
                activeCamera.Follow = DungeonPlayer.Instance.transform;

            var lens = activeCamera.Lens;
            lens.OrthographicSize = fillScreenInterior
                ? ComputeFillOrthoSize()
                : (matchOutdoorZoom ? savedOutdoorZoom : interiorCameraZoom);
            activeCamera.Lens = lens;

            if (conf != null)
            {
                conf.enabled = true;
                conf.BoundingShape2D = interiorCameraBounds;
                conf.InvalidateBoundingShapeCache();
            }
            activeCamera.PreviousStateIsValid = false;
        }
        else if (!indoors)
        {
            activeCamera.Priority = savedOutdoorPriority;
            if (savedOutdoorFollow != null)
                activeCamera.Follow = savedOutdoorFollow;
            else if (DungeonPlayer.Instance != null)
                activeCamera.Follow = DungeonPlayer.Instance.transform;
            if (conf != null)
            {
                conf.enabled = savedConfinerEnabled;
                if (savedOutdoorBounds != null)
                    conf.BoundingShape2D = savedOutdoorBounds;
                else if (conf.BoundingShape2D == interiorCameraBounds)
                    conf.BoundingShape2D = null;
                conf.InvalidateBoundingShapeCache();
            }
            var lens = activeCamera.Lens;
            lens.OrthographicSize = savedOutdoorZoom;
            activeCamera.Lens = lens;
            activeCamera.PreviousStateIsValid = false;
        }
    }

    private void WarpPlayerImmediate(Transform playerTransform, Vector3 targetPos, Vector2 facing)
    {
        Vector3 delta = targetPos - playerTransform.position;
        playerTransform.position = targetPos;
        var rb = playerTransform.GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.position = targetPos;
            rb.linearVelocity = Vector2.zero;
        }
        Physics2D.SyncTransforms();

        var movement = playerTransform.GetComponent<PlayerMovement>();
        if (movement != null && facing.sqrMagnitude > 0.01f)
            movement.Face(facing);

        foreach (var cam in FindObjectsByType<CinemachineCamera>(FindObjectsSortMode.None))
        {
            if (cam == null) continue;
            cam.Follow = playerTransform;
            cam.OnTargetObjectWarped(playerTransform, delta);
            cam.PreviousStateIsValid = false;
        }
        var mainCam = Camera.main;
        var brain = mainCam != null ? mainCam.GetComponent<CinemachineBrain>() : null;
        if (brain != null)
        {
            brain.ResetState();
            Vector3 snapPos = targetPos;
            if (IsPlayerInside && interiorCameraBounds != null)
            {
                var b = interiorCameraBounds.bounds;
                float halfH = activeCamera != null ? activeCamera.Lens.OrthographicSize : mainCam.orthographicSize;
                float halfW = halfH * (mainCam.aspect > 0.2f ? mainCam.aspect : (16f / 9f));
                snapPos.x = Mathf.Clamp(snapPos.x, b.min.x + halfW, b.max.x - halfW);
                snapPos.y = Mathf.Clamp(snapPos.y, b.min.y + halfH, b.max.y - halfH);
            }
            mainCam.transform.position = new Vector3(snapPos.x, snapPos.y, mainCam.transform.position.z);
        }
    }

    private void SetPrompt(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            if (promptPanel != null && promptPanel.activeSelf)
                promptPanel.SetActive(false);
            return;
        }

        EnsurePromptUI();
        if (promptLabel != null && promptLabel.text != text)
            promptLabel.text = text;
        if (promptPanel != null && !promptPanel.activeSelf)
            promptPanel.SetActive(true);
    }

    private void EnsurePromptUI()
    {
        if (promptCanvas != null) return;
        var canvasGo = new GameObject("GreenhousePromptCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvasGo.transform.SetParent(transform, false);
        promptCanvas = canvasGo.GetComponent<Canvas>();
        promptCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        promptCanvas.sortingOrder = 132;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.matchWidthOrHeight = 0.5f;

        promptPanel = new GameObject("PromptPill", typeof(RectTransform), typeof(Image));
        promptPanel.transform.SetParent(canvasGo.transform, false);
        var rect = promptPanel.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 168f);
        rect.sizeDelta = new Vector2(240f, 38f);
        var bg = promptPanel.GetComponent<Image>();
        bg.color = new Color(0.14f, 0.11f, 0.08f, 0.88f);
        bg.raycastTarget = false;

        var txtGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        txtGo.transform.SetParent(promptPanel.transform, false);
        var tRect = txtGo.GetComponent<RectTransform>();
        tRect.anchorMin = Vector2.zero;
        tRect.anchorMax = Vector2.one;
        tRect.offsetMin = tRect.offsetMax = Vector2.zero;
        promptLabel = txtGo.GetComponent<TextMeshProUGUI>();
        promptLabel.fontSize = 18;
        promptLabel.fontStyle = FontStyles.Bold;
        promptLabel.color = new Color(1f, 0.96f, 0.82f, 1f);
        promptLabel.alignment = TextAlignmentOptions.Center;
        promptLabel.raycastTarget = false;
        GameText.Apply(promptLabel);
        promptPanel.SetActive(false);
    }
}
