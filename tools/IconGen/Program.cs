using System;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace IconGen
{
    /// <summary>
    /// Draws the Discord Rich Presence art assets (1024 x 1024 PNG). Upload each one in the Discord
    /// developer portal under Rich Presence > Art Assets; the file name (without .png) is the key.
    /// Small images show as ~20 px circles on Discord, so the glyphs are bold and simple.
    /// Usage: IconGen [outputFolder]
    /// </summary>
    internal static class Program
    {
        private const double S = 1024;
        private static readonly Brush White = Brushes.White;

        [STAThread]
        private static int Main(string[] args)
        {
            string outDir = args.Length > 0 ? args[0] : Path.Combine(Environment.CurrentDirectory, "assets", "discord");
            Directory.CreateDirectory(outDir);

            Save(outDir, "logo", Logo);
            Save(outDir, "view_plan", dc => Badge(dc, "#2F80ED", Plan));
            Save(outDir, "view_rcp", dc => Badge(dc, "#11A3A3", Ceiling));
            Save(outDir, "view_3d", dc => Badge(dc, "#8E44AD", Cube));
            Save(outDir, "view_section", dc => Badge(dc, "#E67E22", SectionHead));
            Save(outDir, "view_elevation", dc => Badge(dc, "#27AE60", Facade));
            Save(outDir, "view_sheet", dc => Badge(dc, "#4A6178", Sheet));
            Save(outDir, "view_schedule", dc => Badge(dc, "#3F51B5", Table));
            Save(outDir, "view_drafting", dc => Badge(dc, "#A0522D", Pencil));
            Save(outDir, "view_legend", dc => Badge(dc, "#607D8B", Legend));
            Save(outDir, "family", dc => Badge(dc, "#D35454", Shapes));
            Save(outDir, "idle", dc => Badge(dc, "#2C2F38", Moon));

            Console.WriteLine("Wrote 12 icons to " + outDir);
            return 0;
        }

        // ------------------------------------------------------------ glyphs

        private static void Logo(DrawingContext dc)
        {
            dc.DrawRoundedRectangle(Hex("#1B2A41"), null, new Rect(0, 0, S, S), 200, 200);
            var stroke = Line(58);
            // Three stacked floor plates: a "levels" mark.
            foreach (double y in new[] { 700.0, 560.0 })
                dc.DrawGeometry(null, stroke, Poly(false, (212, y), (512, y + 150), (812, y)));
            dc.DrawGeometry(Hex("#4FC3F7"), stroke, Poly(true, (212, 420), (512, 270), (812, 420), (512, 570)));
        }

        private static void Plan(DrawingContext dc)
        {
            var p = Line(64);
            dc.DrawRectangle(null, p, new Rect(262, 262, 500, 500));
            dc.DrawLine(p, new Point(512, 262), new Point(512, 540));
            dc.DrawLine(p, new Point(262, 540), new Point(400, 540));
            dc.DrawLine(p, new Point(624, 540), new Point(762, 540));
        }

        private static void Ceiling(DrawingContext dc)
        {
            var p = Line(56);
            dc.DrawRectangle(null, p, new Rect(262, 262, 500, 500));
            dc.DrawLine(p, new Point(429, 262), new Point(429, 762));
            dc.DrawLine(p, new Point(595, 262), new Point(595, 762));
            dc.DrawLine(p, new Point(262, 429), new Point(762, 429));
            dc.DrawLine(p, new Point(262, 595), new Point(762, 595));
        }

        private static void Cube(DrawingContext dc)
        {
            var p = Line(60);
            dc.DrawGeometry(null, p, Poly(true, (512, 232), (754, 372), (754, 652), (512, 792), (270, 652), (270, 372)));
            dc.DrawLine(p, new Point(512, 512), new Point(270, 372));
            dc.DrawLine(p, new Point(512, 512), new Point(754, 372));
            dc.DrawLine(p, new Point(512, 512), new Point(512, 792));
        }

        private static void SectionHead(DrawingContext dc)
        {
            var p = Line(60);
            dc.DrawLine(p, new Point(212, 512), new Point(560, 512));
            var c = new Point(680, 512);
            const double r = 132;
            // Top half filled, like a section head.
            var half = new StreamGeometry();
            using (var g = half.Open())
            {
                g.BeginFigure(new Point(c.X - r, c.Y), true, true);
                g.ArcTo(new Point(c.X + r, c.Y), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
            }

            dc.DrawGeometry(White, null, half);
            dc.DrawEllipse(null, p, c, r, r);
        }

        private static void Facade(DrawingContext dc)
        {
            var p = Line(60);
            dc.DrawGeometry(null, p, Poly(true, (262, 782), (762, 782), (762, 472), (512, 262), (262, 472)));
            dc.DrawRectangle(White, null, new Rect(330, 520, 110, 110));
            dc.DrawRectangle(White, null, new Rect(584, 520, 110, 110));
            dc.DrawRectangle(White, null, new Rect(462, 650, 100, 132));
        }

        private static void Sheet(DrawingContext dc)
        {
            var p = Line(56);
            dc.DrawRectangle(null, p, new Rect(222, 302, 580, 420));
            dc.DrawLine(p, new Point(672, 302), new Point(672, 722));
            dc.DrawLine(p, new Point(672, 560), new Point(802, 560));
            dc.DrawRectangle(White, null, new Rect(292, 372, 300, 210));
        }

        private static void Table(DrawingContext dc)
        {
            var p = Line(52);
            dc.DrawRectangle(Hex("#FFFFFF", 0.0), p, new Rect(252, 282, 520, 460));
            dc.DrawRectangle(White, null, new Rect(252, 282, 520, 110));
            dc.DrawLine(p, new Point(252, 508), new Point(772, 508));
            dc.DrawLine(p, new Point(252, 625), new Point(772, 625));
            dc.DrawLine(p, new Point(446, 392), new Point(446, 742));
        }

        private static void Pencil(DrawingContext dc)
        {
            // A pencil pointing down-left.
            var body = Poly(true, (380, 724), (300, 644), (640, 304), (720, 384));
            dc.DrawGeometry(White, null, body);
            dc.DrawGeometry(White, null, Poly(true, (300, 644), (380, 724), (250, 774)));
            dc.DrawLine(new Pen(Hex("#A0522D"), 22), new Point(590, 354), new Point(670, 434));
        }

        private static void Legend(DrawingContext dc)
        {
            var p = Line(56);
            foreach (double y in new[] { 342.0, 512.0, 682.0 })
            {
                dc.DrawRectangle(White, null, new Rect(262, y - 52, 104, 104));
                dc.DrawLine(p, new Point(430, y), new Point(762, y));
            }
        }

        private static void Shapes(DrawingContext dc)
        {
            var p = Line(52);
            dc.DrawGeometry(null, p, Poly(true, (512, 232), (650, 462), (374, 462)));
            dc.DrawRectangle(null, p, new Rect(262, 540, 210, 210));
            dc.DrawEllipse(null, p, new Point(660, 645), 112, 112);
        }

        private static void Moon(DrawingContext dc)
        {
            var moon = new CombinedGeometry(
                GeometryCombineMode.Exclude,
                new EllipseGeometry(new Point(470, 560), 250, 250),
                new EllipseGeometry(new Point(600, 450), 225, 225));
            dc.DrawGeometry(White, null, moon);
            var z = new FormattedText("z", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Black, FontStretches.Normal), 260, White, 1.0);
            dc.DrawText(z, new Point(620, 150));
        }

        // ------------------------------------------------------------ helpers

        private static void Badge(DrawingContext dc, string color, Action<DrawingContext> glyph)
        {
            dc.DrawEllipse(Hex(color), null, new Point(S / 2, S / 2), S / 2, S / 2);
            glyph(dc);
        }

        private static Pen Line(double width) => new Pen(White, width)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round,
        };

        private static Geometry Poly(bool closed, params (double X, double Y)[] pts)
        {
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(new Point(pts[0].X, pts[0].Y), closed, closed);
                for (int i = 1; i < pts.Length; i++) ctx.LineTo(new Point(pts[i].X, pts[i].Y), true, true);
            }

            g.Freeze();
            return g;
        }

        private static SolidColorBrush Hex(string hex, double opacity = 1.0)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)) { Opacity = opacity };
            b.Freeze();
            return b;
        }

        private static void Save(string dir, string name, Action<DrawingContext> draw)
        {
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen()) draw(dc);
            var bmp = new RenderTargetBitmap((int)S, (int)S, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(visual);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bmp));
            using var fs = File.Create(Path.Combine(dir, name + ".png"));
            encoder.Save(fs);
        }
    }
}
