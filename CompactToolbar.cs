using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TarkovLocator
{
    /// <summary>Single-line controls for the compact map. The owner is responsible for changing application state.</summary>
    public sealed class CompactToolbar : UserControl
    {
        private readonly ToolTip tips = new ToolTip { ShowAlways = true, InitialDelay = 250, ReshowDelay = 100 };
        private readonly Font face = DesktopStyle.Face(9);
        private readonly ToolButton map, pin, pass, center, expand;
        private string recoveryText = "Ctrl+Alt+L 恢复";
        private string floorText;
        public void SetRecoveryKey(string text) { recoveryText = text ?? "系统托盘恢复"; }
        public void SetFloor(string text) { floorText = text; }

        public event EventHandler MapClicked;
        public event EventHandler TopClicked;
        public event EventHandler PassThroughClicked;
        public event EventHandler CenterClicked;
        public event EventHandler ExpandClicked;
        /// <summary>Raised on a left mouse down over the grab handle or other non-button space.</summary>
        public event MouseEventHandler DragRequested;

        public CompactToolbar()
        {
            BackColor = DesktopStyle.Panel;
            ForeColor = DesktopStyle.Ink;
            Font = face;
            Cursor = Cursors.SizeAll;
            Size = new Size(390, 34);
            Margin = Padding.Empty;
            TabStop = false;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

            map = Make(Symbol.Map, "选择地图", 0, delegate { Raise(MapClicked); });
            pin = Make(Symbol.Pin, "切换窗口置顶", 1, delegate { Raise(TopClicked); });
            pass = Make(Symbol.Pass, "切换鼠标穿透，Ctrl+Alt+L 恢复", 2, delegate { Raise(PassThroughClicked); });
            center = Make(Symbol.Center, "地图回中", 3, delegate { Raise(CenterClicked); });
            expand = Make(Symbol.Expand, "展开完整窗口", 4, delegate { Raise(ExpandClicked); });
            UpdateState(null, false, false, false);
        }

        public void UpdateState(string mapText, bool top, bool passthrough, bool hasFix)
        {
            string name = String.IsNullOrWhiteSpace(mapText) ? "地图" : mapText.Trim();
            map.Text = name;
            map.AccessibleName = "选择地图，当前：" + name;
            pin.SetActive(top);
            pass.SetActive(passthrough);
            center.Enabled = hasFix;

            tips.SetToolTip(map, "选择地图 · " + name + (String.IsNullOrWhiteSpace(floorText) ? "" : "\n" + floorText + "\n右键工具栏切换楼层"));
            string pinTip = top ? "置顶已开启，点击关闭" : "置顶已关闭，点击开启";
            string passTip = (passthrough ? "鼠标穿透已开启 · " : "开启鼠标穿透 · ") + recoveryText;
            pin.AccessibleName = pinTip;
            pass.AccessibleName = passTip;
            tips.SetToolTip(pin, pinTip);
            tips.SetToolTip(pass, passTip);
            tips.SetToolTip(center, hasFix ? "回中到截图位置" : "暂无截图位置");
        }

        public override Size GetPreferredSize(Size proposedSize)
        {
            return new Size(proposedSize.Width > 0 ? proposedSize.Width : 390, 34);
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (expand == null) return;

            var area = ClientRectangle;
            int left = area.Left + 18, right = area.Right - 4;
            int y = area.Top + 3, h = Math.Max(0, area.Height - 6);
            const int gap = 4;
            bool showLabels = area.Width >= 290;
            pin.ShowCaption = pass.ShowCaption = center.ShowCaption = expand.ShowCaption = showLabels;
            int pinWidth = showLabels ? 52 : 28;
            int passWidth = showLabels ? 55 : 28;
            int rightWidth = showLabels ? 52 : 28;
            expand.SetBounds(right - rightWidth, y, rightWidth, h); right -= rightWidth + gap;
            center.SetBounds(right - rightWidth, y, rightWidth, h); right -= rightWidth + gap;
            pass.SetBounds(right - passWidth, y, passWidth, h); right -= passWidth + gap;
            pin.SetBounds(right - pinWidth, y, pinWidth, h); right -= pinWidth + gap;
            map.SetBounds(left, y, Math.Max(0, right - left), h);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var pen = new Pen(DesktopStyle.Border))
                e.Graphics.DrawLine(pen, 0, ClientSize.Height - 1, ClientSize.Width, ClientSize.Height - 1);
            using (var fill = new SolidBrush(DesktopStyle.Muted))
                for (int row = 0; row < 3; row++)
                    for (int col = 0; col < 2; col++)
                        e.Graphics.FillEllipse(fill, 5 + col * 4, (ClientSize.Height - 10) / 2 + row * 4, 2, 2);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                MouseEventHandler request = DragRequested;
                if (request != null) request(this, e);
            }
        }

        private ToolButton Make(Symbol symbol, string description, int index, EventHandler handler)
        {
            var button = new ToolButton(symbol) { AccessibleName = description, TabIndex = index, Font = face };
            button.Click += handler;
            tips.SetToolTip(button, description);
            Controls.Add(button);
            return button;
        }

        private void Raise(EventHandler handler)
        {
            if (handler != null) handler(this, EventArgs.Empty);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) tips.Dispose();
            base.Dispose(disposing);
            if (disposing) face.Dispose();
        }

        private enum Symbol { Map, Pin, Pass, Center, Expand }

        private sealed class ToolButton : Button
        {
            private readonly Symbol symbol;
            private bool active, hover, pressed, showCaption = true;

            public ToolButton(Symbol symbol)
            {
                this.symbol = symbol;
                FlatStyle = FlatStyle.Flat;
                FlatAppearance.BorderSize = 0;
                UseMnemonic = false;
                Cursor = Cursors.Hand;
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            }

            public bool ShowCaption
            {
                set { if (value != showCaption) { showCaption = value; Invalidate(); } }
            }

            public void SetActive(bool value)
            {
                if (value != active) { active = value; Invalidate(); }
            }

            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; pressed = false; Invalidate(); }
            protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); pressed = e.Button == MouseButtons.Left; Invalidate(); }
            protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); pressed = false; Invalidate(); }
            protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
            protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.Clear(DesktopStyle.Panel);
                if (Width < 12 || Height < 12) return;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                Color ink = !Enabled ? DesktopStyle.Muted : active ? DesktopStyle.Accent : DesktopStyle.Ink;
                Color bg = active ? Color.FromArgb(53, 43, 80) : DesktopStyle.Raised;
                if (Enabled && (hover || pressed))
                    bg = pressed ? DesktopStyle.Background : active ? Color.FromArgb(68, 55, 103) : Color.FromArgb(40, 47, 63);
                Color border = Focused ? DesktopStyle.Accent : active ? Color.FromArgb(99, 78, 146) : DesktopStyle.Border;

                using (var path = DesktopStyle.Button.Rounded(new Rectangle(0, 0, Width - 1, Height - 1), 6))
                using (var brush = new SolidBrush(bg))
                using (var stroke = new Pen(border))
                {
                    g.FillPath(brush, path);
                    g.DrawPath(stroke, path);
                }

                const TextFormatFlags format = TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
                if (symbol == Symbol.Map)
                {
                    if (Width > 27)
                        TextRenderer.DrawText(g, Text, Font, new Rectangle(8, 0, Width - 28, Height), ink, format | TextFormatFlags.EndEllipsis);
                    using (var pen = Stroke(ink))
                    {
                        float x = Width - 11, y = Height / 2f;
                        g.DrawLines(pen, new[] { new PointF(x - 3, y - 1.5f), new PointF(x, y + 1.5f), new PointF(x + 3, y - 1.5f) });
                    }
                }
                else
                {
                    float x = showCaption ? 12f : (Width - 1) / 2f;
                    DrawIcon(g, x, (Height - 1) / 2f, ink);
                    if (showCaption)
                    {
                        string label = symbol == Symbol.Pin ? "置顶" : symbol == Symbol.Pass ? "穿透" : symbol == Symbol.Center ? "回中" : "展开";
                        TextRenderer.DrawText(g, label, Font, new Rectangle(22, 0, Width - 24, Height), ink, format);
                    }
                }
            }

            private void DrawIcon(Graphics g, float x, float y, Color ink)
            {
                using (var pen = Stroke(ink))
                {
                    if (symbol == Symbol.Pin)
                    {
                        g.DrawLines(pen, new[] { new PointF(x - 3, y - 5), new PointF(x + 3, y - 5), new PointF(x + 2, y - 1), new PointF(x + 4, y + 1), new PointF(x + 4, y + 2), new PointF(x - 4, y + 2), new PointF(x - 4, y + 1), new PointF(x - 2, y - 1), new PointF(x - 3, y - 5) });
                        g.DrawLine(pen, x, y + 2, x, y + 6);
                    }
                    else if (symbol == Symbol.Pass)
                    {
                        g.DrawLines(pen, new[] { new PointF(x - 4, y - 5), new PointF(x - 4, y + 4), new PointF(x - 1, y + 2), new PointF(x + 1, y + 6), new PointF(x + 3, y + 5), new PointF(x + 1, y + 1), new PointF(x + 5, y + 1), new PointF(x - 4, y - 5) });
                    }
                    else if (symbol == Symbol.Center)
                    {
                        g.DrawEllipse(pen, x - 3.5f, y - 3.5f, 7, 7);
                        g.DrawLine(pen, x - 6, y, x - 3.5f, y);
                        g.DrawLine(pen, x + 3.5f, y, x + 6, y);
                        g.DrawLine(pen, x, y - 6, x, y - 3.5f);
                        g.DrawLine(pen, x, y + 3.5f, x, y + 6);
                    }
                    else
                    {
                        g.DrawLines(pen, new[] { new PointF(x - 5, y + 1), new PointF(x - 5, y + 5), new PointF(x + 4, y + 5), new PointF(x + 4, y + 1) });
                        g.DrawLines(pen, new[] { new PointF(x + 1, y - 5), new PointF(x + 5, y - 5), new PointF(x + 5, y - 1) });
                        g.DrawLine(pen, x + 5, y - 5, x - 1, y + 1);
                    }
                }
            }

            private static Pen Stroke(Color color)
            {
                return new Pen(color, 1.3f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            }
        }
    }
}
