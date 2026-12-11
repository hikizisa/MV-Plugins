using System;
using System.Collections.Generic;
using System.Linq;
using MapsetVerifier.Parser.Objects;

namespace MapsetVerifier.Plugin.SkinChecks.Model
{
    public static class SkinRegistry
    {
        public static readonly List<SkinSetDefinition> AllSets = new();

        static SkinRegistry()
        {
            RegisterOsuSets();
            RegisterTaikoSets();
            RegisterCatchSets();
            RegisterManiaSets();
        }

        private static void RegisterOsuSets()
        {
            // Cursor set
            AllSets.Add(new SkinSetDefinition(
                "Cursor Set",
                SkinMode.Standard,
                new List<SkinElementRequirement>
                {
                    new("cursor.png", isRequired: true, note: "Should always be included with cursortrail.png"),
                    new("cursortrail.png", isRequired: true, note: "Should always be included with cursor.png"),
                    new("cursormiddle.png", isRequired: false),
                    new("cursor-smoke.png", isRequired: false)
                }
            ));

            // Hitcircle set
            var hitcircleElements = new List<SkinElementRequirement>
            {
                new("hitcircle.png", isRequired: true),
                new("hitcircleoverlay{-n}.png", isRequired: true, isAnimatable: true),
                new("approachcircle.png", isRequired: true)
            };
            for (int i = 0; i <= 9; i++)
            {
                hitcircleElements.Add(new SkinElementRequirement($"default-{i}.png", isRequired: false, group: "ComboNumbers"));
            }
            AllSets.Add(new SkinSetDefinition("Hitcircle Set", SkinMode.Standard, hitcircleElements));

            // Slidertrack set
            AllSets.Add(new SkinSetDefinition(
                "Slidertrack Set",
                SkinMode.Standard,
                new List<SkinElementRequirement>
                {
                    new("sliderb.png", isRequired: true, isAnimatable: true),
                    new("sliderfollowcircle{-n}.png", isRequired: true, isAnimatable: true),
                    new("reversearrow.png", isRequired: true),
                    new("sliderpoint10.png", isRequired: false),
                    new("sliderpoint30.png", isRequired: false),
                    new("sliderstartcircle.png", isRequired: false, group: "SliderStart"),
                    new("sliderstartcircleoverlay{-n}.png", isRequired: false, isAnimatable: true, group: "SliderStart"),
                    new("sliderendcircle.png", isRequired: false, group: "SliderEnd"),
                    new("sliderendcircleoverlay{-n}.png", isRequired: false, isAnimatable: true, group: "SliderEnd")
                }
            ));

            // Hitburst set (Standard)
            AllSets.Add(new SkinSetDefinition(
                "Hitburst Set (osu!)",
                SkinMode.Standard,
                new List<SkinElementRequirement>
                {
                    new("hit0{-n}.png", isRequired: true, isAnimatable: true),
                    new("hit50{-n}.png", isRequired: true, isAnimatable: true),
                    new("hit100{-n}.png", isRequired: true, isAnimatable: true),
                    new("hit100k{-n}.png", isRequired: true, isAnimatable: true),
                    new("hit300{-n}.png", isRequired: true, isAnimatable: true),
                    new("hit300g{-n}.png", isRequired: true, isAnimatable: true),
                    new("hit300k{-n}.png", isRequired: true, isAnimatable: true)
                }
            ));

            // Hit lighting set
            AllSets.Add(new SkinSetDefinition(
                "Hit Lighting Set",
                SkinMode.Standard,
                new List<SkinElementRequirement>
                {
                    new("lighting{-n}.png", isRequired: true, isAnimatable: true)
                }
            ));

            // Spinner (New Style)
            AllSets.Add(new SkinSetDefinition(
                "Spinner Set (New Style)",
                SkinMode.Standard,
                new List<SkinElementRequirement>
                {
                    new("spinner-top.png", isRequired: true),
                    new("spinner-bottom.png", isRequired: true),
                    new("spinner-middle.png", isRequired: true),
                    new("spinner-middle2.png", isRequired: true),
                    new("spinner-glow.png", isRequired: true),
                    new("spinner-clear.png", isRequired: true),
                    new("spinner-spin.png", isRequired: false),
                    new("spinner-rpm.png", isRequired: false)
                }
            ));

            // Spinner (Old Style)
            AllSets.Add(new SkinSetDefinition(
                "Spinner Set (Old Style)",
                SkinMode.Standard,
                new List<SkinElementRequirement>
                {
                    new("spinner-background.png", isRequired: true),
                    new("spinner-circle.png", isRequired: true),
                    new("spinner-approachcircle.png", isRequired: true),
                    new("spinner-clear.png", isRequired: true),
                    new("spinner-spin.png", isRequired: false),
                    new("spinner-rpm.png", isRequired: false)
                }
            ));
        }

        private static void RegisterTaikoSets()
        {
            AllSets.Add(new SkinSetDefinition(
                "Hit Object Set (Taiko)",
                SkinMode.Taiko,
                new List<SkinElementRequirement>
                {
                    new("taikohitcircle.png", isRequired: true),
                    new("taikohitcircleoverlay{-n}.png", isRequired: true, isAnimatable: true),
                    new("taikobigcircle.png", isRequired: true),
                    new("taikobigcircleoverlay{-n}.png", isRequired: true, isAnimatable: true),
                    new("sliderscorepoint.png", isRequired: true),
                    new("taiko-roll-middle.png", isRequired: true),
                    new("taiko-roll-end.png", isRequired: true),
                    new("spinner-warning.png", isRequired: true)
                }
            ));

            AllSets.Add(new SkinSetDefinition(
                "Hitburst Set (Taiko)",
                SkinMode.Taiko,
                new List<SkinElementRequirement>
                {
                    new("taiko-hit0{-n}.png", isRequired: true, isAnimatable: true),
                    new("taiko-hit100{-n}.png", isRequired: true, isAnimatable: true),
                    new("taiko-hit100k{-n}.png", isRequired: true, isAnimatable: true),
                    new("taiko-hit300{-n}.png", isRequired: true, isAnimatable: true),
                    new("taiko-hit300k{-n}.png", isRequired: true, isAnimatable: true)
                }
            ));

            AllSets.Add(new SkinSetDefinition(
                "Pippidon Set (Taiko)",
                SkinMode.Taiko,
                new List<SkinElementRequirement>
                {
                    new("pippidonclear{-n}.png", isRequired: true, isAnimatable: true),
                    new("pippidonfail{-n}.png", isRequired: true, isAnimatable: true),
                    new("pippidonidle{-n}.png", isRequired: true, isAnimatable: true),
                    new("pippidonkiai{-n}.png", isRequired: true, isAnimatable: true)
                }
            ));
        }

        private static void RegisterCatchSets()
        {
            AllSets.Add(new SkinSetDefinition(
                "Fruits Set (Catch)",
                SkinMode.Catch,
                new List<SkinElementRequirement>
                {
                    new("fruit-apple.png", isRequired: true),
                    new("fruit-apple-overlay.png", isRequired: true),
                    new("fruit-grapes.png", isRequired: true),
                    new("fruit-grapes-overlay.png", isRequired: true),
                    new("fruit-orange.png", isRequired: true),
                    new("fruit-orange-overlay.png", isRequired: true),
                    new("fruit-pear.png", isRequired: true),
                    new("fruit-pear-overlay.png", isRequired: true),
                    new("fruit-bananas.png", isRequired: true),
                    new("fruit-bananas-overlay.png", isRequired: true),
                    new("fruit-drop.png", isRequired: true),
                    new("fruit-drop-overlay.png", isRequired: true),
                    new("fruit-drop-empty.png", isRequired: false)
                }
            ));

            AllSets.Add(new SkinSetDefinition(
                "Catcher Set (Catch)",
                SkinMode.Catch,
                new List<SkinElementRequirement>
                {
                    new("fruit-catcher-idle{-n}.png", isRequired: true, isAnimatable: true),
                    new("fruit-catcher-fail{-n}.png", isRequired: true, isAnimatable: true),
                    new("fruit-catcher-kiai{-n}.png", isRequired: true, isAnimatable: true)
                }
            ));
        }

        private static void RegisterManiaSets()
        {
            AllSets.Add(new SkinSetDefinition(
                "Hitburst Set (Mania)",
                SkinMode.Mania,
                new List<SkinElementRequirement>
                {
                    new("mania-hit0{-n}.png", isRequired: true, isAnimatable: true),
                    new("mania-hit50{-n}.png", isRequired: true, isAnimatable: true),
                    new("mania-hit100{-n}.png", isRequired: true, isAnimatable: true),
                    new("mania-hit200{-n}.png", isRequired: true, isAnimatable: true),
                    new("mania-hit300{-n}.png", isRequired: true, isAnimatable: true),
                    new("mania-hit300g{-n}.png", isRequired: true, isAnimatable: true)
                }
            ));

            AllSets.Add(new SkinSetDefinition(
                "Stage Set (Mania)",
                SkinMode.Mania,
                new List<SkinElementRequirement>
                {
                    new("stage-bottom.png", isRequired: false),
                    new("stage-hint.png", isRequired: false),
                    new("stage-light.png", isRequired: false),
                    new("stage-left.png", isRequired: false),
                    new("stage-right.png", isRequired: false)
                }
            ));
        }
    }
}
