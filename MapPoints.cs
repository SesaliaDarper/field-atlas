using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;

namespace TarkovLocator
{
    [Flags]
    public enum PointLayers { None = 0, Extract = 1, Transit = 2, Landmark = 4, Quest = 8, Danger = 16, All = 31 }

    public sealed class MapPoint
    {
        public string mapId { get; set; }
        public string category { get; set; }
        public string name { get; set; }
        public double? x { get; set; }
        public double? y { get; set; }
        public double? z { get; set; }
        public string detail { get; set; }
        public string faction { get; set; }
        public string taskId { get; set; }
        public string taskName { get; set; }
        public string objectiveName { get; set; }
        public string taskNameEn { get; set; }
        public string objectiveNameEn { get; set; }

        public string Description(PointLayer layer)
        {
            string group = faction == "Both" ? "PMC / Scav" : faction;
            string position = String.Format(CultureInfo.InvariantCulture, "X {0:0.##}  {1}Z {2:0.##}", x, y.HasValue ? String.Format(CultureInfo.InvariantCulture, "Y {0:0.##}  ", y) : "", z);
            return name + "\n" + layer.Title + (String.IsNullOrWhiteSpace(group) ? "" : " · " + group) +
                (String.IsNullOrWhiteSpace(detail) ? "" : "\n" + detail) + "\n" + position;
        }
    }

    public sealed class PointLayer
    {
        public readonly PointLayers Flag;
        public readonly string Code, Title;
        public readonly int Shape;
        public readonly Color Color;
        private PointLayer(PointLayers flag, string code, string title, Color color, int shape)
        { Flag = flag; Code = code; Title = title; Color = color; Shape = shape; }

        // Draw less important shapes first; extracts remain visible over other categories.
        public static readonly PointLayer[] All = {
            new PointLayer(PointLayers.Danger, "danger", "危险点", Color.FromArgb(250, 111, 112), 2),
            new PointLayer(PointLayers.Quest, "quest", "任务点", Color.FromArgb(246, 188, 95), 1),
            new PointLayer(PointLayers.Landmark, "landmark", "地标", Color.FromArgb(98, 182, 255), 3),
            new PointLayer(PointLayers.Transit, "transit", "跨图转移", Color.FromArgb(206, 156, 255), 1),
            new PointLayer(PointLayers.Extract, "extract", "撤离点", Color.FromArgb(155, 235, 136), 0)
        };

        public void Draw(Graphics g, float x, float y, float r)
        {
            using (Pen outline = new Pen(Color.FromArgb(240, 12, 19, 25), 2.4f))
            using (Brush fill = new SolidBrush(Color))
            {
                if (Shape == 0)
                {
                    RectangleF box = new RectangleF(x - r, y - r, r * 2, r * 2);
                    g.FillRectangle(fill, box); g.DrawRectangle(outline, box.X, box.Y, box.Width, box.Height);
                    using (Pen glyph = new Pen(outline.Color, 1.35f))
                    {
                        g.DrawLine(glyph, x - r * .53f, y, x + r * .52f, y);
                        g.DrawLines(glyph, new PointF[] { new PointF(x + r * .06f, y - r * .42f), new PointF(x + r * .52f, y), new PointF(x + r * .06f, y + r * .42f) });
                    }
                }
                else if (Shape == 3) { g.FillEllipse(fill, x - r, y - r, 2 * r, 2 * r); g.DrawEllipse(outline, x - r, y - r, 2 * r, 2 * r); }
                else
                {
                    PointF[] polygon = Shape == 1 ? new[] { new PointF(x, y - r), new PointF(x + r, y), new PointF(x, y + r), new PointF(x - r, y) } : new[] { new PointF(x, y - r), new PointF(x + r, y + r), new PointF(x - r, y + r) };
                    g.FillPolygon(fill, polygon); g.DrawPolygon(outline, polygon);
                }
            }
        }

        public Bitmap MakeIcon()
        {
            Bitmap icon = new Bitmap(18, 18);
            using (Graphics g = Graphics.FromImage(icon)) { g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; Draw(g, 9, 9, 6); }
            return icon;
        }
    }

    public sealed class ProjectedPoint
    {
        public MapPoint Point;
        public PointLayer Layer;
        public double U, V;
    }

    public sealed class PointDocument { public List<MapPoint> points { get; set; } }

    public sealed class PointCatalog
    {
        private readonly Dictionary<string, List<ProjectedPoint>> byMap = new Dictionary<string, List<ProjectedPoint>>(StringComparer.OrdinalIgnoreCase);
        private static readonly ProjectedPoint[] Empty = new ProjectedPoint[0];
        public IList<ProjectedPoint> ForMap(string id)
        { List<ProjectedPoint> list; return id != null && byMap.TryGetValue(id, out list) ? (IList<ProjectedPoint>)list : Empty; }

        public static PointCatalog Load(string dataDir, IEnumerable<MapDefinition> maps)
        {
            PointDocument doc = Storage.Load<PointDocument>(Path.Combine(dataDir, "poi.json"));
            if (doc == null || doc.points == null || doc.points.Count == 0) throw new InvalidDataException("点位数据为空。");
            var mapIndex = maps.ToDictionary(m => m.id, StringComparer.OrdinalIgnoreCase);
            var layerIndex = PointLayer.All.ToDictionary(l => l.Code, StringComparer.OrdinalIgnoreCase);
            PointCatalog result = new PointCatalog();
            foreach (MapPoint p in doc.points)
            {
                MapDefinition map; PointLayer layer;
                if (p == null || String.IsNullOrWhiteSpace(p.mapId) || !mapIndex.TryGetValue(p.mapId, out map) ||
                    String.IsNullOrWhiteSpace(p.category) || !layerIndex.TryGetValue(p.category, out layer) ||
                    String.IsNullOrWhiteSpace(p.name) || !Coordinate(p.x) || !Coordinate(p.z) || (p.y.HasValue && !Coordinate(p.y)))
                    throw new InvalidDataException("点位缺少地图、分类、名称或有效坐标。");
                double[] uv = map.ToUV(p.x.Value, p.z.Value);
                // Never clamp points outside a calibrated image onto its edge.
                if (!(uv[0] >= -1e-9 && uv[0] <= 1 + 1e-9 && uv[1] >= -1e-9 && uv[1] <= 1 + 1e-9)) continue;
                List<ProjectedPoint> list;
                if (!result.byMap.TryGetValue(map.id, out list)) result.byMap.Add(map.id, list = new List<ProjectedPoint>());
                list.Add(new ProjectedPoint { Point = p, Layer = layer, U = uv[0], V = uv[1] });
            }
            foreach (List<ProjectedPoint> list in result.byMap.Values) list.Sort((a, b) => Array.IndexOf(PointLayer.All, a.Layer).CompareTo(Array.IndexOf(PointLayer.All, b.Layer)));
            return result;
        }

        private static bool Coordinate(double? n) { return n.HasValue && Math.Abs(n.Value) <= 1000000; }
    }
}
