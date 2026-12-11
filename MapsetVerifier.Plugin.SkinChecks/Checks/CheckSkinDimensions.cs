using System;
using System.Collections.Generic;
using System.IO;
using MapsetVerifier.Framework.Objects;
using MapsetVerifier.Framework.Objects.Attributes;
using MapsetVerifier.Framework.Objects.Metadata;
using MapsetVerifier.Parser.Objects;
using MapsetVerifier.Plugin.SkinChecks.Model;
using SixLabors.ImageSharp;

namespace MapsetVerifier.Plugin.SkinChecks.Checks
{
    [Check]
    public class CheckSkinDimensions : GeneralCheck
    {
        public override CheckMetadata GetMetadata() =>
            new CheckMetadata
            {
                Category = "Skinning",
                Message = "Comboburst dimensions",
                Author = "MapsetVerifier"
            };

        public override Dictionary<string, IssueTemplate> GetTemplates() =>
            new Dictionary<string, IssueTemplate>
            {
                {
                    "ComboburstTooTall",
                    new IssueTemplate(
                        Issue.Level.Problem,
                        "\"{0}\" exceeds maximum allowed height ({1} px > {2} px).",
                        "File Name", "Actual Height", "Max Height")
                }
            };

        public override IEnumerable<Issue> GetIssues(BeatmapSet beatmapSet)
        {
            var assets = SkinScanner.GetSkinAssets(beatmapSet);
            var issues = new List<Issue>();

            foreach (var asset in assets)
            {
                if (!asset.RawBaseName.StartsWith("comboburst"))
                    continue;

                ImageInfo? info = null;
                try
                {
                    info = Image.Identify(asset.FullPath);
                }
                catch
                {
                    // Handled by CheckSkinFormat
                }

                if (info == null)
                    continue;

                int scale = asset.IsRetina ? 2 : 1;
                int maxH = 768 * scale;
                if (info.Height > maxH)
                {
                    issues.Add(new Issue(GetTemplate("ComboburstTooTall"), null,
                        asset.RelativePath, info.Height, maxH));
                }
            }

            return issues;
        }
    }
}
