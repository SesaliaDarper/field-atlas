using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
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
            Text = guide.title ?? "任务物品指引";
            Font = DesktopStyle.Face(9.5f);
            BackColor = DesktopStyle.Background;
            ForeColor = DesktopStyle.Ink;
            Size = new Size(760, 580);
            MinimumSize = new Size(460, 360);
            StartPosition = FormStartPosition.CenterParent;
            HandleCreated += delegate { DesktopStyle.ApplyDarkChrome(this); };

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                Padding = new Padding(20, 16, 20, 16),
                BackColor = DesktopStyle.Background
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 58));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 42));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(layout);

            // Header block
            var header = new Panel { Dock = DockStyle.Top, Height = 46, Margin = new Padding(0, 0, 0, 12), BackColor = DesktopStyle.Background };
            header.Paint += delegate(object sender, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var badge = new Rectangle(0, 6, 30, 30);
                using (var bp = DesktopStyle.Button.Rounded(badge, 7))
                using (var bf = new SolidBrush(DesktopStyle.AccentSoft))
                using (var be = new Pen(DesktopStyle.AccentBorder))
                { e.Graphics.FillPath(bf, bp); e.Graphics.DrawPath(be, bp); }
                DesktopStyle.DrawIcon(e.Graphics, DesktopStyle.GlyphIcon.Guide, 15, 21, DesktopStyle.Accent, 1.35f);
                using (var rule = new Pen(DesktopStyle.Border))
                    e.Graphics.DrawLine(rule, 0, header.Height - 1, header.Width, header.Height - 1);
            };
            var titleLabel = new Label
            {
                Text = guide.title ?? "任务物品指引",
                Font = DesktopStyle.Face(12.5f, FontStyle.Bold),
                ForeColor = DesktopStyle.Ink,
                AutoEllipsis = true,
                Location = new Point(40, 2),
                Size = new Size(660, 24),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            var subLabel = new Label
            {
                Text = "PICKUP GUIDE  ·  拾取位置参考  ·  版本更新可能影响物品摆放",
                Font = DesktopStyle.Face(7.5f, FontStyle.Bold),
                ForeColor = DesktopStyle.Accent,
                Location = new Point(41, 25),
                AutoSize = true
            };
            header.Controls.Add(titleLabel);
            header.Controls.Add(subLabel);
            layout.Controls.Add(header, 0, 0);

            var picCard = new Panel { Dock = DockStyle.Fill, BackColor = DesktopStyle.Panel, Padding = new Padding(6), Margin = new Padding(0, 0, 0, 10) };
            picCard.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (var pen = new Pen(DesktopStyle.Border))
                    e.Graphics.DrawRectangle(pen, 0, 0, picCard.Width - 1, picCard.Height - 1);
            };
            var picture = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = DesktopStyle.Void };
            if (!String.IsNullOrWhiteSpace(guide.image))
            {
                string image = Path.GetFullPath(Path.Combine(directory, guide.image));
                if (image.StartsWith(Path.GetFullPath(directory).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase) && File.Exists(image))
                    try { using (Image original = Image.FromFile(image)) guideImage = new Bitmap(original); picture.Image = guideImage; } catch { }
            }
            picCard.Controls.Add(picture);
            layout.Controls.Add(picCard, 0, 1);
            if (guideImage == null) { picCard.Visible = false; layout.RowStyles[1].Height = 0; layout.RowStyles[2].Height = 100; }

            var textCard = new Panel { Dock = DockStyle.Fill, BackColor = DesktopStyle.Panel, Padding = new Padding(14, 12, 12, 12), Margin = new Padding(0, 0, 0, 12) };
            textCard.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (var pen = new Pen(DesktopStyle.Border))
                    e.Graphics.DrawRectangle(pen, 0, 0, textCard.Width - 1, textCard.Height - 1);
            };
            var text = new TextBox
            {
                Text = guide.text,
                ReadOnly = true,
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                Dock = DockStyle.Fill,
                BackColor = DesktopStyle.Panel,
                ForeColor = DesktopStyle.InkSoft,
                BorderStyle = BorderStyle.None,
                Font = DesktopStyle.Face(9.5f)
            };
            textCard.Controls.Add(text);
            layout.Controls.Add(textCard, 0, 2);

            // Footer bar
            var footer = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 3, RowCount = 1, BackColor = DesktopStyle.Background, Margin = Padding.Empty };
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var credit = new Label
            {
                Text = guideImage == null ? "文字参考" : "图片参考 · " + (guide.imageCredit ?? "来源见链接"),
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                ForeColor = DesktopStyle.Muted,
                Font = DesktopStyle.Face(8.25f)
            };
            var sourceBtn = new DesktopStyle.Button("查看原始攻略 ↗", delegate
            {
                if (PickupGuideCatalog.WebUrl(guide.sourceUrl))
                    try { Process.Start(new ProcessStartInfo(guide.sourceUrl) { UseShellExecute = true }); } catch { }
            })
            {
                Tone = DesktopStyle.ButtonTone.AccentSoft,
                Font = DesktopStyle.Face(8.5f),
                Margin = new Padding(0, 0, 6, 0)
            };
            var closeBtn = new DesktopStyle.Button("关闭", delegate { Close(); })
            {
                Font = DesktopStyle.Face(8.5f),
                Margin = Padding.Empty
            };
            footer.Controls.Add(credit, 0, 0);
            footer.Controls.Add(sourceBtn, 1, 0);
            footer.Controls.Add(closeBtn, 2, 0);
            layout.Controls.Add(footer, 0, 3);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && guideImage != null) guideImage.Dispose();
            base.Dispose(disposing);
        }
    }
}
