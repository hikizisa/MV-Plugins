using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using MapsetVerifier.Framework.Objects;
using MapsetVerifier.Parser.Objects;
using MapsetVerifier.Plugin.RhythmChecks.Checks;
using Xunit;

namespace MV_Robust_Snapshot.Tests
{
    public class UnusualGapTests : IDisposable
    {
        private readonly string _tempDir;

        public UnusualGapTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "MV_Gap_Test_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        public void Dispose()
        {
            if (Directory.Exists(_tempDir))
            {
                try { Directory.Delete(_tempDir, true); } catch { }
            }
        }

        private Beatmap CreateBeatmap(IEnumerable<double> circleTimes, double msPerBeat = 400.0, string extraTimingPoints = "")
        {
            var hitObjects = string.Join("\n", circleTimes.Select(t =>
                $"256,192,{Math.Round(t).ToString(CultureInfo.InvariantCulture)},1,0,0:0:0:0:"));

            string osuContent =
                "[General]\nMode: 0\n\n" +
                "[Metadata]\nTitle:Test\nArtist:Test\nCreator:Test\nVersion:Test\n\n" +
                "[Difficulty]\nSliderMultiplier:1.4\nSliderTickRate:1\n\n" +
                $"[TimingPoints]\n0,{msPerBeat.ToString(CultureInfo.InvariantCulture)},4,1,0,100,1,0\n{extraTimingPoints}\n" +
                $"[HitObjects]\n{hitObjects}\n";

            File.WriteAllText(Path.Combine(_tempDir, "test.osu"), osuContent);
            var set = new BeatmapSet(_tempDir);
            return set.Beatmaps.Single();
        }

        [Fact]
        public void Rare3EighthsGap_WhenEighthsAndQuartersAreCommon_FlagsWarning()
        {
            // 150 BPM -> 400 ms per beat -> 1/8 = 50 ms, 1/4 = 100 ms, 3/8 = 150 ms.
            var times = new List<double>();
            double t = 0;

            // Many 1/4 (100ms) and 1/8 (50ms) gaps so both 1/4 and 1/8 snaps are very common.
            for (int i = 0; i < 20; i++)
            {
                times.Add(t);
                t += 100; // 1/4
                times.Add(t);
                t += 50;  // 1/8
            }

            // Introduce a single rare 3/8 (150ms) gap.
            times.Add(t);
            t += 150; // 3/8
            times.Add(t);

            var beatmap = CreateBeatmap(times, msPerBeat: 400.0);
            var check = new CheckUnusualGaps();
            var issues = check.GetIssues(beatmap).ToList();

            var issue = Assert.Single(issues);
            Assert.Equal(Issue.Level.Warning, issue.level);
            Assert.Contains("3/8", issue.message);
        }

        [Fact]
        public void Rare5EighthsAnd3QuartersGaps_FlaggedSeparately()
        {
            var times = new List<double>();
            double t = 0;

            for (int i = 0; i < 25; i++)
            {
                times.Add(t);
                t += 100; // 1/4
            }

            // One 5/8 gap (250ms)
            times.Add(t);
            t += 250;
            times.Add(t);
            t += 100;

            // One 3/4 gap (300ms)
            times.Add(t);
            t += 300;
            times.Add(t);

            var beatmap = CreateBeatmap(times, msPerBeat: 400.0);
            var check = new CheckUnusualGaps();
            var issues = check.GetIssues(beatmap).ToList();

            Assert.Equal(2, issues.Count);
            Assert.Contains(issues, i => i.message.Contains("5/8") && i.level == Issue.Level.Warning);
            Assert.Contains(issues, i => i.message.Contains("3/4") && i.level == Issue.Level.Warning);
        }

        [Fact]
        public void Common3QuartersGap_IsNotFlagged()
        {
            var times = new List<double>();
            double t = 0;

            // 10 occurrences of 3/4 (300ms) and 10 occurrences of 1/4 (100ms) -> 50% each, count > 7.
            for (int i = 0; i < 10; i++)
            {
                times.Add(t);
                t += 300; // 3/4
                times.Add(t);
                t += 100; // 1/4
            }

            var beatmap = CreateBeatmap(times, msPerBeat: 400.0);
            var check = new CheckUnusualGaps();
            var issues = check.GetIssues(beatmap).ToList();

            Assert.Empty(issues);
        }

        [Fact]
        public void RareUnitFractions_AreNotFlaggedByGapCheck()
        {
            var times = new List<double>();
            double t = 0;

            for (int i = 0; i < 20; i++)
            {
                times.Add(t);
                t += 200; // 1/2
            }

            // Single 1/8 (50ms) gap -> unit fraction, handled by CheckWrongSnapping instead.
            times.Add(t);
            t += 50;
            times.Add(t);

            var beatmap = CreateBeatmap(times, msPerBeat: 400.0);
            var check = new CheckUnusualGaps();
            var issues = check.GetIssues(beatmap).ToList();

            Assert.Empty(issues);
        }

        [Fact]
        public void GapAcrossBpmChange_IsIgnored()
        {
            var times = new List<double> { 0, 100, 200, 300, 400, 550 };
            // Red line at 500ms changes BPM to 120 BPM (500ms/beat), so 400 -> 550 crosses the red line.
            var beatmap = CreateBeatmap(times, msPerBeat: 400.0, extraTimingPoints: "500,500,4,1,0,100,1,0\n");
            var check = new CheckUnusualGaps();
            var issues = check.GetIssues(beatmap).ToList();

            Assert.Empty(issues);
        }

        [Fact]
        public void CommonPassive3EighthsGap_DoesNotMaskRareActive3EighthsGap()
        {
            // 150 BPM -> 400 ms per beat, SliderMultiplier 1.4 -> 140 px = 1 beat, 17.5 px = 1/8 beat (50 ms).
            var lines = new List<string>();
            double t = 0;

            // 10 passive 3/8 gaps (1/8 slider followed by 3/8 gap = 200 ms start-to-start).
            for (int i = 0; i < 10; i++)
            {
                lines.Add($"100,100,{Math.Round(t).ToString(CultureInfo.InvariantCulture)},2,0,L|150:100,1,17.5");
                t += 50 + 150; // 50ms slider + 150ms (3/8) passive gap
            }

            // Common 1/4 active gaps.
            for (int i = 0; i < 10; i++)
            {
                lines.Add($"256,192,{Math.Round(t).ToString(CultureInfo.InvariantCulture)},1,0,0:0:0:0:");
                t += 100;
            }

            // 1 rare active 3/8 gap (150ms after circle).
            lines.Add($"256,192,{Math.Round(t).ToString(CultureInfo.InvariantCulture)},1,0,0:0:0:0:");
            t += 150;
            lines.Add($"256,192,{Math.Round(t).ToString(CultureInfo.InvariantCulture)},1,0,0:0:0:0:");

            string osuContent =
                "[General]\nMode: 0\n\n" +
                "[Metadata]\nTitle:Test\nArtist:Test\nCreator:Test\nVersion:Test\n\n" +
                "[Difficulty]\nSliderMultiplier:1.4\nSliderTickRate:1\n\n" +
                "[TimingPoints]\n0,400,4,1,0,100,1,0\n\n" +
                $"[HitObjects]\n{string.Join("\n", lines)}\n";

            File.WriteAllText(Path.Combine(_tempDir, "test.osu"), osuContent);
            var beatmap = new BeatmapSet(_tempDir).Beatmaps.Single();

            var issues = new CheckUnusualGaps().GetIssues(beatmap).ToList();
            var issue = Assert.Single(issues);
            Assert.Contains("3/8 active", issue.message);
        }

        [Fact]
        public void QuarterSliderFollowedByHalfGap_FlagsRare3QuartersActiveGap()
        {
            // 150 BPM -> 400 ms per beat, SliderMultiplier 1.4 -> 35 px = 1/4 beat (100 ms).
            var lines = new List<string>();
            double t = 0;

            // Common 1/4 sliders followed by 1/4 gaps (start-to-start = 1/2 beat).
            for (int i = 0; i < 15; i++)
            {
                lines.Add($"100,100,{Math.Round(t).ToString(CultureInfo.InvariantCulture)},2,0,L|150:100,1,35");
                t += 100 + 100; // 1/4 slider + 1/4 passive gap = 1/2 active gap
            }

            // 1 rare 1/4 slider followed by 1/2 gap -> 3/4 active (onset-to-onset) gap.
            lines.Add($"100,100,{Math.Round(t).ToString(CultureInfo.InvariantCulture)},2,0,L|150:100,1,35");
            t += 100 + 200; // 1/4 slider + 1/2 passive gap = 3/4 active gap
            lines.Add($"256,192,{Math.Round(t).ToString(CultureInfo.InvariantCulture)},1,0,0:0:0:0:");

            string osuContent =
                "[General]\nMode: 0\n\n" +
                "[Metadata]\nTitle:Test\nArtist:Test\nCreator:Test\nVersion:Test\n\n" +
                "[Difficulty]\nSliderMultiplier:1.4\nSliderTickRate:1\n\n" +
                "[TimingPoints]\n0,400,4,1,0,100,1,0\n\n" +
                $"[HitObjects]\n{string.Join("\n", lines)}\n";

            File.WriteAllText(Path.Combine(_tempDir, "test.osu"), osuContent);
            var beatmap = new BeatmapSet(_tempDir).Beatmaps.Single();

            var issues = new CheckUnusualGaps().GetIssues(beatmap).ToList();
            var issue = Assert.Single(issues);
            Assert.Equal(Issue.Level.Warning, issue.level);
            Assert.Contains("3/4 active", issue.message);
        }
    }
}
