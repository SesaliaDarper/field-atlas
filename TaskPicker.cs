using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace TarkovLocator
{
    public sealed class TaskOption
    {
        public string Id, Name, SearchText, Summary;
        public int PointCount;
    }

    public sealed class TaskPicker : UserControl
    {
        private static readonly CompareInfo Compare = CultureInfo.InvariantCulture.CompareInfo;
        private const CompareOptions MatchRules = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace | CompareOptions.IgnoreWidth;

        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        private readonly TextBox search = new TextBox();
        private readonly Label counts = new Label();
        private readonly Label status = new Label();
        private readonly ClearChip clearBtn = new ClearChip();
        private readonly IndexHeader header;
        private readonly Font baseFont = DesktopStyle.Face(9F);
        private readonly Font titleFont = DesktopStyle.Face(11.5F, FontStyle.Bold);
        private readonly Font secondaryFont = DesktopStyle.Face(8F);
        private readonly Font badgeFont = DesktopStyle.Face(7.5F, FontStyle.Bold);
        private readonly Font indexFont = DesktopStyle.Mono(8F, FontStyle.Bold);
        private readonly TaskList list;
        private List<TaskOption> options = new List<TaskOption>();
        private Dictionary<string, TaskOption> index = new Dictionary<string, TaskOption>(StringComparer.Ordinal);
        private string selectedId;

        public event EventHandler SelectionChanged;
        public string SelectedId { get { return selectedId; } }
        internal int MatchedCount { get { return list.Count; } }

        public TaskPicker()
        {
            AutoScaleMode = AutoScaleMode.Font;
            Font = baseFont;
            Width = 310;
            BackColor = DesktopStyle.Panel;
            ForeColor = DesktopStyle.Ink;
            Padding = new Padding(14, 12, 14, 8);

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 5,
                BackColor = DesktopStyle.Panel,
                Margin = Padding.Empty
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(layout);

            header = new IndexHeader(titleFont, indexFont) { Dock = DockStyle.Top, Height = 30, Margin = new Padding(0, 0, 0, 9) };
            layout.Controls.Add(header, 0, 0);

            var searchFrame = new SearchFrame(search) { Dock = DockStyle.Top, Margin = new Padding(0, 0, 0, 8), TabStop = false };
            searchFrame.Height = Math.Max(32, search.PreferredHeight + 14);
            search.BorderStyle = BorderStyle.None;
            search.BackColor = DesktopStyle.Void;
            search.ForeColor = DesktopStyle.Ink;
            search.AccessibleName = "搜索任务：中文、英文或目标关键词";
            search.Dock = DockStyle.Fill;
            search.HandleCreated += delegate { ApplyCueBanner(); };

            searchFrame.Controls.Add(search);
            searchFrame.ClearClicked += delegate { search.Clear(); search.Focus(); };

            search.TextChanged += delegate { searchFrame.Invalidate(); Rebuild(); };
            search.GotFocus += delegate { searchFrame.Invalidate(); };
            search.LostFocus += delegate { searchFrame.Invalidate(); };
            search.PreviewKeyDown += delegate(object sender, PreviewKeyDownEventArgs e) { if (e.KeyCode == Keys.Down) e.IsInputKey = true; };
            layout.Controls.Add(searchFrame, 0, 1);

            var toolbar = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = DesktopStyle.Panel,
                Margin = new Padding(0, 0, 0, 6)
            };
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            counts.AutoSize = true;
            counts.Anchor = AnchorStyles.Left;
            counts.ForeColor = DesktopStyle.Muted;
            counts.Font = secondaryFont;
            counts.Margin = new Padding(2, 2, 2, 2);

            clearBtn.Text = "清除选择";
            clearBtn.Font = secondaryFont;
            clearBtn.Click += delegate { SetSelected(null); };

            toolbar.Controls.Add(counts, 0, 0);
            toolbar.Controls.Add(clearBtn, 1, 0);
            layout.Controls.Add(toolbar, 0, 2);

            list = new TaskList(baseFont, badgeFont, indexFont) { Dock = DockStyle.Fill, Margin = Padding.Empty, TabIndex = 0 };
            list.ActivateRow += delegate(TaskOption entry) { SetSelected(entry.Id); };
            layout.Controls.Add(list, 0, 3);

            search.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape && search.TextLength > 0) { search.Clear(); e.SuppressKeyPress = true; }
                else if (e.KeyCode == Keys.Down && list.Count > 0) { list.Focus(); list.FocusFirstResult(); e.SuppressKeyPress = true; }
                else if (e.KeyCode == Keys.Enter && list.Count > 0) { list.ActivateCurrent(); e.SuppressKeyPress = true; }
            };

            status.ForeColor = DesktopStyle.Muted;
            status.Font = secondaryFont;
            status.AutoEllipsis = true;
            status.Dock = DockStyle.Top;
            status.Height = secondaryFont.Height + 7;
            status.Margin = new Padding(2, 6, 0, 0);
            layout.Controls.Add(status, 0, 4);

            Rebuild();
        }

        private void ApplyCueBanner()
        {
            if (search.IsHandleCreated)
                SendMessage(search.Handle, 0x1501, new IntPtr(1), "搜索中英文任务名或目标…");
        }

        // Suppress notifications while replacing the catalog or restoring the active task.
        public void SetOptions(IEnumerable<TaskOption> source, string selectedId)
        {
            index = new Dictionary<string, TaskOption>(StringComparer.Ordinal);
            foreach (TaskOption entry in source ?? Enumerable.Empty<TaskOption>())
                if (entry != null && !String.IsNullOrWhiteSpace(entry.Id) && !String.IsNullOrWhiteSpace(entry.Name) && !index.ContainsKey(entry.Id))
                    index.Add(entry.Id, entry);
            options = index.Values.OrderBy(entry => entry.Name, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(entry => entry.Id, StringComparer.Ordinal).ToList();
            this.selectedId = !String.IsNullOrEmpty(selectedId) && index.ContainsKey(selectedId) ? selectedId : null;
            Rebuild();
        }

        public void SetSelected(string id)
        {
            if (String.IsNullOrEmpty(id)) id = null;
            if ((id != null && !index.ContainsKey(id)) || selectedId == id) return;
            selectedId = id;
            list.SetActive(id, true);
            UpdateState();
            var handler = SelectionChanged;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        public void SetSearch(string text) { search.Text = text ?? ""; }

        private void Rebuild()
        {
            string[] terms = search.Text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            List<TaskOption> results = options.Where(entry => terms.All(term =>
                Compare.IndexOf(entry.Name, term, MatchRules) >= 0 ||
                Compare.IndexOf(entry.SearchText ?? "", term, MatchRules) >= 0 ||
                Compare.IndexOf(entry.Summary ?? "", term, MatchRules) >= 0)).ToList();
            list.SetResults(results, selectedId, options.Count > 0 ? "没有匹配的任务" : "先选择地图；仅列有点位的任务");
            header.CountText = options.Count.ToString("0", CultureInfo.InvariantCulture);
            header.Invalidate();
            counts.Text = terms.Length == 0
                ? String.Format(CultureInfo.CurrentCulture, "定位索引 · 共 {0} 项", results.Count)
                : String.Format(CultureInfo.CurrentCulture, "筛选结果 · {0} / {1} 项", results.Count, options.Count);
            UpdateState();
        }

        private void UpdateState()
        {
            clearBtn.Enabled = selectedId != null;
            TaskOption active;
            if (selectedId != null && index.TryGetValue(selectedId, out active))
            {
                status.ForeColor = DesktopStyle.Accent;
                status.Text = "●  已叠加  ·  " + active.Name;
            }
            else
            {
                status.ForeColor = DesktopStyle.Muted;
                status.Text = "↑ ↓ 浏览  ·  Enter 标注到地图";
            }
        }

        private sealed class ClearChip : Button
        {
            private bool hover;
            internal ClearChip()
            {
                AutoSize = false;
                Size = new Size(58, 22);
                Margin = Padding.Empty;
                FlatStyle = FlatStyle.Flat;
                FlatAppearance.BorderSize = 0;
                BackColor = DesktopStyle.Panel;
                Cursor = Cursors.Hand;
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint, true);
            }
            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
            protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Cursor = Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); }
            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(DesktopStyle.Panel);
                Color fg = !Enabled ? Color.FromArgb(72, 82, 95) : hover ? DesktopStyle.Accent : DesktopStyle.InkSoft;
                if (Enabled && hover)
                {
                    using (var path = DesktopStyle.Button.Rounded(new Rectangle(0, 0, Width - 1, Height - 1), 5))
                    using (var bg = new SolidBrush(DesktopStyle.AccentSoft))
                    using (var pen = new Pen(DesktopStyle.AccentBorder))
                    { g.FillPath(bg, path); g.DrawPath(pen, path); }
                }
                TextRenderer.DrawText(g, Text, Font, ClientRectangle, fg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }
        }

        private sealed class IndexHeader : Control
        {
            private readonly Font title, numeral;
            internal string CountText = "0";
            internal IndexHeader(Font title, Font numeral)
            {
                this.title = title;
                this.numeral = numeral;
                BackColor = DesktopStyle.Panel;
                TabStop = false;
                AccessibleName = "本图任务 · 定位索引";
                SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.Clear(DesktopStyle.Panel);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                int size = 24;
                var r = new Rectangle(0, (Height - size) / 2, size, size);
                using (GraphicsPath tile = DesktopStyle.Button.Rounded(r, 6))
                using (var bg = new SolidBrush(DesktopStyle.AccentSoft))
                using (var pen = new Pen(DesktopStyle.AccentBorder))
                {
                    g.FillPath(bg, tile);
                    g.DrawPath(pen, tile);
                }
                DesktopStyle.DrawIcon(g, DesktopStyle.GlyphIcon.Tasks, r.Left + size / 2f, r.Top + size / 2f, DesktopStyle.Accent, 1.3f);

                const TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix;
                int textX = r.Right + 9;
                int badgeW = Math.Max(26, TextRenderer.MeasureText(g, CountText, numeral).Width + 12);
                var badge = new Rectangle(Width - badgeW, (Height - 20) / 2, badgeW, 20);
                if (Width >= 140)
                {
                    using (var bp = DesktopStyle.Button.Rounded(badge, 10))
                    using (var bf = new SolidBrush(DesktopStyle.Raised))
                    using (var be = new Pen(DesktopStyle.Border))
                    { g.FillPath(bf, bp); g.DrawPath(be, bp); }
                    TextRenderer.DrawText(g, CountText, numeral, badge, DesktopStyle.InkSoft,
                        flags | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
                }
                TextRenderer.DrawText(g, "本图任务", title,
                    new Rectangle(textX, 0, Math.Max(1, badge.Left - textX - 6), Height),
                    DesktopStyle.Ink, flags | TextFormatFlags.EndEllipsis);
            }
        }

        private sealed class SearchFrame : Panel
        {
            private readonly TextBox entry;
            private bool hover, overClear;
            internal event EventHandler ClearClicked;
            private Rectangle ClearRect { get { return new Rectangle(Width - 26, (Height - 20) / 2, 20, 20); } }

            internal SearchFrame(TextBox entry)
            {
                this.entry = entry;
                BackColor = DesktopStyle.Panel;
                Padding = new Padding(32, 7, 28, 6);
                SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
                entry.MouseEnter += delegate { hover = true; Invalidate(); };
                entry.MouseLeave += delegate { hover = false; Invalidate(); };
            }

            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = overClear = false; Cursor = Cursors.Default; Invalidate(); }
            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                bool hit = entry.TextLength > 0 && ClearRect.Contains(e.Location);
                if (hit != overClear) { overClear = hit; Cursor = hit ? Cursors.Hand : Cursors.IBeam; Invalidate(); }
            }
            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (entry.TextLength > 0 && ClearRect.Contains(e.Location))
                {
                    var h = ClearClicked;
                    if (h != null) h(this, EventArgs.Empty);
                    return;
                }
                entry.Focus();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.Clear(DesktopStyle.Panel);
                if (Width < 6 || Height < 6) return;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Color border = entry.Focused ? DesktopStyle.Accent : hover ? DesktopStyle.BorderStrong : DesktopStyle.Border;
                using (GraphicsPath path = DesktopStyle.Button.Rounded(new Rectangle(0, 0, Width - 1, Height - 1), 7))
                using (var fill = new SolidBrush(DesktopStyle.Void))
                using (var pen = new Pen(border))
                {
                    g.FillPath(fill, path);
                    g.DrawPath(pen, path);
                }
                Color iconColor = entry.Focused ? DesktopStyle.Accent : DesktopStyle.Muted;
                using (var glyph = new Pen(iconColor, 1.35f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    float cy = Height / 2f;
                    g.DrawEllipse(glyph, 11, cy - 5, 8.5f, 8.5f);
                    g.DrawLine(glyph, 18.2f, cy + 2.2f, 21.5f, cy + 5.5f);
                }
                if (entry.TextLength > 0)
                {
                    Rectangle cr = ClearRect;
                    if (overClear)
                    {
                        using (var bg = new SolidBrush(DesktopStyle.Raised))
                            g.FillEllipse(bg, cr);
                    }
                    DesktopStyle.DrawIcon(g, DesktopStyle.GlyphIcon.Clear, cr.Left + cr.Width / 2f, cr.Top + cr.Height / 2f,
                        overClear ? DesktopStyle.Ink : DesktopStyle.Muted, 1.3f);
                }
            }
        }

        private sealed class TaskList : Control
        {
            private readonly Font textFont, badgeFont, sequenceFont;
            private List<TaskOption> rows = new List<TaskOption>();
            private string activeId, emptyText;
            private int keyboardIndex = -1, mouseIndex = -1, scrollY, dragOffset;
            private bool dragging;

            internal event Action<TaskOption> ActivateRow;
            internal int Count { get { return rows.Count; } }
            private int RowHeight { get { return Math.Max(36, textFont.Height + 19); } }
            private int MaxScroll { get { return Math.Max(0, rows.Count * RowHeight - ClientSize.Height); } }

            internal TaskList(Font textFont, Font badgeFont, Font sequenceFont)
            {
                this.textFont = textFont;
                this.badgeFont = badgeFont;
                this.sequenceFont = sequenceFont;
                BackColor = DesktopStyle.Panel;
                ForeColor = DesktopStyle.Ink;
                TabStop = true;
                AccessibleRole = AccessibleRole.List;
                AccessibleName = "本图任务的定位索引";
                AccessibleDescription = "方向键浏览，Enter 或空格将所选任务标到地图";
                SetStyle(ControlStyles.UserPaint | ControlStyles.Selectable | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            }

            internal void SetResults(List<TaskOption> results, string selected, string empty)
            {
                rows = results;
                activeId = selected;
                emptyText = empty;
                mouseIndex = -1;
                scrollY = 0;
                keyboardIndex = rows.FindIndex(entry => entry.Id == selected);
                if (keyboardIndex >= 0) EnsureVisible(keyboardIndex);
                Invalidate();
            }

            internal void SetActive(string id, bool reveal)
            {
                activeId = id;
                int i = rows.FindIndex(entry => entry.Id == id);
                if (reveal && i >= 0) { keyboardIndex = i; EnsureVisible(i); }
                Invalidate();
            }

            internal void FocusFirstResult()
            {
                if (rows.Count == 0) return;
                keyboardIndex = 0;
                EnsureVisible(0);
                Invalidate();
            }

            internal void ActivateCurrent()
            {
                if (rows.Count == 0) return;
                ActivateAt(keyboardIndex < 0 ? 0 : keyboardIndex);
            }

            private void ActivateAt(int i)
            {
                if (i < 0 || i >= rows.Count) return;
                var handler = ActivateRow;
                if (handler != null) handler(rows[i]);
            }

            protected override bool IsInputKey(Keys keyData)
            {
                switch (keyData & Keys.KeyCode)
                {
                    case Keys.Up: case Keys.Down: case Keys.PageUp: case Keys.PageDown:
                    case Keys.Home: case Keys.End: case Keys.Enter: case Keys.Space:
                        return true;
                    default:
                        return base.IsInputKey(keyData);
                }
            }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                base.OnKeyDown(e);
                if (rows.Count == 0) return;
                int i = keyboardIndex;
                switch (e.KeyCode)
                {
                    case Keys.Down: i++; break;
                    case Keys.Up: i = i < 0 ? 0 : i - 1; break;
                    case Keys.PageDown: i += Math.Max(1, ClientSize.Height / RowHeight); break;
                    case Keys.PageUp: i -= Math.Max(1, ClientSize.Height / RowHeight); break;
                    case Keys.Home: i = 0; break;
                    case Keys.End: i = rows.Count - 1; break;
                    case Keys.Enter: case Keys.Space: ActivateCurrent(); e.Handled = e.SuppressKeyPress = true; return;
                    default: return;
                }
                keyboardIndex = Math.Max(0, Math.Min(i, rows.Count - 1));
                EnsureVisible(keyboardIndex);
                Invalidate();
                e.Handled = e.SuppressKeyPress = true;
            }

            private void EnsureVisible(int i)
            {
                int y = i * RowHeight;
                if (y < scrollY) ScrollTo(y);
                else if (y + RowHeight > scrollY + Height) ScrollTo(y + RowHeight - Height);
            }

            protected override void OnResize(EventArgs e) { base.OnResize(e); ScrollTo(scrollY); }
            protected override void OnGotFocus(EventArgs e)
            {
                base.OnGotFocus(e);
                if (keyboardIndex < 0 && rows.Count > 0) keyboardIndex = Math.Min(rows.Count - 1, scrollY / RowHeight);
                Invalidate();
            }
            protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

            private void ScrollTo(int value)
            {
                int next = Math.Max(0, Math.Min(MaxScroll, value));
                if (next == scrollY) return;
                scrollY = next;
                mouseIndex = -1;
                Invalidate();
            }

            protected override void OnMouseWheel(MouseEventArgs e)
            {
                base.OnMouseWheel(e);
                int lines = SystemInformation.MouseWheelScrollLines;
                if (lines == 0) return;
                ScrollTo(scrollY - (int)Math.Round(e.Delta / 120.0 * (lines < 0 ? Height : RowHeight * lines)));
            }

            private Rectangle Rail { get { return new Rectangle(Math.Max(0, Width - 6), 2, 4, Math.Max(0, Height - 4)); } }
            private Rectangle Thumb
            {
                get
                {
                    Rectangle track = Rail;
                    if (MaxScroll == 0 || track.Height == 0) return Rectangle.Empty;
                    int size = Math.Min(track.Height, Math.Max(24, (int)(track.Height * (double)Height / (rows.Count * RowHeight))));
                    int y = track.Top + (int)Math.Round((track.Height - size) * (double)scrollY / MaxScroll);
                    return new Rectangle(track.Left, y, track.Width, size);
                }
            }

            private Rectangle CardBounds(int i)
            {
                return new Rectangle(0, i * RowHeight - scrollY, Math.Max(0, Width - (MaxScroll > 0 ? 11 : 0)), RowHeight);
            }

            private int IndexAt(Point p)
            {
                if (p.Y < 0 || p.Y >= Height || p.X < 0 || p.X >= Width) return -1;
                int i = (p.Y + scrollY) / RowHeight;
                return i < rows.Count && CardBounds(i).Contains(p) ? i : -1;
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.Button != MouseButtons.Left) return;
                Focus();
                Rectangle thumb = Thumb;
                if (!thumb.IsEmpty && e.X >= Rail.Left - 4 && e.Y >= Rail.Top && e.Y < Rail.Bottom)
                {
                    if (e.Y >= thumb.Top && e.Y < thumb.Bottom)
                    {
                        dragOffset = e.Y - thumb.Top;
                        dragging = true;
                        Capture = true;
                    }
                    else ScrollTo(scrollY + (e.Y < thumb.Top ? -Height : Height));
                    return;
                }
                int i = IndexAt(e.Location);
                if (i >= 0) { keyboardIndex = i; Invalidate(); ActivateAt(i); }
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                if (dragging)
                {
                    int range = Rail.Height - Thumb.Height;
                    if (range > 0) ScrollTo((int)Math.Round((e.Y - dragOffset - Rail.Top) * (double)MaxScroll / range));
                    return;
                }
                int i = IndexAt(e.Location);
                if (i == mouseIndex) return;
                mouseIndex = i;
                Cursor = i >= 0 ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }

            protected override void OnMouseUp(MouseEventArgs e)
            {
                base.OnMouseUp(e);
                if (!dragging || e.Button != MouseButtons.Left) return;
                dragging = false;
                Capture = false;
            }

            protected override void OnMouseCaptureChanged(EventArgs e) { base.OnMouseCaptureChanged(e); if (!Capture) dragging = false; }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); mouseIndex = -1; Cursor = Cursors.Default; Invalidate(); }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.Clear(DesktopStyle.Panel);
                g.SmoothingMode = SmoothingMode.AntiAlias;

                // Subtle top framing line above the task list
                using (var topEdge = new Pen(DesktopStyle.Border))
                    g.DrawLine(topEdge, 0, 0, Width, 0);

                if (rows.Count == 0)
                {
                    TextRenderer.DrawText(g, emptyText ?? "", badgeFont, ClientRectangle, DesktopStyle.Muted,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
                    return;
                }

                int first = scrollY / RowHeight;
                int last = Math.Min(rows.Count - 1, (scrollY + Height) / RowHeight);
                for (int i = first; i <= last; i++) DrawRow(g, i);

                Rectangle thumb = Thumb;
                if (thumb.IsEmpty) return;
                using (GraphicsPath trackPath = DesktopStyle.Button.Rounded(Rail, 2))
                using (GraphicsPath thumbPath = DesktopStyle.Button.Rounded(thumb, 2))
                using (var track = new SolidBrush(Color.FromArgb(40, 56, 70, 88)))
                using (var fill = new SolidBrush(dragging ? DesktopStyle.Accent : Color.FromArgb(72, 88, 108)))
                {
                    g.FillPath(track, trackPath);
                    g.FillPath(fill, thumbPath);
                }
            }

            private void DrawRow(Graphics g, int i)
            {
                Rectangle r = CardBounds(i);
                if (r.Width < 14) return;
                TaskOption entry = rows[i];
                bool picked = entry.Id == activeId;
                bool hovered = mouseIndex == i;
                bool focus = Focused && keyboardIndex == i;

                Rectangle pill = new Rectangle(r.X + 1, r.Y + 2, Math.Max(0, r.Width - 2), Math.Max(0, r.Height - 4));
                if (picked)
                {
                    using (GraphicsPath path = DesktopStyle.Button.Rounded(pill, 6))
                    using (var fill = new SolidBrush(DesktopStyle.AccentSoft))
                    using (var outline = new Pen(DesktopStyle.AccentBorder))
                    {
                        g.FillPath(fill, path);
                        g.DrawPath(outline, path);
                    }
                    using (var bar = new SolidBrush(DesktopStyle.Accent))
                        g.FillRectangle(bar, pill.Left + 1, pill.Top + 7, 3, Math.Max(6, pill.Height - 14));
                }
                else if (hovered || focus)
                {
                    using (GraphicsPath path = DesktopStyle.Button.Rounded(pill, 6))
                    using (var fill = new SolidBrush(DesktopStyle.Raised))
                    {
                        g.FillPath(fill, path);
                        if (focus)
                            using (var outline = new Pen(DesktopStyle.BorderStrong)) g.DrawPath(outline, path);
                    }
                }
                else
                {
                    // Clean hairline divider between unhighlighted rows
                    using (var rule = new Pen(Color.FromArgb(30, 38, 48)))
                        g.DrawLine(rule, r.Left + 8, r.Bottom - 1, r.Right - 8, r.Bottom - 1);
                }

                const TextFormatFlags format = TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix;
                int middle = r.Top + r.Height / 2;
                bool useIndex = r.Width >= 130;
                int start = r.Left + (useIndex ? 34 : 8);

                if (useIndex)
                {
                    if (picked)
                        DesktopStyle.DrawIcon(g, DesktopStyle.GlyphIcon.Tasks, r.Left + 19f, middle, DesktopStyle.Accent, 1.2f);
                    else
                        TextRenderer.DrawText(g, (i + 1).ToString("00", CultureInfo.InvariantCulture), sequenceFont,
                            new Rectangle(r.Left + 6, r.Top, 24, r.Height), DesktopStyle.Muted,
                            format | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
                }

                string label = entry.PointCount > 0 ? entry.PointCount.ToString(CultureInfo.CurrentCulture) + " 点" : "无点";
                int labelWidth = Math.Min(r.Width / 3, TextRenderer.MeasureText(g, label, badgeFont).Width + 11);
                var badge = new Rectangle(r.Right - 7 - labelWidth, middle - 9, labelWidth, 18);
                if (labelWidth > 8)
                {
                    using (GraphicsPath bp = DesktopStyle.Button.Rounded(badge, 5))
                    using (var bf = new SolidBrush(picked ? Color.FromArgb(62, 48, 28) : entry.PointCount > 0 ? DesktopStyle.MintSoft : DesktopStyle.Raised))
                        g.FillPath(bf, bp);
                    TextRenderer.DrawText(g, label, badgeFont, badge,
                        picked ? DesktopStyle.Accent : entry.PointCount > 0 ? DesktopStyle.Mint : DesktopStyle.Muted,
                        format | TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                }

                TextRenderer.DrawText(g, entry.Name, textFont,
                    new Rectangle(start, r.Y, Math.Max(0, badge.Left - start - 6), r.Height),
                    picked ? DesktopStyle.Accent : hovered ? DesktopStyle.Ink : DesktopStyle.InkSoft,
                    format | TextFormatFlags.EndEllipsis);
            }
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) { baseFont.Dispose(); titleFont.Dispose(); secondaryFont.Dispose(); badgeFont.Dispose(); indexFont.Dispose(); }
        }
    }
}
