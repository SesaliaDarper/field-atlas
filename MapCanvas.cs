using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace TarkovLocator
{
    public sealed class MapCanvas : Control
    {
        private Image mapImage;
        private MapDefinition map;
        private PositionFix fix;
        private double zoom = 1;
        private PointF pan;
        private Point lastMouse;
        private Point mouseDown;
        private bool dragging;
        private bool moved;
        private PointLayers layers;
        private bool showPointNames;
        private bool showExtractNames = true;
        private string activeTaskId;
        private ProjectedPoint focusedObjective;
        private ProjectedPoint viewAnchor;
        private int focusedObjectiveNumber;
        private IList<ProjectedPoint> mapPoints = new ProjectedPoint[0];
        private readonly List<PointHit> pointHits = new List<PointHit>();
        private readonly List<PointHit> levelHits = new List<PointHit>();
        private readonly Dictionary<MapPoint, MapFloor> pointFloors = new Dictionary<MapPoint, MapFloor>();
        private FloorCatalog floorCatalog;
        private MapFloor displayedFloor;
        private readonly List<PointLabel> pointLabels = new List<PointLabel>();
        private readonly Font labelFont = DesktopStyle.Face(8.5f, FontStyle.Bold);
        private readonly Font compactLabelFont = DesktopStyle.Face(7.75f, FontStyle.Bold);
        private readonly Font monoFont = DesktopStyle.Mono(8f, FontStyle.Bold);
        private readonly Font emptyTitleFont = DesktopStyle.Face(11.5f, FontStyle.Bold);
        private static readonly Color ExitLabelColor = Color.FromArgb(141, 245, 202);
        private static readonly Color LabelInkShadow = Color.FromArgb(10, 14, 18);
        private readonly ToolTip pointTip = new ToolTip { ShowAlways = true, InitialDelay = 280, AutoPopDelay = 15000, ReshowDelay = 100 };
        private ProjectedPoint hoveredPoint;
        private sealed class PointHit { public ProjectedPoint Point; public float X, Y, AnchorX, AnchorY; public int Number, LevelDirection; public MapFloor Floor; public Rectangle GuideBounds; }
        public event Action<ProjectedPoint> ObjectiveClicked;
        public event Action<ProjectedPoint> GuideClicked;
        public event Action<MapFloor> FloorHintClicked;
        public event Action<double> ZoomChanged;
        public Func<MapPoint, bool> HasGuide;
        private sealed class PointLabel { public PointHit Hit; public Rectangle Box; public string Text; }
        public bool Follow = true;
        public bool Compact { get; set; }
        public double ZoomLevel { get { return zoom; } }
        internal PointF? RenderedPlayerCenter { get; private set; }
        public string ImageError = "";
        public string EmptyMessage;

        public MapCanvas()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
            BackColor = DesktopStyle.Void;
            ForeColor = DesktopStyle.InkSoft;
            TabStop = true;
        }

        public void LoadMap(MapDefinition value, string dataDir)
        { LoadMap(value, dataDir, value == null ? null : value.image, false); }

        public void LoadMap(MapDefinition value, string dataDir, string image, bool preserveView)
        {
            if (mapImage != null) { mapImage.Dispose(); mapImage = null; }
            map = value; ImageError = "";
            try
            {
                if (map != null) using (Image source = Image.FromFile(Path.Combine(dataDir, image ?? map.image))) mapImage = new Bitmap(source);
            }
            catch (Exception ex) { ImageError = "底图加载失败：" + ex.Message; }
            if (!preserveView) ResetView(); else Invalidate();
        }

        public void SetFix(PositionFix value)
        {
            if (fix != value && Compact && value != null && map != null && map.Contains(value))
            { pan = PointF.Empty; viewAnchor = null; }
            fix = value; Invalidate();
        }

        public void SetPoints(IList<ProjectedPoint> points)
        {
            mapPoints = points; pointFloors.Clear(); ResetPointHits(); Invalidate();
        }

        public void SetFloorView(FloorCatalog catalog, MapFloor floor)
        { floorCatalog = catalog; displayedFloor = floor; ResetPointHits(); Invalidate(); }

        public void SetLayers(PointLayers value, bool names, bool extractNames)
        { layers = value; showPointNames = names; showExtractNames = extractNames; ResetPointHits(); Invalidate(); }

        public void SetActiveTask(string id)
        {
            if (activeTaskId == id) return;
            activeTaskId = id; ClearObjectiveFocus();
        }

        public void ClearObjectiveFocus()
        { if (viewAnchor != null) pan = PointF.Empty; focusedObjective = viewAnchor = null; ResetPointHits(); Invalidate(); }

        public void CenterPlayer()
        { viewAnchor = null; pan = PointF.Empty; if (!Compact) SetZoom(Math.Max(1.15, zoom)); ResetPointHits(); Invalidate(); }

        public void FocusObjective(ProjectedPoint point, int number)
        { viewAnchor = point; pan = PointF.Empty; SetZoom(Math.Max(1.65, Math.Min(zoom, 4))); HighlightObjective(point, number); }

        public void HighlightObjective(ProjectedPoint point, int number)
        { focusedObjective = point; focusedObjectiveNumber = number; ResetPointHits(); Invalidate(); }

        private void ResetPointHits() { pointHits.Clear(); levelHits.Clear(); pointLabels.Clear(); pointTip.Hide(this); ClearHover(); }
        private void ClearHover() { if (hoveredPoint != null) { hoveredPoint = null; pointTip.SetToolTip(this, null); Cursor = Cursors.Default; } }

        private void SetZoom(double value)
        {
            double next = Math.Max(0.4, Math.Min(18, value));
            if (Math.Abs(next - zoom) > 1e-6)
            {
                zoom = next;
                var h = ZoomChanged;
                if (h != null) h(zoom);
            }
        }

        public void ResetView() { SetZoom(1); pan = PointF.Empty; viewAnchor = null; ResetPointHits(); Invalidate(); }
        public void ZoomBy(double factor) { SetZoom(zoom * factor); ResetPointHits(); Invalidate(); }

        internal int RenderedPointCount { get { return pointHits.Count; } }
        internal int RenderedLabelCount { get; private set; }
        internal int RenderedExtractLabelCount { get; private set; }
        internal int RenderedTaskPointCount { get { return pointHits.Count(p => p.Point.Layer.Flag == PointLayers.Quest); } }
        internal int RenderedFloorHintCount { get { return levelHits.Count; } }
        internal int RenderedUpperHintCount { get { return levelHits.Count(p => p.LevelDirection > 0); } }

        protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); ZoomBy(e.Delta > 0 ? 1.2 : 1 / 1.2); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e); Focus();
            if (e.Button == MouseButtons.Left) { dragging = true; moved = false; mouseDown = lastMouse = e.Location; Capture = true; }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragging)
            {
                moved = moved || Math.Abs(e.X - mouseDown.X) + Math.Abs(e.Y - mouseDown.Y) > 4;
                if (moved) { ClearHover(); Cursor = Cursors.SizeAll; pan.X += e.X - lastMouse.X; pan.Y += e.Y - lastMouse.Y; lastMouse = e.Location; Invalidate(); }
                return;
            }
            PointHit hit = NearestPoint(e.Location);
            ProjectedPoint point = hit == null ? null : hit.Point;
            if (point != hoveredPoint)
            {
                hoveredPoint = point; Cursor = point == null ? Cursors.Default : Cursors.Hand;
                pointTip.SetToolTip(this, point == null ? null : DescribeHit(hit));
            }
        }

        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); ClearHover(); }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (!dragging || e.Button != MouseButtons.Left) return;
            dragging = false; Capture = false; Cursor = Cursors.Default;
            if (moved) return;
            PointHit guide = pointHits.LastOrDefault(p => !p.GuideBounds.IsEmpty && p.GuideBounds.Contains(e.Location));
            if (guide != null && GuideClicked != null) { GuideClicked(guide.Point); return; }
            PointHit hit = NearestPoint(e.Location);
            if (hit == null) return;
            if (hit.LevelDirection != 0)
            {
                if (FloorHintClicked != null) FloorHintClicked(hit.Floor);
                return;
            }
            if (hit.Number > 0 && ObjectiveClicked != null) { ObjectiveClicked(hit.Point); return; }

            var details = new ContextMenuStrip
            {
                BackColor = DesktopStyle.Panel,
                ForeColor = DesktopStyle.Ink,
                Renderer = new DesktopStyle.MenuRenderer()
            };
            foreach (PointHit candidate in pointHits.Where(v => DistanceSquared(hit.X, hit.Y, v.X, v.Y) <= 81).Reverse().Take(16))
            {
                MapPoint point = candidate.Point.Point;
                ToolStripMenuItem entry = new ToolStripMenuItem(candidate.Point.Layer.Title + " · " + point.name.Replace("&", "&&"));
                string description = point.Description(candidate.Point.Layer);
                entry.Click += delegate { pointTip.Show(description, this, e.X + 14, e.Y + 16, 14000); };
                details.Items.Add(entry);
            }
            if (details.Items.Count == 1)
            {
                details.Dispose();
                pointTip.Show(hit.Point.Point.Description(hit.Point.Layer), this, e.X + 14, e.Y + 16, 14000);
            }
            else
            {
                details.Closed += delegate { if (!IsDisposed) BeginInvoke((Action)details.Dispose); };
                details.Show(this, e.Location);
            }
        }

        private string DescribeHit(PointHit hit)
        {
            return (hit.LevelDirection == 0 ? "" : (hit.LevelDirection > 0 ? "↑ 上方 · " : "↓ 下方 · ") + hit.Floor.name + "（点击切层）\n") + hit.Point.Point.Description(hit.Point.Layer);
        }

        private PointHit NearestPoint(Point location)
        {
            PointHit guide = pointHits.LastOrDefault(p => !p.GuideBounds.IsEmpty && p.GuideBounds.Contains(location));
            if (guide != null) return guide;
            for (int n = pointLabels.Count - 1; n >= 0; n--) if (pointLabels[n].Box.Contains(location)) return pointLabels[n].Hit;
            PointHit best = null; float distance = 12 * 12;
            foreach (PointHit hit in pointHits)
            {
                float d = DistanceSquared(location.X, location.Y, hit.X, hit.Y);
                if (d <= distance) { best = hit; distance = d; }
            }
            if (best != null && distance <= 49) return best;
            var hint = levelHits.Where(h => DistanceSquared(location.X, location.Y, h.X, h.Y) <= 121)
                .OrderBy(h => DistanceSquared(location.X, location.Y, h.X, h.Y)).FirstOrDefault();
            return hint ?? best;
        }

        private static float DistanceSquared(float x1, float y1, float x2, float y2)
        { float dx = x1 - x2, dy = y1 - y2; return dx * dx + dy * dy; }

        protected override void OnMouseDoubleClick(MouseEventArgs e) { base.OnMouseDoubleClick(e); ResetView(); }
        protected override void OnMouseCaptureChanged(EventArgs e) { base.OnMouseCaptureChanged(e); if (!Capture) dragging = false; }

        private void PaintTopoGrid(Graphics g)
        {
            int minor = Compact ? 28 : 36;
            int major = minor * 3;
            using (var minorPen = new Pen(Color.FromArgb(Compact ? 12 : 16, 148, 172, 198)))
            using (var majorPen = new Pen(Color.FromArgb(Compact ? 20 : 28, 148, 172, 198)))
            {
                for (int x = minor / 2; x < Width; x += minor)
                    g.DrawLine((x - minor / 2) % major == 0 ? majorPen : minorPen, x, 0, x, Height);
                for (int y = minor / 2; y < Height; y += minor)
                    g.DrawLine((y - minor / 2) % major == 0 ? majorPen : minorPen, 0, y, Width, y);
            }
            if (!Compact && Width > 220 && Height > 180)
            {
                // Tiny crosshair registration marks at major grid intersections
                using (var tick = new Pen(Color.FromArgb(38, 148, 172, 198)))
                {
                    for (int x = minor / 2; x < Width; x += major)
                        for (int y = minor / 2; y < Height; y += major)
                        {
                            g.DrawLine(tick, x - 3, y, x + 3, y);
                            g.DrawLine(tick, x, y - 3, x, y + 3);
                        }
                }
            }
        }

        private void PaintViewfinderCorners(Graphics g)
        {
            if (Compact || Width < 180 || Height < 120) return;
            const int inset = 10, len = 10;
            using (var pen = new Pen(Color.FromArgb(80, DesktopStyle.Accent), 1.3f))
            {
                int r = Width - inset - 1, b = Height - inset - 1;
                g.DrawLines(pen, new[] { new Point(inset, inset + len), new Point(inset, inset), new Point(inset + len, inset) });
                g.DrawLines(pen, new[] { new Point(r - len, inset), new Point(r, inset), new Point(r, inset + len) });
                g.DrawLines(pen, new[] { new Point(inset, b - len), new Point(inset, b), new Point(inset + len, b) });
                g.DrawLines(pen, new[] { new Point(r - len, b), new Point(r, b), new Point(r, b - len) });
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            pointHits.Clear(); levelHits.Clear(); pointLabels.Clear(); RenderedLabelCount = RenderedExtractLabelCount = 0; RenderedPlayerCenter = null;
            Graphics g = e.Graphics;
            g.Clear(DesktopStyle.Void);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = dragging ? InterpolationMode.Low : InterpolationMode.HighQualityBilinear;

            PaintTopoGrid(g);

            if (map == null || mapImage == null)
            {
                int cx = Width / 2, cy = Height / 2;
                using (var ring1 = new Pen(Color.FromArgb(24, 148, 172, 198), 1f))
                using (var ring2 = new Pen(Color.FromArgb(16, 148, 172, 198), 1f) { DashStyle = DashStyle.Dash })
                {
                    g.DrawEllipse(ring1, cx - 72, cy - 92, 144, 144);
                    g.DrawEllipse(ring2, cx - 112, cy - 132, 224, 224);
                }
                BrandMark.Paint(g, new Rectangle(cx - 26, cy - 66, 52, 52), true);
                TextRenderer.DrawText(g, "尚未选定地图", emptyTitleFont, new Rectangle(8, cy - 2, Math.Max(0, Width - 16), 26),
                    DesktopStyle.Ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                TextRenderer.DrawText(g, String.IsNullOrEmpty(ImageError) ? EmptyMessage ?? "从左上角选择一张地图，或直接拖入 / 粘贴原生截图定位" : ImageError,
                    Font, new Rectangle(24, cy + 28, Math.Max(0, Width - 48), 54),
                    DesktopStyle.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak);
                PaintViewfinderCorners(g);
                return;
            }

            double scale = (Compact && fix != null && map.Contains(fix)
                ? Math.Max((double)Width / mapImage.Width, (double)Height / mapImage.Height)
                : Math.Min((double)Width / mapImage.Width, (double)Height / mapImage.Height)) * zoom;
            double w = mapImage.Width * scale, h = mapImage.Height * scale;
            double ox = (Width - w) / 2 + pan.X, oy = (Height - h) / 2 + pan.Y;
            double[] uv = fix == null ? null : map.ToUV(fix.X, fix.Z);
            bool inside = fix != null && map.Contains(fix);
            if (viewAnchor != null && zoom > 1.01) { ox = Width / 2.0 - viewAnchor.U * w + pan.X; oy = Height / 2.0 - viewAnchor.V * h + pan.Y; }
            else if (inside && (Compact || (Follow && zoom > 1.01))) { ox = Width / 2.0 - uv[0] * w + pan.X; oy = Height / 2.0 - uv[1] * h + pan.Y; }

            g.DrawImage(mapImage, new RectangleF((float)ox, (float)oy, (float)w, (float)h));
            PaintViewfinderCorners(g);
            if (!Compact) DrawScale(g, w, h);

            PointF? player = inside ? (PointF?)new PointF((float)(ox + uv[0] * w), (float)(oy + uv[1] * h)) : null;
            PaintPoints(g, ox, oy, w, h, player);

            if (fix == null) return;
            if (!inside)
            {
                Banner(g, "截图坐标超出当前所选地图边界，请核对地图", DesktopStyle.AccentBorder, DesktopStyle.AccentSoft, DesktopStyle.Accent);
                return;
            }

            float px = player.Value.X, py = player.Value.Y;
            RenderedPlayerCenter = player;

            if (fix.HasDirection)
            {
                double[] ahead = map.ToUV(fix.X + fix.ForwardX, fix.Z + fix.ForwardZ);
                double dx = (ahead[0] - uv[0]) * w, dy = (ahead[1] - uv[1]) * h;
                double len = Math.Sqrt(dx * dx + dy * dy);
                if (len > 1e-12)
                {
                    float vx = (float)(dx / len), vy = (float)(dy / len);
                    float range = Compact ? 54f : 74f;
                    float spread = Compact ? 22f : 29f;
                    PointF tip = new PointF(px + vx * range, py + vy * range);
                    PointF leftWing = new PointF(px + vx * range - vy * spread, py + vy * range + vx * spread);
                    PointF rightWing = new PointF(px + vx * range + vy * spread, py + vy * range - vx * spread);
                    PointF[] cone = { new PointF(px, py), leftWing, rightWing };

                    using (var grad = new LinearGradientBrush(new PointF(px, py), tip, Color.FromArgb(108, DesktopStyle.Mint), Color.FromArgb(0, DesktopStyle.Mint)))
                        g.FillPolygon(grad, cone);
                    using (var edgePen = new Pen(Color.FromArgb(65, DesktopStyle.Mint), 1f) { DashStyle = DashStyle.Dash })
                    {
                        g.DrawLine(edgePen, px, py, leftWing.X, leftWing.Y);
                        g.DrawLine(edgePen, px, py, rightWing.X, rightWing.Y);
                    }
                    using (var rayPen = new Pen(Color.FromArgb(205, 130, 248, 208), 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        g.DrawLine(rayPen, px, py, px + vx * (Compact ? 34f : 48f), py + vy * (Compact ? 34f : 48f));
                }
            }

            // Crisp layered player beacon
            using (Brush halo = new SolidBrush(Color.FromArgb(52, DesktopStyle.Mint)))
                g.FillEllipse(halo, px - 16, py - 16, 32, 32);
            using (Brush shadow = new SolidBrush(Color.FromArgb(190, 8, 12, 16)))
                g.FillEllipse(shadow, px - 11.5f, py - 11.5f, 23, 23);
            using (Pen ring = new Pen(Color.FromArgb(245, 252, 255), 2f))
                g.DrawEllipse(ring, px - 8.5f, py - 8.5f, 17, 17);
            using (Brush dot = new SolidBrush(DesktopStyle.Mint))
                g.FillEllipse(dot, px - 5.5f, py - 5.5f, 11, 11);

            if (!Compact)
            {
                const string tag = "截图位置";
                Size tagSize = TextRenderer.MeasureText(g, tag, compactLabelFont);
                var pill = new Rectangle((int)px + 14, (int)py - 10, tagSize.Width + 14, 20);
                using (var pp = DesktopStyle.Button.Rounded(pill, 6))
                using (var bg = new SolidBrush(Color.FromArgb(228, 13, 18, 24)))
                using (var border = new Pen(Color.FromArgb(165, DesktopStyle.MintBorder)))
                {
                    g.FillPath(bg, pp);
                    g.DrawPath(border, pp);
                }
                using (var tinyDot = new SolidBrush(DesktopStyle.Mint))
                    g.FillEllipse(tinyDot, pill.Left + 6, pill.Top + 7.5f, 5, 5);
                TextRenderer.DrawText(g, tag, compactLabelFont, new Rectangle(pill.Left + 14, pill.Top, pill.Width - 16, pill.Height),
                    DesktopStyle.Ink, TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            }
        }

        private void DrawScale(Graphics g, double drawnWidth, double drawnHeight)
        {
            if (Width < 245 || Height < 140 || drawnWidth <= 0 || drawnHeight <= 0) return;
            double[] origin = map.ToUV(0, 0), unitX = map.ToUV(1, 0), unitZ = map.ToUV(0, 1);
            double a = (unitX[0] - origin[0]) * drawnWidth, b = (unitZ[0] - origin[0]) * drawnWidth;
            double c = (unitX[1] - origin[1]) * drawnHeight, d = (unitZ[1] - origin[1]) * drawnHeight;
            double determinant = a * d - b * c;
            double pxPerUnit = Math.Abs(determinant) / Math.Sqrt(d * d + c * c);
            if (pxPerUnit < .00001 || Double.IsNaN(pxPerUnit) || Double.IsInfinity(pxPerUnit)) return;

            double goal = 64 / pxPerUnit;
            double power = Math.Pow(10, Math.Floor(Math.Log10(goal)));
            double units = (goal / power >= 5 ? 5 : goal / power >= 2 ? 2 : 1) * power;
            float barW = (float)(units * pxPerUnit);
            string label = units.ToString("0.##", CultureInfo.InvariantCulture) + " u";

            int pillW = (int)Math.Max(barW, 42) + 18;
            int pillH = 28;
            var pill = new Rectangle(Width - pillW - 18, Height - pillH - 16, pillW, pillH);
            using (var path = DesktopStyle.Button.Rounded(pill, 6))
            using (var bg = new SolidBrush(Color.FromArgb(208, 12, 16, 22)))
            using (var edge = new Pen(Color.FromArgb(140, DesktopStyle.BorderStrong)))
            {
                g.FillPath(bg, path);
                g.DrawPath(edge, path);
            }
            float x = pill.Right - 9 - barW;
            float y = pill.Bottom - 7;
            using (var pen = new Pen(DesktopStyle.Accent, 1.4f))
            {
                g.DrawLine(pen, x, y, x + barW, y);
                g.DrawLine(pen, x, y - 4, x, y);
                g.DrawLine(pen, x + barW, y - 4, x + barW, y);
                g.DrawLine(pen, x + barW / 2f, y - 2.5f, x + barW / 2f, y);
            }
            TextRenderer.DrawText(g, label, monoFont, new Rectangle(pill.Left + 4, pill.Top + 2, pill.Width - 11, 16),
                DesktopStyle.Accent, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        private void PaintPoints(Graphics g, double ox, double oy, double w, double h, PointF? player)
        {
            if (activeTaskId == null && layers == PointLayers.None) return;
            int objectiveNumber = 0;
            foreach (ProjectedPoint point in mapPoints)
            {
                int number = 0;
                if (point.Layer.Flag == PointLayers.Quest)
                {
                    if (activeTaskId == null || !String.Equals(point.Point.taskId, activeTaskId, StringComparison.Ordinal)) continue;
                    number = ++objectiveNumber;
                }
                else if ((layers & point.Layer.Flag) == 0 || (Compact && (point.Layer.Flag & (PointLayers.Extract | PointLayers.Transit)) == 0)) continue;
                float x = (float)(ox + point.U * w), y = (float)(oy + point.V * h);
                if (x < 0 || x >= Width || y < 0 || y >= Height) continue;
                var hit = new PointHit { Point = point, X = x, Y = y, AnchorX = x, AnchorY = y, Number = number };
                if (displayedFloor != null && floorCatalog != null && point.Point.y.HasValue)
                {
                    MapFloor floor;
                    if (!pointFloors.TryGetValue(point.Point, out floor))
                    {
                        floor = floorCatalog.Match(map.id, point.Point.x.Value, point.Point.y.Value, point.Point.z.Value);
                        pointFloors.Add(point.Point, floor);
                    }
                    hit.Floor = floor;
                    hit.LevelDirection = floorCatalog.RelativeLevel(map.id, displayedFloor, floor);
                }
                if (hit.LevelDirection == 0) pointHits.Add(hit); else levelHits.Add(hit);
            }
            PlaceLabels(g, player);
            Font textFont = Compact ? compactLabelFont : labelFont;
            using (Pen halo = new Pen(Color.FromArgb(200, LabelInkShadow), 2.5f))
            using (Pen line = new Pen(Color.White, 1.0f))
            {
                foreach (PointLabel label in pointLabels)
                {
                    Rectangle box = label.Box;
                    Color tint = label.Hit.Point.Layer.Flag == PointLayers.Extract ? ExitLabelColor : label.Hit.Point.Layer.Color;
                    PointF anchor = new PointF(label.Hit.X, label.Hit.Y);
                    PointF end = NearestEdge(box, anchor);
                    line.Color = Color.FromArgb(195, tint);
                    g.DrawLine(halo, anchor, end);
                    g.DrawLine(line, anchor, end);
                }
                foreach (PointLabel label in pointLabels)
                {
                    Color tint = label.Hit.Point.Layer.Flag == PointLayers.Extract ? ExitLabelColor : label.Hit.Point.Layer.Color;
                    DrawOutlinedLabel(g, label, textFont, tint);
                }
            }
            foreach (PointHit hit in pointHits.Where(p => p.Number == 0))
                hit.Point.Layer.Draw(g, hit.X, hit.Y, hit.Point.Layer.Flag == PointLayers.Extract ? 7 : 5.5f);
            if (activeTaskId != null) PaintObjectives(g);
            PaintFloorHints(g, player);
        }

        private void PaintFloorHints(Graphics g, PointF? player)
        {
            if (levelHits.Count == 0) return;
            var displayed = new List<PointHit>();
            PointF center = player ?? new PointF(Width / 2f, Height / 2f);
            foreach (PointHit hit in levelHits.OrderByDescending(h => h.Point == focusedObjective ? 2 : h.Number > 0 ? 1 : 0).ThenBy(h => DistanceSquared(h.X, h.Y, center.X, center.Y)))
            {
                if (displayed.Count >= (Compact ? 8 : 16)) break;
                if (hit.X < 10 || hit.X > Width - 10 || hit.Y < 11 || hit.Y > Height - 11) continue;
                int offset = hit.LevelDirection > 0 ? -18 : 18;
                if (pointHits.Any(p => DistanceSquared(hit.X, hit.Y, p.X, p.Y) < 16 * 16) || player.HasValue && DistanceSquared(hit.X, hit.Y, player.Value.X, player.Value.Y) < 17 * 17)
                    hit.Y = Math.Max(11, Math.Min(Height - 11, hit.Y + offset));
                if (pointHits.Any(p => DistanceSquared(hit.X, hit.Y, p.X, p.Y) < 15 * 15) || player.HasValue && DistanceSquared(hit.X, hit.Y, player.Value.X, player.Value.Y) < 18 * 18) continue;
                int spacing = hit.Number > 0 ? 20 : 25;
                if (displayed.Any(p => DistanceSquared(hit.X, hit.Y, p.X, p.Y) < spacing * spacing) || pointLabels.Any(p => p.Box.Contains((int)hit.X, (int)hit.Y))) continue;
                displayed.Add(hit);
            }
            levelHits.Clear(); levelHits.AddRange(displayed);
            foreach (PointHit hit in levelHits)
            {
                bool up = hit.LevelDirection > 0;
                Color tint = hit.Number > 0 ? DesktopStyle.Accent : up ? DesktopStyle.Landmark : DesktopStyle.Transit;
                float dy = up ? -1 : 1;
                PointF tip = new PointF(hit.X, hit.Y + 6.5f * dy);
                PointF tail = new PointF(hit.X, hit.Y - 6 * dy);
                PointF[] head = { new PointF(hit.X - 5.2f, hit.Y + .8f * dy), tip, new PointF(hit.X + 5.2f, hit.Y + .8f * dy) };
                using (var shadow = new Pen(Color.FromArgb(225, 9, 13, 18), 5f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                using (var ink = new Pen(Color.FromArgb(hit.Point == focusedObjective ? 255 : 228, tint), 2.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                {
                    g.DrawLine(shadow, tail, tip); g.DrawLines(shadow, head);
                    g.DrawLine(ink, tail, tip); g.DrawLines(ink, head);
                }
            }
        }

        private void PaintObjectives(Graphics g)
        {
            var placed = new List<PointHit>();
            var objectives = pointHits.Where(p => p.Number > 0).ToArray();
            foreach (PointHit hit in objectives)
            {
                float distance = 0; bool found = false;
                for (int ringIndex = 0; ringIndex <= 5 && !found; ringIndex++)
                {
                    distance = 22 * ringIndex;
                    int samples = ringIndex == 0 ? 1 : 8 * ringIndex;
                    for (int i = 0; i < samples; i++)
                    {
                        double angle = Math.PI * 2 * i / samples - Math.PI / 2;
                        float x = Math.Max(13, Math.Min(Width - 13, hit.AnchorX + (float)Math.Cos(angle) * distance));
                        float y = Math.Max(13, Math.Min(Height - 13, hit.AnchorY + (float)Math.Sin(angle) * distance));
                        if (placed.Any(other => DistanceSquared(x, y, other.X, other.Y) < 21 * 21)) continue;
                        hit.X = x; hit.Y = y; found = true; break;
                    }
                }
                placed.Add(hit);
            }
            using (Brush shadow = new SolidBrush(Color.FromArgb(185, 8, 12, 16)))
            using (Brush fill = new SolidBrush(DesktopStyle.Accent))
            using (Brush selectedGlow = new SolidBrush(Color.FromArgb(62, DesktopStyle.Accent)))
            using (Brush selectedFill = new SolidBrush(Color.FromArgb(255, 240, 206)))
            using (Pen ring = new Pen(DesktopStyle.Accent, 1.8f))
            using (Pen tether = new Pen(Color.FromArgb(205, DesktopStyle.Accent), 1.3f))
            using (Pen darkOutline = new Pen(Color.FromArgb(230, 12, 16, 22), 1.5f))
            {
                foreach (PointHit hit in objectives)
                    if (DistanceSquared(hit.X, hit.Y, hit.AnchorX, hit.AnchorY) > 9)
                    {
                        g.DrawLine(tether, hit.AnchorX, hit.AnchorY, hit.X, hit.Y);
                        g.FillEllipse(shadow, hit.AnchorX - 3.5f, hit.AnchorY - 3.5f, 7, 7);
                        g.FillEllipse(fill, hit.AnchorX - 2.2f, hit.AnchorY - 2.2f, 4.4f, 4.4f);
                    }
                foreach (PointHit hit in objectives.OrderBy(p => p.Point == focusedObjective ? 1 : 0))
                {
                    bool selected = hit.Point == focusedObjective && hit.Number == focusedObjectiveNumber;
                    float r = selected ? 12.5f : 9.5f;
                    if (selected)
                    {
                        g.FillEllipse(selectedGlow, hit.X - r - 7, hit.Y - r - 7, (r + 7) * 2, (r + 7) * 2);
                        g.DrawEllipse(ring, hit.X - r - 4, hit.Y - r - 4, (r + 4) * 2, (r + 4) * 2);
                    }
                    g.FillEllipse(shadow, hit.X - r - 2.2f, hit.Y - r - 2.2f, (r + 2.2f) * 2, (r + 2.2f) * 2);
                    g.FillEllipse(selected ? selectedFill : fill, hit.X - r, hit.Y - r, r * 2, r * 2);
                    g.DrawEllipse(darkOutline, hit.X - r, hit.Y - r, r * 2, r * 2);
                    TextRenderer.DrawText(g, hit.Number.ToString(CultureInfo.InvariantCulture), monoFont,
                        new Rectangle((int)hit.X - 12, (int)hit.Y - 9, 24, 18), DesktopStyle.AccentInk,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                    if (HasGuide != null && HasGuide(hit.Point.Point))
                    {
                        hit.GuideBounds = new Rectangle((int)(hit.X + r - 3), (int)(hit.Y - r - 10), 15, 15);
                        using (Brush badge = new SolidBrush(DesktopStyle.Panel)) g.FillEllipse(badge, hit.GuideBounds);
                        using (Pen border = new Pen(DesktopStyle.Accent, 1.2f)) g.DrawEllipse(border, hit.GuideBounds);
                        TextRenderer.DrawText(g, "?", compactLabelFont, hit.GuideBounds, DesktopStyle.Accent,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                    }
                }
            }
        }

        private const TextFormatFlags LabelFlags = TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;

        private static void DrawOutlinedLabel(Graphics g, PointLabel label, Font font, Color color)
        {
            Rectangle text = Rectangle.Inflate(label.Box, -1, -1);
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if (dx != 0 || dy != 0)
                    {
                        Rectangle outline = text;
                        outline.Offset(dx, dy);
                        TextRenderer.DrawText(g, label.Text, font, outline, LabelInkShadow, LabelFlags);
                    }
            TextRenderer.DrawText(g, label.Text, font, text, color, LabelFlags);
        }

        private static PointF NearestEdge(Rectangle rect, PointF point)
        {
            return new PointF(Math.Max(rect.Left, Math.Min(rect.Right - 1, point.X)), Math.Max(rect.Top, Math.Min(rect.Bottom - 1, point.Y)));
        }

        private void PlaceLabels(Graphics g, PointF? player)
        {
            Rectangle safe = Rectangle.Inflate(ClientRectangle, -3, -3);
            if (safe.Width < 30 || safe.Height < 24) return;
            PointF preferred = player ?? new PointF(Width / 2f, Height / 2f);
            if (!ClientRectangle.Contains(Point.Round(preferred))) preferred = new PointF(Width / 2f, Height / 2f);
            var used = new List<Rectangle>();
            var occupied = pointHits.Select(h =>
            {
                int r = h.Number > 0 ? 12 : h.Point.Layer.Flag == PointLayers.Extract ? 7 : 5;
                return new Rectangle((int)h.X - r, (int)h.Y - r, r * 2 + 1, r * 2 + 1);
            }).ToList();
            if (player.HasValue)
            {
                int x = (int)player.Value.X, y = (int)player.Value.Y;
                used.Add(Compact ? new Rectangle(x - 21, y - 21, 42, 42) : new Rectangle(x - 16, y - 15, 88, 30));
            }
            if (!Compact && Width >= 245 && Height >= 140)
                used.Add(new Rectangle(Width - 110, Height - 44, 108, 42));

            var labeledExits = new Dictionary<string, List<PointHit>>(StringComparer.CurrentCultureIgnoreCase);
            Font font = Compact ? compactLabelFont : labelFont;
            int budget = Compact ? Math.Min(10, Math.Max(3, safe.Width * safe.Height / 10500)) : 80;
            foreach (PointHit hit in pointHits.OrderByDescending(h => h.Point.Layer.Flag == PointLayers.Extract).ThenBy(h => DistanceSquared(h.X, h.Y, preferred.X, preferred.Y)))
            {
                bool extract = hit.Point.Layer.Flag == PointLayers.Extract;
                if (pointLabels.Count >= budget) break;
                if (hit.Number > 0 || (extract ? !showExtractNames : !showPointNames || Compact)) continue;
                string name = hit.Point.Point.name;
                if (String.IsNullOrWhiteSpace(name)) continue;
                List<PointHit> same = null;
                int mergeRadius = Compact ? 24 : 18;
                if (extract && labeledExits.TryGetValue(name, out same) && same.Any(v => DistanceSquared(v.X, v.Y, hit.X, hit.Y) < mergeRadius * mergeRadius)) continue;
                int limit = Compact ? Math.Min(180, Math.Max(95, safe.Width * 5 / 11)) : (extract ? 250 : 190);
                Size measure = TextRenderer.MeasureText(g, name, font, new Size(limit, 50), LabelFlags);
                int w = Math.Min(Math.Min(limit, safe.Width), measure.Width + 3), h = Math.Max(12, measure.Height + 2);
                if (h > safe.Height) continue;
                Rectangle best = FindLabelBox(hit, safe, w, h, used, occupied, extract);
                if (best.IsEmpty) continue;
                used.Add(best); pointLabels.Add(new PointLabel { Hit = hit, Box = best, Text = name });
                if (extract)
                {
                    RenderedExtractLabelCount++;
                    if (same == null) labeledExits.Add(name, same = new List<PointHit>());
                    same.Add(hit);
                }
            }
            RenderedLabelCount = pointLabels.Count;
        }

        private Rectangle FindLabelBox(PointHit hit, Rectangle safe, int w, int h, List<Rectangle> used, List<Rectangle> occupied, bool extract)
        {
            int x = (int)Math.Round(hit.X), y = (int)Math.Round(hit.Y), pad = extract ? 9 : 8;
            var anchor = new PointF(hit.X, hit.Y);
            Rectangle best = Rectangle.Empty;
            double bestCost = Double.PositiveInfinity;
            int maxLead = Compact ? 25 : 34;
            for (int ring = 0; ring <= 2; ring++)
            {
                int gap = pad + ring * 5, shift = h / 2 + 2 + ring * 4;
                int[] xOffsets = { gap, -w - gap, -w / 2, -w / 2, gap, -w - gap, gap, -w - gap };
                int[] yOffsets = { -h / 2, -h / 2, gap, -h - gap, -h / 2 - shift, -h / 2 - shift, -h / 2 + shift, -h / 2 + shift };
                for (int i = 0; i < xOffsets.Length; i++)
                {
                    int left = Math.Max(safe.Left, Math.Min(safe.Right - w, x + xOffsets[i]));
                    int top = Math.Max(safe.Top, Math.Min(safe.Bottom - h, y + yOffsets[i]));
                    var rect = new Rectangle(left, top, w, h);
                    PointF end = NearestEdge(rect, anchor);
                    float lead = DistanceSquared(anchor.X, anchor.Y, end.X, end.Y);
                    if (lead < 36 || lead > maxLead * maxLead || occupied.Any(o => o.IntersectsWith(rect))) continue;
                    Rectangle padded = Rectangle.Inflate(rect, 2, 1);
                    if (used.Any(other => other.IntersectsWith(padded))) continue;
                    double cost = lead + (i >= 2 ? 9 : 0) + ring * 4;
                    if (cost < bestCost) { bestCost = cost; best = rect; }
                }
                if (bestCost <= gap * gap + 9) break;
            }
            return best;
        }

        private void Banner(Graphics g, string text, Color border, Color fill, Color ink)
        {
            Size sz = TextRenderer.MeasureText(g, text, labelFont);
            int w = Math.Min(Math.Max(120, Width - 32), sz.Width + 32);
            Rectangle r = new Rectangle((Width - w) / 2, 14, w, 34);
            using (var path = DesktopStyle.Button.Rounded(r, 8))
            using (var bg = new SolidBrush(Color.FromArgb(236, fill)))
            using (var pen = new Pen(border, 1.2f))
            { g.FillPath(bg, path); g.DrawPath(pen, path); }
            TextRenderer.DrawText(g, text, labelFont, r, ink,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (mapImage != null) mapImage.Dispose();
                pointTip.Dispose();
                labelFont.Dispose();
                compactLabelFont.Dispose();
                monoFont.Dispose();
                emptyTitleFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
