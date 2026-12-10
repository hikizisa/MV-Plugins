using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using MapsetVerifier.Framework.Objects;
using MapsetVerifier.Framework.Objects.Attributes;
using MapsetVerifier.Framework.Objects.Metadata;
using MapsetVerifier.Parser.Objects;
using MapsetVerifier.Parser.Statics;

namespace MapsetVerifier.Plugin.AiChecks.Checks
{
    [Check]
    public class CheckPotentialAiMap : BeatmapCheck
    {
        private const double TimelineZoomArtifactOffset = 0.00004;
        private const double TimelineZoomOffsetTolerance = 0.000015;

        private const int MinParitySampleSize = 30;
        private const double MinEvenRatio = 0.70;
        private const double MinBinomialZScore = 4.5;

        private const int MinRedundantSampleObjects = 15;
        private const double MinRedundantSampleRatio = 0.85;

        private const int MinOneNodeSliders = 10;
        private const double MinOneNodeBezierRatio = 0.70;

        private const int PlayfieldWidth = 512;
        private const int PlayfieldHeight = 384;

        public override CheckMetadata GetMetadata() =>
            new BeatmapCheckMetadata
            {
                Category = "General",
                Message = "Potential AI-generated beatmap indicators.",
                Author = "Self",
                Documentation = new Dictionary<string, string>
                {
                    {
                        "Purpose",
                        "Detects known metadata, hitsample, and coordinate distribution artifacts commonly produced by AI beatmap generators."
                    },
                    {
                        "Reasoning",
                        @"
                        AI beatmap generators and conversion tools often leave behind distinctive artifacts in .osu files, such as:
                        - Sentinel bookmark values like -330001
                        - TimelineZoom values offset by +0.00004 from standard 0.1 editor steps (e.g. 2.20004)
                        - Invalid -1 sampleset or hitsample values in [TimingPoints] or [HitObjects]
                        - OverlayPosition: Above in [General]
                        - Statistically implausible proportions of even coordinates or even coordinate gaps (excluding editor borders)
                        - Addition sampleset forced to match normal sampleset on almost all objects even when no addition hitsounds are present."
                    }
                }
            };

        public override Dictionary<string, IssueTemplate> GetTemplates() =>
            new()
            {
                {
                    "Bookmark Sentinel",
                    new IssueTemplate(
                        Issue.Level.Warning,
                        "Bookmarks contain -330001, which is a known AI-generated beatmap artifact."
                    )
                        .WithCause("The [Editor] Bookmarks list includes the sentinel value -330001.")
                },
                {
                    "TimelineZoom Artifact",
                    new IssueTemplate(
                        Issue.Level.Warning,
                        "TimelineZoom is {0} (offset {1} from a 0.1 step), matching the 2.20004 AI beatmap artifact.",
                        "value",
                        "offset"
                    )
                        .WithCause("The [Editor] TimelineZoom value is 2.20004 or a 0.1 editor step away from it.")
                },
                {
                    "Negative Timing Sampleset",
                    new IssueTemplate(
                        Issue.Level.Warning,
                        "{0} {1} timing point(s) use -1 as sampleset.",
                        "timestamp(s) -",
                        "count"
                    )
                        .WithCause("One or more lines in [TimingPoints] have a sampleset value of -1.")
                },
                {
                    "Negative HitSample",
                    new IssueTemplate(
                        Issue.Level.Warning,
                        "{0} {1} hit object(s) use -1 in hitSample or edgeSets.",
                        "timestamp(s) -",
                        "count"
                    )
                        .WithCause("One or more lines in [HitObjects] contain -1 in hitSample or slider edgeSets.")
                },
                {
                    "OverlayPosition Above",
                    new IssueTemplate(
                        Issue.Level.Warning,
                        "OverlayPosition: Above is present in [General]."
                    )
                        .WithCause("The [General] section explicitly sets OverlayPosition: Above.")
                },
                {
                    "Even Coordinates",
                    new IssueTemplate(
                        Issue.Level.Warning,
                        "{0}% ({1}/{2}) of non-border hit object/slider node coordinates are even (z = {3}).",
                        "percent",
                        "even",
                        "total",
                        "z-score"
                    )
                        .WithCause("An unusually high proportion of non-border coordinates are even numbers compared to a random 50% expectation.")
                },
                {
                    "Even Coordinate Gaps",
                    new IssueTemplate(
                        Issue.Level.Warning,
                        "{0}% ({1}/{2}) of consecutive non-zero, non-border coordinate gaps are even (z = {3}).",
                        "percent",
                        "even",
                        "total",
                        "z-score"
                    )
                        .WithCause("An unusually high proportion of consecutive object/slider node coordinate deltas are even numbers compared to a random 50% expectation.")
                },
                {
                    "Redundant Addition Sampleset",
                    new IssueTemplate(
                        Issue.Level.Warning,
                        "{0}% ({1}/{2}) of objects without addition hitsounds have addition set equal to sampleset.",
                        "percent",
                        "matching",
                        "total"
                    )
                        .WithCause("Almost all hit objects without Whistle/Finish/Clap hitsounds explicitly mirror their normal sampleset into the addition sampleset.")
                },
                {
                    "Linear Slider As Bezier",
                    new IssueTemplate(
                        Issue.Level.Warning,
                        "{0}% ({1}/{2}) of single-node (linear) sliders use Bezier (B) curve type instead of Linear (L).",
                        "percent",
                        "bezier",
                        "total"
                    )
                        .WithCause("An unusually high proportion of single-node sliders are authored with Bezier (B) curve type instead of Linear (L).")
                }
            };

        public override IEnumerable<Issue> GetIssues(Beatmap beatmap)
        {
            string rawCode = GetRawCode(beatmap);
            if (string.IsNullOrWhiteSpace(rawCode))
                yield break;

            var parsed = ParseOsuSections(rawCode);

            if (HasBookmarkSentinel(parsed.Bookmarks))
                yield return new Issue(GetTemplate("Bookmark Sentinel"), beatmap);

            if (HasTimelineZoomArtifact(parsed.TimelineZoom, out string zoomRaw, out double zoomOffset))
            {
                yield return new Issue(
                    GetTemplate("TimelineZoom Artifact"),
                    beatmap,
                    zoomRaw,
                    zoomOffset.ToString("+0.00000;-0.00000;0", CultureInfo.InvariantCulture)
                );
            }

            if (parsed.NegativeTimingPointStamps.Count > 0)
            {
                yield return new Issue(
                    GetTemplate("Negative Timing Sampleset"),
                    beatmap,
                    FormatTimestampSample(parsed.NegativeTimingPointStamps),
                    parsed.NegativeTimingPointStamps.Count
                );
            }

            if (parsed.NegativeHitSampleStamps.Count > 0)
            {
                yield return new Issue(
                    GetTemplate("Negative HitSample"),
                    beatmap,
                    FormatTimestampSample(parsed.NegativeHitSampleStamps),
                    parsed.NegativeHitSampleStamps.Count
                );
            }

            if (parsed.OverlayPositionAbove)
                yield return new Issue(GetTemplate("OverlayPosition Above"), beatmap);

            if (beatmap.GeneralSettings.mode == Beatmap.Mode.Standard)
            {
                var parity = AnalyzeCoordinateParity(parsed.Points);

                if (IsSignificantlyEven(parity.EvenCoords, parity.TotalCoords, out double coordZ))
                {
                    double pct = Math.Round(100.0 * parity.EvenCoords / parity.TotalCoords, 1);
                    yield return new Issue(
                        GetTemplate("Even Coordinates"),
                        beatmap,
                        pct.ToString("0.0", CultureInfo.InvariantCulture),
                        parity.EvenCoords,
                        parity.TotalCoords,
                        coordZ.ToString("0.00", CultureInfo.InvariantCulture)
                    );
                }

                if (IsSignificantlyEven(parity.EvenGaps, parity.TotalGaps, out double gapZ))
                {
                    double pct = Math.Round(100.0 * parity.EvenGaps / parity.TotalGaps, 1);
                    yield return new Issue(
                        GetTemplate("Even Coordinate Gaps"),
                        beatmap,
                        pct.ToString("0.0", CultureInfo.InvariantCulture),
                        parity.EvenGaps,
                        parity.TotalGaps,
                        gapZ.ToString("0.00", CultureInfo.InvariantCulture)
                    );
                }
            }

            if (parsed.NoAdditionTotal >= MinRedundantSampleObjects &&
                (double)parsed.SameAdditionAsSamplesetCount / parsed.NoAdditionTotal >= MinRedundantSampleRatio)
            {
                double pct = Math.Round(100.0 * parsed.SameAdditionAsSamplesetCount / parsed.NoAdditionTotal, 1);
                yield return new Issue(
                    GetTemplate("Redundant Addition Sampleset"),
                    beatmap,
                    pct.ToString("0.0", CultureInfo.InvariantCulture),
                    parsed.SameAdditionAsSamplesetCount,
                    parsed.NoAdditionTotal
                );
            }

            if (parsed.OneNodeSliderTotal >= MinOneNodeSliders &&
                (double)parsed.OneNodeBezierSliderCount / parsed.OneNodeSliderTotal >= MinOneNodeBezierRatio)
            {
                double pct = Math.Round(100.0 * parsed.OneNodeBezierSliderCount / parsed.OneNodeSliderTotal, 1);
                yield return new Issue(
                    GetTemplate("Linear Slider As Bezier"),
                    beatmap,
                    pct.ToString("0.0", CultureInfo.InvariantCulture),
                    parsed.OneNodeBezierSliderCount,
                    parsed.OneNodeSliderTotal
                );
            }
        }

        private static string GetRawCode(Beatmap beatmap)
        {
            if (!string.IsNullOrEmpty(beatmap.Code))
                return beatmap.Code;

            if (!string.IsNullOrEmpty(beatmap.MapPath) && File.Exists(beatmap.MapPath))
                return File.ReadAllText(beatmap.MapPath);

            return string.Empty;
        }

        private sealed class ParsedOsuData
        {
            public string? Bookmarks { get; set; }
            public string? TimelineZoom { get; set; }
            public bool OverlayPositionAbove { get; set; }
            public List<string> NegativeTimingPointStamps { get; } = new();
            public List<string> NegativeHitSampleStamps { get; } = new();
            public List<(int X, int Y)> Points { get; } = new();
            public int NoAdditionTotal { get; set; }
            public int SameAdditionAsSamplesetCount { get; set; }
            public int OneNodeSliderTotal { get; set; }
            public int OneNodeBezierSliderCount { get; set; }
        }

        private static ParsedOsuData ParseOsuSections(string rawCode)
        {
            var data = new ParsedOsuData();
            string currentSection = string.Empty;

            using var reader = new StringReader(rawCode);
            string? line;
            while ((line = reader.ReadLine()) != null)
            {
                string trimmed = line.Trim();
                if (trimmed.Length == 0 || trimmed.StartsWith("//", StringComparison.Ordinal))
                    continue;

                if (trimmed.StartsWith('[') && trimmed.EndsWith(']'))
                {
                    currentSection = trimmed;
                    continue;
                }

                switch (currentSection)
                {
                    case "[General]":
                        ParseKeyValue(trimmed, out string genKey, out string genVal);
                        if (genKey.Equals("OverlayPosition", StringComparison.OrdinalIgnoreCase) &&
                            genVal.Equals("Above", StringComparison.OrdinalIgnoreCase))
                        {
                            data.OverlayPositionAbove = true;
                        }
                        break;

                    case "[Editor]":
                        ParseKeyValue(trimmed, out string edKey, out string edVal);
                        if (edKey.Equals("Bookmarks", StringComparison.OrdinalIgnoreCase))
                            data.Bookmarks = edVal;
                        else if (edKey.Equals("TimelineZoom", StringComparison.OrdinalIgnoreCase))
                            data.TimelineZoom = edVal;
                        break;

                    case "[TimingPoints]":
                        ParseTimingPointLine(trimmed, data);
                        break;

                    case "[HitObjects]":
                        ParseHitObjectLine(trimmed, data);
                        break;
                }
            }

            return data;
        }

        private static void ParseKeyValue(string line, out string key, out string value)
        {
            int idx = line.IndexOf(':');
            if (idx < 0)
            {
                key = string.Empty;
                value = string.Empty;
                return;
            }

            key = line[..idx].Trim();
            value = line[(idx + 1)..].Trim();
        }

        private static void ParseTimingPointLine(string line, ParsedOsuData data)
        {
            string[] parts = line.Split(',');
            if (parts.Length < 4)
                return;

            if (int.TryParse(parts[3].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int sampleSet) &&
                sampleSet == -1)
            {
                if (double.TryParse(parts[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double timeMs))
                    data.NegativeTimingPointStamps.Add(Timestamp.Get(timeMs));
                else
                    data.NegativeTimingPointStamps.Add(parts[0].Trim());
            }
        }

        private static void ParseHitObjectLine(string line, ParsedOsuData data)
        {
            string[] parts = line.Split(',');
            if (parts.Length < 5)
                return;

            if (!int.TryParse(parts[3].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int type) ||
                !int.TryParse(parts[4].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int hitSound))
            {
                return;
            }

            double.TryParse(parts[2].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double timeMs);
            bool isCircle = (type & 1) != 0;
            bool isSlider = (type & 2) != 0;
            bool isSpinner = (type & 8) != 0;
            bool isHold = (type & 128) != 0;

            if (!isSpinner &&
                int.TryParse(parts[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int objX) &&
                int.TryParse(parts[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int objY))
            {
                data.Points.Add((objX, objY));

                if (isSlider && parts.Length >= 6)
                {
                    AppendSliderNodes(parts[5], data.Points);
                    TrackSingleNodeSlider(parts[5], data);
                }
            }

            string? hitSample = null;
            bool hasNegativeSample = false;

            if (isCircle && parts.Length >= 6)
            {
                hitSample = parts[5];
                hasNegativeSample = ContainsNegativeField(hitSample, maxNumericFields: 4, skipFirst: false);
            }
            else if (isSlider)
            {
                if (parts.Length >= 10 && !string.IsNullOrWhiteSpace(parts[9]))
                {
                    foreach (string edgeSet in parts[9].Split('|'))
                    {
                        if (ContainsNegativeField(edgeSet, maxNumericFields: 2, skipFirst: false))
                        {
                            hasNegativeSample = true;
                            break;
                        }
                    }
                }

                if (parts.Length >= 11)
                {
                    hitSample = parts[10];
                    if (ContainsNegativeField(hitSample, maxNumericFields: 4, skipFirst: false))
                        hasNegativeSample = true;
                }
            }
            else if (isSpinner && parts.Length >= 7)
            {
                hitSample = parts[6];
                hasNegativeSample = ContainsNegativeField(hitSample, maxNumericFields: 4, skipFirst: false);
            }
            else if (isHold && parts.Length >= 6)
            {
                hitSample = parts[5];
                hasNegativeSample = ContainsNegativeField(hitSample, maxNumericFields: 4, skipFirst: true);
            }

            if (hasNegativeSample)
                data.NegativeHitSampleStamps.Add(Timestamp.Get(timeMs));

            // Check addition sampleset mirroring when no addition hitsound (Whistle=2, Finish=4, Clap=8) is set.
            if ((hitSound & (2 | 4 | 8)) == 0)
            {
                data.NoAdditionTotal++;
                if (hitSample != null &&
                    TryParseSamplePair(hitSample, skipFirst: isHold, out int normalSet, out int additionSet) &&
                    normalSet > 0 &&
                    additionSet == normalSet)
                {
                    data.SameAdditionAsSamplesetCount++;
                }
            }
        }

        private static void TrackSingleNodeSlider(string curveField, ParsedOsuData data)
        {
            string[] segments = curveField.Split('|');
            if (segments.Length != 2)
                return;

            data.OneNodeSliderTotal++;
            if (segments[0].Trim().Equals("B", StringComparison.OrdinalIgnoreCase))
                data.OneNodeBezierSliderCount++;
        }

        private static void AppendSliderNodes(string curveField, List<(int X, int Y)> points)
        {
            string[] segments = curveField.Split('|');
            for (int i = 1; i < segments.Length; i++)
            {
                string[] xy = segments[i].Split(':');
                if (xy.Length == 2 &&
                    int.TryParse(xy[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int nx) &&
                    int.TryParse(xy[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int ny))
                {
                    points.Add((nx, ny));
                }
            }
        }

        private static bool ContainsNegativeField(string field, int maxNumericFields, bool skipFirst)
        {
            if (string.IsNullOrWhiteSpace(field))
                return false;

            string[] tokens = field.Split(':');
            int start = skipFirst ? 1 : 0;
            int end = Math.Min(tokens.Length, start + maxNumericFields);

            for (int i = start; i < end; i++)
            {
                if (int.TryParse(tokens[i].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int val) && val == -1)
                    return true;
            }

            return false;
        }

        private static bool TryParseSamplePair(string field, bool skipFirst, out int normalSet, out int additionSet)
        {
            normalSet = 0;
            additionSet = 0;

            if (string.IsNullOrWhiteSpace(field))
                return false;

            string[] tokens = field.Split(':');
            int offset = skipFirst ? 1 : 0;
            if (tokens.Length < offset + 2)
                return false;

            return int.TryParse(tokens[offset].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out normalSet) &&
                   int.TryParse(tokens[offset + 1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out additionSet);
        }

        internal static bool HasBookmarkSentinel(string? bookmarks)
        {
            if (string.IsNullOrWhiteSpace(bookmarks))
                return false;

            foreach (string token in bookmarks.Split(','))
            {
                if (int.TryParse(token.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int val) &&
                    val == -330001)
                {
                    return true;
                }
            }

            return false;
        }

        internal static bool HasTimelineZoomArtifact(string? timelineZoomRaw, out string rawValue, out double offsetFromTenth)
        {
            rawValue = timelineZoomRaw ?? string.Empty;
            offsetFromTenth = 0;

            if (string.IsNullOrWhiteSpace(timelineZoomRaw))
                return false;

            if (!double.TryParse(timelineZoomRaw.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double zoom) ||
                zoom <= 0)
            {
                return false;
            }

            double nearestTenth = Math.Round(zoom * 10.0) / 10.0;
            offsetFromTenth = zoom - nearestTenth;

            return Math.Abs(offsetFromTenth - TimelineZoomArtifactOffset) <= TimelineZoomOffsetTolerance;
        }

        private readonly record struct ParityStats(int EvenCoords, int TotalCoords, int EvenGaps, int TotalGaps);

        private static ParityStats AnalyzeCoordinateParity(IReadOnlyList<(int X, int Y)> points)
        {
            int evenCoords = 0;
            int totalCoords = 0;
            int evenGaps = 0;
            int totalGaps = 0;

            (int X, int Y)? prev = null;
            foreach (var pt in points)
            {
                if (prev == null || prev.Value != pt)
                {
                    if (!IsBorderX(pt.X))
                    {
                        totalCoords++;
                        if (Math.Abs(pt.X) % 2 == 0)
                            evenCoords++;
                    }

                    if (!IsBorderY(pt.Y))
                    {
                        totalCoords++;
                        if (Math.Abs(pt.Y) % 2 == 0)
                            evenCoords++;
                    }
                }

                if (prev != null && prev.Value != pt)
                {
                    int dx = pt.X - prev.Value.X;
                    if (dx != 0 && !IsBorderX(pt.X) && !IsBorderX(prev.Value.X))
                    {
                        totalGaps++;
                        if (Math.Abs(dx) % 2 == 0)
                            evenGaps++;
                    }

                    int dy = pt.Y - prev.Value.Y;
                    if (dy != 0 && !IsBorderY(pt.Y) && !IsBorderY(prev.Value.Y))
                    {
                        totalGaps++;
                        if (Math.Abs(dy) % 2 == 0)
                            evenGaps++;
                    }
                }

                prev = pt;
            }

            return new ParityStats(evenCoords, totalCoords, evenGaps, totalGaps);
        }

        private static bool IsBorderX(int x) => x == 0 || x == PlayfieldWidth;
        private static bool IsBorderY(int y) => y == 0 || y == PlayfieldHeight;

        private static bool IsSignificantlyEven(int evenCount, int totalCount, out double zScore)
        {
            zScore = 0;
            if (totalCount < MinParitySampleSize)
                return false;

            double ratio = (double)evenCount / totalCount;
            if (ratio < MinEvenRatio)
                return false;

            zScore = (2.0 * evenCount - totalCount) / Math.Sqrt(totalCount);
            return zScore >= MinBinomialZScore;
        }

        private static string FormatTimestampSample(IReadOnlyList<string> timestamps)
        {
            const int maxShown = 5;
            if (timestamps.Count <= maxShown)
                return string.Join(" ", timestamps);

            return $"{string.Join(" ", timestamps.Take(maxShown))} (+{timestamps.Count - maxShown} more)";
        }
    }
}
