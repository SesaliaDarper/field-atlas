using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TarkovLocator
{
    internal static class DesktopStyle
    {
        internal static readonly Color Background = Color.FromArgb(17, 21, 27);
        internal static readonly Color Panel = Color.FromArgb(24, 31, 41);
        internal static readonly Color Raised = Color.FromArgb(34, 43, 54);
        internal static readonly Color Border = Color.FromArgb(53, 64, 79);
        internal static readonly Color Ink = Color.FromArgb(237, 240, 248);
        internal static readonly Color Muted = Color.FromArgb(160, 170, 193);
        internal static readonly Color Accent = Color.FromArgb(246, 190, 101);
        internal static readonly Color Mint = Color.FromArgb(139, 233, 191);
        internal static Font Face(float size, FontStyle style = FontStyle.Regular) { return new Font("Microsoft YaHei UI", size, style); }

        internal static Label Caption(string text, Color color, bool strong = false)
        {
            var label = new Label { Text = text, ForeColor = color, AutoSize = true, Margin = new Padding(0, 0, 8, 0), UseMnemonic = false };
            if (strong) label.Font = Face(9, FontStyle.Bold);
            return label;
        }

        internal static void ThemeInput(TextBox input) { input.BackColor = Background; input.ForeColor = Ink; input.BorderStyle = BorderStyle.FixedSingle; }

        internal sealed class Button : System.Windows.Forms.Button
        {
            private bool hovered, down, active;
            internal bool Active { get { return active; } set { active = value; Invalidate(); } }
            internal Button(string text, EventHandler action)
            {
                Text = text; AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
                MinimumSize = new Size(36, 30); Padding = new Padding(6, 1, 6, 1); Margin = new Padding(2, 1, 2, 3);
                ForeColor = Ink; BackColor = Panel; FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0; UseMnemonic = false;
                SetStyle(ControlStyles.OptimizedDoubleBuffer, true); Click += action;
            }
            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovered = true; Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovered = down = false; Invalidate(); }
            protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); down = e.Button == MouseButtons.Left; Invalidate(); }
            protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); down = false; Invalidate(); }
            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.Clear(Parent == null ? Background : Parent.BackColor);
                var r = new Rectangle(0, 0, Width - 1, Height - 1);
                if (r.Width < 8 || r.Height < 8) return;
                using (var path = Rounded(r, 8))
                using (var fill = new SolidBrush(active ? down ? Color.FromArgb(90, 65, 40) : hovered ? Color.FromArgb(79, 58, 36) : Color.FromArgb(63, 48, 33) : down ? Background : hovered ? Color.FromArgb(43, 54, 68) : Raised))
                using (var stroke = new Pen(Focused ? Accent : active ? Color.FromArgb(127, 93, 54) : Border))
                {
                    e.Graphics.FillPath(fill, path); e.Graphics.DrawPath(stroke, path);
                }
                TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, !Enabled ? Muted : active ? Accent : ForeColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }
            internal static GraphicsPath Rounded(Rectangle r, int radius)
            {
                int d = radius * 2; var path = new GraphicsPath();
                path.AddArc(r.X, r.Y, d, d, 180, 90); path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
                path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
                path.CloseFigure(); return path;
            }
        }

        internal sealed class Glyph : Control
        {
            internal Glyph() { Size = new Size(44, 44); Margin = new Padding(0, 2, 12, 0); SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); }
            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.Clear(Parent == null ? Background : Parent.BackColor);
                BrandMark.Paint(e.Graphics, ClientRectangle, true);
            }
        }

        internal sealed class CoordinateBar : Control
        {
            private PositionFix fix;
            private readonly Font digits = new Font("Consolas", 10f, FontStyle.Regular);
            private readonly Font labels = Face(8, FontStyle.Bold);
            public CoordinateBar() { Dock = DockStyle.Top; Height = 44; Margin = Padding.Empty; BackColor = Panel; SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); }
            public void SetFix(PositionFix value) { if (fix != value) { fix = value; Invalidate(); } }
            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                using (var line = new Pen(Border)) e.Graphics.DrawLine(line, 0, 0, Width, 0);
                if (Width < 135) return;
                int nameW = Width >= 420 ? 104 : 69;
                int cellW = Math.Max(6, (Width - nameW - 13) / 3), x = nameW;
                using (var dot = new SolidBrush(fix == null ? Muted : Mint)) e.Graphics.FillEllipse(dot, 13, Height / 2 - 3, 6, 6);
                TextRenderer.DrawText(e.Graphics, Width >= 420 ? "快照坐标" : "快照", labels, new Rectangle(25, 0, nameW - 27, Height), Muted, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                string[] axes = { "X", "Y", "Z" };
                double[] values = fix == null ? null : new[] { fix.X, fix.Y, fix.Z };
                for (int i = 0; i < 3; i++, x += cellW)
                {
                    using (var line = new Pen(Border)) e.Graphics.DrawLine(line, x, 11, x, Height - 10);
                    TextRenderer.DrawText(e.Graphics, axes[i], labels, new Rectangle(x + 8, 0, 14, Height), Accent, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                    string value = values == null ? "—" : values[i].ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
                    TextRenderer.DrawText(e.Graphics, value, digits, new Rectangle(x + 23, 0, Math.Max(5, cellW - 25), Height), Ink, TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                }
            }
            protected override void Dispose(bool disposing) { if (disposing) { digits.Dispose(); labels.Dispose(); } base.Dispose(disposing); }
        }

        internal sealed class Toggle : CheckBox
        {
            internal Toggle()
            {
                Appearance = Appearance.Button; FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0;
                AutoSize = false; Size = new Size(62, 30); Margin = new Padding(2, 1, 2, 3);
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); Cursor = Cursors.Hand;
            }
            protected override void OnCheckedChanged(EventArgs e) { base.OnCheckedChanged(e); Invalidate(); }
            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.Clear(Parent == null ? Panel : Parent.BackColor);
                using (var pill = Button.Rounded(new Rectangle(1, 1, Width - 3, Height - 3), 7))
                using (var brush = new SolidBrush(Checked ? Color.FromArgb(40, 49, 54) : Panel))
                using (var border = new Pen(Focused ? Mint : Border))
                { e.Graphics.FillPath(brush, pill); e.Graphics.DrawPath(border, pill); }
                using (var dot = new SolidBrush(Checked ? Mint : Muted)) e.Graphics.FillEllipse(dot, 9, Height / 2 - 2.5f, 5, 5);
                TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(20, 0, Width - 23, Height), Checked ? Ink : Muted, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }

        internal sealed class MenuColors : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground { get { return Panel; } }
            public override Color ImageMarginGradientBegin { get { return Panel; } }
            public override Color ImageMarginGradientMiddle { get { return Panel; } }
            public override Color ImageMarginGradientEnd { get { return Panel; } }
            public override Color MenuItemSelected { get { return Raised; } }
            public override Color MenuItemBorder { get { return Border; } }
            public override Color MenuBorder { get { return Border; } }
            public override Color SeparatorDark { get { return Border; } }
            public override Color SeparatorLight { get { return Panel; } }
            public override Color CheckBackground { get { return Color.FromArgb(106, 74, 44); } }
            public override Color CheckSelectedBackground { get { return Color.FromArgb(132, 94, 54); } }
            public override Color CheckPressedBackground { get { return Color.FromArgb(106, 74, 44); } }
        }
    }
}
