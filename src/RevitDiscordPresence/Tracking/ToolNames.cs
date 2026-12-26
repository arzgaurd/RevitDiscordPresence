using System;
using System.Collections.Generic;
using System.Globalization;
using RevitDiscordPresence.RevitIcons;

namespace RevitDiscordPresence.Tracking
{
    /// <summary>What the user is doing right now: words for the status line and an <see cref="IconCatalog"/> key.</summary>
    internal sealed record ToolInfo(string Text, bool IsTool, string? Icon = null);

    /// <summary>
    /// Friendly names for Revit tools. Contextual ribbon tabs ("Modify | Place Wall") are turned into
    /// text by rule; commands without their own tab are hooked by name. Revit 2027's real titles land in
    /// discovery.txt, so add any odd ones to <see cref="Special"/>.
    /// </summary>
    internal static class ToolNames
    {
        /// <summary>
        /// PostableCommand names to hook (BeforeExecuted only), their label, a word that appears in the
        /// transaction name they commit (used to keep the label alive while the tool is in use), and their icon.
        /// Names that don't exist in this Revit version are skipped.
        /// </summary>
        public static readonly (string Command, string Label, string Transaction, string Icon)[] CommandHooks =
        {
            ("Align", "Aligning", "Align", "align"),
            ("Move", "Moving elements", "Move", "move"),
            ("Copy", "Copying elements", "Copy", "copy"),
            ("Rotate", "Rotating elements", "Rotate", "rotate"),
            ("MirrorPickAxis", "Mirroring elements", "Mirror", "mirror_pick"),
            ("MirrorDrawAxis", "Mirroring elements", "Mirror", "mirror_draw"),
            ("Offset", "Offsetting", "Offset", "offset"),
            ("TrimOrExtendToCorner", "Trimming / extending", "Trim", "trim_corner"),
            ("TrimOrExtendSingleElement", "Trimming / extending", "Extend", "trim_single"),
            ("TrimOrExtendMultipleElements", "Trimming / extending", "Extend", "trim_multiple"),
            ("SplitElement", "Splitting elements", "Split", "split"),
            ("SplitWithGap", "Splitting elements", "Split", "split_gap"),
            ("Array", "Arraying elements", "Array", "array"),
            ("Scale", "Scaling elements", "Scale", "scale"),
            ("MeasureBetweenTwoReferences", "Measuring", "Measure", "measure"),
            ("MeasureAlongAnElement", "Measuring", "Measure", "measure"),
            ("AlignedDimension", "Dimensioning", "Dimension", "dimension"),
            ("LinearDimension", "Dimensioning", "Dimension", "dimension"),
            ("AngularDimension", "Dimensioning", "Dimension", "dimension"),
            ("TagByCategory", "Tagging", "Tag", "tag"),
            ("Text", "Adding text", "Text", "text"),
            ("DetailLine", "Drawing detail lines", "Detail", "detail_line"),
            ("Section", "Cutting a section", "Section", "section"),
            ("Callout", "Adding a callout", "Callout", "callout"),
            ("MatchTypeProperties", "Matching types", "Match", "match_type"),
        };

        /// <summary>Exact contextual-tab titles (the part after "Modify |") with hand-written text.</summary>
        private static readonly Dictionary<string, ToolInfo> Special = new Dictionary<string, ToolInfo>(StringComparer.OrdinalIgnoreCase)
        {
            ["Multi-Select"] = new ToolInfo("Editing a selection", false),
            ["Place Detail Lines"] = new ToolInfo("Drawing detail lines", true),
            ["Place Lines"] = new ToolInfo("Drawing model lines", true),
            ["Place Dimensions"] = new ToolInfo("Dimensioning", true),
            ["Place Text"] = new ToolInfo("Adding text", true),
            ["Place Tag"] = new ToolInfo("Tagging", true),
            ["Create Stair"] = new ToolInfo("Creating stairs", true),
            ["Create Stairs"] = new ToolInfo("Creating stairs", true),
            ["Edit Group"] = new ToolInfo("Editing a group", true),
            ["Section"] = new ToolInfo("Cutting a section", true),
            ["Views"] = new ToolInfo("Editing a view", false),
            ["Viewports"] = new ToolInfo("Arranging viewports", false),
            ["Text Notes"] = new ToolInfo("Editing text", false),
        };

        private static readonly string[] SketchWords = { "Boundary", "Footprint", "Profile", "Sketch", "Path", "Opening" };

        /// <summary>"Modify | Place Wall" → "Placing walls"; "Modify | Walls" → "Editing walls".</summary>
        public static ToolInfo FromRibbon(string title)
        {
            string t = title;
            int bar = t.IndexOf('|');
            if (bar >= 0) t = t.Substring(bar + 1);
            t = t.Trim();
            ToolInfo info = Describe(t);
            return info with { Icon = info.Icon ?? IconCatalog.Match(t) ?? IconCatalog.Modify };
        }

        private static ToolInfo Describe(string t)
        {
            if (t.Length == 0) return new ToolInfo("Modifying", false);

            if (Special.TryGetValue(t, out var special)) return special;

            if (StartsWith(t, "Place ", out string place))
                return new ToolInfo("Placing " + Plural(Lower(place)), true);

            if (StartsWith(t, "Create ", out string create))
            {
                foreach (string w in SketchWords)
                    if (create.EndsWith(w, StringComparison.OrdinalIgnoreCase))
                        return new ToolInfo("Sketching " + Article(Lower(create)), true);
                return new ToolInfo("Creating " + Plural(Lower(create)), true);
            }

            if (StartsWith(t, "Edit ", out string edit))
                return new ToolInfo("Editing " + Article(Lower(edit)), true);

            // A plain category name means elements of that category are selected.
            return new ToolInfo("Editing " + Lower(t), false);
        }

        private static bool StartsWith(string s, string prefix, out string rest)
        {
            if (s.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && s.Length > prefix.Length)
            {
                rest = s.Substring(prefix.Length).Trim();
                return true;
            }

            rest = "";
            return false;
        }

        private static string Lower(string s) => s.ToLower(CultureInfo.InvariantCulture);

        private static string Article(string s) =>
            s.Length > 0 && "aeiou".IndexOf(s[0]) >= 0 ? "an " + s : "a " + s;

        /// <summary>Pluralises the last word: wall → walls, family → families, sketch → sketches.</summary>
        private static string Plural(string s)
        {
            if (s.Length == 0 || s.EndsWith("s")) return s;
            if (s.EndsWith("y") && s.Length > 1 && "aeiou".IndexOf(s[s.Length - 2]) < 0) return s.Substring(0, s.Length - 1) + "ies";
            if (s.EndsWith("ch") || s.EndsWith("sh") || s.EndsWith("x")) return s + "es";
            return s + "s";
        }
    }
}
