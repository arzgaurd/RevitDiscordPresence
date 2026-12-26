using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Resources;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Autodesk.Revit.UI;
using AW = Autodesk.Windows;

namespace RevitDiscordPresence.RevitIcons
{
    /// <summary>
    /// Copies Revit's own icons out of the running Revit into 1024 x 1024 PNGs for Discord's art assets.
    /// Tools are found by their command ID on the ribbon, so each picture is the one Revit shows for that tool.
    /// The pictures belong to Autodesk: they're written to the user's AppData folder and never to the repo.
    /// Call on Revit's UI thread.
    /// </summary>
    internal static class IconExporter
    {
        private const int Size = 1024;

        public static string Folder => Path.Combine(Log.Dir, "revit-icons");
        public static string ReportPath => Path.Combine(Log.Dir, "revit-icons-report.txt");

        internal sealed record Result(List<string> Exported, List<string> Missing);

        private sealed record RibbonIcon(string Where, string Id, string Text, ImageSource? Image);

        private sealed record Art(ImageSource Image, bool ForDarkTheme, string Source);

        public static Result Export()
        {
            Directory.CreateDirectory(Folder);
            foreach (string old in Directory.GetFiles(Folder, IconCatalog.AssetPrefix + "*.png")) File.Delete(old);

            var exported = new List<string>();
            var missing = new List<string>();
            var report = new StringBuilder();
            report.AppendLine("Icons exported " + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
            report.AppendLine();

            if (ProgramIcon() is BitmapSource logo)
            {
                Save(IconCatalog.Logo, logo, Brushes.White, 0.86);
                Save(IconCatalog.LogoBadge, logo, Brushes.White, 0.68); // fits inside Discord's round badge
                exported.Add(IconCatalog.Logo);
                exported.Add(IconCatalog.LogoBadge);
                report.AppendLine("OK       logo <- " + Environment.ProcessPath + " (" + logo.PixelWidth + " px)");
            }
            else
            {
                missing.Add(IconCatalog.Logo);
                report.AppendLine("MISSING  logo");
            }

            var ribbon = ReadRibbon();
            foreach (var entry in IconCatalog.Entries)
            {
                try
                {
                    var (found, how) = Find(entry, ribbon);
                    if (found?.Image == null)
                    {
                        missing.Add(entry.Key);
                        report.AppendLine("MISSING  " + entry.Key + " (" + how + ")");
                        continue;
                    }

                    Art art = BestArt(found.Image);
                    Save(entry.Key, art.Image, art.ForDarkTheme ? DarkTile : Brushes.White, 0.7);
                    exported.Add(entry.Key);
                    report.AppendLine("OK       " + entry.Key + " <- " + how + " | " + found.Where + " | " + found.Id
                        + " | " + found.Text + " | " + PixelWidth(art.Image) + " px | " + art.Source);
                }
                catch (Exception ex)
                {
                    missing.Add(entry.Key);
                    report.AppendLine("FAILED   " + entry.Key + ": " + ex.Message);
                }
            }

            WriteReport(report, ribbon);
            Log.Info("Exported " + exported.Count + " Revit icons to " + Folder + "; missing: "
                + (missing.Count == 0 ? "none" : string.Join(", ", missing)));
            return new Result(exported, missing);
        }

        // ------------------------------------------------------------ finding the ribbon button

        private static (RibbonIcon? Icon, string How) Find(IconEntry entry, List<RibbonIcon> ribbon)
        {
            var ids = entry.Commands.Select(CommandId).Where(id => id != null).Select(id => id!).ToList();

            foreach (string id in ids)
                if (ribbon.FirstOrDefault(r => r.Image != null && r.Id.Equals(id, StringComparison.OrdinalIgnoreCase)) is RibbonIcon exact)
                    return (exact, "command ID");

            // Drop-down buttons can carry the command ID with a suffix.
            foreach (string id in ids)
                if (ribbon.FirstOrDefault(r => r.Image != null && r.Id.StartsWith(id + "_", StringComparison.OrdinalIgnoreCase)
                        && entry.Texts.Contains(r.Text, StringComparer.OrdinalIgnoreCase)) is RibbonIcon prefixed)
                    return (prefixed, "command ID prefix");

            foreach (string text in entry.Texts)
                if (ribbon.FirstOrDefault(r => r.Image != null && r.Text.Equals(text, StringComparison.OrdinalIgnoreCase)) is RibbonIcon named)
                    return (named, "caption");

            return (null, "looked for " + string.Join(", ", ids.Concat(entry.Texts)));
        }

        private static string? CommandId(string command)
        {
            try
            {
                return Enum.TryParse(command, out PostableCommand postable)
                    ? RevitCommandId.LookupPostableCommandId(postable)?.Name
                    : null;
            }
            catch
            {
                return null; // not available in this Revit version
            }
        }

        private static List<RibbonIcon> ReadRibbon()
        {
            var list = new List<RibbonIcon>();
            var seen = new HashSet<AW.RibbonItem>(ReferenceEqualityComparer.Instance);

            var ribbon = AW.ComponentManager.Ribbon;
            if (ribbon != null)
                foreach (var tab in ribbon.Tabs)
                {
                    if (tab?.Panels == null) continue;
                    foreach (var panel in tab.Panels)
                        if (panel?.Source?.Items != null)
                            Walk(panel.Source.Items, tab.Title + " > " + panel.Source.Title, list, seen);
                }

            try
            {
                if (AW.ComponentManager.QuickAccessToolBar?.Items is IEnumerable quick)
                    Walk(quick, "Quick Access Toolbar", list, seen);
                if (AW.ComponentManager.ApplicationMenu?.MenuContent is IEnumerable menu)
                    Walk(menu, "File menu", list, seen);
            }
            catch (Exception ex)
            {
                Log.Error("Reading the toolbar and File menu", ex);
            }

            return list;
        }

        private static void Walk(IEnumerable items, string where, List<RibbonIcon> list, HashSet<AW.RibbonItem> seen)
        {
            foreach (object? o in items)
            {
                if (o is not AW.RibbonItem item || !seen.Add(item)) continue;

                string id = item.Id ?? "";
                if (id.StartsWith("CustomCtrl_", StringComparison.Ordinal)) continue; // another add-in's button

                list.Add(new RibbonIcon(where, id, Clean(item.Text), item.LargeImage ?? item.Image));

                if (item is AW.RibbonRowPanel row)
                {
                    if (row.Items != null) Walk(row.Items, where, list, seen);
                    if (row.Source?.Items != null) Walk(row.Source.Items, where, list, seen);
                }
                else if (item is AW.RibbonListButton drop && drop.Items != null)
                {
                    Walk(drop.Items, where + " > " + Clean(item.Text), list, seen);
                }
                else if (item is AW.RibbonMenuItem menu && menu.Items != null)
                {
                    Walk(menu.Items, where + " > " + Clean(item.Text), list, seen);
                }
            }
        }

        private static string Clean(string? s) => Regex.Replace(s ?? "", @"\s+", " ").Trim();

        // ------------------------------------------------------------ getting the best picture

        private static readonly Brush DarkTile = Frozen(Color.FromRgb(0x3B, 0x44, 0x53));

        /// <summary>
        /// Ribbon pictures come in several sizes and a light and dark version ("..._16_dark.png").
        /// Prefers the largest light-theme one; falls back to exactly what the button shows.
        /// </summary>
        private static Art BestArt(ImageSource image)
        {
            string uri = image.ToString() ?? "";
            if (TryLoadBetter(uri) is Art better) return better;

            if (image is BitmapFrame frame)
            {
                try
                {
                    var largest = frame.Decoder?.Frames.OrderByDescending(f => f.PixelWidth).FirstOrDefault(); // .ico files
                    if (largest != null && largest.PixelWidth > frame.PixelWidth) image = largest;
                }
                catch (Exception)
                {
                    // keep the frame the button uses
                }
            }

            bool known = uri.Contains(";component/", StringComparison.OrdinalIgnoreCase)
                && Regex.IsMatch(uri, "_(light|dark)", RegexOptions.IgnoreCase);
            bool dark = known
                ? uri.Contains("_dark", StringComparison.OrdinalIgnoreCase)
                : UIThemeManager.CurrentTheme == UITheme.Dark;
            return new Art(image, dark, uri.Length == 0 ? image.GetType().Name : uri);
        }

        private static Art? TryLoadBetter(string uri)
        {
            int at = uri.IndexOf(";component/", StringComparison.OrdinalIgnoreCase);
            if (at < 0) return null;
            string assembly = uri.Substring(0, at);
            assembly = assembly.Substring(assembly.LastIndexOf('/') + 1);
            string path = Uri.UnescapeDataString(uri.Substring(at + ";component/".Length)).ToLowerInvariant();

            string light = Regex.Replace(path, @"_dark(?=[_.])", "_light");
            var names = ResourceNames(assembly);
            foreach (string themed in new[] { light, path }.Distinct())
                foreach (int px in new[] { 256, 128, 96, 64, 48, 32 })
                {
                    string candidate = Regex.Replace(themed, @"_(16|24|32)(?=[_.])", "_" + px);
                    if (!candidate.EndsWith(".png", StringComparison.Ordinal) || !names.Contains(candidate)) continue;
                    try
                    {
                        string pack = "pack://application:,,,/" + assembly + ";component/" + Uri.EscapeDataString(candidate).Replace("%2F", "/");
                        var frame = BitmapFrame.Create(new Uri(pack, UriKind.Absolute), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                        return new Art(frame, Regex.IsMatch(candidate, @"_dark(?=[_.])"), pack);
                    }
                    catch (Exception ex)
                    {
                        Log.Info("Could not load " + candidate + ": " + ex.Message);
                    }
                }

            return null;
        }

        private static readonly Dictionary<string, HashSet<string>> ResourceCache =
            new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Names of the WPF resources in an assembly that Revit has loaded.</summary>
        private static HashSet<string> ResourceNames(string assemblyName)
        {
            if (ResourceCache.TryGetValue(assemblyName, out var cached)) return cached;

            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            ResourceCache[assemblyName] = names;
            try
            {
                Assembly? assembly = AppDomain.CurrentDomain.GetAssemblies()
                    .FirstOrDefault(a => string.Equals(a.GetName().Name, assemblyName, StringComparison.OrdinalIgnoreCase));
                using Stream? stream = assembly?.GetManifestResourceStream(assembly.GetName().Name + ".g.resources");
                if (stream == null) return names;
                using var reader = new ResourceReader(stream);
                var e = reader.GetEnumerator();
                while (e.MoveNext()) names.Add(Uri.UnescapeDataString((string)e.Key));
            }
            catch (Exception ex)
            {
                Log.Error("Listing resources in " + assemblyName, ex);
            }

            return names;
        }

        /// <summary>The Revit program icon at up to 256 px.</summary>
        private static BitmapSource? ProgramIcon()
        {
            string? exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe)) return null;
            var handles = new IntPtr[1];
            var ids = new uint[1];
            try
            {
                uint count = PrivateExtractIcons(exe, 0, 256, 256, handles, ids, 1, 0);
                if (count == 0 || count == uint.MaxValue || handles[0] == IntPtr.Zero) return null;
                var icon = Imaging.CreateBitmapSourceFromHIcon(handles[0], Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                icon.Freeze();
                return icon;
            }
            catch (Exception ex)
            {
                Log.Error("Reading the Revit program icon", ex);
                return null;
            }
            finally
            {
                if (handles[0] != IntPtr.Zero) DestroyIcon(handles[0]);
            }
        }

        // ------------------------------------------------------------ writing files

        private static void Save(string key, ImageSource image, Brush tile, double fill)
        {
            double w = image.Width, h = image.Height;
            if (!(w > 0) || !(h > 0)) throw new InvalidOperationException("the picture is empty");
            double scale = Size * fill / Math.Max(w, h);
            w *= scale;
            h *= scale;

            var visual = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);
            using (var dc = visual.RenderOpen())
            {
                dc.DrawRectangle(tile, null, new Rect(0, 0, Size, Size));
                dc.DrawImage(image, new Rect((Size - w) / 2, (Size - h) / 2, w, h));
            }

            var bitmap = new RenderTargetBitmap(Size, Size, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var file = File.Create(Path.Combine(Folder, IconCatalog.AssetPrefix + key + ".png"));
            encoder.Save(file);
        }

        /// <summary>What matched, plus every ribbon button and picture name, for fixing the catalog.</summary>
        private static void WriteReport(StringBuilder report, List<RibbonIcon> ribbon)
        {
            try
            {
                report.AppendLine().AppendLine("Every ribbon button (where | ID | caption | picture)");
                foreach (var r in ribbon)
                    report.AppendLine(r.Where + " | " + r.Id + " | " + r.Text + " | " + (r.Image?.ToString() ?? "none"));
                report.AppendLine().AppendLine("Pictures in UIFrameworkRes");
                foreach (string name in ResourceNames("UIFrameworkRes").OrderBy(n => n, StringComparer.Ordinal))
                    report.AppendLine(name);
                File.WriteAllText(ReportPath, report.ToString());
            }
            catch (Exception ex)
            {
                Log.Error("Writing the icon report", ex);
            }
        }

        private static string PixelWidth(ImageSource image) =>
            image is BitmapSource b ? b.PixelWidth.ToString(CultureInfo.InvariantCulture) : "vector";

        private static Brush Frozen(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "PrivateExtractIconsW")]
        private static extern uint PrivateExtractIcons(string file, int index, int cx, int cy,
            [Out] IntPtr[] icons, [Out] uint[] ids, uint count, uint flags);

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr icon);
    }
}
