using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace RevitDiscordPresence.UI
{
    /// <summary>Ribbon button images, drawn in code so the add-in ships as a single DLL.</summary>
    internal static class Icons
    {
        private static readonly Color Blurple = Color.FromRgb(0x58, 0x65, 0xF2);
        private static readonly Color Grey = Color.FromRgb(0x80, 0x84, 0x8E);

        public static BitmapSource Presence(bool on, int size) => Draw(size, (dc, s) =>
        {
            var bg = new SolidColorBrush(on ? Blurple : Grey);
            dc.DrawRoundedRectangle(bg, null, new Rect(0, 0, s, s), s * 0.22, s * 0.22);
            // speech-bubble-ish disc with a status dot
            dc.DrawEllipse(Brushes.White, null, new Point(s * 0.46, s * 0.48), s * 0.27, s * 0.24);
            var dot = new SolidColorBrush(on ? Color.FromRgb(0x23, 0xA5, 0x5A) : Color.FromRgb(0x4E, 0x50, 0x58));
            dc.DrawEllipse(dot, new Pen(Brushes.White, s * 0.06), new Point(s * 0.74, s * 0.74), s * 0.15, s * 0.15);
        });

        public static BitmapSource Stats(int size) => Draw(size, (dc, s) =>
        {
            dc.DrawRoundedRectangle(new SolidColorBrush(Blurple), null, new Rect(0, 0, s, s), s * 0.22, s * 0.22);
            double w = s * 0.16, baseY = s * 0.8;
            double[] heights = { 0.3, 0.5, 0.42 };
            for (int i = 0; i < 3; i++)
            {
                double x = s * 0.2 + i * (w + s * 0.06);
                double h = s * heights[i] * 1.1;
                dc.DrawRectangle(Brushes.White, null, new Rect(x, baseY - h, w, h));
            }
        });

        public static BitmapSource Gear(int size) => Draw(size, (dc, s) =>
        {
            dc.DrawRoundedRectangle(new SolidColorBrush(Grey), null, new Rect(0, 0, s, s), s * 0.22, s * 0.22);
            var c = new Point(s / 2.0, s / 2.0);
            for (int i = 0; i < 8; i++)
            {
                dc.PushTransform(new RotateTransform(i * 45, c.X, c.Y));
                dc.DrawRectangle(Brushes.White, null, new Rect(c.X - s * 0.07, s * 0.12, s * 0.14, s * 0.2));
                dc.Pop();
            }

            dc.DrawEllipse(Brushes.White, null, c, s * 0.27, s * 0.27);
            dc.DrawEllipse(new SolidColorBrush(Grey), null, c, s * 0.11, s * 0.11);
        });

        public static BitmapSource Picture(int size) => Draw(size, (dc, s) =>
        {
            dc.DrawRoundedRectangle(new SolidColorBrush(Blurple), null, new Rect(0, 0, s, s), s * 0.22, s * 0.22);
            dc.DrawRectangle(null, new Pen(Brushes.White, s * 0.08), new Rect(s * 0.2, s * 0.24, s * 0.6, s * 0.52));
            dc.DrawEllipse(Brushes.White, null, new Point(s * 0.38, s * 0.42), s * 0.07, s * 0.07);
            dc.DrawLine(new Pen(Brushes.White, s * 0.08), new Point(s * 0.3, s * 0.7), new Point(s * 0.68, s * 0.42));
        });

        private static BitmapSource Draw(int size, Action<DrawingContext, double> draw)
        {
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen()) draw(dc, size);
            var bmp = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(visual);
            bmp.Freeze();
            return bmp;
        }
    }
}
