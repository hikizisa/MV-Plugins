using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using MapsetVerifier.Framework.Objects;
using MapsetVerifier.Parser.Objects;
using MapsetVerifier.Plugin.AiChecks.Checks;
using Xunit;

namespace MV_Robust_Snapshot.Tests
{
    public class PotentialAiMapTests : IDisposable
    {
        private readonly string _tempDir;

        public PotentialAiMapTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "MV_AiMap_Test_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        public void Dispose()
        {
            if (Directory.Exists(_tempDir))
            {
                try { Directory.Delete(_tempDir, true); } catch { }
            }
        }

        private Beatmap CreateBeatmap(
            string generalExtra = "",
            string editorExtra = "",
            string timingPoints = "0,500,4,1,0,100,1,0",
            string hitObjects = "101,103,1000,1,0,0:0:0:0:",
            int mode = 0)
        {
            string osuContent =
                $"[General]\nMode: {mode}\n{generalExtra}\n\n" +
                (string.IsNullOrEmpty(editorExtra) ? "" : $"[Editor]\n{editorExtra}\n\n") +
                "[Metadata]\nTitle:Test\nArtist:Test\nCreator:Test\nVersion:Test\n\n" +
                "[Difficulty]\nSliderMultiplier:1.4\nSliderTickRate:1\n\n" +
                $"[TimingPoints]\n{timingPoints}\n\n" +
                $"[HitObjects]\n{hitObjects}\n";

            File.WriteAllText(Path.Combine(_tempDir, "test.osu"), osuContent);
            var set = new BeatmapSet(_tempDir);
            return set.Beatmaps.Single();
        }

        [Fact]
        public void BookmarksWithMinus330001_IsFlagged()
        {
            var beatmap = CreateBeatmap(editorExtra: "Bookmarks: 1200,5400,-330001,9000");
            var issues = new CheckPotentialAiMap().GetIssues(beatmap).ToList();

            var issue = Assert.Single(issues);
            Assert.Equal(Issue.Level.Warning, issue.level);
            Assert.Contains("-330001", issue.message);
        }

        [Fact]
        public void NormalBookmarks_AreNotFlagged()
        {
            var beatmap = CreateBeatmap(editorExtra: "Bookmarks: 1200,5400,9000");
            var issues = new CheckPotentialAiMap().GetIssues(beatmap).ToList();

            Assert.Empty(issues);
        }

        [Theory]
        [InlineData("2.20004", true)]
        [InlineData("2.30004", true)]
        [InlineData("1.90004", true)]
        [InlineData("2.10003996", true)]
        [InlineData("2.2000401", true)]
        [InlineData("2.2", false)]
        [InlineData("2.20000005", false)]
        [InlineData("1.5", false)]
        public void TimelineZoomArtifact_DetectsExactAndTenthSteppedValues(string zoomValue, bool shouldFlag)
        {
            var beatmap = CreateBeatmap(editorExtra: $"TimelineZoom: {zoomValue}");
            var issues = new CheckPotentialAiMap().GetIssues(beatmap).ToList();

            if (shouldFlag)
            {
                var issue = Assert.Single(issues);
                Assert.Contains("TimelineZoom", issue.message);
            }
            else
            {
                Assert.Empty(issues);
            }
        }

        [Fact]
        public void NegativeTimingPointSampleset_IsFlagged()
        {
            var beatmap = CreateBeatmap(timingPoints: "0,500,4,1,0,100,1,0\n2000,-100,4,-1,0,100,0,0");
            var issues = new CheckPotentialAiMap().GetIssues(beatmap).ToList();

            var issue = Assert.Single(issues);
            Assert.Contains("timing point", issue.message);
            Assert.Contains("00:02:000", issue.message);
        }

        [Fact]
        public void NegativeHitSample_InCircleAndSliderEdge_IsFlagged()
        {
            string objects =
                "101,103,1000,1,0,-1:0:0:0:\n" +
                "201,153,2000,2,0,L|301:153,1,100,0|0,2:-1|0:0,0:0:0:0:";
            var beatmap = CreateBeatmap(hitObjects: objects);
            var issues = new CheckPotentialAiMap().GetIssues(beatmap).ToList();

            var issue = Assert.Single(issues);
            Assert.Contains("hitSample", issue.message);
            Assert.Contains("2 hit object", issue.message);
        }

        [Fact]
        public void OverlayPositionAbove_IsFlagged()
        {
            var beatmap = CreateBeatmap(generalExtra: "OverlayPosition: Above");
            var issues = new CheckPotentialAiMap().GetIssues(beatmap).ToList();

            var issue = Assert.Single(issues);
            Assert.Contains("OverlayPosition: Above", issue.message);
        }

        [Fact]
        public void OverlayPositionNoChange_IsNotFlagged()
        {
            var beatmap = CreateBeatmap(generalExtra: "OverlayPosition: NoChange");
            var issues = new CheckPotentialAiMap().GetIssues(beatmap).ToList();

            Assert.Empty(issues);
        }

        [Fact]
        public void HighFrequencyEvenCoordinatesAndGaps_IsFlagged()
        {
            var lines = new List<string>();
            for (int i = 0; i < 30; i++)
            {
                int x = 64 + ((i * 14) % 360); // always even, non-border
                int y = 64 + ((i * 18) % 240); // always even, non-border
                lines.Add($"{x},{y},{1000 + i * 200},1,0,0:0:0:0:");
            }

            var beatmap = CreateBeatmap(hitObjects: string.Join("\n", lines));
            var issues = new CheckPotentialAiMap().GetIssues(beatmap).ToList();

            Assert.Contains(issues, i => i.message.Contains("non-border hit object/slider node coordinates are even"));
            Assert.Contains(issues, i => i.message.Contains("coordinate gaps are even"));
        }

        [Fact]
        public void EditorBorderCoordinates_AreExcludedFromEvenParityCheck()
        {
            var lines = new List<string>();
            for (int i = 0; i < 40; i++)
            {
                int x = (i % 2 == 0) ? 0 : 512;
                int y = (i % 2 == 0) ? 0 : 384;
                lines.Add($"{x},{y},{1000 + i * 200},1,0,0:0:0:0:");
            }

            var beatmap = CreateBeatmap(hitObjects: string.Join("\n", lines));
            var issues = new CheckPotentialAiMap().GetIssues(beatmap).ToList();

            Assert.Empty(issues);
        }

        [Fact]
        public void BalancedRandomLikeCoordinates_AreNotFlagged()
        {
            var rng = new Random(42);
            var lines = new List<string>();
            for (int i = 0; i < 60; i++)
            {
                int x = rng.Next(20, 492);
                int y = rng.Next(20, 364);
                lines.Add($"{x},{y},{1000 + i * 200},1,0,0:0:0:0:");
            }

            var beatmap = CreateBeatmap(hitObjects: string.Join("\n", lines));
            var issues = new CheckPotentialAiMap().GetIssues(beatmap).ToList();

            Assert.Empty(issues);
        }

        [Fact]
        public void TaikoMode_DoesNotFlagEvenCoordinates()
        {
            var lines = new List<string>();
            for (int i = 0; i < 40; i++)
            {
                lines.Add($"256,192,{1000 + i * 200},1,0,0:0:0:0:");
            }

            var beatmap = CreateBeatmap(hitObjects: string.Join("\n", lines), mode: 1);
            var issues = new CheckPotentialAiMap().GetIssues(beatmap).ToList();

            Assert.Empty(issues);
        }

        [Fact]
        public void RedundantAdditionSampleset_OnNoAdditionObjects_IsFlagged()
        {
            var lines = new List<string>();
            for (int i = 0; i < 20; i++)
            {
                int x = 101 + i * 3;
                int y = 103 + i * 5;
                // hitSound = 0 (no addition), hitSample = 3:3:0:0: (Drum / Drum)
                lines.Add($"{x},{y},{1000 + i * 200},1,0,3:3:0:0:");
            }

            var beatmap = CreateBeatmap(hitObjects: string.Join("\n", lines));
            var issues = new CheckPotentialAiMap().GetIssues(beatmap).ToList();

            var issue = Assert.Single(issues);
            Assert.Contains("addition set equal to sampleset", issue.message);
        }

        [Fact]
        public void DefaultZeroAdditionSampleset_IsNotFlagged()
        {
            var lines = new List<string>();
            for (int i = 0; i < 20; i++)
            {
                int x = 101 + i * 3;
                int y = 103 + i * 5;
                // hitSound = 0 (no addition), hitSample = 3:0:0:0: (Drum / Auto)
                lines.Add($"{x},{y},{1000 + i * 200},1,0,3:0:0:0:");
            }

            var beatmap = CreateBeatmap(hitObjects: string.Join("\n", lines));
            var issues = new CheckPotentialAiMap().GetIssues(beatmap).ToList();

            Assert.Empty(issues);
        }

        [Fact]
        public void HighFrequencySingleNodeBezierSliders_IsFlagged()
        {
            var lines = new List<string>();
            for (int i = 0; i < 15; i++)
            {
                int x1 = 101 + i * 7;
                int y1 = 103 + (i % 5) * 11;
                int x2 = x1 + 51;
                int y2 = y1 + 21;
                lines.Add($"{x1},{y1},{1000 + i * 300},2,0,B|{x2}:{y2},1,70");
            }

            var beatmap = CreateBeatmap(hitObjects: string.Join("\n", lines));
            var issues = new CheckPotentialAiMap().GetIssues(beatmap).ToList();

            var issue = Assert.Single(issues);
            Assert.Contains("single-node (linear) sliders use Bezier (B)", issue.message);
        }

        [Fact]
        public void OccasionalSingleNodeBezierSliders_IsNotFlagged()
        {
            var lines = new List<string>();
            for (int i = 0; i < 20; i++)
            {
                int x1 = 101 + i * 7;
                int y1 = 103 + (i % 5) * 11;
                int x2 = x1 + 51;
                int y2 = y1 + 21;
                string curveType = i < 2 ? "B" : "L";
                lines.Add($"{x1},{y1},{1000 + i * 300},2,0,{curveType}|{x2}:{y2},1,70");
            }

            var beatmap = CreateBeatmap(hitObjects: string.Join("\n", lines));
            var issues = new CheckPotentialAiMap().GetIssues(beatmap).ToList();

            Assert.Empty(issues);
        }
    }
}
