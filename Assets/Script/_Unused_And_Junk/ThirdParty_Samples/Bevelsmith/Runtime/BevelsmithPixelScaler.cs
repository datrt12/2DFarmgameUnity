// Bevelsmith: keeps a Canvas pixel-sharp. Put it on a Canvas that has a CanvasScaler.
// It sets the scaler to Constant Pixel Size and picks the biggest WHOLE number scale that still shows the whole
// reference screen, so one kit pixel is always a whole number of screen pixels (no blurry or uneven pixels). Only a window
// smaller than the reference screen gets a fractional scale below 1x (shrinkToFit), so nothing runs off the screen.
#if BEVELSMITH_UGUI
using UnityEngine;
using UnityEngine.UI;

namespace Bevelsmith
{
    [ExecuteAlways]
    [RequireComponent(typeof(Canvas), typeof(CanvasScaler))]
    public class BevelsmithPixelScaler : MonoBehaviour
    {
        [Tooltip("The size of the kit's sample screen in canvas pixels (the kit is designed for this size).")]
        public int referenceWidth = 768;
        public int referenceHeight = 432;
        [Tooltip("When the window is smaller than the reference screen even at 1x, shrink the UI to fit (pixels may be slightly uneven) instead of letting it run off the screen.")]
        public bool shrinkToFit = true;

        int lastW, lastH;

        void OnEnable() { Apply(true); }
        void Update() { Apply(false); }

        System.Collections.IEnumerator Start()
        {
            if (!Application.isPlaying) yield break;
            // Unity 6 enters Play mode without reloading scripts. In the editor session that imported the kit, uGUI then
            // sometimes skips the first layout pass of a whole layout group (seen on the sample scene's right column: its
            // panel drawn half off-place). Asking once for a fresh layout of everything under this Canvas, one frame
            // after loading, puts it right; when nothing was skipped, it changes nothing.
            yield return null;
            foreach (Transform child in transform)
                if (child is RectTransform rt) LayoutRebuilder.MarkLayoutForRebuild(rt);
        }

        /// <summary>The whole-number scale for a window of this size (at least 1).</summary>
        public static int ScaleFor(int screenW, int screenH, int refW, int refH)
        {
            if (refW < 1 || refH < 1) return 1;
            return Mathf.Max(1, Mathf.FloorToInt(Mathf.Min((float)screenW / refW, (float)screenH / refH)));
        }

        /// <summary>Like ScaleFor, but below 1x (a window smaller than the reference screen) it returns the fraction that fits.</summary>
        public static float FitScaleFor(int screenW, int screenH, int refW, int refH)
        {
            if (refW < 1 || refH < 1 || screenW < 1 || screenH < 1) return 1;
            float fit = Mathf.Min((float)screenW / refW, (float)screenH / refH);
            return fit >= 1 ? Mathf.Floor(fit) : fit;
        }

        void Apply(bool force)
        {
            if (!force && Screen.width == lastW && Screen.height == lastH) return;
            lastW = Screen.width;
            lastH = Screen.height;
            var scaler = GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = shrinkToFit ? FitScaleFor(Screen.width, Screen.height, referenceWidth, referenceHeight) : ScaleFor(Screen.width, Screen.height, referenceWidth, referenceHeight);
        }
    }
}
#endif
