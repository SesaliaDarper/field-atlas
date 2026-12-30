using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace TarkovLocator
{
    internal static class BrandMark
    {
        private static readonly Color TileTop = Color.FromArgb(28, 36, 46);
        private static readonly Color TileBottom = Color.FromArgb(14, 18, 24);
        private static readonly Color Edge = Color.FromArgb(58, 72, 88);
        private static readonly Color Contour = Color.FromArgb(72, 88, 108);
        private static readonly Color Amber = Color.FromArgb(240, 180, 90);
        private static readonly Color AmberGlow = Color.FromArgb(72, 240, 180, 90);
        private static readonly Color Warm = Color.FromArgb(255, 232, 186);
        private static readonly Color Mint = Color.FromArgb(76, 224, 168);
        private static readonly Color MintGlow = Color.FromArgb(70, 76, 224, 168);

        internal static void Paint(Graphics g, Rectangle bounds, bool contours)
        {
            if (bounds.Width < 9 || bounds.Height < 9) return;
            GraphicsState state = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                float size = Math.Min(bounds.Width, bounds.Height);
                g.TranslateTransform(bounds.Left + (bounds.Width - size) / 2f, bounds.Top + (bounds.Height - size) / 2f);
                g.ScaleTransform(size / 64f, size / 64f);

                using (var shape = DesktopStyle.Button.Rounded(new Rectangle(2, 2, 60, 60), 15))
                using (var fill = new LinearGradientBrush(new PointF(0, 2), new PointF(64, 62), TileTop, TileBottom))
                using (var edge = new Pen(Edge, 1.35f))
                {
                    g.FillPath(fill, shape);
                    if (size >= 24)
                    {
                        using (var sheen = new LinearGradientBrush(new PointF(0, 2), new PointF(0, 28), Color.FromArgb(28, 255, 255, 255), Color.FromArgb(0, 255, 255, 255)))
                            g.FillPath(sheen, shape);
                        g.DrawPath(edge, shape);
                    }
                }

                if (contours && size >= 24)
                {
                    using (var clip = DesktopStyle.Button.Rounded(new Rectangle(3, 3, 58, 58), 14))
                    using (var line = new Pen(Color.FromArgb(size < 40 ? 90 : 75, Contour), 1.0f))
                    using (var cross = new Pen(Color.FromArgb(34, 148, 175, 200), 0.75f))
                    {
                        GraphicsState region = g.Save();
                        g.SetClip(clip);
                        g.DrawLine(cross, 32, 4, 32, 60);
                        g.DrawLine(cross, 4, 32, 60, 32);
                        for (int i = 0; i < 3; i++)
                        {
                            float d = i * 6.5f;
                            g.DrawBezier(line, 26 + d, 65, 32 + d, 40, 50 + d, 45, 66, 33 + d);
                            g.DrawBezier(line, -3, 27 + d, 11, 29 + d, 8 + d, 13, 22 + d * 0.6f, -3);
                        }
                        g.Restore(region);
                    }
                }

                PointF[] path =
                {
                    new PointF(16, 46),
                    new PointF(27, 29),
                    new PointF(38, 34),
                    new PointF(49, 17)
                };
                PointF[] head =
                {
                    new PointF(39, 18.5f),
                    new PointF(49, 17),
                    new PointF(50.5f, 27)
                };

                float strokeWidth = size < 25 ? 5.6f : 4.2f;
                if (size >= 28)
                {
                    using (var glow = new Pen(AmberGlow, strokeWidth + 4.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    {
                        g.DrawLines(glow, path);
                        g.DrawLines(glow, head);
                    }
                }
                using (var route = new Pen(Amber, strokeWidth) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                {
                    g.DrawLines(route, path);
                    g.DrawLines(route, head);
                }

                // Signal-mint origin beacon anchors the user's snapshot start point.
                if (size >= 24)
                {
                    using (var halo = new SolidBrush(MintGlow))
                        g.FillEllipse(halo, 9.2f, 39.2f, 13.6f, 13.6f);
                }
                using (var ring = new SolidBrush(TileBottom))
                using (var core = new SolidBrush(size < 20 ? Warm : Mint))
                {
                    g.FillEllipse(ring, 11.2f, 41.2f, 9.6f, 9.6f);
                    g.FillEllipse(core, 12.8f, 42.8f, 6.4f, 6.4f);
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
            for (int i = 0; i < sizes.Length; i++)
                using (Bitmap b = Create(sizes[i]))
                using (var ms = new MemoryStream())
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
