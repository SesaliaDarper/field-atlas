using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace TarkovLocator
{
    public sealed class PickupGuide
    {
        public string taskId { get; set; }
        public string objectiveName { get; set; }
        public string mapId { get; set; }
        public string title { get; set; }
        public string text { get; set; }
        public string image { get; set; }
        public string sourceUrl { get; set; }
        public string imageCredit { get; set; }
    }
    public sealed class PickupGuideDocument { public List<PickupGuide> guides { get; set; } }
    public sealed class PickupGuideCatalog
    {
        private List<PickupGuide> guides = new List<PickupGuide>();
        public static PickupGuideCatalog Load(string directory)
        {
            var catalog = new PickupGuideCatalog();
            string path = Path.Combine(directory, "guides.json");
            if (!File.Exists(path)) return catalog;
            var doc = Storage.Load<PickupGuideDocument>(path);
            if (doc != null && doc.guides != null) catalog.guides = doc.guides.Where(g => g != null && !String.IsNullOrWhiteSpace(g.taskId) && !String.IsNullOrWhiteSpace(g.text) && WebUrl(g.sourceUrl)).ToList();
            return catalog;
        }
        public PickupGuide ForPoint(MapPoint point)
        {
            if (point == null || point.taskId == null) return null;
            return guides.Where(g => g.taskId == point.taskId && (String.IsNullOrWhiteSpace(g.mapId) || g.mapId == point.mapId) &&
                (String.IsNullOrWhiteSpace(g.objectiveName) || g.objectiveName == point.objectiveName || g.objectiveName == point.objectiveNameEn)).OrderByDescending(g => !String.IsNullOrWhiteSpace(g.objectiveName)).FirstOrDefault();
        }
        public static bool WebUrl(string url) { Uri u; return Uri.TryCreate(url, UriKind.Absolute, out u) && (u.Scheme == "https" || u.Scheme == "http"); }
    }

    internal sealed class PickupGuideForm : Form
    {
        private Image guideImage;
        internal PickupGuideForm(PickupGuide guide, string directory)
        {
            Text = guide.title ?? "任务物品指引"; Font = DesktopStyle.Face(10); BackColor = DesktopStyle.Background; ForeColor = DesktopStyle.Ink;
            Size = new Size(790, 630); MinimumSize = new Size(470, 380); StartPosition = FormStartPosition.CenterParent;
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(18) };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); layout.RowStyles.Add(new RowStyle(SizeType.Percent, 62));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 38)); layout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); layout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); Controls.Add(layout);
            var title = new Label { Text = guide.title ?? "任务物品指引", AutoSize = true, ForeColor = DesktopStyle.Accent, Font = DesktopStyle.Face(14, FontStyle.Bold), Margin = new Padding(0, 0, 0, 12) }; layout.Controls.Add(title, 0, 0);
            var picture = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = DesktopStyle.Panel, Margin = new Padding(0, 0, 0, 10) };
            if (!String.IsNullOrWhiteSpace(guide.image))
            {
                string image = Path.GetFullPath(Path.Combine(directory, guide.image));
                if (image.StartsWith(Path.GetFullPath(directory).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase) && File.Exists(image))
                    try { using (Image original = Image.FromFile(image)) guideImage = new Bitmap(original); picture.Image = guideImage; } catch { }
            }
            layout.Controls.Add(picture, 0, 1);
            if (guideImage == null) { picture.Visible = false; layout.RowStyles[1].Height = 0; layout.RowStyles[2].Height = 100; }
            var text = new TextBox { Text = guide.text, ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, BackColor = DesktopStyle.Panel, ForeColor = DesktopStyle.Ink, BorderStyle = BorderStyle.None, Margin = Padding.Empty };
            layout.Controls.Add(text, 0, 2);
            var credit = new Label { Text = (guideImage == null ? "文字参考" : "图片参考 · " + (guide.imageCredit ?? "来源见链接")) + "  /  版本更新可能影响摆放", AutoSize = true, ForeColor = DesktopStyle.Muted, Margin = new Padding(0, 10, 0, 5) }; layout.Controls.Add(credit, 0, 3);
            var source = new LinkLabel { Text = "查看原始攻略来源 ↗", AutoSize = true, LinkColor = DesktopStyle.Accent, ActiveLinkColor = DesktopStyle.Ink, Margin = Padding.Empty };
            source.LinkClicked += delegate { if (PickupGuideCatalog.WebUrl(guide.sourceUrl)) try { Process.Start(new ProcessStartInfo(guide.sourceUrl) { UseShellExecute = true }); } catch { } };
            layout.Controls.Add(source, 0, 4);
        }
        protected override void Dispose(bool disposing) { if (disposing && guideImage != null) guideImage.Dispose(); base.Dispose(disposing); }
    }
}
