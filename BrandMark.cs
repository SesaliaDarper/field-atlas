using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace TarkovLocator
{
    internal static class BrandMark
    {
        private static readonly Color Tile = Color.FromArgb(24, 31, 40), Edge = Color.FromArgb(55, 66, 81);
        private static readonly Color Amber = Color.FromArgb(246, 190, 101), Warm = Color.FromArgb(255, 224, 172);

        internal static void Paint(Graphics g, Rectangle bounds, bool contours)
        {
            if (bounds.Width < 9 || bounds.Height < 9) return;
            GraphicsState state = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float size = Math.Min(bounds.Width, bounds.Height);
                g.TranslateTransform(bounds.Left + (bounds.Width - size) / 2, bounds.Top + (bounds.Height - size) / 2);
                g.ScaleTransform(size / 64, size / 64);
                using (var shape = DesktopStyle.Button.Rounded(new Rectangle(2, 2, 60, 60), 15))
                using (var fill = new SolidBrush(Tile))
                using (var edge = new Pen(Edge, 1.4f))
                { g.FillPath(fill, shape); if (size >= 26) g.DrawPath(edge, shape); }
                if (contours && size >= 28)
                {
                    using (var line = new Pen(Color.FromArgb(63, 79, 95), 1.0f))
                    using (var clip = DesktopStyle.Button.Rounded(new Rectangle(3, 3, 58, 58), 14))
                    {
                        GraphicsState region = g.Save(); g.SetClip(clip);
                        for (int i = 0; i < 3; i++)
                        {
                            float d = i * 6;
                            g.DrawBezier(line, 28 + d, 64, 33 + d, 41, 51 + d, 46, 66, 35 + d);
                            g.DrawBezier(line, -3, 26 + d, 10, 28 + d, 8 + d, 12, 20 + d * .6f, -2);
                        }
                        g.Restore(region);
                    }
                }
                using (var route = new Pen(Amber, size < 25 ? 5.8f : 4.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                using (var light = new SolidBrush(Warm))
                {
                    g.DrawLines(route, new[] { new PointF(15, 47), new PointF(26, 29), new PointF(38, 33), new PointF(50, 17) });
                    g.DrawLines(route, new[] { new PointF(39, 18), new PointF(50, 17), new PointF(51, 28) });
                    g.FillEllipse(light, 11.7f, 43.7f, 6.6f, 6.6f);
                }
            }
            finally { g.Restore(state); }
        }

        internal static Bitmap Create(int size)
        {
            var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bitmap)) Paint(g, new Rectangle(0, 0, size, size), true);
            return bitmap;
        }

        internal static void WriteAssets(string folder)
        {
            Directory.CreateDirectory(folder);
            using (Bitmap large = Create(512)) large.Save(Path.Combine(folder, "FieldAtlas-logo.png"), ImageFormat.Png);
            int[] sizes = { 16, 24, 32, 48, 64, 128, 256 };
            byte[][] png = new byte[sizes.Length][];
            for (int i = 0; i < sizes.Length; i++) using (Bitmap b = Create(sizes[i])) using (var ms = new MemoryStream())
            { b.Save(ms, ImageFormat.Png); png[i] = ms.ToArray(); }
            using (var w = new BinaryWriter(File.Create(Path.Combine(folder, "FieldAtlas.ico"))))
            {
                w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
                int offset = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    byte dim = sizes[i] == 256 ? (byte)0 : (byte)sizes[i];
                    w.Write(dim); w.Write(dim); w.Write((byte)0); w.Write((byte)0); w.Write((short)1); w.Write((short)32);
                    w.Write(png[i].Length); w.Write(offset); offset += png[i].Length;
                }
                foreach (byte[] bytes in png) w.Write(bytes);
            }
        }
    }
}
