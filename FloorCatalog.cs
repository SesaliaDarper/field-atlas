using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace TarkovLocator
{
    public sealed class FloorRegion
    {
        public double minX { get; set; }
        public double maxX { get; set; }
        public double minZ { get; set; }
        public double maxZ { get; set; }
        public bool Contains(double x, double z) { return x >= minX && x <= maxX && z >= minZ && z <= maxZ; }
    }
    public class FloorExtent
    {
        public double? minY { get; set; }
        public double? maxY { get; set; }
        public List<FloorRegion> regions { get; set; }
        public bool Matches(double x, double y, double z)
        {
            return (minY.HasValue || maxY.HasValue) && (!minY.HasValue || y >= minY.Value) && (!maxY.HasValue || y < maxY.Value) &&
                (regions == null || regions.Count == 0 || regions.Any(r => r.Contains(x, z)));
        }
    }
    public sealed class MapFloor
    {
        public string id { get; set; }
        public string name { get; set; }
        public string image { get; set; }
        public double? minY { get; set; }
        public double? maxY { get; set; }
        public List<FloorRegion> regions { get; set; }
        public List<FloorExtent> extents { get; set; }
        public string note { get; set; }
        public bool HasAutomaticBounds { get { return minY.HasValue || maxY.HasValue || extents != null && extents.Count > 0; } }
        public bool Matches(double x, double y, double z)
        {
            if (extents != null && extents.Count > 0) return extents.Any(e => e.Matches(x, y, z));
            return HasAutomaticBounds && (!minY.HasValue || y >= minY.Value) && (!maxY.HasValue || y < maxY.Value) &&
                (regions == null || regions.Count == 0 || regions.Any(r => r.Contains(x, z)));
        }
        public override string ToString() { return name; }
    }
    public sealed class FloorMap
    {
        public string mapId { get; set; }
        public string defaultFloorId { get; set; }
        public List<MapFloor> floors { get; set; }
    }
    public sealed class FloorDocument { public List<FloorMap> maps { get; set; } }

    public sealed class FloorCatalog
    {
        private readonly Dictionary<string, FloorMap> maps = new Dictionary<string, FloorMap>(StringComparer.OrdinalIgnoreCase);
        public static FloorCatalog Load(string directory)
        {
            var result = new FloorCatalog();
            string path = Path.Combine(directory, "floors.json");
            if (!File.Exists(path)) return result;
            FloorDocument doc = Storage.Load<FloorDocument>(path);
            if (doc == null || doc.maps == null) throw new InvalidDataException("楼层目录格式有误。");
            foreach (FloorMap map in doc.maps)
            {
                if (map == null || String.IsNullOrWhiteSpace(map.mapId) || map.floors == null || map.floors.Count == 0 || result.maps.ContainsKey(map.mapId)) throw new InvalidDataException("楼层缺少地图或列表。");
                var ids = new HashSet<string>(StringComparer.Ordinal);
                foreach (MapFloor floor in map.floors)
                {
                    if (floor == null || String.IsNullOrWhiteSpace(floor.id) || String.IsNullOrWhiteSpace(floor.name) || !ids.Add(floor.id)) throw new InvalidDataException("楼层名称或标识有误。");
                    string full = Path.GetFullPath(Path.Combine(directory, floor.image ?? ""));
                    if (!full.StartsWith(Path.GetFullPath(directory).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase) || !File.Exists(full)) throw new InvalidDataException("楼层底图缺失或路径有误：" + floor.id);
                    if (floor.minY.HasValue && !Finite(floor.minY.Value) || floor.maxY.HasValue && !Finite(floor.maxY.Value) || floor.minY.HasValue && floor.maxY.HasValue && floor.minY.Value >= floor.maxY.Value) throw new InvalidDataException("楼层高度区间有误。");
                    if (floor.regions != null && floor.regions.Any(r => r == null || !Finite(r.minX) || !Finite(r.maxX) || !Finite(r.minZ) || !Finite(r.maxZ) || r.minX > r.maxX || r.minZ > r.maxZ)) throw new InvalidDataException("楼层水平区域有误。");
                    if (floor.extents != null && floor.extents.Any(e => e == null || !e.minY.HasValue && !e.maxY.HasValue || e.minY.HasValue && !Finite(e.minY.Value) || e.maxY.HasValue && !Finite(e.maxY.Value) || e.minY.HasValue && e.maxY.HasValue && e.minY.Value >= e.maxY.Value || e.regions != null && e.regions.Any(r => r == null || !Finite(r.minX) || !Finite(r.maxX) || !Finite(r.minZ) || !Finite(r.maxZ) || r.minX > r.maxX || r.minZ > r.maxZ))) throw new InvalidDataException("楼层分区高度范围有误。");
                }
                if (!ids.Contains(map.defaultFloorId ?? "")) throw new InvalidDataException("缺少默认楼层：" + map.mapId);
                result.maps.Add(map.mapId, map);
            }
            return result;
        }
        private static bool Finite(double value) { return !Double.IsNaN(value) && !Double.IsInfinity(value); }
        public FloorMap ForMap(string mapId) { FloorMap value; return mapId != null && maps.TryGetValue(mapId, out value) ? value : null; }
        public MapFloor Match(string mapId, double x, double y, double z)
        {
            FloorMap map = ForMap(mapId); if (map == null) return null;
            var matches = map.floors.Where(f => f.id != map.defaultFloorId && f.Matches(x, y, z)).ToArray();
            // Prefer bounded indoor regions. Outside those regions, retain the map's
            // calibrated default floor rather than extending an indoor height globally.
            if (matches.Length == 1) return matches[0];
            return matches.Length == 0 && map.floors.Any(f => f.HasAutomaticBounds) ? map.floors.First(f => f.id == map.defaultFloorId) : null;
        }
        // Compare IDs from the same calibrated floor map, not raw Y values from
        // unrelated regions (e.g. an outdoor hill and a mall upper floor).
        public int RelativeLevel(string mapId, MapFloor reference, MapFloor target)
        {
            if (reference == null || target == null || reference.id == target.id) return 0;
            FloorMap map = ForMap(mapId);
            if (map == null) return 0;
            double? from = LevelSortKey(reference), to = LevelSortKey(target);
            if (!from.HasValue || !to.HasValue) return 0;
            return Math.Sign(to.Value - from.Value);
        }
        private static double? LevelSortKey(MapFloor floor)
        {
            return floor.extents != null && floor.extents.Count > 0
                ? floor.extents.Where(r => r.minY.HasValue).Select(r => r.minY).DefaultIfEmpty(null).Min()
                : floor.minY;
        }
    }
}
