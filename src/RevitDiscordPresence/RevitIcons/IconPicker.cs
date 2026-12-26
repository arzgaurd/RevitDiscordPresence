using System;
using System.Collections.Generic;

namespace RevitDiscordPresence.RevitIcons
{
    /// <summary>The Discord asset names for one status.</summary>
    internal readonly record struct IconChoice(string Large, string LargeText, string? Small, string? SmallText);

    /// <summary>
    /// Chooses the pictures. With Revit's own icons on, the current tool (or view) is the large image and the
    /// Revit logo is the corner badge. Otherwise it's the hand-drawn logo with a small view icon, as before.
    /// </summary>
    internal static class IconPicker
    {
        /// <param name="exported">Keys that were exported, or null while Revit's own icons are off.</param>
        /// <param name="candidates">Catalog keys, best first; the first one that was exported is used.</param>
        /// <param name="caption">Tooltip for the tool or view icon.</param>
        /// <param name="legacySmall">Hand-drawn small icon for the old layout.</param>
        public static IconChoice Pick(
            ICollection<string>? exported,
            IEnumerable<string?> candidates,
            string? caption,
            string revit,
            string legacyLarge,
            string? legacySmall,
            string? legacySmallText)
        {
            if (exported == null || !exported.Contains(IconCatalog.Logo))
                return new IconChoice(legacyLarge, revit, legacySmall, legacySmall == null ? null : legacySmallText);

            foreach (string? key in candidates)
            {
                if (key == null || !exported.Contains(key)) continue;
                string? badge = exported.Contains(IconCatalog.LogoBadge) ? Asset(IconCatalog.LogoBadge) : null;
                return new IconChoice(Asset(key), string.IsNullOrWhiteSpace(caption) ? revit : caption, badge, badge == null ? null : revit);
            }

            return new IconChoice(Asset(IconCatalog.Logo), revit, null, null);
        }

        private static string Asset(string key) => IconCatalog.AssetPrefix + key;
    }
}
