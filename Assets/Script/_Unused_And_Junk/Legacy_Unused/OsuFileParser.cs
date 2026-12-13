using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace FarmGame.Fishing
{
    /// <summary>
    /// Parses osu! beatmap (.osu) files into 4K ManiaChartEntry data:
    /// - Mode 3 + CircleSize 4: native 4K osu!mania (preserves exact lanes, chords, and Long Notes).
    /// - Mode 0 (osu!standard): smart rhythmic 4K converter (maps X -> 4 lanes, avoids awkward jacks,
    ///   converts long sliders into Hold Notes using TimingPoints BPM/SV, avoids overlapping LNs).
    /// - Rejects non-4K Mania (e.g. 7K) and unsupported modes cleanly.
    /// </summary>
    public static class OsuFileParser
    {
        private struct TimingPoint
        {
            public double timeMs;
            public double beatLength;
            public bool uninherited;
        }

        public static bool TryParse(
            string osuText,
            string chartId,
            out ManiaChartEntry entry,
            out string audioFilename,
            out string rejectReason)
        {
            entry = null;
            audioFilename = null;
            rejectReason = null;

            if (string.IsNullOrWhiteSpace(osuText))
            {
                rejectReason = "Empty .osu content";
                return false;
            }

            int mode = 0;
            float circleSize = 4f;
            float overallDifficulty = 7f;
            float sliderMultiplier = 1.4f;
            float previewTimeMs = -1f;
            string title = chartId;
            string artist = "";
            string version = "";

            var timingPoints = new List<TimingPoint>();
            var rawHitLines = new List<string>();

            string section = "";
            var lines = osuText.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (string.IsNullOrEmpty(line) || line.StartsWith("//"))
                    continue;

                if (line.StartsWith("[") && line.EndsWith("]"))
                {
                    section = line.Substring(1, line.Length - 2);
                    continue;
                }

                switch (section)
                {
                    case "General":
                        if (TrySplitKV(line, out string gk, out string gv))
                        {
                            if (gk == "AudioFilename") audioFilename = gv;
                            else if (gk == "Mode") int.TryParse(gv, NumberStyles.Integer, CultureInfo.InvariantCulture, out mode);
                            else if (gk == "PreviewTime") float.TryParse(gv, NumberStyles.Float, CultureInfo.InvariantCulture, out previewTimeMs);
                        }
                        break;

                    case "Metadata":
                        if (TrySplitKV(line, out string mk, out string mv))
                        {
                            if (mk == "Title") title = mv;
                            else if (mk == "Artist") artist = mv;
                            else if (mk == "Version") version = mv;
                        }
                        break;

                    case "Difficulty":
                        if (TrySplitKV(line, out string dk, out string dv))
                        {
                            if (dk == "CircleSize") float.TryParse(dv, NumberStyles.Float, CultureInfo.InvariantCulture, out circleSize);
                            else if (dk == "OverallDifficulty") float.TryParse(dv, NumberStyles.Float, CultureInfo.InvariantCulture, out overallDifficulty);
                            else if (dk == "SliderMultiplier") float.TryParse(dv, NumberStyles.Float, CultureInfo.InvariantCulture, out sliderMultiplier);
                        }
                        break;

                    case "TimingPoints":
                        var tp = line.Split(',');
                        if (tp.Length >= 2 &&
                            double.TryParse(tp[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double tMs) &&
                            double.TryParse(tp[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double bl))
                        {
                            bool uninherited = tp.Length >= 7
                                ? tp[6].Trim() == "1"
                                : bl > 0;
                            timingPoints.Add(new TimingPoint
                            {
                                timeMs = tMs,
                                beatLength = bl,
                                uninherited = uninherited
                            });
                        }
                        break;

                    case "HitObjects":
                        rawHitLines.Add(line);
                        break;
                }
            }

            if (mode == 3 && Mathf.Abs(circleSize - 4f) > 0.05f)
            {
                rejectReason = $"Mania {circleSize:0}K is not 4K";
                return false;
            }
            if (mode != 3 && mode != 0)
            {
                rejectReason = $"Unsupported osu! mode {mode}";
                return false;
            }
            if (rawHitLines.Count < 10)
            {
                rejectReason = "Too few hit objects";
                return false;
            }

            // Compute primary BPM from first positive timing point
            float primaryBpm = 120f;
            for (int i = 0; i < timingPoints.Count; i++)
            {
                if (timingPoints[i].uninherited && timingPoints[i].beatLength > 0)
                {
                    primaryBpm = (float)(60000.0 / timingPoints[i].beatLength);
                    break;
                }
            }

            var notes = mode == 3
                ? ParseNativeMania4K(rawHitLines)
                : ConvertStandardTo4K(rawHitLines, timingPoints, sliderMultiplier);

            if (notes.Count < 10)
            {
                rejectReason = "Parsed fewer than 10 notes";
                return false;
            }

            // Sort by time then lane
            notes.Sort((a, b) =>
            {
                int cmp = a.timeSec.CompareTo(b.timeSec);
                return cmp != 0 ? cmp : a.lane.CompareTo(b.lane);
            });

            // Compute stats (duration, avg NPS, peak 15s NPS)
            float firstTime = notes[0].timeSec;
            float lastTime = firstTime;
            for (int i = 0; i < notes.Count; i++)
                if (notes[i].endTimeSec > lastTime) lastTime = notes[i].endTimeSec;

            float duration = Mathf.Max(1f, lastTime - firstTime);
            float avgNps = notes.Count / duration;
            float peakNps = ComputePeakNps(notes, 15f);

            entry = new ManiaChartEntry
            {
                chartId = chartId,
                title = string.IsNullOrWhiteSpace(title) ? chartId : title,
                artist = artist,
                difficultyName = version,
                isNativeMania4K = mode == 3,
                overallDifficulty = Mathf.Clamp(overallDifficulty, 1f, 10f),
                bpm = Mathf.Clamp(primaryBpm, 40f, 360f),
                previewTimeSec = previewTimeMs >= 0f ? previewTimeMs / 1000f : -1f,
                totalDurationSec = lastTime,
                averageNps = avgNps,
                peakNps = peakNps,
                notes = notes
            };
            return true;
        }

        private static List<ManiaNoteData> ParseNativeMania4K(List<string> rawLines)
        {
            var notes = new List<ManiaNoteData>(rawLines.Count);
            float[] lastLaneTime = { -10f, -10f, -10f, -10f };

            for (int i = 0; i < rawLines.Count; i++)
            {
                var p = rawLines[i].Split(',');
                if (p.Length < 4) continue;
                if (!float.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float x)) continue;
                if (!double.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out double timeMs)) continue;
                if (!int.TryParse(p[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int type)) continue;

                int lane = Mathf.Clamp(Mathf.FloorToInt(x * 4f / 512f), 0, 3);
                float timeSec = (float)(timeMs / 1000.0);
                float endSec = timeSec;

                bool isHold = (type & 128) != 0;
                if (isHold && p.Length >= 6)
                {
                    string endToken = p[5].Split(':')[0];
                    if (double.TryParse(endToken, NumberStyles.Float, CultureInfo.InvariantCulture, out double endMs) && endMs > timeMs + 45.0)
                        endSec = (float)(endMs / 1000.0);
                }

                // Avoid malformed duplicate notes on identical lane+time
                if (timeSec - lastLaneTime[lane] < 0.015f)
                    continue;

                lastLaneTime[lane] = endSec;
                notes.Add(new ManiaNoteData(lane, timeSec, endSec));
            }

            return notes;
        }

        private static List<ManiaNoteData> ConvertStandardTo4K(
            List<string> rawLines,
            List<TimingPoint> timingPoints,
            float sliderMultiplier)
        {
            var notes = new List<ManiaNoteData>(rawLines.Count);
            float[] laneBusyUntil = { -10f, -10f, -10f, -10f };
            int lastLane = -1;
            float lastTime = -10f;
            int stepDir = 1;

            for (int i = 0; i < rawLines.Count; i++)
            {
                var p = rawLines[i].Split(',');
                if (p.Length < 4) continue;
                if (!float.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float x)) continue;
                if (!double.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out double timeMs)) continue;
                if (!int.TryParse(p[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int type)) continue;

                // Skip spinners
                if ((type & 8) != 0) continue;

                float timeSec = (float)(timeMs / 1000.0);
                float endSec = timeSec;

                bool isSlider = (type & 2) != 0;
                if (isSlider && p.Length >= 8)
                {
                    if (int.TryParse(p[6], NumberStyles.Integer, CultureInfo.InvariantCulture, out int slides) &&
                        double.TryParse(p[7], NumberStyles.Float, CultureInfo.InvariantCulture, out double pixelLen))
                    {
                        double durMs = ComputeSliderDurationMs(timeMs, pixelLen, Math.Max(1, slides), sliderMultiplier, timingPoints);
                        if (durMs >= 260.0 && durMs <= 2200.0)
                            endSec = (float)((timeMs + durMs) / 1000.0);
                    }
                }

                int preferredLane = Mathf.Clamp(Mathf.FloorToInt(x * 4f / 512f), 0, 3);
                int chosenLane = ChoosePlayableLane(preferredLane, timeSec, lastLane, lastTime, laneBusyUntil, ref stepDir);
                if (chosenLane < 0)
                    continue;

                laneBusyUntil[chosenLane] = endSec + 0.055f;
                lastLane = chosenLane;
                lastTime = timeSec;
                notes.Add(new ManiaNoteData(chosenLane, timeSec, endSec));
            }

            return notes;
        }

        private static int ChoosePlayableLane(
            int preferred,
            float timeSec,
            int lastLane,
            float lastTime,
            float[] laneBusyUntil,
            ref int stepDir)
        {
            // Avoid uncomfortable rapid jacks when converting Standard circles
            bool avoidLastLane = lastLane >= 0 && (timeSec - lastTime) < 0.20f;

            if (laneBusyUntil[preferred] <= timeSec && (!avoidLastLane || preferred != lastLane))
                return preferred;

            // Step smoothly along lanes for natural 4K hand alternation
            int start = (lastLane >= 0 ? lastLane : preferred) + stepDir;
            if (start < 0 || start > 3)
            {
                stepDir = -stepDir;
                start = Mathf.Clamp((lastLane >= 0 ? lastLane : preferred) + stepDir, 0, 3);
            }

            int[] tryOrder = { start, (start + 1) & 3, (start + 3) & 3, (start + 2) & 3 };
            for (int i = 0; i < tryOrder.Length; i++)
            {
                int l = tryOrder[i];
                if (laneBusyUntil[l] <= timeSec && (!avoidLastLane || l != lastLane))
                    return l;
            }

            // Last resort: any non-held lane
            for (int l = 0; l < 4; l++)
                if (laneBusyUntil[l] <= timeSec)
                    return l;

            return -1;
        }

        private static double ComputeSliderDurationMs(
            double timeMs,
            double pixelLength,
            int slides,
            float sliderMultiplier,
            List<TimingPoint> timingPoints)
        {
            double beatLength = 500.0; // default 120 BPM
            double svMult = 1.0;

            for (int i = 0; i < timingPoints.Count; i++)
            {
                var tp = timingPoints[i];
                if (tp.timeMs > timeMs + 1.0)
                    break;

                if (tp.uninherited && tp.beatLength > 0)
                {
                    beatLength = tp.beatLength;
                    svMult = 1.0;
                }
                else if (!tp.uninherited && tp.beatLength < 0)
                {
                    svMult = Math.Clamp(-100.0 / tp.beatLength, 0.1, 10.0);
                }
            }

            double denom = Math.Max(0.1, sliderMultiplier * 100.0 * svMult);
            return (pixelLength / denom) * beatLength * slides;
        }

        private static float ComputePeakNps(List<ManiaNoteData> notes, float windowSec)
        {
            if (notes == null || notes.Count == 0 || windowSec <= 0.1f) return 0f;
            int maxCount = 0;
            int left = 0;
            for (int right = 0; right < notes.Count; right++)
            {
                while (notes[right].timeSec - notes[left].timeSec > windowSec)
                    left++;
                int count = right - left + 1;
                if (count > maxCount) maxCount = count;
            }
            return maxCount / windowSec;
        }

        private static bool TrySplitKV(string line, out string key, out string val)
        {
            int idx = line.IndexOf(':');
            if (idx <= 0)
            {
                key = val = null;
                return false;
            }
            key = line.Substring(0, idx).Trim();
            val = line.Substring(idx + 1).Trim();
            return true;
        }
    }
}
