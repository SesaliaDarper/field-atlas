using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace TarkovLocator
{
    public sealed class MissionRecord
    {
        public string id { get; set; }
        public string name { get; set; }
        public string nameEn { get; set; }
        public string summary { get; set; }
        public string searchText { get; set; }
    }
    public sealed class MissionDocument { public List<MissionRecord> tasks { get; set; } }

    internal sealed class MissionCatalog
    {
        private readonly Dictionary<string, ProjectedPoint[]> coordinates;
        private readonly Dictionary<string, MissionRecord> records;
        public readonly TaskOption[] Options;

        public MissionCatalog(string dataDir, IEnumerable<MapDefinition> maps, PointCatalog points)
        {
            coordinates = maps.SelectMany(m => points.ForMap(m.id))
                .Where(p => p.Layer.Flag == PointLayers.Quest && !String.IsNullOrWhiteSpace(p.Point.taskId))
                .GroupBy(p => p.Point.taskId, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.ToArray(), StringComparer.Ordinal);
            records = new Dictionary<string, MissionRecord>(StringComparer.Ordinal);
            string path = Path.Combine(dataDir, "tasks.json");
            if (File.Exists(path))
            {
                var doc = Storage.Load<MissionDocument>(path);
                if (doc != null && doc.tasks != null)
                    foreach (MissionRecord record in doc.tasks)
                        if (record != null && !String.IsNullOrWhiteSpace(record.id) && !String.IsNullOrWhiteSpace(record.name) && !records.ContainsKey(record.id)) records.Add(record.id, record);
            }
            foreach (var group in coordinates.Where(g => !records.ContainsKey(g.Key)))
            {
                MapPoint p = group.Value[0].Point;
                records.Add(group.Key, new MissionRecord { id = group.Key, name = p.taskName ?? p.name, nameEn = p.taskNameEn });
            }
            Options = records.Values.Select(r =>
            {
                ProjectedPoint[] positions = For(r.id);
                var terms = positions.SelectMany(p => new[] { p.Point.taskNameEn, p.Point.objectiveName, p.Point.objectiveNameEn }).Concat(new[] { r.nameEn, r.searchText });
                return new TaskOption { Id = r.id, Name = r.name, PointCount = positions.Length, Summary = r.summary, SearchText = String.Join(" / ", terms.Where(s => !String.IsNullOrWhiteSpace(s)).Distinct()) };
            }).ToArray();
            foreach (var names in Options.GroupBy(o => o.Name).Where(g => g.Count() > 1).ToArray())
            {
                int variant = 1;
                foreach (var option in names.OrderBy(o => o.Id, StringComparer.Ordinal)) option.Name += " · " + variant++;
            }
        }
        public MissionRecord Find(string id)
        { MissionRecord value; return id != null && records.TryGetValue(id, out value) ? value : null; }
        public ProjectedPoint[] For(string id)
        { ProjectedPoint[] value; return id != null && coordinates.TryGetValue(id, out value) ? value : new ProjectedPoint[0]; }
        public TaskOption[] ForMap(string id)
        {
            if (id == null) return new TaskOption[0];
            return Options.Select(o => new { Option = o, Count = For(o.Id).Count(p => p.Point.mapId == id) })
                .Where(row => row.Count > 0).Select(row => new TaskOption { Id = row.Option.Id, Name = row.Option.Name, PointCount = row.Count, SearchText = row.Option.SearchText, Summary = row.Option.Summary }).ToArray();
        }
    }
}
