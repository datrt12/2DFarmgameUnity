// ============================================================================
// [CHỨC NĂNG]: OsuManiaBeatmapData — Hệ thống Câu cá Nhịp điệu
// [MODULE]:    Assets/Script/Core/Fishing/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Câu cá Nhịp điệu trong dự án FarmGame.
// ============================================================================
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarmGame.Fishing
{
    [Serializable]
    public struct ManiaNoteData
    {
        public int lane;         // 0 = D, 1 = F, 2 = J, 3 = K
        public float timeSec;    // Hit time in song seconds
        public float endTimeSec; // Hold release time (> timeSec for LN)

        public bool IsHold => endTimeSec > timeSec + 0.045f;

        public ManiaNoteData(int lane, float timeSec, float endTimeSec)
        {
            this.lane = Mathf.Clamp(lane, 0, 3);
            this.timeSec = timeSec;
            this.endTimeSec = Mathf.Max(timeSec, endTimeSec);
        }
    }

    [Serializable]
    public sealed class ManiaChartEntry
    {
        public string chartId;
        public string title;
        public string artist;
        public string difficultyName;
        public bool isNativeMania4K;
        public float overallDifficulty = 7f;
        public float bpm = 120f;
        public float previewTimeSec = -1f;
        public float totalDurationSec;
        public float averageNps;
        public float peakNps;
        public AudioClip audioClip;
        public List<ManiaNoteData> notes = new();

        public string DisplayLabel =>
            string.IsNullOrEmpty(difficultyName)
                ? title
                : $"{title} [{difficultyName}]";

        /// <summary>
        /// Slices an exciting 15-20s gameplay segment (biasing around PreviewTime and high-energy sections)
        /// and outputs notes with times relative to song audio time [startSec..endSec].
        /// </summary>
        public bool SelectExcitingSegment(
            float desiredDurationSec,
            out float startSec,
            out float endSec,
            out List<ManiaNoteData> segmentNotes,
            int? deterministicChoice = null)
        {
            segmentNotes = new List<ManiaNoteData>();
            startSec = 0f;
            endSec = desiredDurationSec;

            if (notes == null || notes.Count == 0)
                return false;

            float firstNote = notes[0].timeSec;
            float lastNote = notes[notes.Count - 1].endTimeSec;
            float songSpan = Mathf.Max(0.1f, lastNote - firstNote);
            float segLen = Mathf.Clamp(desiredDurationSec, 12f, 22f);

            if (songSpan <= segLen + 1.5f)
            {
                startSec = Mathf.Max(0f, firstNote - 0.1f);
                endSec = lastNote + 0.25f;
                CollectNotesInRange(startSec, endSec, segmentNotes);
                return segmentNotes.Count > 0;
            }

            float maxStart = Mathf.Max(firstNote, lastNote - segLen);
            var candidates = new List<(float start, int count, bool nearPreview)>();

            // 1. Candidate windows near PreviewTime (usually the chorus!)
            if (previewTimeSec >= 0f && previewTimeSec <= maxStart + 2f)
            {
                float p1 = Mathf.Clamp(previewTimeSec, firstNote, maxStart);
                int c1 = CountNotesInRange(p1, p1 + segLen);
                if (c1 >= 10) candidates.Add((p1, c1, true));

                float p2 = Mathf.Clamp(previewTimeSec - 2.0f, firstNote, maxStart);
                if (Mathf.Abs(p2 - p1) > 0.8f)
                {
                    int c2 = CountNotesInRange(p2, p2 + segLen);
                    if (c2 >= 10) candidates.Add((p2, c2, true));
                }
            }

            // 2. Scan windows across the song for active high-energy phrases
            int maxWindowCount = 0;
            var scanned = new List<(float start, int count)>();
            float step = 3.5f;
            for (float s = firstNote; s <= maxStart; s += step)
            {
                int cnt = CountNotesInRange(s, s + segLen);
                if (cnt > maxWindowCount) maxWindowCount = cnt;
                scanned.Add((s, cnt));
            }

            int minAccepted = Mathf.Max(8, Mathf.RoundToInt(maxWindowCount * 0.58f));
            for (int i = 0; i < scanned.Count; i++)
            {
                if (scanned[i].count >= minAccepted)
                    candidates.Add((scanned[i].start, scanned[i].count, false));
            }

            if (candidates.Count == 0 && scanned.Count > 0)
            {
                // Fallback to densest window
                int bestIdx = 0;
                for (int i = 1; i < scanned.Count; i++)
                    if (scanned[i].count > scanned[bestIdx].count) bestIdx = i;
                candidates.Add((scanned[bestIdx].start, scanned[bestIdx].count, false));
            }

            if (candidates.Count == 0)
            {
                startSec = firstNote;
                endSec = firstNote + segLen;
                CollectNotesInRange(startSec, endSec, segmentNotes);
                return segmentNotes.Count > 0;
            }

            // Pick randomly (or deterministically for automated tests) with slight preference for preview/chorus windows
            int chosenIdx;
            if (deterministicChoice.HasValue)
            {
                chosenIdx = Mathf.Abs(deterministicChoice.Value) % candidates.Count;
            }
            else
            {
                var previewOnly = new List<int>();
                for (int i = 0; i < candidates.Count; i++)
                    if (candidates[i].nearPreview) previewOnly.Add(i);

                if (previewOnly.Count > 0 && UnityEngine.Random.value < 0.40f)
                    chosenIdx = previewOnly[UnityEngine.Random.Range(0, previewOnly.Count)];
                else
                    chosenIdx = UnityEngine.Random.Range(0, candidates.Count);
            }

            startSec = candidates[chosenIdx].start;
            endSec = startSec + segLen;
            CollectNotesInRange(startSec, endSec, segmentNotes);

            // Snap startSec close to first note in segment so audio jumps cleanly into action
            if (segmentNotes.Count > 0)
            {
                float firstInSeg = segmentNotes[0].timeSec;
                if (firstInSeg - startSec > 0.6f)
                {
                    startSec = Mathf.Max(0f, firstInSeg - 0.25f);
                    endSec = startSec + segLen;
                    segmentNotes.Clear();
                    CollectNotesInRange(startSec, endSec, segmentNotes);
                }
            }

            return segmentNotes.Count > 0;
        }

        private int CountNotesInRange(float startSec, float endSec)
        {
            int count = 0;
            for (int i = 0; i < notes.Count; i++)
            {
                float t = notes[i].timeSec;
                if (t < startSec) continue;
                if (t > endSec) break;
                count++;
            }
            return count;
        }

        private void CollectNotesInRange(float startSec, float endSec, List<ManiaNoteData> dest)
        {
            for (int i = 0; i < notes.Count; i++)
            {
                var n = notes[i];
                if (n.timeSec < startSec) continue;
                if (n.timeSec > endSec - 0.12f) break;

                float clampedEnd = n.IsHold ? Mathf.Min(n.endTimeSec, endSec) : n.timeSec;
                if (clampedEnd - n.timeSec < 0.08f)
                    clampedEnd = n.timeSec;
                dest.Add(new ManiaNoteData(n.lane, n.timeSec, clampedEnd));
            }
        }
    }
}
