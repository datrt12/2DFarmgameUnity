// ============================================================================
// [CHỨC NĂNG]: Điều khiển Ra/Vào Nhà Nông trại
// [MODULE]:    Assets/Script/Core/Farmhouse/
// [MÔ TẢ]:     Chuyển cảnh mượt giữa ngoài sân và nội thất nhà, đồng bộ vùng Camera trong nhà.
// ============================================================================
using System.Collections;
using System.Collections.Generic;
using FarmDungeon;
using FarmGame.Audio;
using FarmGame.MenuSystem;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarmGame.Farmhouse
{
    /// <summary>
    /// Scene controller for the Player Farmhouse (exterior + 4-room interior in Vung1.unity).
    /// Handles door transitions with fade + camera confiner switching, proximity interaction prompts,
    /// bedroom wake-up spawning (for Sleep & Dungeon Death Recovery), and Save/Load chest + indoor state.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class FarmhouseController : MonoBehaviour
    {
        public static FarmhouseController Instance { get; private set; }

        [Header("Spawn Points")]
        public Transform exteriorPorchSpawn;
        public Transform interiorEntrySpawn;
        public Transform bedroomWakeSpawn;

        [Header("Camera Confiners")]
        public PolygonCollider2D interiorCameraBounds;
        public float interiorCameraZoom = 6.3f;

        public bool IsPlayerInside { get; private set; }
        public bool IsTransitioningDoor { get; private set; }

        private readonly List<FarmhouseInteractableBase> interactables = new();
        private readonly List<ChestInteractable> chests = new();
        private FarmhouseInteractableBase currentCandidate;

        private Collider2D savedOutdoorBounds;
        private float savedOutdoorZoom = 6.8f;
        private int savedOutdoorPriority = 20;
        private bool hasCapturedOutdoorState;
        private CinemachineCamera activeCamera;
        private float nextInteractAllowedAt;
        private bool restoredFromSave;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() => Instance = null;

        // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
        private void Awake()
        {
            Instance = this;
            CacheChildren();
        }

        // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
        private void OnEnable()
        {
            Instance = this;
        }

        // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
        private void OnDisable()
        {
            GameplayEnvironment.SetIndoor(this, false);
            FarmhouseInteractionUI.Instance?.SetPrompt(null);
            if (Instance == this) Instance = null;
        }

        // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
        private IEnumerator Start()
        {
            CacheChildren();
            CaptureOutdoorCameraState();

            // Wait until DungeonPlayer finishes reading SaveData before restoring chests/indoor camera state
            while (DungeonPlayer.Instance == null || !DungeonPlayer.Instance.Ready)
                yield return null;

            RestoreFromPlayerSave(DungeonPlayer.Instance);
        }

        public void CacheChildren()
        {
            interactables.Clear();
            chests.Clear();
            GetComponentsInChildren(true, interactables);
            GetComponentsInChildren(true, chests);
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
                    savedOutdoorZoom = activeCamera.Lens.OrthographicSize;
                    savedOutdoorPriority = activeCamera.Priority.Value > 0 ? activeCamera.Priority.Value : 20;
                    hasCapturedOutdoorState = true;
                }
            }
        }

        public void RestoreFromPlayerSave(DungeonPlayer player)
        {
            if (player?.Data == null) return;
            CacheChildren();

            if (player.Data.hasFarmhouse && player.Data.farmhouse != null)
            {
                ImportSaveData(player.Data.farmhouse, player.content);

                // If the player saved inside the farmhouse (and is not currently returning from Dungeon/Sleep),
                // ensure indoor environment & camera confiner match seamlessly.
                if (player.Data.farmhouse.playerInsideFarmhouse && !DayAdvanceController.IsAdvancing && !restoredFromSave)
                {
                    restoredFromSave = true;
                    ApplyIndoorState(true);
                    if (interiorCameraBounds != null && !interiorCameraBounds.OverlapPoint(player.transform.position))
                    {
                        if (bedroomWakeSpawn != null) WarpPlayerImmediate(player.transform, bedroomWakeSpawn.position, Vector2.down);
                        else if (interiorEntrySpawn != null) WarpPlayerImmediate(player.transform, interiorEntrySpawn.position, Vector2.up);
                    }
                }
            }
        }

        // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
        private void Update()
        {
            var player = DungeonPlayer.Instance;
            var ui = FarmhouseInteractionUI.Instance;

            if (player == null || !player.Ready || IsTransitioningDoor || DayAdvanceController.IsAdvancing ||
                DungeonPlayer.ControlBlocked || UIStateManager.IsMainMenuScene)
            {
                currentCandidate = null;
                ui?.SetPrompt(null);
                return;
            }

            // Pick closest valid interactable
            FarmhouseInteractableBase best = null;
            float bestDist = float.MaxValue;
            Vector3 pPos = player.transform.position;

            for (int i = 0; i < interactables.Count; i++)
            {
                var item = interactables[i];
                if (item == null || !item.isActiveAndEnabled) continue;
                if (!item.CanInteract(player, IsPlayerInside)) continue;
                float d = Vector2.Distance(pPos, item.transform.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = item;
                }
            }

            currentCandidate = best;
            if (best != null)
            {
                FarmhouseInteractionUI.EnsureInstance().SetPrompt(best.GetPromptText());
                if (Time.unscaledTime >= nextInteractAllowedAt &&
                    Keyboard.current != null &&
                    Keyboard.current.eKey.wasPressedThisFrame)
                {
                    nextInteractAllowedAt = Time.unscaledTime + 0.35f;
                    best.Interact(player);
                }
            }
            else
            {
                ui?.SetPrompt(null);
            }
        }

        // =========================================================================
        // ENTER / EXIT / WAKE WARPS
        // =========================================================================

        public void EnterHouse()
        {
            if (IsTransitioningDoor || IsPlayerInside || interiorEntrySpawn == null) return;
            StartCoroutine(DoorTransitionRoutine(entering: true));
        }

        public void ExitHouse()
        {
            if (IsTransitioningDoor || !IsPlayerInside || exteriorPorchSpawn == null) return;
            StartCoroutine(DoorTransitionRoutine(entering: false));
        }

        private IEnumerator DoorTransitionRoutine(bool entering)
        {
            var player = DungeonPlayer.Instance;
            if (player == null) yield break;

            IsTransitioningDoor = true;
            var ui = FarmhouseInteractionUI.EnsureInstance();
            ui.SetPrompt(null);

            player.Tools?.Cancel();
            player.Combat?.CancelAttack();
            player.GetComponent<PlayerFarmActions>()?.CancelAction();

            var movement = player.GetComponent<PlayerMovement>();
            if (movement != null) movement.enabled = false;
            var rb = player.GetComponent<Rigidbody2D>();
            if (rb != null) rb.linearVelocity = Vector2.zero;

            GameplaySFXManager.PlayDoorOpen();
            yield return ui.QuickFadeTo(1f, 0.16f);  // Làm tối màn hình mượt khi bước qua cửa

            CaptureOutdoorCameraState();
            ApplyIndoorState(entering);  // Chuyển đổi vùng ánh sáng và giới hạn Camera trong/ngoài nhà

            Transform dest = entering ? interiorEntrySpawn : exteriorPorchSpawn;
            Vector2 face = entering ? Vector2.up : Vector2.down;
            WarpPlayerImmediate(player.transform, dest.position, face);  // Dịch chuyển tức thì nhân vật sang vị trí nội thất/hiên nhà

            yield return null;
            GameplaySFXManager.PlayDoorClose();
            yield return ui.QuickFadeTo(0f, 0.18f);

            if (movement != null) movement.enabled = true;
            IsTransitioningDoor = false;
            player.MarkDirty();
        }

        public void PlacePlayerAtBedroomWakeSpawn(Transform playerTransform)
        {
            if (playerTransform == null) return;
            CaptureOutdoorCameraState();
            ApplyIndoorState(true);
            Transform dest = bedroomWakeSpawn != null ? bedroomWakeSpawn : interiorEntrySpawn;
            if (dest != null)
            {
                WarpPlayerImmediate(playerTransform, dest.position, Vector2.down);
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

            // Temporarily toggle Area1/Area2/Area3 confiners cleanly so Cinemachine locks onto the interior
            foreach (var cam in FindObjectsByType<CinemachineCamera>(FindObjectsSortMode.None))
            {
                if (cam == null) continue;
                var conf = cam.GetComponent<CinemachineConfiner2D>();
                if (indoors && interiorCameraBounds != null)
                {
                    if (cam == activeCamera)
                    {
                        cam.Priority = 50;
                        if (conf != null)
                        {
                            conf.BoundingShape2D = interiorCameraBounds;
                            conf.InvalidateBoundingShapeCache();
                        }
                        var lens = cam.Lens;
                        lens.OrthographicSize = interiorCameraZoom;
                        cam.Lens = lens;
                    }
                }
                else if (!indoors && cam == activeCamera)
                {
                    cam.Priority = savedOutdoorPriority;
                    if (conf != null)
                    {
                        if (savedOutdoorBounds != null)
                            conf.BoundingShape2D = savedOutdoorBounds;
                        else if (conf.BoundingShape2D == interiorCameraBounds)
                            conf.BoundingShape2D = null;
                        conf.InvalidateBoundingShapeCache();
                    }
                    var lens = cam.Lens;
                    lens.OrthographicSize = savedOutdoorZoom;
                    cam.Lens = lens;
                    cam.PreviousStateIsValid = false;
                }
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
                mainCam.transform.position = new Vector3(targetPos.x, targetPos.y, mainCam.transform.position.z);
            }
        }

        // =========================================================================
        // SAVE / LOAD
        // =========================================================================

        public FarmhouseSaveData ExportSaveData()
        {
            var data = new FarmhouseSaveData
            {
                playerInsideFarmhouse = IsPlayerInside
            };
            for (int i = 0; i < chests.Count; i++)
            {
                if (chests[i] != null)
                    data.chests.Add(chests[i].ExportSave());
            }
            return data;
        }

        public void ImportSaveData(FarmhouseSaveData data, DungeonContent content)
        {
            if (data == null) return;
            CacheChildren();
            if (data.chests != null)
            {
                foreach (var saved in data.chests)
                {
                    if (saved == null || string.IsNullOrEmpty(saved.chestId)) continue;
                    var chest = chests.Find(c => c != null && c.chestId == saved.chestId);
                    chest?.ImportSave(saved, content);
                }
            }
        }
    }
}
