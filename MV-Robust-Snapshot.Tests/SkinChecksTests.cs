using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MapsetVerifier.Framework.Objects;
using MapsetVerifier.Parser.Objects;
using MapsetVerifier.Plugin.SkinChecks.Checks;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Xunit;

namespace MV_Robust_Snapshot.Tests
{
    public class SkinChecksTests : IDisposable
    {
        private readonly string _tempDir;

        public SkinChecksTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "MV_Skin_Test_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        public void Dispose()
        {
            if (Directory.Exists(_tempDir))
            {
                try { Directory.Delete(_tempDir, true); } catch { }
            }
        }

        private BeatmapSet CreateMockBeatmapSet(Beatmap.Mode mode = Beatmap.Mode.Standard, bool withSpinner = false)
        {
            return BeatmapSetHelper.CreateMock(_tempDir, mode, withSpinner);
        }

        private void CreateTestPng(string fileName, int width, int height, Rgba32 color)
        {
            string path = Path.Combine(_tempDir, fileName);
            using var image = new Image<Rgba32>(width, height);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    image[x, y] = color;
                }
            }
            image.SaveAsPng(path);
        }

        [Fact]
        public void TestComboburstTooTall()
        {
            CreateTestPng("comboburst.png", 256, 800, new Rgba32(255, 255, 255, 255));
            var set = CreateMockBeatmapSet();

            var check = new CheckSkinDimensions();
            var issues = check.GetIssues(set).ToList();

            Assert.Contains(issues, i => i.message.Contains("800 px > 768 px"));
        }

        [Fact]
        public void TestComboburstValidHeight()
        {
            CreateTestPng("comboburst.png", 256, 768, new Rgba32(255, 255, 255, 255));
            var set = CreateMockBeatmapSet();

            var check = new CheckSkinDimensions();
            var issues = check.GetIssues(set).ToList();

            Assert.Empty(issues);
        }

        [Fact]
        public void TestCatchFruitGreyscaleRequirement()
        {
            CreateTestPng("fruit-apple.png", 128, 128, new Rgba32(255, 0, 0, 255));
            CreateTestPng("fruit-pear.png", 128, 128, new Rgba32(0, 200, 0, 255));
            var set = CreateMockBeatmapSet(Beatmap.Mode.Catch);

            var check = new CheckCatchSkinRules();
            var issues = check.GetIssues(set).ToList();

            Assert.Contains(issues, i => i.message.Contains("fruit-apple.png") && i.message.Contains("non-greyscale"));
            Assert.Contains(issues, i => i.message.Contains("fruit-pear.png") && i.message.Contains("non-greyscale"));

            CreateTestPng("fruit-apple.png", 128, 128, new Rgba32(160, 160, 160, 255));
            CreateTestPng("fruit-pear.png", 128, 128, new Rgba32(160, 160, 160, 255));
            var issuesAfter = check.GetIssues(set).ToList();
            Assert.DoesNotContain(issuesAfter, i => i.message.Contains("non-greyscale"));
        }

        [Fact]
        public void TestInvisibleGameplayElement()
        {
            CreateTestPng("hitcircle.png", 128, 128, new Rgba32(0, 0, 0, 0));
            var set = CreateMockBeatmapSet();

            var check = new CheckSkinVisibility();
            var issues = check.GetIssues(set).ToList();

            Assert.Contains(issues, i => i.message.Contains("transparent/invisible"));

            CreateTestPng("cursormiddle.png", 32, 32, new Rgba32(0, 0, 0, 0));
            var issuesWithMiddle = check.GetIssues(set).ToList();
            Assert.DoesNotContain(issuesWithMiddle, i => i.message.Contains("cursormiddle.png"));
        }

        [Fact]
        public void TestZeroByteFile()
        {
            string zeroFile = Path.Combine(_tempDir, "cursor.png");
            File.WriteAllBytes(zeroFile, Array.Empty<byte>());
            var set = CreateMockBeatmapSet();

            var check = new CheckSkinFormat();
            var issues = check.GetIssues(set).ToList();

            Assert.Contains(issues, i => i.message.Contains("0 bytes"));
        }
    }
}
