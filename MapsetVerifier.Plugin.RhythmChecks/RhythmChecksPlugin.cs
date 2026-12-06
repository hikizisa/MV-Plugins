using System;
using System.Collections.Generic;
using MapsetVerifier.Framework.Objects;
using MapsetVerifier.Framework.Objects.Attributes;
using MapsetVerifier.Framework.Objects.Metadata;
using MapsetVerifier.Parser.Objects;
using Serilog;

namespace MapsetVerifier.Plugin.RhythmChecks
{
    [Check]
    public class RhythmChecksPlugin : GeneralCheck
    {
        static RhythmChecksPlugin()
        {
            Log.Information("[RhythmChecksPlugin] MapsetVerifier Rhythm Checks Plugin loaded successfully.");
        }

        public override CheckMetadata GetMetadata() =>
            new CheckMetadata
            {
                Category = "Timing",
                Message = "Rhythm Checks Plugin Marker",
                Author = "Self"
            };

        public override Dictionary<string, IssueTemplate> GetTemplates() => new();

        public override IEnumerable<Issue> GetIssues(BeatmapSet beatmapSet) => Array.Empty<Issue>();
    }
}
