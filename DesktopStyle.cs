using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace TarkovLocator
{
    internal static class DesktopStyle
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        // Obsidian Topo + Brass Amber + Signal Mint
        internal static readonly Color Void = Color.FromArgb(11, 14, 18);
        internal static readonly Color Background = Color.FromArgb(15, 19, 24);
        internal static readonly Color Panel = Color.FromArgb(20, 25, 32);
        internal static readonly Color Card = Color.FromArgb(25, 32, 41);
        internal static readonly Color Raised = Color.FromArgb(31, 40, 51);
        internal static readonly Color Hover = Color.FromArgb(39, 50, 64);
        internal static readonly Color Pressed = Color.FromArgb(17, 22, 28);
        internal static readonly Color Border = Color.FromArgb(36, 46, 58);
        internal static readonly Color BorderStrong = Color.FromArgb(56, 70, 88);

        internal static readonly Color Ink = Color.FromArgb(237, 241, 246);
        internal static readonly Color InkSoft = Color.FromArgb(184, 195, 208);
        internal static readonly Color Muted = Color.FromArgb(116, 130, 148);

        internal static readonly Color Accent = Color.FromArgb(240, 180, 90);
        internal static readonly Color AccentHover = Color.FromArgb(248, 200, 122);
        internal static readonly Color AccentSoft = Color.FromArgb(42, 34, 22);
        internal static readonly Color AccentBorder = Color.FromArgb(124, 92, 44);
        internal static readonly Color AccentInk = Color.FromArgb(26, 20, 10);

        internal static readonly Color Mint = Color.FromArgb(76, 224, 168);
        internal static readonly Color MintSoft = Color.FromArgb(20, 42, 35);
        internal static readonly Color MintBorder = Color.FromArgb(39, 90, 71);

        internal static readonly Color Danger = Color.FromArgb(240, 109, 109);
        internal static readonly Color DangerSoft = Color.FromArgb(45, 25, 26);
        internal static readonly Color DangerBorder = Color.FromArgb(110, 50, 52);

        internal static readonly Color Transit = Color.FromArgb(194, 157, 249);
        internal static readonly Color Landmark = Color.FromArgb(99, 184, 255);

        internal static Font Face(float size, FontStyle style = FontStyle.Regular)
        {
            return new Font("Microsoft YaHei UI", size, style);
        }

        internal static Font Mono(float size, FontStyle style = FontStyle.Regular)
        {
            return new Font("Consolas", size, style);
        }

        internal static void ApplyDarkChrome(Form form)
        {
            if (form == null || !form.IsHandleCreated) return;
            try
            {
                int dark = 1;
                if (DwmSetWindowAttribute(form.Handle, 20, ref dark, 4) != 0)
                    DwmSetWindowAttribute(form.Handle, 19, ref dark, 4);
                int corners = 2; // DWMWCP_ROUND
                DwmSetWindowAttribute(form.Handle, 33, ref corners, 4);
                int border = ToColorRef(Border);
                DwmSetWindowAttribute(form.Handle, 34, ref border, 4);
                int caption = ToColorRef(Background);
                DwmSetWindowAttribute(form.Handle, 35, ref caption, 4);
                int text = ToColorRef(Ink);
                DwmSetWindowAttribute(form.Handle, 36, ref text, 4);
            }
            catch { }
        }

        private static int ToColorRef(Color c)
        {
            return c.R | (c.G << 8) | (c.B << 16);
        }

        internal static Label Caption(string text, Color color, bool strong = false)
        {
            var label = new Label { Text = text, ForeColor = color, AutoSize = true, Margin = new Padding(0, 0, 8, 0), UseMnemonic = false };
            if (strong) label.Font = Face(8.5f, FontStyle.Bold);
            return label;
        }

        internal static void ThemeInput(TextBox input)
        {
            input.BackColor = Void;
            input.ForeColor = Ink;
            input.BorderStyle = BorderStyle.None;
        }

        internal enum ButtonTone { Surface, Ghost, Primary, AccentSoft, MintSoft }

        internal enum GlyphIcon
        {
            None, Map, Layers, Tasks, Input, Window, Compact, Floor,
            Folder, Refresh, Paste, Parse, Plus, Minus, Fit, Center,
            Prev, Next, Locate, Guide, Clear, ChevronDown, Pin, Pass, Expand
        }

        internal static void DrawIcon(Graphics g, GlyphIcon icon, float cx, float cy, Color color, float stroke = 1.35f)
        {
            if (icon == GlyphIcon.None) return;
            using (var pen = new Pen(color, stroke) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (var brush = new SolidBrush(color))
            {
                switch (icon)
                {
                    case GlyphIcon.Map:
                        g.DrawLines(pen, new[] {
                            new PointF(cx - 5.5f, cy - 3.5f), new PointF(cx - 1.8f, cy - 5f),
                            new PointF(cx + 1.8f, cy - 3.5f), new PointF(cx + 5.5f, cy - 5f),
                            new PointF(cx + 5.5f, cy + 3.5f), new PointF(cx + 1.8f, cy + 5f),
                            new PointF(cx - 1.8f, cy + 3.5f), new PointF(cx - 5.5f, cy + 5f),
                            new PointF(cx - 5.5f, cy - 3.5f)
                        });
                        g.DrawLine(pen, cx - 1.8f, cy - 5f, cx - 1.8f, cy + 3.5f);
                        g.DrawLine(pen, cx + 1.8f, cy - 3.5f, cx + 1.8f, cy + 5f);
                        break;
                    case GlyphIcon.Layers:
                        g.DrawLines(pen, new[] {
                            new PointF(cx, cy - 5f), new PointF(cx + 5.5f, cy - 2f),
                            new PointF(cx, cy + 1f), new PointF(cx - 5.5f, cy - 2f), new PointF(cx, cy - 5f)
                        });
                        g.DrawLines(pen, new[] { new PointF(cx - 5.5f, cy + 1.5f), new PointF(cx, cy + 4.5f), new PointF(cx + 5.5f, cy + 1.5f) });
                        break;
                    case GlyphIcon.Tasks:
                        g.DrawLines(pen, new[] {
                            new PointF(cx, cy - 5.5f), new PointF(cx + 4.3f, cy - 1.8f),
                            new PointF(cx + 3.4f, cy + 2f), new PointF(cx, cy + 5.5f),
                            new PointF(cx - 3.4f, cy + 2f), new PointF(cx - 4.3f, cy - 1.8f), new PointF(cx, cy - 5.5f)
                        });
                        g.FillEllipse(brush, cx - 1.5f, cy - 2.6f, 3f, 3f);
                        break;
                    case GlyphIcon.Input:
                        g.DrawLines(pen, new[] { new PointF(cx - 5.5f, cy - 2f), new PointF(cx - 5.5f, cy - 4.5f), new PointF(cx - 3f, cy - 4.5f) });
                        g.DrawLines(pen, new[] { new PointF(cx + 5.5f, cy - 2f), new PointF(cx + 5.5f, cy - 4.5f), new PointF(cx + 3f, cy - 4.5f) });
                        g.DrawLines(pen, new[] { new PointF(cx - 5.5f, cy + 2f), new PointF(cx - 5.5f, cy + 4.5f), new PointF(cx - 3f, cy + 4.5f) });
                        g.DrawLines(pen, new[] { new PointF(cx + 5.5f, cy + 2f), new PointF(cx + 5.5f, cy + 4.5f), new PointF(cx + 3f, cy + 4.5f) });
                        g.DrawEllipse(pen, cx - 2.2f, cy - 2.2f, 4.4f, 4.4f);
                        break;
                    case GlyphIcon.Window:
                        g.DrawRectangle(pen, cx - 5f, cy - 4f, 10f, 8f);
                        g.DrawLine(pen, cx - 5f, cy - 1.5f, cx + 5f, cy - 1.5f);
                        break;
                    case GlyphIcon.Compact:
                        g.DrawRectangle(pen, cx - 5f, cy - 4f, 10f, 8f);
                        g.FillRectangle(brush, cx + 0.5f, cy - 1f, 3f, 3.2f);
                        break;
                    case GlyphIcon.Floor:
                        g.DrawLine(pen, cx - 5f, cy - 3.5f, cx + 5f, cy - 3.5f);
                        g.DrawLine(pen, cx - 5f, cy, cx + 5f, cy);
                        g.DrawLine(pen, cx - 5f, cy + 3.5f, cx + 5f, cy + 3.5f);
                        break;
                    case GlyphIcon.Folder:
                        g.DrawLines(pen, new[] {
                            new PointF(cx - 5.5f, cy - 4f), new PointF(cx - 1.5f, cy - 4f),
                            new PointF(cx, cy - 2.2f), new PointF(cx + 5.5f, cy - 2.2f),
                            new PointF(cx + 5.5f, cy + 4f), new PointF(cx - 5.5f, cy + 4f),
                            new PointF(cx - 5.5f, cy - 4f)
                        });
                        break;
                    case GlyphIcon.Refresh:
                        g.DrawArc(pen, cx - 4.5f, cy - 4.5f, 9f, 9f, -45, 290);
                        g.DrawLines(pen, new[] { new PointF(cx + 2.2f, cy - 5.2f), new PointF(cx + 4.3f, cy - 2.5f), new PointF(cx + 1.2f, cy - 1.6f) });
                        break;
                    case GlyphIcon.Paste:
                        g.DrawRectangle(pen, cx - 4f, cy - 3.5f, 8f, 8.5f);
                        g.DrawRectangle(pen, cx - 2f, cy - 5f, 4f, 2f);
                        break;
                    case GlyphIcon.Parse:
                        g.DrawLines(pen, new[] { new PointF(cx - 4.5f, cy + 0.5f), new PointF(cx - 1.2f, cy + 3.8f), new PointF(cx + 4.8f, cy - 3.5f) });
                        break;
                    case GlyphIcon.Plus:
                        g.DrawLine(pen, cx - 4f, cy, cx + 4f, cy);
                        g.DrawLine(pen, cx, cy - 4f, cx, cy + 4f);
                        break;
                    case GlyphIcon.Minus:
                        g.DrawLine(pen, cx - 4f, cy, cx + 4f, cy);
                        break;
                    case GlyphIcon.Fit:
                        g.DrawLines(pen, new[] { new PointF(cx - 5f, cy - 2f), new PointF(cx - 5f, cy - 5f), new PointF(cx - 2f, cy - 5f) });
                        g.DrawLines(pen, new[] { new PointF(cx + 5f, cy - 2f), new PointF(cx + 5f, cy - 5f), new PointF(cx + 2f, cy - 5f) });
                        g.DrawLines(pen, new[] { new PointF(cx - 5f, cy + 2f), new PointF(cx - 5f, cy + 5f), new PointF(cx - 2f, cy + 5f) });
                        g.DrawLines(pen, new[] { new PointF(cx + 5f, cy + 2f), new PointF(cx + 5f, cy + 5f), new PointF(cx + 2f, cy + 5f) });
                        break;
                    case GlyphIcon.Center:
                        g.DrawEllipse(pen, cx - 3.4f, cy - 3.4f, 6.8f, 6.8f);
                        g.DrawLine(pen, cx - 5.8f, cy, cx - 3.4f, cy);
                        g.DrawLine(pen, cx + 3.4f, cy, cx + 5.8f, cy);
                        g.DrawLine(pen, cx, cy - 5.8f, cx, cy - 3.4f);
                        g.DrawLine(pen, cx, cy + 3.4f, cx, cy + 5.8f);
                        break;
                    case GlyphIcon.Prev:
                        g.DrawLines(pen, new[] { new PointF(cx + 2f, cy - 4f), new PointF(cx - 2f, cy), new PointF(cx + 2f, cy + 4f) });
                        break;
                    case GlyphIcon.Next:
                        g.DrawLines(pen, new[] { new PointF(cx - 2f, cy - 4f), new PointF(cx + 2f, cy), new PointF(cx - 2f, cy + 4f) });
                        break;
                    case GlyphIcon.Locate:
                        g.DrawEllipse(pen, cx - 3.6f, cy - 3.6f, 7.2f, 7.2f);
                        g.FillEllipse(brush, cx - 1.3f, cy - 1.3f, 2.6f, 2.6f);
                        break;
                    case GlyphIcon.Guide:
                        g.DrawRectangle(pen, cx - 4.5f, cy - 4.8f, 9f, 9.6f);
                        g.DrawLine(pen, cx - 2.3f, cy - 2f, cx + 2.3f, cy - 2f);
                        g.DrawLine(pen, cx - 2.3f, cy + 0.5f, cx + 2.3f, cy + 0.5f);
                        g.DrawLine(pen, cx - 2.3f, cy + 2.8f, cx + 0.8f, cy + 2.8f);
                        break;
                    case GlyphIcon.Clear:
                        g.DrawLine(pen, cx - 3.2f, cy - 3.2f, cx + 3.2f, cy + 3.2f);
                        g.DrawLine(pen, cx + 3.2f, cy - 3.2f, cx - 3.2f, cy + 3.2f);
                        break;
                    case GlyphIcon.ChevronDown:
                        g.DrawLines(pen, new[] { new PointF(cx - 3.2f, cy - 1.5f), new PointF(cx, cy + 1.8f), new PointF(cx + 3.2f, cy - 1.5f) });
                        break;
                    case GlyphIcon.Pin:
                        g.DrawLines(pen, new[] {
                            new PointF(cx - 2.8f, cy - 4.8f), new PointF(cx + 2.8f, cy - 4.8f),
                            new PointF(cx + 1.8f, cy - 1f), new PointF(cx + 3.8f, cy + 1f),
                            new PointF(cx + 3.8f, cy + 2f), new PointF(cx - 3.8f, cy + 2f),
                            new PointF(cx - 3.8f, cy + 1f), new PointF(cx - 1.8f, cy - 1f),
                            new PointF(cx - 2.8f, cy - 4.8f)
                        });
                        g.DrawLine(pen, cx, cy + 2f, cx, cy + 5.6f);
                        break;
                    case GlyphIcon.Pass:
                        g.DrawLines(pen, new[] {
                            new PointF(cx - 3.5f, cy - 5f), new PointF(cx - 3.5f, cy + 4f),
                            new PointF(cx - 0.8f, cy + 2f), new PointF(cx + 1.2f, cy + 5.5f),
                            new PointF(cx + 3f, cy + 4.5f), new PointF(cx + 1f, cy + 1f),
                            new PointF(cx + 4.5f, cy + 1f), new PointF(cx - 3.5f, cy - 5f)
                        });
                        break;
                    case GlyphIcon.Expand:
                        g.DrawLines(pen, new[] { new PointF(cx - 4.5f, cy + 1f), new PointF(cx - 4.5f, cy + 4.5f), new PointF(cx + 4f, cy + 4.5f), new PointF(cx + 4f, cy + 1f) });
                        g.DrawLines(pen, new[] { new PointF(cx + 1f, cy - 4.5f), new PointF(cx + 4.5f, cy - 4.5f), new PointF(cx + 4.5f, cy - 1f) });
                        g.DrawLine(pen, cx + 4.5f, cy - 4.5f, cx - 1f, cy + 1f);
                        break;
                }
            }
        }

        internal sealed class Button : System.Windows.Forms.Button
        {
            private bool hovered, down, active;
            private GlyphIcon icon = GlyphIcon.None;
            private ButtonTone tone = ButtonTone.Surface;
            private Color? dotColor;
            private int radius = 7;

            internal bool Active { get { return active; } set { if (active != value) { active = value; Invalidate(); } } }
            internal GlyphIcon Icon { get { return icon; } set { if (icon != value) { icon = value; Invalidate(); } } }
            internal ButtonTone Tone { get { return tone; } set { if (tone != value) { tone = value; Invalidate(); } } }
            internal Color? DotColor { get { return dotColor; } set { if (dotColor != value) { dotColor = value; Invalidate(); } } }
            internal int Radius { get { return radius; } set { radius = value; Invalidate(); } }

            internal Button(string text, EventHandler action)
            {
                Text = text;
                AutoSize = true;
                AutoSizeMode = AutoSizeMode.GrowAndShrink;
                MinimumSize = new Size(30, 30);
                Padding = new Padding(8, 1, 8, 1);
                Margin = new Padding(2, 1, 2, 1);
                ForeColor = Ink;
                BackColor = Panel;
                FlatStyle = FlatStyle.Flat;
                FlatAppearance.BorderSize = 0;
                UseMnemonic = false;
                Cursor = Cursors.Hand;
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint, true);
                if (action != null) Click += action;
            }

            public override Size GetPreferredSize(Size proposedSize)
            {
                Size baseSize = base.GetPreferredSize(proposedSize);
                int extra = 0;
                if (icon != GlyphIcon.None && !String.IsNullOrEmpty(Text)) extra += 18;
                else if (icon != GlyphIcon.None) return new Size(Math.Max(MinimumSize.Width, 30), Math.Max(MinimumSize.Height, 30));
                if (dotColor.HasValue) extra += 10;
                return new Size(Math.Max(MinimumSize.Width, baseSize.Width + extra), Math.Max(MinimumSize.Height, baseSize.Height));
            }

            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovered = true; Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovered = down = false; Invalidate(); }
            protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); down = e.Button == MouseButtons.Left; Invalidate(); }
            protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); down = false; Invalidate(); }
            protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
            protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
            protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Cursor = Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Parent == null ? Background : Parent.BackColor);
                var r = new Rectangle(0, 0, Width - 1, Height - 1);
                if (r.Width < 6 || r.Height < 6) return;

                Color fillColor, edgeColor, textColor;
                if (!Enabled)
                {
                    fillColor = tone == ButtonTone.Ghost ? Color.Transparent : Panel;
                    edgeColor = tone == ButtonTone.Ghost ? Color.Transparent : Border;
                    textColor = Color.FromArgb(88, 100, 114);
                }
                else if (tone == ButtonTone.Primary)
                {
                    fillColor = down ? Color.FromArgb(212, 152, 64) : hovered ? AccentHover : Accent;
                    edgeColor = Focused ? Ink : fillColor;
                    textColor = AccentInk;
                }
                else if (active || tone == ButtonTone.AccentSoft)
                {
                    fillColor = down ? Color.FromArgb(62, 48, 30) : hovered ? Color.FromArgb(54, 42, 26) : AccentSoft;
                    edgeColor = Focused ? AccentHover : AccentBorder;
                    textColor = Accent;
                }
                else if (tone == ButtonTone.MintSoft)
                {
                    fillColor = down ? Color.FromArgb(24, 58, 46) : hovered ? Color.FromArgb(26, 56, 46) : MintSoft;
                    edgeColor = Focused ? Mint : MintBorder;
                    textColor = Mint;
                }
                else if (tone == ButtonTone.Ghost)
                {
                    fillColor = down ? Pressed : hovered ? Raised : Color.Transparent;
                    edgeColor = Focused ? Accent : hovered ? Border : Color.Transparent;
                    textColor = hovered ? Ink : InkSoft;
                }
                else
                {
                    fillColor = down ? Pressed : hovered ? Hover : Raised;
                    edgeColor = Focused ? Accent : hovered ? BorderStrong : Border;
                    textColor = ForeColor;
                }

                if (fillColor.A > 0 || edgeColor.A > 0)
                {
                    using (var path = Rounded(r, radius))
                    {
                        if (fillColor.A > 0)
                            using (var fill = new SolidBrush(fillColor)) g.FillPath(fill, path);
                        if (edgeColor.A > 0)
                            using (var stroke = new Pen(edgeColor)) g.DrawPath(stroke, path);
                    }
                }

                string label = Text ?? "";
                bool hasText = label.Length > 0;
                float cy = Height / 2f;
                const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;

                if (icon != GlyphIcon.None && !hasText)
                {
                    DrawIcon(g, icon, Width / 2f, cy, textColor);
                    return;
                }

                int textWidth = hasText ? TextRenderer.MeasureText(g, label, Font, new Size(Width, Height), flags).Width : 0;
                int contentWidth = textWidth + (icon != GlyphIcon.None ? 17 : 0) + (dotColor.HasValue ? 10 : 0);
                int x = Math.Max(6, (Width - contentWidth) / 2);

                if (dotColor.HasValue)
                {
                    using (var dot = new SolidBrush(Enabled ? dotColor.Value : Muted))
                        g.FillEllipse(dot, x, cy - 2.5f, 5f, 5f);
                    x += 10;
                }
                if (icon != GlyphIcon.None)
                {
                    DrawIcon(g, icon, x + 6f, cy, textColor, 1.3f);
                    x += 17;
                }
                if (hasText)
                {
                    int avail = Math.Max(1, Width - x - 5);
                    TextRenderer.DrawText(g, label, Font, new Rectangle(x, 0, avail, Height), textColor, flags | TextFormatFlags.EndEllipsis);
                }
            }

            internal static GraphicsPath Rounded(Rectangle r, int radius)
            {
                var path = new GraphicsPath();
                if (r.Width <= 0 || r.Height <= 0) { path.AddRectangle(r); return path; }
                int d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
                if (d < 2) { path.AddRectangle(r); return path; }
                path.AddArc(r.X, r.Y, d, d, 180, 90);
                path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
                path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
                path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
                path.CloseFigure();
                return path;
            }
        }

        internal sealed class Glyph : Control
        {
            internal Glyph(int size = 34)
            {
                Size = new Size(size, size);
                Margin = new Padding(0, 0, 10, 0);
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.Clear(Parent == null ? Background : Parent.BackColor);
                BrandMark.Paint(e.Graphics, ClientRectangle, true);
            }
        }

        internal sealed class InputFrame : Panel
        {
            private readonly TextBox entry;
            private readonly GlyphIcon icon;
            private bool hover;

            internal InputFrame(TextBox entry, GlyphIcon icon)
            {
                this.entry = entry;
                this.icon = icon;
                BackColor = Panel;
                Padding = new Padding(icon == GlyphIcon.None ? 10 : 30, 6, 8, 5);
                Height = Math.Max(30, entry.PreferredHeight + 12);
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
                entry.GotFocus += delegate { Invalidate(); };
                entry.LostFocus += delegate { Invalidate(); };
                entry.MouseEnter += delegate { hover = true; Invalidate(); };
                entry.MouseLeave += delegate { hover = false; Invalidate(); };
            }

            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
            protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); entry.Focus(); }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Parent == null ? Panel : Parent.BackColor);
                if (Width < 6 || Height < 6) return;
                Color edge = entry.Focused ? Accent : hover ? BorderStrong : Border;
                using (var path = Button.Rounded(new Rectangle(0, 0, Width - 1, Height - 1), 7))
                using (var fill = new SolidBrush(Void))
                using (var pen = new Pen(edge))
                {
                    g.FillPath(fill, path);
                    g.DrawPath(pen, path);
                }
                if (icon != GlyphIcon.None)
                    DrawIcon(g, icon, 15f, Height / 2f, entry.Focused ? Accent : Muted, 1.25f);
            }
        }

        internal sealed class CoordinateBar : Control
        {
            private PositionFix fix;
            private bool outOfBounds;
            private readonly Font digits = Mono(9.25f, FontStyle.Regular);
            private readonly Font labels = Face(7.5f, FontStyle.Bold);
            private readonly Font small = Mono(8f, FontStyle.Regular);

            public CoordinateBar()
            {
                Dock = DockStyle.Bottom;
                Height = 34;
                Margin = Padding.Empty;
                BackColor = Panel;
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
            }

            public void SetFix(PositionFix value)
            {
                SetFix(value, false);
            }

            public void SetFix(PositionFix value, bool isOutOfBounds)
            {
                if (fix != value || outOfBounds != isOutOfBounds)
                {
                    fix = value;
                    outOfBounds = isOutOfBounds;
                    Invalidate();
                }
            }

            private static string CompassLabel(double fx, double fz)
            {
                // World +Z is North, +X is East in Tarkov map space.
                double deg = Math.Atan2(fx, fz) * (180.0 / Math.PI);
                if (deg < 0) deg += 360.0;
                string[] dirs = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
                string cardinal = dirs[(int)Math.Floor((deg + 22.5) / 45.0) % 8];
                return String.Format(CultureInfo.InvariantCulture, "{0} {1:000}°", cardinal, Math.Round(deg) % 360);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Panel);
                using (var topRule = new Pen(Border))
                    g.DrawLine(topRule, 0, 0, Width, 0);

                if (Width < 160) return;

                Color dotColor = fix == null ? Muted : outOfBounds ? Accent : Mint;
                if (fix != null)
                {
                    using (var halo = new SolidBrush(Color.FromArgb(46, dotColor)))
                        g.FillEllipse(halo, 10, Height / 2f - 6, 12, 12);
                }
                using (var dot = new SolidBrush(dotColor))
                    g.FillEllipse(dot, 13, Height / 2f - 3, 6, 6);

                bool showFullBadge = Width >= 540;
                bool showBearing = Width >= 430 && fix != null && fix.HasDirection;
                bool showTime = Width >= 650 && fix != null;

                int x = 26;
                string statusTag = fix == null ? "待机" : outOfBounds ? "越界" : "快照";
                int tagW = showFullBadge ? 42 : 34;
                TextRenderer.DrawText(g, statusTag, labels, new Rectangle(x, 0, tagW, Height), dotColor,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                x += tagW;

                int rightReserve = 12;
                if (showTime) rightReserve += 108;
                if (showBearing) rightReserve += 98;

                int coordTotal = Math.Max(90, Width - x - rightReserve);
                int cellW = coordTotal / 3;
                string[] axes = { "X", "Y", "Z" };
                double[] values = fix == null ? null : new[] { fix.X, fix.Y, fix.Z };
                using (var divider = new Pen(Border))
                {
                    for (int i = 0; i < 3; i++, x += cellW)
                    {
                        g.DrawLine(divider, x, 9, x, Height - 9);
                        TextRenderer.DrawText(g, axes[i], labels, new Rectangle(x + 9, 0, 14, Height), Accent,
                            TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                        string val = values == null ? "—" : values[i].ToString("0.00", CultureInfo.InvariantCulture);
                        TextRenderer.DrawText(g, val, digits, new Rectangle(x + 23, 0, Math.Max(8, cellW - 26), Height),
                            fix == null ? Muted : Ink,
                            TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                    }

                    int rx = Width - 12;
                    if (showTime)
                    {
                        string ts = fix.ObservedUtc.ToLocalTime().ToString("MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                        TextRenderer.DrawText(g, ts, small, new Rectangle(rx - 98, 0, 98, Height), Muted,
                            TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                        rx -= 106;
                        g.DrawLine(divider, rx, 9, rx, Height - 9);
                        rx -= 6;
                    }
                    if (showBearing)
                    {
                        string bearing = CompassLabel(fix.ForwardX, fix.ForwardZ);
                        TextRenderer.DrawText(g, "朝向", labels, new Rectangle(rx - 86, 0, 30, Height), Muted,
                            TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                        TextRenderer.DrawText(g, bearing, digits, new Rectangle(rx - 56, 0, 56, Height), Mint,
                            TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                    }
                }
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) { digits.Dispose(); labels.Dispose(); small.Dispose(); }
                base.Dispose(disposing);
            }
        }

        internal sealed class Toggle : CheckBox
        {
            private bool hovered;
            internal Toggle()
            {
                Appearance = Appearance.Button;
                FlatStyle = FlatStyle.Flat;
                FlatAppearance.BorderSize = 0;
                AutoSize = false;
                Size = new Size(64, 30);
                Margin = new Padding(2, 1, 2, 1);
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint, true);
                Cursor = Cursors.Hand;
            }
            protected override void OnCheckedChanged(EventArgs e) { base.OnCheckedChanged(e); Invalidate(); }
            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovered = true; Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovered = false; Invalidate(); }
            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Parent == null ? Panel : Parent.BackColor);
                Color fillColor = Checked ? (hovered ? Color.FromArgb(26, 56, 46) : MintSoft) : (hovered ? Hover : Raised);
                Color edgeColor = Focused ? Mint : Checked ? MintBorder : hovered ? BorderStrong : Border;
                using (var pill = Button.Rounded(new Rectangle(0, 0, Width - 1, Height - 1), 7))
                using (var brush = new SolidBrush(fillColor))
                using (var border = new Pen(edgeColor))
                {
                    g.FillPath(brush, pill);
                    g.DrawPath(border, pill);
                }
                using (var dot = new SolidBrush(Checked ? Mint : Muted))
                    g.FillEllipse(dot, 10, Height / 2f - 2.5f, 5, 5);
                TextRenderer.DrawText(g, Text, Font, new Rectangle(21, 0, Width - 25, Height), Checked ? Mint : InkSoft,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            }
        }

        internal sealed class SwitchBox : CheckBox
        {
            private bool hovered;
            internal SwitchBox()
            {
                AutoSize = false;
                Height = 26;
                Width = 188;
                Cursor = Cursors.Hand;
                ForeColor = InkSoft;
                Margin = new Padding(8, 2, 4, 2);
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint, true);
            }

            public override Size GetPreferredSize(Size proposedSize)
            {
                Size textSize = TextRenderer.MeasureText(Text ?? "", Font);
                return new Size(38 + textSize.Width + 4, 26);
            }

            protected override void OnTextChanged(EventArgs e)
            {
                base.OnTextChanged(e);
                Width = GetPreferredSize(Size.Empty).Width;
                Invalidate();
            }

            protected override void OnFontChanged(EventArgs e)
            {
                base.OnFontChanged(e);
                Width = GetPreferredSize(Size.Empty).Width;
                Invalidate();
            }

            protected override void OnCheckedChanged(EventArgs e) { base.OnCheckedChanged(e); Invalidate(); }
            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovered = true; Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovered = false; Invalidate(); }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Parent == null ? Panel : Parent.BackColor);
                float trackW = 30f, trackH = 16f;
                float ty = (Height - trackH) / 2f;
                var trackRect = new Rectangle(0, (int)Math.Round(ty), (int)trackW, (int)trackH);
                Color trackBg = Checked ? MintSoft : Void;
                Color trackEdge = Focused ? Accent : Checked ? Mint : hovered ? BorderStrong : Border;
                using (var track = Button.Rounded(trackRect, 8))
                using (var fill = new SolidBrush(trackBg))
                using (var pen = new Pen(trackEdge, 1.2f))
                {
                    g.FillPath(fill, track);
                    g.DrawPath(pen, track);
                }
                float knobD = 10f;
                float kx = Checked ? trackW - knobD - 3.5f : 3.5f;
                float ky = ty + (trackH - knobD) / 2f;
                using (var knob = new SolidBrush(Checked ? Mint : Muted))
                    g.FillEllipse(knob, kx, ky, knobD, knobD);

                TextRenderer.DrawText(g, Text, Font, new Rectangle(37, 0, Math.Max(1, Width - 38), Height),
                    Checked ? Ink : InkSoft,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            }
        }

        internal sealed class MenuRenderer : ToolStripProfessionalRenderer
        {
            internal MenuRenderer() : base(new MenuColors()) { RoundedEdges = false; }

            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
            {
                using (var bg = new SolidBrush(Panel))
                    e.Graphics.FillRectangle(bg, e.AffectedBounds);
            }

            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
            {
                var r = new Rectangle(0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
                using (var pen = new Pen(BorderStrong))
                    e.Graphics.DrawRectangle(pen, r);
            }

            protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
            {
                if (!e.Item.Enabled) return;
                if (!e.Item.Selected) return;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var r = new Rectangle(4, 1, e.Item.Width - 9, e.Item.Height - 3);
                using (var path = Button.Rounded(r, 5))
                using (var fill = new SolidBrush(Raised))
                    e.Graphics.FillPath(fill, path);
            }

            protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var box = new Rectangle(e.ImageRectangle.Left + 2, e.ImageRectangle.Top + 2, 16, 16);
                using (var path = Button.Rounded(box, 4))
                using (var fill = new SolidBrush(MintSoft))
                using (var edge = new Pen(MintBorder))
                {
                    e.Graphics.FillPath(fill, path);
                    e.Graphics.DrawPath(edge, path);
                }
                using (var check = new Pen(Mint, 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                {
                    e.Graphics.DrawLines(check, new[] {
                        new PointF(box.Left + 4, box.Top + 8.5f),
                        new PointF(box.Left + 7, box.Top + 11.5f),
                        new PointF(box.Left + 12, box.Top + 5f)
                    });
                }
            }

            protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
            {
                int y = e.Item.Height / 2;
                using (var pen = new Pen(Border))
                    e.Graphics.DrawLine(pen, 10, y, e.Item.Width - 10, y);
            }

            protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
            {
                e.ArrowColor = Muted;
                base.OnRenderArrow(e);
            }

            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            {
                e.TextColor = !e.Item.Enabled ? Muted : e.Item.Selected ? Ink : InkSoft;
                base.OnRenderItemText(e);
            }
        }

        internal sealed class MenuColors : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground { get { return Panel; } }
            public override Color ImageMarginGradientBegin { get { return Panel; } }
            public override Color ImageMarginGradientMiddle { get { return Panel; } }
            public override Color ImageMarginGradientEnd { get { return Panel; } }
            public override Color MenuItemSelected { get { return Raised; } }
            public override Color MenuItemBorder { get { return BorderStrong; } }
            public override Color MenuBorder { get { return BorderStrong; } }
            public override Color SeparatorDark { get { return Border; } }
            public override Color SeparatorLight { get { return Panel; } }
            public override Color CheckBackground { get { return MintSoft; } }
            public override Color CheckSelectedBackground { get { return MintSoft; } }
            public override Color CheckPressedBackground { get { return MintSoft; } }
        }
    }
}
