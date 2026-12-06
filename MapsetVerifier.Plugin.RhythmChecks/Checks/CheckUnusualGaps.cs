using System;
using System.Collections.Generic;
using System.Linq;
using MapsetVerifier.Framework.Objects;
using MapsetVerifier.Framework.Objects.Attributes;
using MapsetVerifier.Framework.Objects.Metadata;
using MapsetVerifier.Parser.Objects;
using MapsetVerifier.Parser.Objects.HitObjects;
using MapsetVerifier.Parser.Objects.HitObjects.Catch;
using MapsetVerifier.Parser.Objects.TimingLines;
using MapsetVerifier.Parser.Statics;

namespace MapsetVerifier.Plugin.RhythmChecks.Checks
{
    [Check]
    public class CheckUnusualGaps : BeatmapCheck
    {
        private const double SnapToleranceMs = 2.0;

        public readonly record struct GapFraction(int Num, int Den)
        {
            public override string ToString() => $"{Num}/{Den}";
        }

        public readonly record struct GapKey(GapFraction Fraction, bool IsPassive)
        {
            public string RhythmLabel => IsPassive ? "passive" : "active";
        }

        internal sealed record RareGapStamps(
            IReadOnlyCollection<(GapKey Key, string Timestamp)> CountWarning,
            IReadOnlyCollection<(GapKey Key, string Timestamp)> CountMinor,
            IReadOnlyCollection<(GapKey Key, string Timestamp)> PercentWarning,
            IReadOnlyCollection<(GapKey Key, string Timestamp)> PercentMinor
        );

        public override CheckMetadata GetMetadata() =>
            new BeatmapCheckMetadata
            {
                Category = "Timing",
                Message = "Unusual or rare beat gaps between hit objects.",
                Author = "Self",
                Documentation = new Dictionary<string, string>
                {
                    {
                        "Purpose",
                        @"
                        Detecting awkward or rare sub-beat gaps between consecutive hit objects (such as 3/8, 5/8, or 3/4),
                        even when the individual snap divisors (such as 1/8 or 1/4) are common in the difficulty."
                    },
                    {
                        "Reasoning",
                        @"
                        Standard snap checks only count how often each snap divisor is used. If 1/4 and 1/8 are both common,
                        an accidental 3/8 or 5/8 gap between objects will not be flagged as a rare snap, even though it
                        creates an unusual rhythm that should be verified against the song.

                        Active gaps (onset-to-onset between consecutive objects, including slider heads) and passive gaps
                        (tail-to-onset after sliders or hold notes) are tracked separately so e.g. a 1/4 slider followed by
                        a 1/2 gap is still caught as a 3/4 active gap."
                    }
                }
            };

        public override Dictionary<string, IssueTemplate> GetTemplates() =>
            new()
            {
                {
                    "Gap Count",
                    new IssueTemplate(
                        Issue.Level.Warning,
                        "{0} {1}/{2} {3} beat gap is used 3 times or less, ensure this makes sense.",
                        "timestamp(s) -",
                        "numerator",
                        "denominator",
                        "rhythm"
                    )
                        .WithCause(
                            "A non-unit sub-beat gap between consecutive hit objects is used 3 times or less in the same difficulty (tracked separately for active onset-to-onset and passive tail-to-onset rhythms)."
                        )
                },
                {
                    "Gap Percent",
                    new IssueTemplate(
                        Issue.Level.Warning,
                        "{0} {1}/{2} {3} beat gap makes out 0.5% or less of {3} sub-beat gaps, ensure this makes sense.",
                        "timestamp(s) -",
                        "numerator",
                        "denominator",
                        "rhythm"
                    )
                        .WithCause(
                            "A non-unit sub-beat gap between consecutive hit objects makes out less than 0.5% of active or passive sub-beat gaps in the same difficulty."
                        )
                },
                {
                    "Minor Gap Count",
                    new IssueTemplate(
                        Issue.Level.Minor,
                        "{0} {1}/{2} {3} beat gap is used 7 times or less, ensure this makes sense.",
                        "timestamp(s) -",
                        "numerator",
                        "denominator",
                        "rhythm"
                    )
                        .WithCause("Same as the other check, except with 7 as threshold instead.")
                },
                {
                    "Minor Gap Percent",
                    new IssueTemplate(
                        Issue.Level.Minor,
                        "{0} {1}/{2} {3} beat gap makes out 5% or less of {3} sub-beat gaps, ensure this makes sense.",
                        "timestamp(s) -",
                        "numerator",
                        "denominator",
                        "rhythm"
                    )
                        .WithCause("Same as the other check, except with 5% as threshold instead.")
                }
            };

        public override IEnumerable<Issue> GetIssues(Beatmap beatmap)
        {
            if (!beatmap.TimingLines.OfType<UninheritedLine>().Any())
                yield break;

            var rareGaps = AnalyzeRareGaps(beatmap);

            foreach (var issue in CreateGapIssues(beatmap, rareGaps.CountWarning, "Gap Count"))
                yield return issue;

            foreach (var issue in CreateGapIssues(beatmap, rareGaps.PercentWarning, "Gap Percent"))
                yield return issue;

            foreach (var issue in CreateGapIssues(beatmap, rareGaps.CountMinor, "Minor Gap Count"))
                yield return issue;

            foreach (var issue in CreateGapIssues(beatmap, rareGaps.PercentMinor, "Minor Gap Percent"))
                yield return issue;
        }

        internal static RareGapStamps AnalyzeRareGaps(Beatmap beatmap)
        {
            const int countWarning = 3;
            const int countMinor = 7;
            const double percentWarning = 0.005;
            const double percentMinor = 0.05;

            var entries = new List<(GapKey Key, string Timestamp)>();
            var gapCounts = new Dictionary<GapKey, int>();

            var objects = beatmap.HitObjects;
            for (int i = 0; i < objects.Count - 1; i++)
            {
                var prev = objects[i];
                var next = objects[i + 1];

                if (prev is Spinner || next is Spinner || prev is Bananas || next is Bananas)
                    continue;

                // Active (onset-to-onset) gap for all consecutive objects, including slider/hold heads.
                RecordGap(beatmap, prev.time, next.time, isPassive: false, gapCounts, entries);

                // Passive (tail-to-onset) gap for sliders and hold notes.
                if (prev is Slider || prev is JuiceStream || prev is HoldNote)
                    RecordGap(beatmap, prev.GetEndTime(), next.time, isPassive: true, gapCounts, entries);
            }

            if (gapCounts.Count == 0)
            {
                return new RareGapStamps(
                    Array.Empty<(GapKey, string)>(),
                    Array.Empty<(GapKey, string)>(),
                    Array.Empty<(GapKey, string)>(),
                    Array.Empty<(GapKey, string)>()
                );
            }

            int totalActive = gapCounts.Where(kv => !kv.Key.IsPassive).Sum(kv => kv.Value);
            int totalPassive = gapCounts.Where(kv => kv.Key.IsPassive).Sum(kv => kv.Value);

            var countWarningGaps = new HashSet<GapKey>();
            var countMinorGaps = new HashSet<GapKey>();
            var percentWarningGaps = new HashSet<GapKey>();
            var percentMinorGaps = new HashSet<GapKey>();

            foreach (var (key, count) in gapCounts)
            {
                if (key.Fraction.Num <= 1)
                    continue;

                int totalForRhythm = key.IsPassive ? totalPassive : totalActive;
                double percentage = totalForRhythm > 0 ? count / (double)totalForRhythm : 0;

                if (count <= countWarning)
                    countWarningGaps.Add(key);
                else if (count <= countMinor)
                    countMinorGaps.Add(key);

                if (percentage < percentWarning)
                    percentWarningGaps.Add(key);
                else if (percentage < percentMinor)
                    percentMinorGaps.Add(key);
            }

            var countWarningStamps = new List<(GapKey, string)>();
            var countMinorStamps = new List<(GapKey, string)>();
            var percentWarningStamps = new List<(GapKey, string)>();
            var percentMinorStamps = new List<(GapKey, string)>();

            foreach (var entry in entries)
            {
                if (countWarningGaps.Contains(entry.Key))
                    countWarningStamps.Add(entry);
                else if (percentWarningGaps.Contains(entry.Key))
                    percentWarningStamps.Add(entry);
                else if (countMinorGaps.Contains(entry.Key))
                    countMinorStamps.Add(entry);
                else if (percentMinorGaps.Contains(entry.Key))
                    percentMinorStamps.Add(entry);
            }

            return new RareGapStamps(
                countWarningStamps.Distinct().ToList(),
                countMinorStamps.Distinct().ToList(),
                percentWarningStamps.Distinct().ToList(),
                percentMinorStamps.Distinct().ToList()
            );
        }

        private static void RecordGap(
            Beatmap beatmap,
            double startTime,
            double endTime,
            bool isPassive,
            Dictionary<GapKey, int> gapCounts,
            List<(GapKey Key, string Timestamp)> entries
        )
        {
            double gapMs = endTime - startTime;
            if (gapMs <= 1.0)
                return;

            var line1 = beatmap.GetTimingLine<UninheritedLine>(startTime);
            var line2 = beatmap.GetTimingLine<UninheritedLine>(endTime);
            if (line1 == null || line2 == null || line1 != line2 || line1.msPerBeat <= 0)
                return;

            if (gapMs >= line1.msPerBeat - SnapToleranceMs)
                return;

            if (beatmap.GetUnsnapIssue(startTime) != null || beatmap.GetUnsnapIssue(endTime) != null)
                return;

            if (beatmap.GetLowestDivisor(startTime) == 0 || beatmap.GetLowestDivisor(endTime) == 0)
                return;

            var quantized = QuantizeSubBeatGap(gapMs, line1.msPerBeat);
            if (quantized == null)
                return;

            var key = new GapKey(quantized.Value, isPassive);
            gapCounts[key] = gapCounts.GetValueOrDefault(key) + 1;

            // Unit fractions (1/N) are already covered by CheckWrongSnapping.
            if (quantized.Value.Num > 1)
                entries.Add((key, Timestamp.Get(endTime)));
        }

        internal static GapFraction? QuantizeSubBeatGap(double gapMs, double msPerBeat)
        {
            if (gapMs <= 1.0 || msPerBeat <= 0 || gapMs >= msPerBeat - SnapToleranceMs)
                return null;

            double gapBeats = gapMs / msPerBeat;

            foreach (int den in Beatmap.SnapDivisors)
            {
                if (den <= 1)
                    continue;

                int num = (int)Math.Round(gapBeats * den);
                if (num <= 0 || num >= den)
                    continue;

                double expectedMs = (num / (double)den) * msPerBeat;
                if (Math.Abs(gapMs - expectedMs) <= SnapToleranceMs)
                {
                    int g = Gcd(num, den);
                    return new GapFraction(num / g, den / g);
                }
            }

            return null;
        }

        private static int Gcd(int a, int b)
        {
            while (b != 0)
            {
                int t = a % b;
                a = b;
                b = t;
            }
            return a;
        }

        private IEnumerable<Issue> CreateGapIssues(
            Beatmap beatmap,
            IReadOnlyCollection<(GapKey Key, string Timestamp)> entries,
            string templateKey
        )
        {
            if (entries.Count == 0)
                yield break;

            foreach (var key in entries.Select(e => e.Key).Distinct())
            {
                var stamps = entries
                    .Where(e => e.Key == key)
                    .Select(e => e.Timestamp);

                yield return new Issue(
                    GetTemplate(templateKey),
                    beatmap,
                    string.Join(" ", stamps),
                    key.Fraction.Num,
                    key.Fraction.Den,
                    key.RhythmLabel
                );
            }
        }
    }
}
