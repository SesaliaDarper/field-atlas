using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace TarkovLocator
{
    internal static class Tests
    {
        private static readonly List<string> results = new List<string>();
        private static void Check(bool condition, string name) { results.Add((condition ? "PASS " : "FAIL ") + name); }
        private static bool Near(double a, double b) { return Math.Abs(a - b) < 1e-6; }
        public static int Run(string output)
        {
            try
            {
                PositionFix p;
                Check(ShotParser.TryParse("2026-08-30[17-30]_388.36, 2.64, -114.48_0.00027, 0.98771, -0.00171, 0.15626_8.60 (0).png", out p) && Near(p.X, 388.36) && Near(p.Y, 2.64) && Near(p.Z, -114.48) && p.HasDirection, "real screenshot format");
                Check(ShotParser.TryParse("\"C:\\图片\\2026-09-04[18-33]_7.86, 38.06, -27.57_-0.03307, -0.13322, 0.00384, -0.99053_21.87 (0).png\"", out p) && Near(p.X, 7.86) && Near(p.Y, 38.06) && p.ForwardX > 0 && p.ForwardZ > 0, "quoted Unicode full path and forward vector");
                Check(ShotParser.TryParse("-1.2, +3.4, 5e1", out p) && Near(p.Z, 50) && !p.HasDirection, "manual XYZ");
                Check(ShotParser.TryParse("1,2,3.png", out p) && Near(p.Z, 3), "coordinates-only image filename");
                Check(ShotParser.TryParse("2025-01-01[01-01]_1,2,3_0,0,0,1_1.png", out p) && p.HasDirection && Near(p.ForwardX, 0) && Near(p.ForwardZ, 1), "identity quaternion");
                Check(ShotParser.TryParse("2025-01-01[01-01]_1,2,3_0,0.7071067811865475,0,0.7071067811865475_1.png", out p) && Near(p.ForwardX, 1) && Near(p.ForwardZ, 0), "90-degree yaw quaternion");
                Check(ShotParser.TryParse("x_1,2,3_0,0,0,0_1.png", out p) && !p.HasDirection, "zero quaternion retains valid position");
                Check(ShotParser.TryParse("x_1,2,3_0,0,0,1.PNG", out p) && p.HasDirection && Near(p.ForwardZ, 1), "quaternion directly before extension");
                Check(!ShotParser.TryParse("2026-09-04[18-33] (0).png", out p), "menu screenshot ignored");
                Check(!ShotParser.TryParse("NaN, 2, 3", out p), "NaN ignored");
                Check(!ShotParser.TryParse("1e999,2,3", out p), "overflow ignored");
                Check(!ShotParser.TryParse("999999999,2,3", out p), "unreasonable coordinate ignored");
                Check(!ShotParser.TryParse("1,2,3\n4,5,6", out p), "multiple lines rejected");
                Check(!ShotParser.TryParse("", out p) && !ShotParser.TryParse(null, out p), "empty input ignored");
                Check(ShotParser.IsImage("a.PNG") && ShotParser.IsImage("a.JPEG") && !ShotParser.IsImage("a.txt"), "supported extensions");
                CultureInfo previous = CultureInfo.CurrentCulture;
                try { System.Threading.Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE"); Check(ShotParser.TryParse("1.25,2.5,-3.75", out p) && Near(p.X, 1.25), "locale-independent decimal parsing"); }
                finally { System.Threading.Thread.CurrentThread.CurrentCulture = previous; }

                MapDefinition normal = new MapDefinition { left = -100, top = 100, right = 100, bottom = -100 };
                double[] uv = normal.ToUV(0, 0); Check(Near(uv[0], 0.5) && Near(uv[1], 0.5), "map center");
                MapDefinition flipped = new MapDefinition { left = 598, top = -442, right = -433, bottom = 426 };
                uv = flipped.ToUV(7.86, -27.57); Check(Math.Abs(uv[0] - 0.572396) < 0.00001 && Math.Abs(uv[1] - 0.477454) < 0.00001, "published Interchange coordinate example");
                MapDefinition affine = new MapDefinition { affine = new double[] { 0, .01, .5, -.01, 0, .5 } };
                uv = affine.ToUV(10, 20); Check(Near(uv[0], .7) && Near(uv[1], .4), "rotated affine transform");
                Check(normal.Contains(new PositionFix { X = 0, Z = 0 }) && !normal.Contains(new PositionFix { X = 101, Z = 0 }), "map bounds check");

                string temp = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(output)), ".test-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(temp);
                try
                {
                    // These fixtures are empty by design: the locator must not read their pixels.
                    string a = Path.Combine(temp, "2025-01-01[00-00]_1,2,3_0,0,0,1_1.png");
                    string b = Path.Combine(temp, "2025-01-01[00-01]_4,5,6_0,0,0,1_1.png");
                    string menu = Path.Combine(temp, "menu.png");
                    File.WriteAllBytes(a, new byte[0]); File.SetLastWriteTimeUtc(a, DateTime.UtcNow.AddMinutes(-3));
                    File.WriteAllBytes(b, new byte[0]); File.SetLastWriteTimeUtc(b, DateTime.UtcNow.AddMinutes(-2));
                    File.WriteAllBytes(menu, new byte[0]);
                    DateTime stamp;
                    PositionFix latest = ShotDirectory.Latest(temp, out stamp);
                    Check(latest != null && Near(latest.X, 4), "latest valid screenshot; newer menu ignored; pixels unopened");
                    string settings = Path.Combine(temp, "settings.json");
                    Storage.Save(settings, new UserSettings { MapId = "测试" });
                    Storage.Save(settings, new UserSettings { MapId = "customs", VisiblePointLayers = 0, ShowPointNames = true, ShowExtractNames = false, TaskPanelOpen = false, SelectedTaskIds = new[] { "known-task" } });
                    UserSettings reloaded = Storage.Load<UserSettings>(settings);
                    Check(reloaded.MapId == "customs", "settings atomic save and reload");
                    Check(reloaded.VisiblePointLayers == 0 && reloaded.ShowPointNames, "persist all layers off and point names on");
                    Check(!reloaded.ShowExtractNames && !reloaded.TaskPanelOpen && reloaded.SelectedTaskIds.SequenceEqual(new[] { "known-task" }), "persist exit name setting, task selection and sidebar state");
                    File.WriteAllText(settings, "{\"MapId\":\"customs\"}");
                    UserSettings legacy = Storage.Load<UserSettings>(settings);
                    Check((legacy.VisiblePointLayers & (int)PointLayers.Extract) != 0 && legacy.ShowExtractNames && legacy.SelectedTaskIds.Length == 0, "legacy settings enable exit names and no tasks by default");
                    affine.id = "rotated";
                    File.WriteAllText(Path.Combine(temp, "poi.json"), "{\"points\":[{\"mapId\":\"rotated\",\"category\":\"extract\",\"name\":\"In bounds\",\"x\":10,\"y\":0,\"z\":20},{\"mapId\":\"rotated\",\"category\":\"transit\",\"name\":\"Outside\",\"x\":150,\"z\":20}]}");
                    IList<ProjectedPoint> synthetic = PointCatalog.Load(temp, new[] { affine }).ForMap(affine.id);
                    Check(synthetic.Count == 1 && Near(synthetic[0].U, .7) && Near(synthetic[0].V, .4) && synthetic[0].Layer.Flag == PointLayers.Extract, "POI shares rotated transform and clips out-of-bounds positions");
                    File.WriteAllText(Path.Combine(temp, "poi.json"), "{\"points\":[{\"mapId\":\"rotated\",\"category\":\"extract\",\"name\":\"Missing X\",\"z\":20}]}");
                    bool rejected = false;
                    try { PointCatalog.Load(temp, new[] { affine }); } catch (InvalidDataException) { rejected = true; }
                    Check(rejected, "POI without X is rejected, never marked at the origin");
                }
                finally { Directory.Delete(temp, true); }
                string data = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data");
                List<MapDefinition> maps = Storage.ReadMaps(data);
                PointCatalog pointCatalog = PointCatalog.Load(data, maps);
                foreach (MapDefinition m in maps)
                {
                    using (Image img = Image.FromFile(Path.Combine(data, m.image))) Check(img.Width >= 256 && img.Height >= 256, "map image " + m.id + " " + img.Width + "x" + img.Height);
                    IList<ProjectedPoint> points = pointCatalog.ForMap(m.id);
                    Check(points.Any(marker => marker.Layer.Flag == PointLayers.Extract), "real extracts on " + m.id + " (" + points.Count(marker => marker.Layer.Flag == PointLayers.Extract) + ")");
                }
                foreach (PointLayer layer in PointLayer.All)
                    Check(maps.Any(m => pointCatalog.ForMap(m.id).Any(marker => marker.Layer == layer)), "real POI layer " + layer.Code);
                MapPoint[] taskPoints = maps.SelectMany(m => pointCatalog.ForMap(m.id)).Where(marker => marker.Layer.Flag == PointLayers.Quest).Select(marker => marker.Point).ToArray();
                Check(taskPoints.Length > 0 && taskPoints.All(task => !String.IsNullOrWhiteSpace(task.taskId) && !String.IsNullOrWhiteSpace(task.taskName) && !String.IsNullOrWhiteSpace(task.objectiveName)), "all bundled task points have a stable ID and objective");
                var taskGroups = taskPoints.GroupBy(task => task.taskId).ToArray();
                Check(taskGroups.Length > 0 && taskGroups.All(group => group.Select(task => task.taskName).Distinct().Count() == 1), "task IDs group exactly one task title (" + taskGroups.Length + " tasks)");
                Check(taskPoints.Any(task => task.taskName == "风火轮" && task.taskNameEn == "Hot Wheels" && !String.IsNullOrWhiteSpace(task.objectiveNameEn)), "localized task and English searchable aliases");
                MissionCatalog missions = new MissionCatalog(data, maps, pointCatalog);
                Check(missions.Options.Length > taskGroups.Length && missions.Options.Count(o => o.PointCount > 0) == taskGroups.Length && missions.Options.Sum(o => o.PointCount) == taskPoints.Length, "global catalog includes all coordinate and no-coordinate tasks");
                Check(maps.Count(m => m.Contains(new PositionFix { X = 0, Z = 0 })) > 1, "origin must not silently choose between overlapping maps");
                FloorCatalog floors = FloorCatalog.Load(data);
                Check(floors.Match("interchange", 0, 24.99, 0).id == "ground" && floors.Match("interchange", 0, 25, 0).id == "first" && floors.Match("interchange", 0, 34, 0).id == "second", "Interchange height boundaries match parking / mall floors");
                Check(floors.Match("interchange", 500, 38, 0).id == "ground", "Interchange outdoor height must not select the mall upper floor");
                Check(floors.Match("factory", 0, -2, 0).id == "basement" && floors.Match("factory", 0, 4, 0).id == "second" && floors.Match("factory", 0, 6, 0).id == "third", "Factory basement and above-ground heights");
                Check(floors.Match("reserve", -100, -8, 0).id == "bunkers" && floors.Match("reserve", 250, -8, 200).id == "ground", "Reserve regional bunker bounds do not become a global height cutoff");
                foreach (MapDefinition map in maps)
                {
                    FloorMap fm = floors.ForMap(map.id); if (fm == null) continue;
                    foreach (MapFloor floor in fm.floors)
                        using (Image image = Image.FromFile(Path.Combine(data, floor.image)))
                        using (Image main = Image.FromFile(Path.Combine(data, map.image))) Check(image.Width == main.Width && image.Height == main.Height, "floor image matches calibrated canvas " + map.id + "/" + floor.id);
                }
                PickupGuideCatalog guides = PickupGuideCatalog.Load(data);
                Check(taskPoints.Count(point => guides.ForPoint(point) != null) >= 6, "pickup text guides link to real objective IDs and English aliases");
                Check(taskPoints.Where(point => point.taskId == "597a0f5686f774273b74f676").All(point => guides.ForPoint(point) == null), "non-pickup Chemical 4 has no misleading pickup guide");
            }
            catch (Exception ex) { results.Add("FAIL unhandled: " + ex); }
            int failures = results.Count(s => s.StartsWith("FAIL"));
            results.Add("SUMMARY " + results.Count(s => s.StartsWith("PASS")) + " passed; " + failures + " failed");
            File.WriteAllLines(output, results.ToArray(), new UTF8Encoding(false));
            return failures == 0 ? 0 : 1;
        }
    }
}
