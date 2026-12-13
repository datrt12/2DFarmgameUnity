// ============================================================================
// [CHỨC NĂNG]: TreeCanopyFader — Hệ thống Thế giới (Thời gian, Mùa, Rừng, Thị trấn, Scene)
// [MODULE]:    Assets/Script/Core/World/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Thế giới (Thời gian, Mùa, Rừng, Thị trấn, Scene) trong dự án FarmGame.
// ============================================================================
using UnityEngine;

/// <summary>
/// Gently fades large tree canopies when the player walks behind the trunk so visibility stays crystal clear.
/// </summary>
[DisallowMultipleComponent]
public sealed class TreeCanopyFader : MonoBehaviour
{
    [SerializeField] private SpriteRenderer targetRenderer;
    [SerializeField, Range(0.25f, 1f)] private float fadedAlpha = 0.50f;
    [SerializeField] private float fadeSpeed = 8f;

    private int playerOverlapCount;
    private float currentAlpha = 1f;

    private void Reset()
    {
        targetRenderer = GetComponentInParent<SpriteRenderer>();
    }

    public void Configure(SpriteRenderer renderer, float alpha = 0.50f)
    {
        targetRenderer = renderer;
        fadedAlpha = alpha;
    }

    // [Va chạm Trigger] Xử lý khi nhân vật hoặc vật thể đi vào vùng tương tác
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other != null && other.GetComponentInParent<PlayerMovement>() != null)
            playerOverlapCount++;
    }

    // [Thoát Trigger] Xử lý khi nhân vật rời khỏi vùng tương tác
    private void OnTriggerExit2D(Collider2D other)
    {
        if (other != null && other.GetComponentInParent<PlayerMovement>() != null)
            playerOverlapCount = Mathf.Max(0, playerOverlapCount - 1);
    }

    // [Cập nhật cuối khung] Đồng bộ hiển thị, camera hoặc vị trí sau Update
    private void LateUpdate()
    {
        if (targetRenderer == null) return;
        float desired = playerOverlapCount > 0 ? fadedAlpha : 1f;
        if (Mathf.Approximately(currentAlpha, desired)) return;

        currentAlpha = Mathf.MoveTowards(currentAlpha, desired, fadeSpeed * Time.deltaTime);
        var c = targetRenderer.color;
        c.a = currentAlpha;
        targetRenderer.color = c;
    }
}
