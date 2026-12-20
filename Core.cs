using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace TarkovLocator
{
    public sealed class PositionFix
    {
        public double X, Y, Z;
        public double ForwardX, ForwardZ;
        public bool HasDirection;
        public string Source;
        public string ScreenshotPath;
        public DateTime ObservedUtc;
    }

    public static class ShotParser
    {
        private const string N = @"[+-]?(?:\d+(?:\.\d*)?|\.\d+)(?:[eE][+-]?\d+)?";
        private static readonly Regex FileCoordinates = new Regex(
            @"(?:^|_)(?<x>" + N + @")\s*,\s*(?<y>" + N + @")\s*,\s*(?<z>" + N + @")(?=_|\.(?:png|jpe?g|bmp|webp)$|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex Quaternion = new Regex(
            @"^_\s*(?<a>" + N + @")\s*,\s*(?<b>" + N + @")\s*,\s*(?<c>" + N + @")\s*,\s*(?<d>" + N + @")(?=_|\.(?:png|jpe?g|bmp|webp)$|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static bool TryParse(string text, out PositionFix fix)
        {
            fix = null;
            if (String.IsNullOrWhiteSpace(text) || text.Length > 32768) return false;
            string s = text.Trim().Trim('"', '\'');
            // Only accept one filename/coordinate record, not arbitrary numbers from a paragraph.
            if (s.IndexOf('\n') >= 0 || s.IndexOf('\r') >= 0) return false;
            int slash = Math.Max(s.LastIndexOf('\\'), s.LastIndexOf('/'));
            if (slash >= 0) s = s.Substring(slash + 1).Trim('"');
            Match m = FileCoordinates.Match(s);
            if (!m.Success) return false;
            double x, y, z;
            if (!Number(m.Groups["x"].Value, out x) || !Number(m.Groups["y"].Value, out y) || !Number(m.Groups["z"].Value, out z)) return false;
            if (Math.Abs(x) > 1000000 || Math.Abs(y) > 1000000 || Math.Abs(z) > 1000000) return false;
            fix = new PositionFix { X = x, Y = y, Z = z, Source = s, ObservedUtc = DateTime.UtcNow };
            Match q = Quaternion.Match(s.Substring(m.Index + m.Length));
            if (q.Success)
            {
                double a, b, c, d;
                if (Number(q.Groups["a"].Value, out a) && Number(q.Groups["b"].Value, out b) && Number(q.Groups["c"].Value, out c) && Number(q.Groups["d"].Value, out d))
                {
                    double norm = Math.Sqrt(a * a + b * b + c * c + d * d);
                    if (norm > 1e-12 && !Double.IsInfinity(norm))
                    {
                        a /= norm; b /= norm; c /= norm; d /= norm;
                        fix.ForwardX = 2 * (a * c + b * d);
                        fix.ForwardZ = 1 - 2 * (a * a + b * b);
                        fix.HasDirection = fix.ForwardX * fix.ForwardX + fix.ForwardZ * fix.ForwardZ > 1e-10;
                    }
                }
            }
            return true;
        }
        private static bool Number(string s, out double value)
        {
            return Double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && !Double.IsNaN(value) && !Double.IsInfinity(value);
        }
        public static bool IsImage(string path)
        {
            string e = Path.GetExtension(path).ToLowerInvariant();
            return e == ".png" || e == ".jpg" || e == ".jpeg" || e == ".bmp" || e == ".webp";
        }
    }

    public sealed class MapDefinition
    {
        public string id { get; set; }
        public string name { get; set; }
        public string image { get; set; }
        public double left { get; set; }
        public double top { get; set; }
        public double right { get; set; }
        public double bottom { get; set; }
        public double[] affine { get; set; }
        public string note { get; set; }
        public double[] ToUV(double x, double z)
        {
            if (affine != null && affine.Length == 6)
                return new double[] { affine[0] * x + affine[1] * z + affine[2], affine[3] * x + affine[4] * z + affine[5] };
            return new double[] { (x - left) / (right - left), (z - top) / (bottom - top) };
        }
        public bool Contains(PositionFix fix)
        {
            double[] uv = ToUV(fix.X, fix.Z);
            const double epsilon = 1e-9;
            return uv[0] >= -epsilon && uv[0] <= 1 + epsilon && uv[1] >= -epsilon && uv[1] <= 1 + epsilon;
        }
        public override string ToString() { return name; }
    }
    public sealed class MapCatalog { public List<MapDefinition> maps { get; set; } }

    public sealed class UserSettings
    {
        public string DirectoryPath { get; set; }
        public string MapId { get; set; }
        public bool AlwaysOnTop { get; set; }
        public bool Follow { get; set; }
        public int OpacityPercent { get; set; }
        public int WindowX { get; set; }
        public int WindowY { get; set; }
        public int WindowWidth { get; set; }
        public int WindowHeight { get; set; }
        public int VisiblePointLayers { get; set; }
        public bool ShowPointNames { get; set; }
        public bool ShowExtractNames { get; set; }
        public string[] SelectedTaskIds { get; set; }
        public string ActiveMissionId { get; set; }
        public bool TaskPanelOpen { get; set; }
        public bool RecycleNewScreenshots { get; set; }
        public UserSettings()
        {
            AlwaysOnTop = true; Follow = true; OpacityPercent = 96;
            VisiblePointLayers = (int)(PointLayers.Extract | PointLayers.Transit | PointLayers.Landmark | PointLayers.Quest);
            ShowExtractNames = true; TaskPanelOpen = true; SelectedTaskIds = new string[0];
            WindowX = -1; WindowY = -1; WindowWidth = 1140; WindowHeight = 770;
            DirectoryPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Escape from Tarkov", "Screenshots");
        }
    }

    public static class Storage
    {
        public static T Load<T>(string path) { return new JavaScriptSerializer().Deserialize<T>(File.ReadAllText(path)); }
        public static void Save<T>(string path, T item)
        {
            string temp = path + ".tmp";
            File.WriteAllText(temp, new JavaScriptSerializer().Serialize(item), new System.Text.UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(temp, path, null); else File.Move(temp, path);
        }
        public static List<MapDefinition> ReadMaps(string dataDir)
        {
            MapCatalog catalog = Load<MapCatalog>(Path.Combine(dataDir, "maps.json"));
            if (catalog == null || catalog.maps == null || catalog.maps.Count == 0) throw new InvalidDataException("地图目录为空。");
            HashSet<string> ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (MapDefinition m in catalog.maps)
            {
                if (m == null || String.IsNullOrWhiteSpace(m.id) || String.IsNullOrWhiteSpace(m.name) || String.IsNullOrWhiteSpace(m.image)) throw new InvalidDataException("地图缺少 id、name 或 image。");
                if (!ids.Add(m.id)) throw new InvalidDataException("地图 id 重复。");
                if (m.affine != null)
                {
                    if (m.affine.Length != 6 || m.affine.Any(v => Double.IsNaN(v) || Double.IsInfinity(v))) throw new InvalidDataException("地图 affine 应为六个有效数值。");
                    double det = m.affine[0] * m.affine[4] - m.affine[1] * m.affine[3];
                    if (Double.IsNaN(det) || Double.IsInfinity(det) || Math.Abs(det) < 1e-15) throw new InvalidDataException("地图 affine 变换退化。");
                }
                else if (m.left == m.right || m.top == m.bottom || new double[] { m.right - m.left, m.bottom - m.top }.Any(v => Double.IsNaN(v) || Double.IsInfinity(v))) throw new InvalidDataException("地图边界无效。");
                string full = Path.GetFullPath(Path.Combine(dataDir, m.image));
                if (!full.StartsWith(Path.GetFullPath(dataDir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("底图路径应位于 data 目录内。");
            }
            return catalog.maps;
        }
    }

    public sealed class ShotDirectory
    {
        public static PositionFix Latest(string directory, out DateTime fileUtc)
        {
            fileUtc = DateTime.MinValue;
            PositionFix found = null;
            // Stream enumeration: never load screenshot pixels, never sort the entire folder.
            foreach (string path in System.IO.Directory.EnumerateFiles(directory))
            {
                if (!ShotParser.IsImage(path)) continue;
                PositionFix fix;
                if (!ShotParser.TryParse(path, out fix)) continue;
                DateTime t;
                try { t = File.GetLastWriteTimeUtc(path); }
                catch (IOException) { continue; }
                catch (UnauthorizedAccessException) { continue; }
                if (found == null || t > fileUtc || (t == fileUtc && String.CompareOrdinal(fix.Source, found.Source) > 0))
                { found = fix; fileUtc = t; fix.ObservedUtc = t; fix.ScreenshotPath = path; }
            }
            return found;
        }
    }
}
