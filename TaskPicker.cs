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
        private static readonly Color Background = Color.FromArgb(17, 21, 27);
        private static readonly Color Surface = Color.FromArgb(24, 31, 41);
        private static readonly Color Raised = Color.FromArgb(34, 43, 54);
        private static readonly Color Edge = Color.FromArgb(53, 64, 79);
        private static readonly Color Paper = Color.FromArgb(239, 242, 246);
        private static readonly Color Muted = Color.FromArgb(156, 169, 185);
        private static readonly Color Accent = Color.FromArgb(246, 190, 101);
        private static readonly Color Coord = Color.FromArgb(141, 217, 194);
        private static readonly Color Selected = Color.FromArgb(51, 42, 31);
        private static readonly Color SelectedEdge = Color.FromArgb(151, 109, 59);
        private static readonly CompareInfo Compare = CultureInfo.InvariantCulture.CompareInfo;
        private const CompareOptions MatchRules = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace | CompareOptions.IgnoreWidth;
        private readonly TextBox search = new TextBox();
        private readonly Label placeholder = new Label(), counts = new Label(), status = new Label();
        private readonly Button clear = new Button();
        private readonly Font baseFont = new Font("Microsoft YaHei UI", 9F);
        private readonly Font titleFont = new Font("Microsoft YaHei UI", 14F, FontStyle.Bold);
        private readonly Font secondaryFont = new Font("Microsoft YaHei UI", 8F);
        private readonly Font indexFont = new Font("Consolas", 8F, FontStyle.Bold);
        private readonly TaskList list;
        private List<TaskOption> options = new List<TaskOption>();
        private Dictionary<string, TaskOption> index = new Dictionary<string, TaskOption>(StringComparer.Ordinal);
        private string selectedId;

        public event EventHandler SelectionChanged;
        public string SelectedId { get { return selectedId; } }
        internal int MatchedCount { get { return list.Count; } }

        public TaskPicker()
        {
            AutoScaleMode = AutoScaleMode.Font; Font = baseFont; Width = 300;
            BackColor = Background; ForeColor = Paper; Padding = new Padding(14, 11, 14, 8);
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, BackColor = Background, Margin = Padding.Empty };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < 6; i++) layout.RowStyles.Add(i == 4 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));
            Controls.Add(layout);
            var header = new IndexHeader(titleFont, indexFont) { Dock = DockStyle.Top, Height = titleFont.Height + 8, Margin = new Padding(0, 0, 0, 1) };
            layout.Controls.Add(header, 0, 0);
            var intro = new Label { Text = "选中条目，即在当前地图标注地点", Font = secondaryFont, ForeColor = Muted, AutoSize = true, Margin = new Padding(1, 0, 0, 9) };
            layout.Controls.Add(intro, 0, 1);

            var searchFrame = new SearchFrame(search) { Dock = DockStyle.Top, Margin = new Padding(0, 0, 0, 8), TabStop = false };
            searchFrame.Height = search.PreferredHeight + 15;
            search.BorderStyle = BorderStyle.None; search.BackColor = Raised; search.ForeColor = Paper;
            search.AccessibleName = "搜索任务：中文、英文或目标关键词"; search.Dock = DockStyle.Fill;
            placeholder.Text = "搜索任务或目标关键词"; placeholder.Font = baseFont; placeholder.ForeColor = Muted; placeholder.BackColor = Raised;
            placeholder.Dock = DockStyle.Fill; placeholder.AutoEllipsis = true; placeholder.Cursor = Cursors.IBeam; placeholder.TextAlign = ContentAlignment.TopLeft;
            placeholder.Click += delegate { search.Focus(); };
            searchFrame.Controls.Add(search); searchFrame.Controls.Add(placeholder); placeholder.BringToFront();
            search.TextChanged += delegate { UpdatePlaceholder(); Rebuild(); };
            search.GotFocus += delegate { UpdatePlaceholder(); searchFrame.Invalidate(); };
            search.LostFocus += delegate { UpdatePlaceholder(); searchFrame.Invalidate(); };
            search.MouseDown += delegate { UpdatePlaceholder(); };
            search.PreviewKeyDown += delegate(object sender, PreviewKeyDownEventArgs e) { if (e.KeyCode == Keys.Down) e.IsInputKey = true; };
            layout.Controls.Add(searchFrame, 0, 2);

            var toolbar = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 0, 0, 5) };
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            counts.AutoSize = true; counts.Anchor = AnchorStyles.Left; counts.ForeColor = Muted; counts.Font = secondaryFont; counts.Margin = new Padding(2, 3, 2, 3);
            clear.AutoSize = true; clear.Text = "清除选择"; clear.FlatStyle = FlatStyle.Flat; clear.FlatAppearance.BorderColor = Edge;
            clear.FlatAppearance.MouseOverBackColor = Raised; clear.FlatAppearance.MouseDownBackColor = Selected;
            clear.BackColor = Surface; clear.ForeColor = Accent; clear.Font = secondaryFont; clear.Padding = new Padding(5, 0, 5, 0); clear.Margin = Padding.Empty;
            clear.Click += delegate { SetSelected(null); };
            toolbar.Controls.Add(counts, 0, 0); toolbar.Controls.Add(clear, 1, 0); layout.Controls.Add(toolbar, 0, 3);

            list = new TaskList(baseFont, secondaryFont, indexFont) { Dock = DockStyle.Fill, Margin = Padding.Empty, TabIndex = 0 };
            list.ActivateRow += delegate(TaskOption entry) { SetSelected(entry.Id); };
            layout.Controls.Add(list, 0, 4);
            search.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape && search.TextLength > 0) { search.Clear(); e.SuppressKeyPress = true; }
                else if (e.KeyCode == Keys.Down && list.Count > 0) { list.Focus(); list.FocusFirstResult(); e.SuppressKeyPress = true; }
                else if (e.KeyCode == Keys.Enter && list.Count > 0) { list.ActivateCurrent(); e.SuppressKeyPress = true; }
            };
            status.ForeColor = Muted; status.Font = secondaryFont; status.AutoEllipsis = true;
            status.Dock = DockStyle.Top; status.Height = secondaryFont.Height + 5; status.Margin = new Padding(2, 5, 0, 0);
            layout.Controls.Add(status, 0, 5);
            Rebuild();
        }

        private void UpdatePlaceholder()
        {
            placeholder.Visible = !search.Focused && search.TextLength == 0;
            if (placeholder.Visible) placeholder.BringToFront();
        }

        // Suppress notifications while replacing the catalog or restoring the active task.
        public void SetOptions(IEnumerable<TaskOption> source, string selectedId)
        {
            index = new Dictionary<string, TaskOption>(StringComparer.Ordinal);
            foreach (TaskOption entry in source ?? Enumerable.Empty<TaskOption>())
                if (entry != null && !String.IsNullOrWhiteSpace(entry.Id) && !String.IsNullOrWhiteSpace(entry.Name) && !index.ContainsKey(entry.Id)) index.Add(entry.Id, entry);
            options = index.Values.OrderBy(entry => entry.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(entry => entry.Id, StringComparer.Ordinal).ToList();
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
                Compare.IndexOf(entry.Name, term, MatchRules) >= 0 || Compare.IndexOf(entry.SearchText ?? "", term, MatchRules) >= 0 ||
                Compare.IndexOf(entry.Summary ?? "", term, MatchRules) >= 0)).ToList();
            list.SetResults(results, selectedId, options.Count > 0 ? "没有匹配的任务" : "先选择地图；仅展示该图有点位的任务");
            counts.Text = terms.Length == 0 ? String.Format(CultureInfo.CurrentCulture, "定位索引  ·  {0:00} 项", results.Count) :
                String.Format(CultureInfo.CurrentCulture, "匹配  {0:00} / {1:00} 项", results.Count, options.Count);
            UpdateState();
        }

        private void UpdateState()
        {
            clear.Enabled = selectedId != null;
            TaskOption active;
            if (selectedId != null && index.TryGetValue(selectedId, out active))
            {
                status.ForeColor = Accent; status.Text = "已在地图标注  ·  " + active.Name;
            }
            else { status.ForeColor = Muted; status.Text = "↑ ↓ 浏览  ·  Enter 选择"; }
        }

        private static GraphicsPath Rounded(Rectangle r, int radius)
        {
            var path = new GraphicsPath();
            int d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d < 2) { path.AddRectangle(r); return path; }
            path.AddArc(r.Left, r.Top, d, d, 180, 90); path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90); path.CloseFigure();
            return path;
        }

        private sealed class IndexHeader : Control
        {
            private readonly Font title, numeral;
            internal IndexHeader(Font title, Font numeral)
            {
                this.title = title; this.numeral = numeral;
                BackColor = Background; TabStop = false; AccessibleName = "本图任务 · 定位索引";
                SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer, true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                int size = Math.Min(25, Math.Max(0, Height - 3));
                if (size < 8 || Width < 35) return;
                var r = new Rectangle(1, (Height - size) / 2, size, size);
                using (GraphicsPath tile = Rounded(r, 6))
                using (var bg = new SolidBrush(Selected))
                using (var pen = new Pen(SelectedEdge))
                {
                    e.Graphics.FillPath(bg, tile); e.Graphics.DrawPath(pen, tile);
                }
                DrawPin(e.Graphics, r.Left + size / 2F, r.Top + size / 2F, Accent);
                const TextFormatFlags line = TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix;
                int textX = r.Right + 9;
                var right = new Rectangle(Math.Max(textX, Width - 49), 0, Math.Min(47, Width - textX), Height);
                if (Width >= 174)
                {
                    using (var rule = new Pen(Edge))
                        e.Graphics.DrawLine(rule, right.Left - 6, Height / 2 - 6, right.Left - 6, Height / 2 + 6);
                    TextRenderer.DrawText(e.Graphics, "索引", numeral, right, Muted, line | TextFormatFlags.Right);
                }
                TextRenderer.DrawText(e.Graphics, "本图任务", title,
                    new Rectangle(textX, 0, Math.Max(1, Width - textX - (Width >= 174 ? 60 : 0)), Height), Paper, line | TextFormatFlags.EndEllipsis);
            }
        }

        private static void DrawPin(Graphics graphics, float cx, float cy, Color color)
        {
            using (var line = new Pen(color, 1.2F))
            {
                line.LineJoin = LineJoin.Round;
                graphics.DrawLines(line, new[] { new PointF(cx, cy - 6), new PointF(cx + 5, cy - 2), new PointF(cx + 4, cy + 2), new PointF(cx, cy + 6), new PointF(cx - 4, cy + 2), new PointF(cx - 5, cy - 2), new PointF(cx, cy - 6) });
                graphics.DrawEllipse(line, cx - 1.3F, cy - 2.8F, 2.6F, 2.6F);
            }
        }

        private sealed class SearchFrame : Panel
        {
            private readonly TextBox entry;
            internal SearchFrame(TextBox entry)
            {
                this.entry = entry;
                BackColor = Background; Padding = new Padding(37, 7, 10, 6);
                SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer, true);
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                if (Width < 3 || Height < 3) return;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath path = Rounded(new Rectangle(0, 0, Width - 1, Height - 1), 7))
                using (var fill = new SolidBrush(Raised))
                using (var border = new Pen(entry.Focused ? Accent : Edge))
                using (var glyph = new Pen(entry.Focused ? Accent : Muted, 1.2F))
                using (var divider = new Pen(Edge))
                {
                    e.Graphics.FillPath(fill, path); e.Graphics.DrawPath(border, path);
                    int y = Height / 2 - 6;
                    e.Graphics.DrawEllipse(glyph, 11, y, 9, 9); e.Graphics.DrawLine(glyph, 18, y + 7, 22, y + 11);
                    e.Graphics.DrawLine(divider, 29, y - 1, 29, y + 13);
                }
            }
        }

        private sealed class TaskList : Control
        {
            private readonly Font textFont, smallFont, sequenceFont;
            private List<TaskOption> rows = new List<TaskOption>();
            private string activeId, emptyText;
            private int keyboardIndex = -1, mouseIndex = -1, scrollY, dragOffset;
            private bool dragging;
            internal event Action<TaskOption> ActivateRow;
            internal int Count { get { return rows.Count; } }
            private int RowHeight { get { return Math.Max(33, textFont.Height + 17); } }
            private int MaxScroll { get { return Math.Max(0, rows.Count * RowHeight - ClientSize.Height); } }

            internal TaskList(Font textFont, Font smallFont, Font sequenceFont)
            {
                this.textFont = textFont; this.smallFont = smallFont; this.sequenceFont = sequenceFont;
                BackColor = Background; ForeColor = Paper; TabStop = true; AccessibleRole = AccessibleRole.List;
                AccessibleName = "本图任务的定位索引"; AccessibleDescription = "方向键浏览，Enter 或空格将所选任务标到地图";
                SetStyle(ControlStyles.UserPaint | ControlStyles.Selectable | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            }

            internal void SetResults(List<TaskOption> results, string selected, string empty)
            {
                rows = results; activeId = selected; emptyText = empty; mouseIndex = -1; scrollY = 0;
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
                keyboardIndex = 0; EnsureVisible(0); Invalidate();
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
                    case Keys.Up: case Keys.Down: case Keys.PageUp: case Keys.PageDown: case Keys.Home: case Keys.End: case Keys.Enter: case Keys.Space: return true;
                    default: return base.IsInputKey(keyData);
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
                EnsureVisible(keyboardIndex); Invalidate(); e.Handled = e.SuppressKeyPress = true;
            }

            private void EnsureVisible(int i)
            {
                int y = i * RowHeight;
                if (y < scrollY) ScrollTo(y);
                else if (y + RowHeight > scrollY + Height) ScrollTo(y + RowHeight - Height);
            }

            protected override void OnResize(EventArgs e)
            {
                base.OnResize(e); ScrollTo(scrollY);
            }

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
                scrollY = next; mouseIndex = -1; Invalidate();
            }

            protected override void OnMouseWheel(MouseEventArgs e)
            {
                base.OnMouseWheel(e);
                int lines = SystemInformation.MouseWheelScrollLines;
                if (lines == 0) return;
                ScrollTo(scrollY - (int)Math.Round(e.Delta / 120.0 * (lines < 0 ? Height : RowHeight * lines)));
            }

            private Rectangle Rail { get { return new Rectangle(Math.Max(0, Width - 8), 2, 5, Math.Max(0, Height - 4)); } }
            private Rectangle Thumb
            {
                get
                {
                    Rectangle track = Rail;
                    if (MaxScroll == 0 || track.Height == 0) return Rectangle.Empty;
                    int size = Math.Min(track.Height, Math.Max(20, (int)(track.Height * (double)Height / (rows.Count * RowHeight))));
                    int y = track.Top + (int)Math.Round((track.Height - size) * (double)scrollY / MaxScroll);
                    return new Rectangle(track.Left, y, track.Width, size);
                }
            }

            private Rectangle CardBounds(int index) { return new Rectangle(1, index * RowHeight - scrollY + 1, Math.Max(0, Width - (MaxScroll > 0 ? 13 : 2)), RowHeight - 3); }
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
                if (!thumb.IsEmpty && e.X >= Rail.Left - 3 && e.Y >= Rail.Top && e.Y < Rail.Bottom)
                {
                    if (e.Y >= thumb.Top && e.Y < thumb.Bottom)
                    {
                        dragOffset = e.Y - thumb.Top; dragging = true; Capture = true;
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
                mouseIndex = i; Cursor = i >= 0 ? Cursors.Hand : Cursors.Default; Invalidate();
            }

            protected override void OnMouseUp(MouseEventArgs e)
            {
                base.OnMouseUp(e);
                if (!dragging || e.Button != MouseButtons.Left) return;
                dragging = false; Capture = false;
            }

            protected override void OnMouseCaptureChanged(EventArgs e) { base.OnMouseCaptureChanged(e); if (!Capture) dragging = false; }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); mouseIndex = -1; Cursor = Cursors.Default; Invalidate(); }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                if (rows.Count == 0)
                {
                    TextRenderer.DrawText(e.Graphics, emptyText ?? "", smallFont, ClientRectangle, Muted,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
                    return;
                }
                int first = scrollY / RowHeight, last = Math.Min(rows.Count - 1, (scrollY + Height) / RowHeight);
                for (int i = first; i <= last; i++) DrawCard(e.Graphics, i);
                Rectangle thumb = Thumb;
                if (thumb.IsEmpty) return;
                using (GraphicsPath trackPath = Rounded(Rail, 3))
                using (GraphicsPath thumbPath = Rounded(thumb, 3))
                using (var track = new SolidBrush(Surface))
                using (var fill = new SolidBrush(dragging ? Accent : Color.FromArgb(95, 107, 123)))
                { e.Graphics.FillPath(track, trackPath); e.Graphics.FillPath(fill, thumbPath); }
            }

            private void DrawCard(Graphics graphics, int i)
            {
                Rectangle r = CardBounds(i); if (r.Width < 14) return;
                TaskOption entry = rows[i];
                bool picked = entry.Id == activeId, focus = Focused && keyboardIndex == i;
                Color fill = picked ? Selected : mouseIndex == i || focus ? Raised : Surface;
                Color edge = picked ? SelectedEdge : focus ? Muted : Edge;
                using (GraphicsPath path = Rounded(new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1), 5))
                using (var brush = new SolidBrush(fill))
                using (var outline = new Pen(edge))
                { graphics.FillPath(brush, path); graphics.DrawPath(outline, path); }
                const TextFormatFlags format = TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix;
                int middle = r.Top + r.Height / 2;
                bool useIndex = r.Width >= 123;
                int start = r.Left + (useIndex ? 39 : 7);
                if (useIndex)
                {
                    if (picked)
                    {
                        using (var indicator = new Pen(Accent, 2F))
                            graphics.DrawLine(indicator, r.Left + 2, r.Top + 6, r.Left + 2, r.Bottom - 7);
                        DrawPin(graphics, r.Left + 15F, middle, Accent);
                    }
                    else
                    {
                        TextRenderer.DrawText(graphics, (i + 1).ToString("00", CultureInfo.InvariantCulture), sequenceFont,
                            new Rectangle(r.Left + 5, r.Top, 20, r.Height), Muted, format | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
                    }
                    using (var rule = new Pen(picked ? SelectedEdge : Edge))
                        graphics.DrawLine(rule, r.Left + 30, middle - 6, r.Left + 30, middle + 6);
                }

                string label = entry.PointCount > 0 ? entry.PointCount.ToString(CultureInfo.CurrentCulture) + " 点" : "无坐标";
                int labelWidth = Math.Min(r.Width / 3, TextRenderer.MeasureText(graphics, label, smallFont).Width + 12);
                int labelRight = r.Right - 7;
                var badge = new Rectangle(labelRight - labelWidth, middle - 9, labelWidth, 18);
                if (labelWidth > 6)
                {
                    using (GraphicsPath badgePath = Rounded(badge, 4))
                    using (var badgeFill = new SolidBrush(entry.PointCount > 0 ? Color.FromArgb(37, 56, 55) : Raised))
                        graphics.FillPath(badgeFill, badgePath);
                }
                TextRenderer.DrawText(graphics, entry.Name, textFont,
                    new Rectangle(start, r.Y, Math.Max(0, badge.Left - start - 5), r.Height), picked ? Accent : Paper, format | TextFormatFlags.EndEllipsis);
                TextRenderer.DrawText(graphics, label, smallFont, badge, entry.PointCount > 0 ? Coord : Muted, format | TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis);
            }
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) { baseFont.Dispose(); titleFont.Dispose(); secondaryFont.Dispose(); indexFont.Dispose(); }
        }
    }
}
