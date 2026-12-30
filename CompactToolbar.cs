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
        private readonly Font face = DesktopStyle.Face(8.5f);
        private readonly Font floorFont = DesktopStyle.Face(7.25f, FontStyle.Bold);
        private readonly ToolButton map, pin, pass, center, expand;
        private string recoveryText = "Ctrl+Alt+L 恢复";
        private string floorText;
        private bool isPassThrough;

        public void SetRecoveryKey(string text) { recoveryText = text ?? "系统托盘恢复"; }
        public void SetFloor(string text)
        {
            floorText = text;
            map.FloorBadge = ShortFloor(text);
            map.Invalidate();
        }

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
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);

            map = Make(Symbol.Map, "选择地图", 0, delegate { Raise(MapClicked); });
            map.FloorFont = floorFont;
            pin = Make(Symbol.Pin, "切换窗口置顶", 1, delegate { Raise(TopClicked); });
            pass = Make(Symbol.Pass, "切换鼠标穿透，Ctrl+Alt+L 恢复", 2, delegate { Raise(PassThroughClicked); });
            center = Make(Symbol.Center, "地图回中", 3, delegate { Raise(CenterClicked); });
            expand = Make(Symbol.Expand, "展开完整窗口", 4, delegate { Raise(ExpandClicked); });
            UpdateState(null, false, false, false);
        }

        private static string ShortFloor(string name)
        {
            if (String.IsNullOrWhiteSpace(name)) return null;
            string s = name.Trim();
            if (s.Length <= 3) return s;
            if (s.Contains("地下")) return "B1";
            if (s.Contains("三层") || s.Contains("3")) return "3F";
            if (s.Contains("二层") || s.Contains("2")) return "2F";
            if (s.Contains("一层") || s.Contains("1")) return "1F";
            if (s.Contains("主") || s.Contains("地面")) return null;
            return s.Substring(0, 2);
        }

        public void UpdateState(string mapText, bool top, bool passthrough, bool hasFix)
        {
            string name = String.IsNullOrWhiteSpace(mapText) ? "地图" : mapText.Trim();
            isPassThrough = passthrough;
            map.Text = name;
            map.AccessibleName = "选择地图，当前：" + name;
            pin.SetActive(top);
            pass.SetActive(passthrough);
            center.Enabled = hasFix;

            tips.SetToolTip(map, "选择地图 · " + name + (String.IsNullOrWhiteSpace(floorText) ? "" : "\n楼层：" + floorText + "\n右键工具栏切换楼层"));
            string pinTip = top ? "置顶已开启，点击关闭" : "置顶已关闭，点击开启";
            string passTip = (passthrough ? "鼠标穿透已开启 · " : "开启鼠标穿透 · ") + recoveryText;
            pin.AccessibleName = pinTip;
            pass.AccessibleName = passTip;
            tips.SetToolTip(pin, pinTip);
            tips.SetToolTip(pass, passTip);
            tips.SetToolTip(center, hasFix ? "回中到截图位置" : "暂无截图位置");
            Invalidate();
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
            int left = area.Left + 17, right = area.Right - 4;
            int y = area.Top + 4, h = Math.Max(0, area.Height - 8);
            const int gap = 3;
            bool showLabels = area.Width >= 325;
            pin.ShowCaption = pass.ShowCaption = center.ShowCaption = expand.ShowCaption = showLabels;
            int btnW = showLabels ? 50 : 28;
            int passW = showLabels ? 50 : 28;
            expand.SetBounds(right - btnW, y, btnW, h); right -= btnW + gap;
            center.SetBounds(right - btnW, y, btnW, h); right -= btnW + gap;
            pass.SetBounds(right - passW, y, passW, h); right -= passW + gap;
            pin.SetBounds(right - btnW, y, btnW, h); right -= btnW + gap;
            map.SetBounds(left, y, Math.Max(0, right - left), h);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(DesktopStyle.Panel);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color accentLine = isPassThrough ? DesktopStyle.Mint : DesktopStyle.Border;
            using (var pen = new Pen(accentLine, isPassThrough ? 1.5f : 1f))
                g.DrawLine(pen, 0, ClientSize.Height - 1, ClientSize.Width, ClientSize.Height - 1);

            using (var fill = new SolidBrush(DesktopStyle.Muted))
            {
                int startY = (ClientSize.Height - 10) / 2;
                for (int row = 0; row < 3; row++)
                    for (int col = 0; col < 2; col++)
                        g.FillEllipse(fill, 5 + col * 4, startY + row * 4, 2f, 2f);
            }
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
            if (disposing) { face.Dispose(); floorFont.Dispose(); }
        }

        private enum Symbol { Map, Pin, Pass, Center, Expand }

        private sealed class ToolButton : Button
        {
            private readonly Symbol symbol;
            private bool active, hover, pressed, showCaption = true;
            public string FloorBadge;
            public Font FloorFont;

            public ToolButton(Symbol symbol)
            {
                this.symbol = symbol;
                FlatStyle = FlatStyle.Flat;
                FlatAppearance.BorderSize = 0;
                UseMnemonic = false;
                Cursor = Cursors.Hand;
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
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

                bool isPassActive = active && symbol == Symbol.Pass;
                Color ink = !Enabled ? Color.FromArgb(88, 100, 114)
                    : isPassActive ? DesktopStyle.Mint
                    : active ? DesktopStyle.Accent
                    : hover ? DesktopStyle.Ink
                    : DesktopStyle.InkSoft;

                Color bg = isPassActive ? DesktopStyle.MintSoft
                    : active ? DesktopStyle.AccentSoft
                    : symbol == Symbol.Map ? DesktopStyle.Void
                    : DesktopStyle.Raised;

                if (Enabled && (hover || pressed))
                {
                    if (pressed) bg = DesktopStyle.Pressed;
                    else if (isPassActive) bg = Color.FromArgb(26, 56, 46);
                    else if (active) bg = Color.FromArgb(54, 42, 26);
                    else bg = DesktopStyle.Hover;
                }

                Color border = Focused ? DesktopStyle.Accent
                    : isPassActive ? DesktopStyle.MintBorder
                    : active ? DesktopStyle.AccentBorder
                    : hover ? DesktopStyle.BorderStrong
                    : DesktopStyle.Border;

                using (var path = DesktopStyle.Button.Rounded(new Rectangle(0, 0, Width - 1, Height - 1), 6))
                using (var brush = new SolidBrush(bg))
                using (var stroke = new Pen(border))
                {
                    g.FillPath(brush, path);
                    g.DrawPath(stroke, path);
                }

                const TextFormatFlags format = TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
                float cy = Height / 2f;

                if (symbol == Symbol.Map)
                {
                    int rightReserve = 18;
                    if (!String.IsNullOrEmpty(FloorBadge) && FloorFont != null && Width > 96)
                    {
                        int badgeW = Math.Max(22, TextRenderer.MeasureText(g, FloorBadge, FloorFont).Width + 6);
                        var badge = new Rectangle(Width - 18 - badgeW, (Height - 16) / 2, badgeW, 16);
                        using (var bp = DesktopStyle.Button.Rounded(badge, 4))
                        using (var bf = new SolidBrush(DesktopStyle.AccentSoft))
                        using (var be = new Pen(DesktopStyle.AccentBorder))
                        {
                            g.FillPath(bf, bp);
                            g.DrawPath(be, bp);
                        }
                        TextRenderer.DrawText(g, FloorBadge, FloorFont, badge, DesktopStyle.Accent,
                            format | TextFormatFlags.HorizontalCenter);
                        rightReserve += badgeW + 4;
                    }
                    if (Width > 30)
                    {
                        TextRenderer.DrawText(g, Text, Font, new Rectangle(8, 0, Math.Max(1, Width - 8 - rightReserve), Height),
                            DesktopStyle.Ink, format | TextFormatFlags.EndEllipsis);
                    }
                    DesktopStyle.DrawIcon(g, DesktopStyle.GlyphIcon.ChevronDown, Width - 10f, cy, DesktopStyle.Muted, 1.3f);
                }
                else
                {
                    DesktopStyle.GlyphIcon glyph = symbol == Symbol.Pin ? DesktopStyle.GlyphIcon.Pin
                        : symbol == Symbol.Pass ? DesktopStyle.GlyphIcon.Pass
                        : symbol == Symbol.Center ? DesktopStyle.GlyphIcon.Center
                        : DesktopStyle.GlyphIcon.Expand;

                    if (showCaption)
                    {
                        DesktopStyle.DrawIcon(g, glyph, 11.5f, cy, ink, 1.25f);
                        string label = symbol == Symbol.Pin ? "置顶" : symbol == Symbol.Pass ? "穿透" : symbol == Symbol.Center ? "回中" : "展开";
                        TextRenderer.DrawText(g, label, Font, new Rectangle(21, 0, Width - 23, Height), ink, format);
                    }
                    else
                    {
                        DesktopStyle.DrawIcon(g, glyph, Width / 2f, cy, ink, 1.3f);
                    }
                }
            }
        }
    }
}
