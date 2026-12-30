using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace TarkovLocator
{
    public sealed class MainForm : Form
    {
        [DllImport("user32.dll", SetLastError = true)] private static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);
        [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hwnd, int id);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW", SetLastError = true)] private static extern int GetWindowLong(IntPtr h, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongW", SetLastError = true)] private static extern int SetWindowLong(IntPtr h, int index, int value);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint color, byte alpha, uint flags);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);
        [DllImport("kernel32.dll", EntryPoint = "SetLastError")] private static extern void ClearNativeError(uint error);
        [DllImport("user32.dll")] private static extern bool ReleaseCapture();
        [DllImport("user32.dll", EntryPoint = "SendMessageW")] private static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr param, IntPtr data);

        private readonly string dataDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data");
        private readonly string settingsPath;
        private readonly List<MapDefinition> maps;
        private readonly PointCatalog pointCatalog;
        private readonly MissionCatalog missions;
        private readonly FloorCatalog floorCatalog;
        private readonly PickupGuideCatalog guideCatalog;
        private MapFloor shownFloor;
        private string manualFloorId;
        private string loadedMapImage;
        private bool objectiveFloorPreview;
        private PickupGuide shownGuide;

        private readonly ContextMenuStrip layerMenu = new ContextMenuStrip();
        private readonly Dictionary<PointLayer, ToolStripMenuItem> layerItems = new Dictionary<PointLayer, ToolStripMenuItem>();
        private readonly List<Image> layerIcons = new List<Image>();
        private readonly ToolStripMenuItem layerNames = new ToolStripMenuItem("显示其他点位名称") { CheckOnClick = true };
        private readonly ToolStripMenuItem extractNames = new ToolStripMenuItem("直接显示撤离点名称") { CheckOnClick = true };
        private readonly ContextMenuStrip windowMenu = new ContextMenuStrip();

        private DesktopStyle.Button layerButton, tasksButton, sourcesButton, browseMapButton;
        private DesktopStyle.Button prevObjective, nextObjective, focusObjective, floorButton, guideButton, windowButton, centerPlayerBtn;
        private Button compactButton;
        private Label zoomBadge;

        private PointLayers visibleLayers;
        private bool syncingLayers;
        private bool taskPanelOpen, sourcePanelOpen;
        private readonly TaskPicker taskPicker = new TaskPicker();
        private readonly CompactToolbar compactBar = new CompactToolbar();
        private string activeMissionId;
        private int objectiveIndex;
        private ProjectedPoint[] missionMapPoints = new ProjectedPoint[0];

        private readonly TableLayoutPanel sidebar = new TableLayoutPanel();
        private readonly Panel sidebarWrap = new Panel();
        private readonly TableLayoutPanel missionCard = new TableLayoutPanel();
        private readonly Label missionLabel = new Label(), missionObjective = new Label(), missionPosition = new Label();
        private readonly Label wpCoordX = new Label(), wpCoordY = new Label(), wpCoordZ = new Label();

        private readonly TableLayoutPanel workArea = new TableLayoutPanel();
        private readonly Panel mapFrame = new Panel();
        private readonly TableLayoutPanel mapInner = new TableLayoutPanel();
        private readonly UserSettings settings;
        private readonly MapCanvas canvas = new MapCanvas();
        private readonly ComboBox mapSelect = new ComboBox();
        private readonly TextBox folderBox = new TextBox();
        private readonly TextBox input = new TextBox();
        private readonly Label status = new Label(), sourceLabel = new Label(), mapHeading = new Label(), mapSubTag = new Label();
        private readonly DesktopStyle.CoordinateBar geoBar = new DesktopStyle.CoordinateBar();
        private readonly DesktopStyle.Toggle top = new DesktopStyle.Toggle(), follow = new DesktopStyle.Toggle();
        private readonly DesktopStyle.SwitchBox recycleAfterFix = new DesktopStyle.SwitchBox();

        private readonly Panel toolbar = new Panel();
        private readonly Panel headerSlot = new Panel();
        private readonly TableLayoutPanel inputDrawer = new TableLayoutPanel();
        private readonly TableLayoutPanel folderRow = new TableLayoutPanel(), pasteRow = new TableLayoutPanel();
        private readonly TableLayoutPanel zoomRow = new TableLayoutPanel();
        private readonly TableLayoutPanel footerBar = new TableLayoutPanel();
        private readonly TableLayoutPanel root = new TableLayoutPanel();

        private readonly Timer timer = new Timer();
        private readonly ToolTip tips = new ToolTip { InitialDelay = 250, ReshowDelay = 100 };
        private readonly NotifyIcon tray = new NotifyIcon();
        private FileSystemWatcher watcher;
        private ShotCleanupSession cleanup;
        private bool firstScan, recycling, smokeRecycle;
        private PositionFix lastAutomaticFix;
        private string cleanupMessage, protectedScreenshotPath;
        private bool manualDirectoryRead;
        private PositionFix current;
        private MapDefinition displayedMap;
        private string mapMessage;
        private string activeFolder, lastFingerprint, monitorMessage;
        private int requestVersion, completedVersion, interactionVersion;
        private bool scanning, closing, compact, clickThrough;
        private int scanGeneration, ticks;
        private bool hotkeyVisible, hotkeyClick;
        private IntPtr registeredHandle;
        private string clickRecoveryKey;
        private ToolStripMenuItem visibilityMenuItem, recoveryMenuItem;
        private Size fullSize;
        private static readonly Size FullMinimum = new Size(780, 500), CompactMinimum = new Size(340, 245);
        private readonly bool smoke;
        private readonly string previewPath;
        private DateTime lastFullScan = DateTime.MinValue;
        public bool SmokePassed { get; private set; }

        public MainForm(bool smokeTest, string previewOutput = null)
        {
            smoke = smokeTest;
            previewPath = previewOutput;
            maps = Storage.ReadMaps(dataDir);
            string pointDataError = null;
            try { pointCatalog = PointCatalog.Load(dataDir, maps); }
            catch (Exception ex) { pointCatalog = new PointCatalog(); pointDataError = ex.Message; }
            try { missions = new MissionCatalog(dataDir, maps, pointCatalog); }
            catch { missions = new MissionCatalog("", maps, pointCatalog); }
            floorCatalog = FloorCatalog.Load(dataDir);
            guideCatalog = PickupGuideCatalog.Load(dataDir);

            string settingsDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TarkovLocator");
            settingsPath = Path.Combine(settingsDir, "settings.json");
            try { settings = !smoke && File.Exists(settingsPath) ? Storage.Load<UserSettings>(settingsPath) : new UserSettings(); }
            catch { settings = new UserSettings(); }
            if (settings == null) settings = new UserSettings();

            Text = "Field Atlas  ·  塔科夫地图台";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application;
            Font = DesktopStyle.Face(9);
            BackColor = DesktopStyle.Background;
            ForeColor = DesktopStyle.Ink;
            taskPanelOpen = settings.TaskPanelOpen;
            sourcePanelOpen = !smoke && !Directory.Exists(settings.DirectoryPath);
            MinimumSize = FullMinimum;
            Size = new Size(
                Math.Max(FullMinimum.Width, Math.Min(Screen.PrimaryScreen.WorkingArea.Width, settings.WindowWidth)),
                Math.Max(FullMinimum.Height, Math.Min(Screen.PrimaryScreen.WorkingArea.Height, settings.WindowHeight)));
            StartPosition = FormStartPosition.CenterScreen;
            Rectangle saved = new Rectangle(settings.WindowX, settings.WindowY, Width, Height);
            if (settings.WindowX != -1 && Screen.AllScreens.Any(s => Rectangle.Intersect(s.WorkingArea, saved).Width >= 100 && Rectangle.Intersect(s.WorkingArea, saved).Height >= 100))
            { StartPosition = FormStartPosition.Manual; Location = saved.Location; }
            TopMost = settings.AlwaysOnTop;
            Opacity = Math.Max(50, Math.Min(100, settings.OpacityPercent)) / 100.0;
            KeyPreview = true;
            AllowDrop = true;
            DoubleBuffered = true;

            // Root layout: 0 Header | 1 Input Drawer | 2 WorkArea (100%) | 3 Footer
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 1;
            root.RowCount = 4;
            root.Padding = Padding.Empty;
            root.Margin = Padding.Empty;
            root.BackColor = DesktopStyle.Background;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(root);

            // Hidden model ComboBox preserves existing selection API and smoke tests.
            mapSelect.DropDownStyle = ComboBoxStyle.DropDownList;
            mapSelect.Items.Add("自动选图");
            mapSelect.Items.AddRange(maps.Cast<object>().ToArray());

            BuildHeader(pointDataError);
            BuildInputDrawer();
            BuildWorkArea();
            BuildFooter();
            SetupWindowMenu();

            mapSelect.SelectedIndexChanged += delegate { SelectMap(); };
            int selected = maps.FindIndex(m => m.id == settings.MapId);
            mapSelect.SelectedIndex = selected + 1;
            taskPicker.SetOptions(missions.ForMap(displayedMap == null ? null : displayedMap.id), settings.ActiveMissionId);
            ApplyTaskSelection();
            RefreshLayout();

            DragEnter += delegate(object s, DragEventArgs e)
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop) || e.Data.GetDataPresent(DataFormats.UnicodeText))
                    e.Effect = DragDropEffects.Copy;
            };
            DragDrop += delegate(object s, DragEventArgs e)
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop))
                {
                    string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
                    if (files != null && files.Length > 0) ParseInput(files[0]);
                }
                else if (e.Data.GetDataPresent(DataFormats.UnicodeText))
                    ParseInput((string)e.Data.GetData(DataFormats.UnicodeText));
            };
            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Control && e.KeyCode == Keys.V && !taskPicker.ContainsFocus && !folderBox.Focused && !input.Focused)
                { PastePosition(); e.SuppressKeyPress = true; }
            };

            ContextMenuStrip trayMenu = new ContextMenuStrip
            {
                BackColor = DesktopStyle.Panel,
                ForeColor = DesktopStyle.Ink,
                Renderer = new DesktopStyle.MenuRenderer()
            };
            visibilityMenuItem = (ToolStripMenuItem)trayMenu.Items.Add("显示 / 隐藏", null, delegate { ToggleVisible(); });
            recoveryMenuItem = (ToolStripMenuItem)trayMenu.Items.Add("关闭鼠标穿透并恢复窗口", null, delegate { RestoreWindow(); });
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("退出", null, delegate { Close(); });
            tray.Icon = Icon;
            tray.Text = "Field Atlas · 塔科夫地图台";
            tray.ContextMenuStrip = trayMenu;
            tray.Visible = !smoke;
            tray.DoubleClick += delegate { RestoreWindow(); };

            HandleCreated += delegate
            {
                DesktopStyle.ApplyDarkChrome(this);
                if (!closing) RegisterOverlayKeys();
            };
            Shown += delegate
            {
                DesktopStyle.ApplyDarkChrome(this);
                RegisterOverlayKeys();
                if (!smoke) SetFolder(folderBox.Text, false);
                if (!hotkeyVisible || !hotkeyClick || clickRecoveryKey != "Ctrl+Alt+L") ShowOverlayNotice("窗口快捷键", RecoveryInstructions());
                if (smoke) RunSmoke();
            };
            timer.Interval = 1000;
            timer.Tick += delegate { TickMonitor(); };
            timer.Start();
        }

        private void BuildHeader(string pointDataError)
        {
            headerSlot.AutoSize = true;
            headerSlot.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            headerSlot.Dock = DockStyle.Top;
            headerSlot.Margin = Padding.Empty;
            headerSlot.BackColor = DesktopStyle.Panel;

            // Compact mini-map single-row header
            compactBar.Dock = DockStyle.Top;
            compactBar.Height = 34;
            compactBar.Visible = false;
            compactBar.MapClicked += delegate { ShowBrowseMaps(compactBar); };
            compactBar.TopClicked += delegate { top.Checked = !top.Checked; };
            compactBar.PassThroughClicked += delegate { ToggleClickThrough(); };
            compactBar.CenterClicked += delegate { canvas.CenterPlayer(); };
            compactBar.ExpandClicked += delegate { SetCompact(false); };
            compactBar.DragRequested += delegate { ReleaseCapture(); SendMessage(Handle, 0x00A1, new IntPtr(2), IntPtr.Zero); };
            var compactFloorMenu = new ContextMenuStrip();
            compactFloorMenu.Opening += delegate(object sender, System.ComponentModel.CancelEventArgs e) { e.Cancel = true; ShowFloors(compactBar); };
            compactBar.ContextMenuStrip = compactFloorMenu;
            headerSlot.Controls.Add(compactBar);

            // Unified 50px desktop command bar
            toolbar.Dock = DockStyle.Top;
            toolbar.Height = 50;
            toolbar.Margin = Padding.Empty;
            toolbar.BackColor = DesktopStyle.Panel;
            toolbar.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (var rule = new Pen(DesktopStyle.Border))
                    e.Graphics.DrawLine(rule, 0, toolbar.Height - 1, toolbar.Width, toolbar.Height - 1);
            };

            var barGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(12, 0, 12, 1),
                Margin = Padding.Empty,
                BackColor = DesktopStyle.Panel
            };
            barGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            barGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            barGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var leftFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Margin = Padding.Empty,
                Padding = new Padding(0, 8, 0, 0),
                BackColor = DesktopStyle.Panel
            };

            var brandGlyph = new DesktopStyle.Glyph(30) { Margin = new Padding(0, 1, 9, 0) };
            leftFlow.Controls.Add(brandGlyph);

            var brandText = new Panel { Width = 86, Height = 32, Margin = new Padding(0, 0, 4, 0), BackColor = DesktopStyle.Panel };
            var brandTitle = new Label
            {
                Text = "FIELD ATLAS",
                Font = DesktopStyle.Face(9.5f, FontStyle.Bold),
                ForeColor = DesktopStyle.Ink,
                Location = new Point(0, 0),
                AutoSize = true,
                UseMnemonic = false
            };
            var brandSub = new Label
            {
                Text = "塔科夫地图台",
                Font = DesktopStyle.Face(7.25f),
                ForeColor = DesktopStyle.Muted,
                Location = new Point(1, 17),
                AutoSize = true,
                UseMnemonic = false
            };
            brandText.Controls.Add(brandTitle);
            brandText.Controls.Add(brandSub);
            leftFlow.Controls.Add(brandText);

            var sep1 = MakeDivider();
            leftFlow.Controls.Add(sep1);

            browseMapButton = new DesktopStyle.Button("地图 ▾", delegate { ShowBrowseMaps(); })
            {
                Icon = DesktopStyle.GlyphIcon.Map,
                Font = DesktopStyle.Face(8.75f, FontStyle.Bold),
                MinimumSize = new Size(76, 30),
                Margin = new Padding(2, 1, 4, 1)
            };
            leftFlow.Controls.Add(browseMapButton);

            floorButton = new DesktopStyle.Button("楼层 ▾", delegate { ShowFloors(floorButton); })
            {
                Icon = DesktopStyle.GlyphIcon.Floor,
                Font = DesktopStyle.Face(8.5f),
                Tone = DesktopStyle.ButtonTone.AccentSoft,
                MinimumSize = new Size(64, 30),
                Margin = new Padding(0, 1, 4, 1),
                Visible = false
            };
            leftFlow.Controls.Add(floorButton);

            layerButton = new DesktopStyle.Button("图层 ▾", delegate { layerMenu.Show(layerButton, new Point(0, layerButton.Height + 3)); })
            {
                Icon = DesktopStyle.GlyphIcon.Layers,
                Font = DesktopStyle.Face(8.5f),
                Margin = new Padding(0, 1, 4, 1)
            };
            leftFlow.Controls.Add(layerButton);

            var rightFlow = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Margin = Padding.Empty,
                Padding = new Padding(0, 8, 0, 0),
                BackColor = DesktopStyle.Panel
            };

            top.Text = "置顶";
            top.Checked = TopMost;
            top.CheckedChanged += delegate { TopMost = top.Checked; RefreshCompactBar(); };

            follow.Text = "跟随";
            follow.Checked = settings.Follow;
            follow.CheckedChanged += delegate { canvas.Follow = follow.Checked; canvas.Invalidate(); };

            sourcesButton = new DesktopStyle.Button("截图输入", delegate { sourcePanelOpen = !sourcePanelOpen; RefreshLayout(); })
            {
                Icon = DesktopStyle.GlyphIcon.Input,
                Font = DesktopStyle.Face(8.5f),
                Tone = DesktopStyle.ButtonTone.Ghost,
                Margin = new Padding(0, 1, 3, 1)
            };
            rightFlow.Controls.Add(sourcesButton);

            tasksButton = new DesktopStyle.Button("本图任务", delegate { ToggleTaskPanel(); })
            {
                Icon = DesktopStyle.GlyphIcon.Tasks,
                Font = DesktopStyle.Face(8.5f),
                Tone = DesktopStyle.ButtonTone.Ghost,
                Margin = new Padding(0, 1, 3, 1)
            };
            rightFlow.Controls.Add(tasksButton);

            windowButton = new DesktopStyle.Button("窗口 ▾", delegate { windowMenu.Show(windowButton, new Point(0, windowButton.Height + 3)); })
            {
                Icon = DesktopStyle.GlyphIcon.Window,
                Font = DesktopStyle.Face(8.5f),
                Tone = DesktopStyle.ButtonTone.Ghost,
                Margin = new Padding(0, 1, 5, 1)
            };
            rightFlow.Controls.Add(windowButton);

            var sep2 = MakeDivider();
            sep2.Margin = new Padding(2, 6, 6, 0);
            rightFlow.Controls.Add(sep2);

            var compactBtn = new DesktopStyle.Button("小窗", delegate { SetCompact(!compact); })
            {
                Icon = DesktopStyle.GlyphIcon.Compact,
                Font = DesktopStyle.Face(8.5f, FontStyle.Bold),
                Tone = DesktopStyle.ButtonTone.AccentSoft,
                MinimumSize = new Size(64, 30),
                Margin = new Padding(0, 1, 0, 1)
            };
            compactButton = compactBtn;
            rightFlow.Controls.Add(compactBtn);

            barGrid.Controls.Add(leftFlow, 0, 0);
            barGrid.Controls.Add(rightFlow, 1, 0);
            toolbar.Controls.Add(barGrid);
            headerSlot.Controls.Add(toolbar);

            SetupLayers(pointDataError);
            root.Controls.Add(headerSlot, 0, 0);
        }

        private static Panel MakeDivider()
        {
            var div = new Panel { Width = 1, Height = 20, Margin = new Padding(8, 6, 8, 0), BackColor = DesktopStyle.Border };
            return div;
        }

        private void BuildInputDrawer()
        {
            inputDrawer.Dock = DockStyle.Top;
            inputDrawer.AutoSize = true;
            inputDrawer.ColumnCount = 1;
            inputDrawer.RowCount = 2;
            inputDrawer.BackColor = DesktopStyle.Panel;
            inputDrawer.Padding = new Padding(12, 8, 12, 8);
            inputDrawer.Margin = Padding.Empty;
            inputDrawer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            inputDrawer.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            inputDrawer.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            inputDrawer.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (var rule = new Pen(DesktopStyle.Border))
                    e.Graphics.DrawLine(rule, 0, inputDrawer.Height - 1, inputDrawer.Width, inputDrawer.Height - 1);
            };

            // Row 1: Screenshot directory
            SetupInputRow(folderRow, 4);
            folderRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 62));
            folderRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            folderRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            folderRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            var folderCaption = MakeRowTag("目录");
            DesktopStyle.ThemeInput(folderBox);
            folderBox.Text = settings.DirectoryPath;
            folderBox.Dock = DockStyle.Fill;
            folderBox.AccessibleName = "游戏截图目录";
            folderBox.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { SetFolder(folderBox.Text); e.SuppressKeyPress = true; } };
            var folderFrame = new DesktopStyle.InputFrame(folderBox, DesktopStyle.GlyphIcon.Folder) { Dock = DockStyle.Fill, Margin = new Padding(0, 1, 6, 1) };
            folderFrame.Controls.Add(folderBox);

            var browseDirBtn = new DesktopStyle.Button("选择…", delegate
            {
                using (FolderBrowserDialog d = new FolderBrowserDialog())
                {
                    d.Description = "选择塔科夫原生截图目录";
                    if (Directory.Exists(folderBox.Text)) d.SelectedPath = folderBox.Text;
                    if (d.ShowDialog(this) == DialogResult.OK) { folderBox.Text = d.SelectedPath; SetFolder(d.SelectedPath); }
                }
            }) { Icon = DesktopStyle.GlyphIcon.Folder, Font = DesktopStyle.Face(8.5f), Margin = new Padding(0, 1, 4, 1) };

            var readLatestBtn = new DesktopStyle.Button("读取最新", delegate { SetFolder(folderBox.Text); })
            {
                Icon = DesktopStyle.GlyphIcon.Refresh,
                Font = DesktopStyle.Face(8.5f),
                Margin = new Padding(0, 1, 0, 1)
            };

            folderRow.Controls.Add(folderCaption, 0, 0);
            folderRow.Controls.Add(folderFrame, 1, 0);
            folderRow.Controls.Add(browseDirBtn, 2, 0);
            folderRow.Controls.Add(readLatestBtn, 3, 0);
            inputDrawer.Controls.Add(folderRow, 0, 0);

            // Row 2: Manual paste / drag input + recycle toggle
            SetupInputRow(pasteRow, 5);
            pasteRow.Margin = new Padding(0, 6, 0, 0);
            pasteRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 62));
            pasteRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            pasteRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            pasteRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            pasteRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            var pasteCaption = MakeRowTag("输入");
            DesktopStyle.ThemeInput(input);
            input.Dock = DockStyle.Fill;
            input.AccessibleName = "截图文件名或坐标";
            input.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { ParseInput(input.Text); e.SuppressKeyPress = true; } };
            var pasteFrame = new DesktopStyle.InputFrame(input, DesktopStyle.GlyphIcon.Paste) { Dock = DockStyle.Fill, Margin = new Padding(0, 1, 6, 1) };
            pasteFrame.Controls.Add(input);
            tips.SetToolTip(input, "粘贴截图文件名、完整路径或 X,Y,Z；按回车解析。也可直接拖入截图文件。");

            var pasteBtn = new DesktopStyle.Button("粘贴", delegate { PastePosition(); })
            { Icon = DesktopStyle.GlyphIcon.Paste, Font = DesktopStyle.Face(8.5f), Margin = new Padding(0, 1, 4, 1) };

            var parseBtn = new DesktopStyle.Button("解析定位", delegate { ParseInput(input.Text); })
            {
                Icon = DesktopStyle.GlyphIcon.Parse,
                Tone = DesktopStyle.ButtonTone.Primary,
                Font = DesktopStyle.Face(8.5f, FontStyle.Bold),
                Margin = new Padding(0, 1, 8, 1)
            };

            recycleAfterFix.Text = "定位后回收新截图";
            recycleAfterFix.Font = DesktopStyle.Face(8.25f);
            recycleAfterFix.Checked = settings.RecycleNewScreenshots;
            recycleAfterFix.Anchor = AnchorStyles.Left;
            recycleAfterFix.Margin = new Padding(2, 2, 0, 2);
            tips.SetToolTip(recycleAfterFix, "仅回收开启后自动监视并成功定位的原生新截图，移入 Windows 回收站。启动/重选目录初读、手动读取、粘贴和历史文件均保留。");
            recycleAfterFix.CheckedChanged += delegate { if (activeFolder != null) SetFolder(activeFolder, false); };

            pasteRow.Controls.Add(pasteCaption, 0, 0);
            pasteRow.Controls.Add(pasteFrame, 1, 0);
            pasteRow.Controls.Add(pasteBtn, 2, 0);
            pasteRow.Controls.Add(parseBtn, 3, 0);
            pasteRow.Controls.Add(recycleAfterFix, 4, 0);
            inputDrawer.Controls.Add(pasteRow, 0, 1);

            root.Controls.Add(inputDrawer, 0, 1);
        }

        private static void SetupInputRow(TableLayoutPanel row, int cols)
        {
            row.Dock = DockStyle.Top;
            row.AutoSize = true;
            row.ColumnCount = cols;
            row.RowCount = 1;
            row.Margin = Padding.Empty;
            row.BackColor = DesktopStyle.Panel;
            row.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        }

        private static Label MakeRowTag(string text)
        {
            return new Label
            {
                Text = text,
                Font = DesktopStyle.Face(8.25f, FontStyle.Bold),
                ForeColor = DesktopStyle.Muted,
                Anchor = AnchorStyles.Left,
                AutoSize = true,
                Margin = new Padding(2, 0, 4, 0),
                UseMnemonic = false
            };
        }

        private void BuildWorkArea()
        {
            workArea.Dock = DockStyle.Fill;
            workArea.Margin = Padding.Empty;
            workArea.BackColor = DesktopStyle.Background;
            workArea.ColumnCount = 2;
            workArea.RowCount = 1;
            workArea.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            workArea.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 344));
            workArea.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            // Map viewport container
            mapFrame.Dock = DockStyle.Fill;
            mapFrame.Margin = Padding.Empty;
            mapFrame.Padding = Padding.Empty;
            mapFrame.BackColor = DesktopStyle.Void;

            mapInner.Dock = DockStyle.Fill;
            mapInner.ColumnCount = 1;
            mapInner.RowCount = 3;
            mapInner.Margin = Padding.Empty;
            mapInner.Padding = Padding.Empty;
            mapInner.BackColor = DesktopStyle.Void;
            mapInner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            mapInner.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            mapInner.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            mapInner.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            // Slim 36px viewport toolbar strip
            zoomRow.Dock = DockStyle.Top;
            zoomRow.Height = 36;
            zoomRow.ColumnCount = 2;
            zoomRow.RowCount = 1;
            zoomRow.Padding = new Padding(12, 0, 8, 1);
            zoomRow.Margin = Padding.Empty;
            zoomRow.BackColor = DesktopStyle.Background;
            zoomRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            zoomRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            zoomRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            zoomRow.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (var rule = new Pen(DesktopStyle.Border))
                    e.Graphics.DrawLine(rule, 0, zoomRow.Height - 1, zoomRow.Width, zoomRow.Height - 1);
            };

            var headingFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Margin = Padding.Empty,
                Padding = new Padding(0, 7, 0, 0),
                BackColor = DesktopStyle.Background
            };
            mapHeading.Text = "离线图集";
            mapHeading.Font = DesktopStyle.Face(9.25f, FontStyle.Bold);
            mapHeading.AutoSize = true;
            mapHeading.ForeColor = DesktopStyle.Ink;
            mapHeading.Margin = new Padding(0, 2, 10, 0);
            mapHeading.UseMnemonic = false;

            mapSubTag.Text = "";
            mapSubTag.Font = DesktopStyle.Face(7.75f, FontStyle.Bold);
            mapSubTag.ForeColor = DesktopStyle.Accent;
            mapSubTag.AutoSize = true;
            mapSubTag.Margin = new Padding(0, 4, 0, 0);
            mapSubTag.UseMnemonic = false;

            headingFlow.Controls.Add(mapHeading);
            headingFlow.Controls.Add(mapSubTag);

            var zoomControls = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Margin = Padding.Empty,
                Padding = new Padding(0, 4, 0, 0),
                BackColor = DesktopStyle.Background
            };

            var zoomOutBtn = new DesktopStyle.Button("", delegate { canvas.ZoomBy(1 / 1.3); })
            {
                Icon = DesktopStyle.GlyphIcon.Minus,
                Tone = DesktopStyle.ButtonTone.Ghost,
                MinimumSize = new Size(28, 26),
                Size = new Size(28, 26),
                Margin = new Padding(0, 0, 1, 0)
            };
            tips.SetToolTip(zoomOutBtn, "缩小");

            zoomBadge = new Label
            {
                Text = "100%",
                Font = DesktopStyle.Mono(8f, FontStyle.Bold),
                ForeColor = DesktopStyle.InkSoft,
                TextAlign = ContentAlignment.MiddleCenter,
                Size = new Size(44, 26),
                Margin = new Padding(0, 0, 1, 0),
                UseMnemonic = false
            };

            var zoomInBtn = new DesktopStyle.Button("", delegate { canvas.ZoomBy(1.3); })
            {
                Icon = DesktopStyle.GlyphIcon.Plus,
                Tone = DesktopStyle.ButtonTone.Ghost,
                MinimumSize = new Size(28, 26),
                Size = new Size(28, 26),
                Margin = new Padding(0, 0, 6, 0)
            };
            tips.SetToolTip(zoomInBtn, "放大");

            var fitBtn = new DesktopStyle.Button("全图", delegate { canvas.ResetView(); })
            {
                Icon = DesktopStyle.GlyphIcon.Fit,
                Tone = DesktopStyle.ButtonTone.Ghost,
                Font = DesktopStyle.Face(8.25f),
                MinimumSize = new Size(52, 26),
                Height = 26,
                Margin = new Padding(0, 0, 2, 0)
            };
            tips.SetToolTip(fitBtn, "复位全图视角（双击地图）");

            centerPlayerBtn = new DesktopStyle.Button("回中", delegate { canvas.CenterPlayer(); })
            {
                Icon = DesktopStyle.GlyphIcon.Center,
                Tone = DesktopStyle.ButtonTone.Ghost,
                Font = DesktopStyle.Face(8.25f),
                MinimumSize = new Size(52, 26),
                Height = 26,
                Enabled = false,
                Margin = Padding.Empty
            };
            tips.SetToolTip(centerPlayerBtn, "以最新截图位置为中心");

            zoomControls.Controls.Add(zoomOutBtn);
            zoomControls.Controls.Add(zoomBadge);
            zoomControls.Controls.Add(zoomInBtn);
            zoomControls.Controls.Add(fitBtn);
            zoomControls.Controls.Add(centerPlayerBtn);

            zoomRow.Controls.Add(headingFlow, 0, 0);
            zoomRow.Controls.Add(zoomControls, 1, 0);
            mapInner.Controls.Add(zoomRow, 0, 0);

            canvas.Dock = DockStyle.Fill;
            canvas.Margin = Padding.Empty;
            canvas.MinimumSize = new Size(120, 80);
            canvas.Follow = follow.Checked;
            canvas.ZoomChanged += delegate(double z) { zoomBadge.Text = ((int)Math.Round(z * 100)).ToString(CultureInfo.InvariantCulture) + "%"; };
            tips.SetToolTip(canvas, "滚轮缩放 · 拖拽平移 · 双击复位全图");
            mapInner.Controls.Add(canvas, 0, 1);

            geoBar.Dock = DockStyle.Bottom;
            mapInner.Controls.Add(geoBar, 0, 2);

            mapFrame.Controls.Add(mapInner);
            workArea.Controls.Add(mapFrame, 0, 0);

            // Seamless Right Sidebar with crisp 1px left divider
            sidebarWrap.Dock = DockStyle.Fill;
            sidebarWrap.Margin = Padding.Empty;
            sidebarWrap.Padding = new Padding(1, 0, 0, 0);
            sidebarWrap.BackColor = DesktopStyle.Border;

            sidebar.Dock = DockStyle.Fill;
            sidebar.ColumnCount = 1;
            sidebar.RowCount = 2;
            sidebar.Margin = Padding.Empty;
            sidebar.Padding = Padding.Empty;
            sidebar.BackColor = DesktopStyle.Panel;
            sidebar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            sidebar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            sidebar.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            taskPicker.Dock = DockStyle.Fill;
            taskPicker.Margin = Padding.Empty;
            sidebar.Controls.Add(taskPicker, 0, 0);

            SetupMissionCard();
            sidebar.Controls.Add(missionCard, 0, 1);

            sidebarWrap.Controls.Add(sidebar);
            workArea.Controls.Add(sidebarWrap, 1, 0);

            taskPicker.SelectionChanged += delegate { ApplyTaskSelection(); };
            canvas.ObjectiveClicked += delegate(ProjectedPoint point)
            {
                int index = Array.IndexOf(missionMapPoints, point);
                if (index >= 0) SelectObjective(index, false);
            };
            canvas.HasGuide = delegate(MapPoint point) { return guideCatalog.ForPoint(point) != null; };
            canvas.GuideClicked += delegate(ProjectedPoint point)
            {
                int index = Array.IndexOf(missionMapPoints, point);
                if (index >= 0) { SelectObjective(index, false); ShowPickupGuide(); }
            };
            canvas.FloorHintClicked += delegate(MapFloor floor) { PreviewFloor(floor); };

            root.Controls.Add(workArea, 0, 2);
        }

        private void BuildFooter()
        {
            footerBar.Dock = DockStyle.Bottom;
            footerBar.Height = 25;
            footerBar.ColumnCount = 2;
            footerBar.RowCount = 1;
            footerBar.Margin = Padding.Empty;
            footerBar.Padding = new Padding(12, 0, 12, 0);
            footerBar.BackColor = DesktopStyle.Background;
            footerBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            footerBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            footerBar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            footerBar.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (var rule = new Pen(DesktopStyle.Border))
                    e.Graphics.DrawLine(rule, 0, 0, footerBar.Width, 0);
            };

            status.Dock = DockStyle.Fill;
            status.TextAlign = ContentAlignment.MiddleLeft;
            status.AutoEllipsis = true;
            status.Font = DesktopStyle.Face(7.75f);
            status.ForeColor = DesktopStyle.Muted;
            status.Text = "等待截图";
            status.UseMnemonic = false;

            sourceLabel.AutoSize = false;
            sourceLabel.Size = new Size(340, 17);
            sourceLabel.Anchor = AnchorStyles.Right;
            sourceLabel.Margin = new Padding(12, 0, 0, 0);
            sourceLabel.TextAlign = ContentAlignment.MiddleRight;
            sourceLabel.AutoEllipsis = true;
            sourceLabel.Font = DesktopStyle.Mono(7.5f);
            sourceLabel.ForeColor = DesktopStyle.Muted;
            sourceLabel.UseMnemonic = false;

            footerBar.Controls.Add(status, 0, 0);
            footerBar.Controls.Add(sourceLabel, 1, 0);
            root.Controls.Add(footerBar, 0, 3);
        }

        private void SetupMissionCard()
        {
            missionCard.Dock = DockStyle.Bottom;
            missionCard.AutoSize = true;
            missionCard.ColumnCount = 1;
            missionCard.RowCount = 5;
            missionCard.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            missionCard.Padding = new Padding(14, 12, 14, 13);
            missionCard.Margin = Padding.Empty;
            missionCard.BackColor = DesktopStyle.Card;
            for (int i = 0; i < 5; i++) missionCard.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            missionCard.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (var topLine = new Pen(DesktopStyle.Border))
                    e.Graphics.DrawLine(topLine, 0, 0, missionCard.Width, 0);
                using (var accent = new Pen(DesktopStyle.Accent, 2f))
                    e.Graphics.DrawLine(accent, 0, 1, 72, 1);
            };

            // Row 0: Eyebrow + counter badge
            var eyebrowRow = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = DesktopStyle.Card,
                Margin = new Padding(0, 0, 0, 5)
            };
            eyebrowRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            eyebrowRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var eyebrow = new Label
            {
                Text = "当前目标  ·  WAYPOINT",
                Font = DesktopStyle.Face(7.5f, FontStyle.Bold),
                ForeColor = DesktopStyle.Accent,
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                UseMnemonic = false
            };
            missionPosition.Text = "0 / 0";
            missionPosition.Font = DesktopStyle.Mono(7.75f, FontStyle.Bold);
            missionPosition.ForeColor = DesktopStyle.Accent;
            missionPosition.BackColor = DesktopStyle.Card;
            missionPosition.Padding = new Padding(7, 2, 7, 2);
            missionPosition.AutoSize = true;
            missionPosition.Anchor = AnchorStyles.Right;
            missionPosition.UseMnemonic = false;
            missionPosition.Paint += delegate(object sender, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.Clear(DesktopStyle.Card);
                var r = new Rectangle(0, 0, missionPosition.Width - 1, missionPosition.Height - 1);
                using (var path = DesktopStyle.Button.Rounded(r, 5))
                using (var fill = new SolidBrush(DesktopStyle.AccentSoft))
                using (var pen = new Pen(DesktopStyle.AccentBorder))
                { e.Graphics.FillPath(fill, path); e.Graphics.DrawPath(pen, path); }
                TextRenderer.DrawText(e.Graphics, missionPosition.Text, missionPosition.Font, missionPosition.ClientRectangle, DesktopStyle.Accent,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            };
            eyebrowRow.Controls.Add(eyebrow, 0, 0);
            eyebrowRow.Controls.Add(missionPosition, 1, 0);
            missionCard.Controls.Add(eyebrowRow, 0, 0);

            // Row 1: Title
            missionLabel.Dock = DockStyle.Top;
            missionLabel.AutoSize = false;
            missionLabel.Height = 25;
            missionLabel.AutoEllipsis = true;
            missionLabel.Font = DesktopStyle.Face(11.5f, FontStyle.Bold);
            missionLabel.ForeColor = DesktopStyle.Ink;
            missionLabel.Margin = new Padding(0, 0, 0, 3);
            missionLabel.UseMnemonic = false;
            missionCard.Controls.Add(missionLabel, 0, 1);

            // Row 2: Objective text (wrapped up to 2 lines cleanly)
            missionObjective.Dock = DockStyle.Top;
            missionObjective.AutoSize = false;
            missionObjective.Height = 36;
            missionObjective.AutoEllipsis = true;
            missionObjective.Font = DesktopStyle.Face(8.5f);
            missionObjective.ForeColor = DesktopStyle.InkSoft;
            missionObjective.Margin = new Padding(0, 0, 0, 8);
            missionObjective.UseMnemonic = false;
            missionCard.Controls.Add(missionObjective, 0, 2);

            // Row 3: 3-column tactical coordinate grid
            var coordGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 45,
                ColumnCount = 3,
                RowCount = 1,
                BackColor = DesktopStyle.Card,
                Margin = new Padding(0, 0, 0, 10)
            };
            coordGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            coordGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            coordGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.34f));
            coordGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            coordGrid.Controls.Add(MakeCoordCell("X", wpCoordX, new Padding(0, 0, 3, 0)), 0, 0);
            coordGrid.Controls.Add(MakeCoordCell("Y", wpCoordY, new Padding(2, 0, 2, 0)), 1, 0);
            coordGrid.Controls.Add(MakeCoordCell("Z", wpCoordZ, new Padding(3, 0, 0, 0)), 2, 0);
            missionCard.Controls.Add(coordGrid, 0, 3);

            // Row 4: Action buttons
            var actions = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                WrapContents = true,
                BackColor = DesktopStyle.Card,
                Margin = Padding.Empty
            };
            prevObjective = new DesktopStyle.Button("", delegate { SelectObjective(objectiveIndex - 1, false); })
            {
                Icon = DesktopStyle.GlyphIcon.Prev,
                MinimumSize = new Size(32, 30),
                Size = new Size(32, 30),
                Margin = new Padding(0, 0, 4, 0)
            };
            tips.SetToolTip(prevObjective, "上一个目标点");

            nextObjective = new DesktopStyle.Button("", delegate { SelectObjective(objectiveIndex + 1, false); })
            {
                Icon = DesktopStyle.GlyphIcon.Next,
                MinimumSize = new Size(32, 30),
                Size = new Size(32, 30),
                Margin = new Padding(0, 0, 8, 0)
            };
            tips.SetToolTip(nextObjective, "下一个目标点");

            focusObjective = new DesktopStyle.Button("定位目标", delegate { SelectObjective(objectiveIndex, true); })
            {
                Icon = DesktopStyle.GlyphIcon.Locate,
                Tone = DesktopStyle.ButtonTone.Primary,
                Font = DesktopStyle.Face(8.5f, FontStyle.Bold),
                MinimumSize = new Size(86, 30),
                Margin = new Padding(0, 0, 6, 0)
            };

            guideButton = new DesktopStyle.Button("拾取指引", delegate { ShowPickupGuide(); })
            {
                Icon = DesktopStyle.GlyphIcon.Guide,
                Tone = DesktopStyle.ButtonTone.AccentSoft,
                Font = DesktopStyle.Face(8.5f),
                Margin = Padding.Empty
            };

            actions.Controls.Add(prevObjective);
            actions.Controls.Add(nextObjective);
            actions.Controls.Add(focusObjective);
            actions.Controls.Add(guideButton);
            missionCard.Controls.Add(actions, 0, 4);
        }

        private static Panel MakeCoordCell(string axis, Label valueLabel, Padding margin)
        {
            var cell = new Panel { Dock = DockStyle.Fill, BackColor = DesktopStyle.Void, Margin = margin };
            cell.Paint += delegate(object sender, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var path = DesktopStyle.Button.Rounded(new Rectangle(0, 0, cell.Width - 1, cell.Height - 1), 5))
                using (var pen = new Pen(DesktopStyle.Border))
                    e.Graphics.DrawPath(pen, path);
            };
            var axisLabel = new Label
            {
                Text = axis,
                Font = DesktopStyle.Face(7f, FontStyle.Bold),
                ForeColor = DesktopStyle.Accent,
                Location = new Point(8, 5),
                AutoSize = true,
                BackColor = DesktopStyle.Void,
                UseMnemonic = false
            };
            valueLabel.Text = "—";
            valueLabel.Font = DesktopStyle.Mono(9f, FontStyle.Regular);
            valueLabel.ForeColor = DesktopStyle.Ink;
            valueLabel.Location = new Point(7, 20);
            valueLabel.Size = new Size(cell.Width - 14, 19);
            valueLabel.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            valueLabel.AutoEllipsis = true;
            valueLabel.BackColor = DesktopStyle.Void;
            valueLabel.UseMnemonic = false;
            cell.Controls.Add(axisLabel);
            cell.Controls.Add(valueLabel);
            return cell;
        }

        private void SetupWindowMenu()
        {
            windowMenu.Renderer = new DesktopStyle.MenuRenderer();
            windowMenu.BackColor = DesktopStyle.Panel;
            windowMenu.ForeColor = DesktopStyle.Ink;
            windowMenu.ShowCheckMargin = true;
            var pin = new ToolStripMenuItem("窗口置顶"); pin.Click += delegate { top.Checked = !top.Checked; };
            var track = new ToolStripMenuItem("放大时跟随玩家"); track.Click += delegate { follow.Checked = !follow.Checked; };
            var click = new ToolStripMenuItem("鼠标穿透"); click.Click += delegate { ToggleClickThrough(); };
            var opacity = new ToolStripMenuItem("窗口透明度");
            var levels = new[] { 100, 96, 85, 70, 50 }.Select(value =>
            {
                var item = new ToolStripMenuItem(value.ToString(CultureInfo.InvariantCulture) + "%") { Tag = value };
                item.Click += delegate { Opacity = value / 100d; if (clickThrough) ApplyClickStyle(); };
                return item;
            }).ToArray();
            opacity.DropDownItems.AddRange(levels);
            windowMenu.Items.AddRange(new ToolStripItem[] { pin, track, click, new ToolStripSeparator(), opacity });
            windowMenu.Opening += delegate
            {
                pin.Checked = top.Checked;
                track.Checked = follow.Checked;
                click.Checked = clickThrough;
                foreach (ToolStripMenuItem item in levels) item.Checked = Math.Abs(Opacity * 100 - (int)item.Tag) < .6;
            };
        }

        private void RefreshLayout()
        {
            bool showPanel = taskPanelOpen && !compact;
            root.Padding = Padding.Empty;
            compactBar.Visible = compact;
            toolbar.Visible = !compact;
            zoomRow.Visible = !compact;
            geoBar.Visible = !compact;
            footerBar.Visible = !compact;
            inputDrawer.Visible = sourcePanelOpen && !compact;
            folderRow.Visible = pasteRow.Visible = sourcePanelOpen && !compact;
            sourceLabel.Visible = !compact && sourceLabel.Text.Length > 0;
            sourcesButton.Active = sourcePanelOpen;
            tasksButton.Active = showPanel || activeMissionId != null;
            sidebarWrap.Visible = showPanel;
            sidebar.Visible = showPanel;
            workArea.ColumnStyles[1].Width = showPanel ? 344 : 0;
            layerButton.Visible = !compact;

            if (compact)
            {
                mapFrame.Padding = new Padding(1, 0, 1, 1);
                mapFrame.BackColor = clickThrough ? DesktopStyle.Mint : DesktopStyle.BorderStrong;
            }
            else
            {
                mapFrame.Padding = Padding.Empty;
                mapFrame.BackColor = DesktopStyle.Void;
                MinimumSize = FullMinimum;
            }

            if (compact)
            {
                headerSlot.Padding = new Padding(1, 1, 1, 0);
                headerSlot.BackColor = clickThrough ? DesktopStyle.Mint : DesktopStyle.BorderStrong;
            }
            else
            {
                headerSlot.Padding = Padding.Empty;
                headerSlot.BackColor = DesktopStyle.Panel;
            }

            bool hasValidFix = current != null && displayedMap != null && displayedMap.Contains(current);
            centerPlayerBtn.Enabled = hasValidFix;
            RefreshCompactBar();
        }

        private void RefreshCompactBar()
        {
            compactBar.SetRecoveryKey(hotkeyClick ? clickRecoveryKey + " 恢复" : "系统托盘恢复");
            compactBar.SetFloor(shownFloor == null ? null : shownFloor.name);
            compactBar.UpdateState(displayedMap == null ? "自动地图" : displayedMap.name.Split(' ')[0], TopMost, clickThrough,
                current != null && displayedMap != null && displayedMap.Contains(current));
        }

        private void ToggleTaskPanel()
        {
            if (compact) { taskPanelOpen = true; SetCompact(false); }
            else { taskPanelOpen = !taskPanelOpen; RefreshLayout(); }
        }

        private void ApplyTaskSelection()
        {
            activeMissionId = taskPicker.SelectedId;
            objectiveIndex = 0;
            canvas.ClearObjectiveFocus();
            tasksButton.Text = activeMissionId == null ? "本图任务" : "本图任务 · 1";
            SelectMap();
            RefreshLayout();
        }

        private void SelectObjective(int index, bool focus)
        {
            MissionRecord record = missions.Find(activeMissionId);
            missionCard.Visible = record != null;
            if (record == null) return;
            missionLabel.Text = record.name;
            bool hasPoint = missionMapPoints.Length > 0;
            objectiveIndex = hasPoint ? Math.Max(0, Math.Min(index, missionMapPoints.Length - 1)) : 0;
            ProjectedPoint projection = hasPoint ? missionMapPoints[objectiveIndex] : null;
            MapPoint point = projection == null ? null : projection.Point;
            missionObjective.Text = point != null ? point.objectiveName ?? point.name : "公开数据中没有可标到随包底图的坐标。";
            if (point == null && !String.IsNullOrWhiteSpace(record.summary)) tips.SetToolTip(missionObjective, record.summary);
            else tips.SetToolTip(missionObjective, missionObjective.Text);

            if (point == null)
            {
                wpCoordX.Text = "—";
                wpCoordY.Text = "—";
                wpCoordZ.Text = "—";
            }
            else
            {
                wpCoordX.Text = point.x.HasValue ? point.x.Value.ToString("F2", CultureInfo.InvariantCulture) : "—";
                wpCoordY.Text = point.y.HasValue ? point.y.Value.ToString("F2", CultureInfo.InvariantCulture) : "—";
                wpCoordZ.Text = point.z.HasValue ? point.z.Value.ToString("F2", CultureInfo.InvariantCulture) : "—";
            }

            shownGuide = guideCatalog.ForPoint(point);
            guideButton.Visible = shownGuide != null;
            guideButton.Text = shownGuide != null && !String.IsNullOrWhiteSpace(shownGuide.image) ? "位置参考图" : "拾取指引";
            missionPosition.Text = (hasPoint ? (objectiveIndex + 1).ToString(CultureInfo.InvariantCulture) : "0") + " / " + missionMapPoints.Length.ToString(CultureInfo.InvariantCulture);
            prevObjective.Enabled = hasPoint && objectiveIndex > 0;
            nextObjective.Enabled = hasPoint && objectiveIndex + 1 < missionMapPoints.Length;
            focusObjective.Enabled = hasPoint;

            if (focus && hasPoint)
            {
                if (point.y.HasValue && displayedMap != null)
                {
                    MapFloor floor = floorCatalog.Match(displayedMap.id, point.x.Value, point.y.Value, point.z.Value);
                    if (floor != null) { objectiveFloorPreview = true; SetFloorImage(floor); }
                }
                canvas.FocusObjective(projection, objectiveIndex + 1);
            }
            else if (hasPoint) canvas.HighlightObjective(projection, objectiveIndex + 1);
        }

        private void ShowPickupGuide()
        {
            if (shownGuide == null) return;
            using (var form = new PickupGuideForm(shownGuide, dataDir)) { form.TopMost = TopMost; form.ShowDialog(this); }
        }

        private void ShowFloors(Control anchor)
        {
            var menu = CreateViewMenu();
            var automatic = new ToolStripMenuItem("自动楼层 · 按新截图 X / Y / Z") { Checked = manualFloorId == null };
            automatic.Click += delegate { manualFloorId = null; objectiveFloorPreview = false; RefreshFloor(); };
            menu.Items.Add(automatic);
            FloorMap map = floorCatalog.ForMap(displayedMap == null ? null : displayedMap.id);
            if (map != null)
            {
                menu.Items.Add(new ToolStripSeparator());
                foreach (MapFloor floor in map.floors)
                {
                    MapFloor selected = floor;
                    var item = new ToolStripMenuItem(floor.name + (!floor.HasAutomaticBounds ? " · 手动" : "")) { Checked = shownFloor == floor };
                    item.Click += delegate { manualFloorId = selected.id; objectiveFloorPreview = false; SetFloorImage(selected); };
                    menu.Items.Add(item);
                }
            }
            else menu.Items.Add(new ToolStripMenuItem("当前地图仅有主楼层") { Enabled = false });
            menu.Show(anchor, new Point(0, anchor.Height + 3));
        }

        private void RefreshFloor()
        {
            FloorMap map = floorCatalog.ForMap(displayedMap == null ? null : displayedMap.id);
            MapFloor floor = null;
            if (map != null)
            {
                floor = manualFloorId == null ? null : map.floors.FirstOrDefault(f => f.id == manualFloorId);
                if (floor == null && current != null && displayedMap.Contains(current)) floor = floorCatalog.Match(map.mapId, current.X, current.Y, current.Z);
                if (floor == null) floor = map.floors.First(f => f.id == map.defaultFloorId);
            }
            SetFloorImage(floor);
        }

        private void SetFloorImage(MapFloor floor)
        {
            shownFloor = floor;
            string image = displayedMap == null ? null : floor == null ? displayedMap.image : floor.image;
            if (image != loadedMapImage)
            { loadedMapImage = image; canvas.LoadMap(displayedMap, dataDir, image, true); }
            canvas.SetFloorView(floorCatalog, floor);
            floorButton.Visible = floor != null;
            floorButton.Text = floor == null ? "主层 ▾" : (objectiveFloorPreview ? "目标 · " : manualFloorId == null ? "自动 · " : "手动 · ") + floor.name + " ▾";
            tips.SetToolTip(floorButton, floor == null ? "当前地图仅有主楼层" : (floor.note ?? "楼层根据最新截图更新，可手动切换。") + "\n↑ 楼上 · ↓ 楼下；点击箭头预览对应楼层。");
            RefreshCompactBar();
        }

        private void PreviewFloor(MapFloor floor)
        {
            if (floor == null || shownFloor == floor) return;
            objectiveFloorPreview = true;
            SetFloorImage(floor);
        }

        private void ShowBrowseMaps(Control anchor = null)
        {
            var menu = CreateViewMenu();
            for (int i = 0; i < mapSelect.Items.Count; i++)
            {
                int index = i;
                var item = new ToolStripMenuItem(mapSelect.Items[index].ToString()) { Checked = index == mapSelect.SelectedIndex };
                item.Click += delegate { mapSelect.SelectedIndex = index; };
                menu.Items.Add(item);
            }
            anchor = anchor ?? browseMapButton;
            menu.Show(anchor, new Point(0, anchor.Height + 3));
        }

        private ContextMenuStrip CreateViewMenu()
        {
            var menu = new ContextMenuStrip
            {
                ForeColor = DesktopStyle.Ink,
                BackColor = DesktopStyle.Panel,
                Renderer = new DesktopStyle.MenuRenderer(),
                ShowCheckMargin = true
            };
            menu.Closed += delegate { if (!IsDisposed && IsHandleCreated) BeginInvoke((Action)menu.Dispose); };
            return menu;
        }

        private void SetupLayers(string dataError)
        {
            layerMenu.Renderer = new DesktopStyle.MenuRenderer();
            layerMenu.BackColor = DesktopStyle.Panel;
            layerMenu.ForeColor = DesktopStyle.Ink;
            foreach (PointLayer layer in PointLayer.All.Reverse())
            {
                if (layer.Flag == PointLayers.Quest) continue;
                Image icon = layer.MakeIcon();
                layerIcons.Add(icon);
                ToolStripMenuItem item = new ToolStripMenuItem(layer.Title, icon) { CheckOnClick = true };
                item.CheckedChanged += delegate { if (!syncingLayers) ApplyLayers(item.Checked ? visibleLayers | layer.Flag : visibleLayers & ~layer.Flag); };
                layerItems.Add(layer, item);
                layerMenu.Items.Add(item);
            }
            layerMenu.ShowCheckMargin = true;
            layerMenu.Items.Add(new ToolStripSeparator());
            layerNames.Checked = settings.ShowPointNames;
            layerNames.CheckedChanged += delegate { ApplyLayers(visibleLayers); };
            extractNames.Checked = settings.ShowExtractNames;
            extractNames.CheckedChanged += delegate { ApplyLayers(visibleLayers); };
            layerMenu.Items.Add(extractNames);
            layerMenu.Items.Add(layerNames);
            layerMenu.Items.Add(new ToolStripSeparator());
            layerMenu.Items.Add("全部显示", null, delegate { ApplyLayers(PointLayers.All); });
            layerMenu.Items.Add("全部隐藏", null, delegate { ApplyLayers(PointLayers.None); });
            layerMenu.Closing += delegate(object sender, ToolStripDropDownClosingEventArgs e)
            { if (e.CloseReason == ToolStripDropDownCloseReason.ItemClicked) e.Cancel = true; };
            if (dataError != null)
            {
                layerMenu.Items.Add(new ToolStripSeparator());
                layerMenu.Items.Add(new ToolStripMenuItem("点位数据加载失败") { Enabled = false });
                tips.SetToolTip(layerButton, "点位数据加载失败：" + dataError);
            }
            else tips.SetToolTip(layerButton, "开启或隐藏撤离点、转移点和兴趣点；悬停标记查看说明。");
            ApplyLayers((PointLayers)settings.VisiblePointLayers);
            RefreshLayerCounts();
        }

        private void ApplyLayers(PointLayers flags)
        {
            visibleLayers = flags & (PointLayers.All & ~PointLayers.Quest);
            syncingLayers = true;
            foreach (var layer in layerItems) layer.Value.Checked = (visibleLayers & layer.Key.Flag) != 0;
            syncingLayers = false;
            canvas.SetLayers(visibleLayers, layerNames.Checked, extractNames.Checked);
            bool any = visibleLayers != PointLayers.None;
            layerButton.Text = any ? "图层 ▾" : "图层 · 关 ▾";
            layerButton.DotColor = any ? (Color?)DesktopStyle.Mint : null;
            layerButton.Tone = any ? DesktopStyle.ButtonTone.MintSoft : DesktopStyle.ButtonTone.Surface;
        }

        private void RefreshLayerCounts()
        {
            IList<ProjectedPoint> points = pointCatalog.ForMap(displayedMap == null ? null : displayedMap.id);
            foreach (var layer in layerItems)
            {
                int count = points.Count(p => p.Layer == layer.Key);
                layer.Value.Text = layer.Key.Flag == PointLayers.Quest ? "任务点 · 仅已选" : displayedMap == null ? layer.Key.Title : layer.Key.Title + "  (" + count + ")";
                layer.Value.Enabled = displayedMap == null || count > 0;
            }
        }

        private void SelectMap()
        {
            MapDefinition m = mapSelect.SelectedItem as MapDefinition;
            mapMessage = null;
            if (m == null && current != null)
            {
                List<MapDefinition> candidates = maps.Where(v => v.Contains(current)).ToList();
                if (candidates.Count == 1) { m = candidates[0]; mapMessage = "边界推测：" + m.name + "。 "; }
                else if (candidates.Count == 0) mapMessage = "坐标未命中内置地图边界，请手动核对地图。 ";
                else mapMessage = "坐标命中多图：" + String.Join("、", candidates.Select(v => v.name.Split(' ')[0])) + "。请选择实际地图。 ";
            }
            if (m != displayedMap)
            {
                displayedMap = m;
                manualFloorId = null;
                objectiveFloorPreview = false;
                shownFloor = null;
                loadedMapImage = null;
                canvas.LoadMap(m, dataDir);
                canvas.SetPoints(pointCatalog.ForMap(m == null ? null : m.id));
                taskPicker.SetOptions(missions.ForMap(m == null ? null : m.id), activeMissionId);
                activeMissionId = taskPicker.SelectedId;
                objectiveIndex = 0;
                tasksButton.Text = activeMissionId == null ? "本图任务" : "本图任务 · 1";
                RefreshLayerCounts();
            }
            if (!objectiveFloorPreview) RefreshFloor();
            browseMapButton.Text = m == null ? "自动选图 ▾" : m.name.Split(' ')[0] + " ▾";
            mapHeading.Text = m == null ? "离线图集" : m.name;
            mapSubTag.Text = activeMissionId == null ? "" : "● 已叠加任务点位";
            canvas.EmptyMessage = mapMessage;
            canvas.SetActiveTask(activeMissionId);
            missionMapPoints = activeMissionId == null || m == null ? new ProjectedPoint[0] : pointCatalog.ForMap(m.id).Where(p => p.Point.taskId == activeMissionId).ToArray();
            SelectObjective(objectiveIndex, false);
            bool oob = current != null && m != null && !m.Contains(current);
            geoBar.SetFix(current, oob);
            canvas.SetFix(current);
            RefreshLayout();
            UpdateStatus();
        }

        private void ParseInput(string text)
        {
            PositionFix fix;
            if (!ShotParser.TryParse(text, out fix))
            { status.Text = "未识别到坐标。请复制塔科夫原生截图的文件名，而不是仅复制图片像素。"; return; }
            interactionVersion++;
            input.Text = fix.Source;
            ApplyFix(fix, "手动输入");
        }

        private void PastePosition()
        {
            try
            {
                if (Clipboard.ContainsFileDropList()) { var files = Clipboard.GetFileDropList(); if (files.Count > 0) { ParseInput(files[0]); return; } }
                if (Clipboard.ContainsText()) { ParseInput(Clipboard.GetText()); return; }
                status.Text = "剪贴板中没有文件名或文件；纯图片不含截图文件名坐标。";
            }
            catch (ExternalException) { status.Text = "剪贴板正在被其他程序占用，请重试。"; }
        }

        private void ApplyFix(PositionFix fix, string kind)
        {
            current = fix;
            objectiveFloorPreview = false;
            sourceLabel.Text = kind + " · " + fix.Source;
            sourceLabel.Visible = !compact;
            tips.SetToolTip(sourceLabel, sourceLabel.Text);
            SelectMap();
        }

        private void UpdateStatus()
        {
            MapDefinition m = displayedMap;
            if (!String.IsNullOrEmpty(canvas.ImageError)) { status.Text = canvas.ImageError; return; }
            string prefix = clickThrough ? "鼠标穿透中 · " + (hotkeyClick ? clickRecoveryKey + " 恢复" : "通知区右键恢复") + "  |  " : "";
            if (current == null) { status.Text = prefix + (monitorMessage ?? "等待带坐标的原生截图"); return; }
            string locationMessage = (m != null && !m.Contains(current) ? "坐标不在所选地图边界内，请手动切换地图。" : "定位为截图时刻，移动后请再次截图。") + "  " + current.ObservedUtc.ToLocalTime().ToString("MM-dd HH:mm:ss");
            status.Text = prefix + (String.IsNullOrEmpty(monitorMessage) ? "" : monitorMessage + " | ") + (mapMessage ?? "") + (m == null ? "" : locationMessage) + (String.IsNullOrEmpty(cleanupMessage) ? "" : "   ·   " + cleanupMessage);
            tips.SetToolTip(status, m == null ? "" : m.note ?? "仅显示随包底图楼层；Y 为截图高度。");
        }

        private void SetFolder(string path) { SetFolder(path, true); }

        private void SetFolder(string path, bool manual)
        {
            if (watcher != null) { watcher.Dispose(); watcher = null; }
            if (cleanup != null) { cleanup.Stop(); cleanup = null; }
            string newFolder = String.IsNullOrWhiteSpace(path) ? "" : path.Trim().Trim('"');
            if (!String.Equals(activeFolder, newFolder, StringComparison.OrdinalIgnoreCase)) { lastAutomaticFix = null; lastFingerprint = null; }
            scanGeneration++;
            monitorMessage = cleanupMessage = protectedScreenshotPath = null;
            firstScan = true;
            manualDirectoryRead = manual;
            activeFolder = newFolder;
            if (!Directory.Exists(activeFolder)) { monitorMessage = "截图目录不存在，现有标记仅为历史记录。"; status.Text = monitorMessage; UpdateStatus(); return; }
            if (recycleAfterFix.Checked && (!smoke || smokeRecycle)) ShotCleanupSession.TryStart(activeFolder, out cleanup, out cleanupMessage);
            ShotCleanupSession session = cleanup;
            try
            {
                watcher = new FileSystemWatcher(activeFolder) { NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.CreationTime, IncludeSubdirectories = false };
                watcher.Created += delegate(object sender, FileSystemEventArgs e) { if (session != null) session.Observe(e.FullPath); RequestScan(); };
                watcher.Changed += delegate { RequestScan(); };
                watcher.Renamed += delegate(object sender, RenamedEventArgs e)
                {
                    PositionFix oldFix;
                    if (session != null && (!ShotParser.IsImage(e.OldName) || !ShotParser.TryParse(e.OldName, out oldFix))) session.Observe(e.FullPath);
                    RequestScan();
                };
                watcher.Deleted += delegate { RequestScan(); };
                watcher.Error += delegate { if (session != null) session.Stop(); RequestScan(); };
                watcher.EnableRaisingEvents = true;
                status.Text = "正在监视截图目录（仅解析文件名）…";
            }
            catch (Exception ex) { if (watcher != null) { watcher.Dispose(); watcher = null; } monitorMessage = "目录事件监视未启动，使用定时检查：" + ex.Message; status.Text = monitorMessage; }
            RequestScan();
            BeginScan();
        }

        private void RequestScan() { System.Threading.Interlocked.Increment(ref requestVersion); }

        private void TickMonitor()
        {
            ticks++;
            if ((DateTime.UtcNow - lastFullScan).TotalSeconds >= 30 && !scanning)
            {
                if (watcher == null && Directory.Exists(activeFolder)) SetFolder(activeFolder, false);
                RequestScan();
            }
            if (requestVersion != completedVersion && !scanning) BeginScan();
            if (current != null && ticks % 5 == 0) UpdateStatus();
        }

        private async void BeginScan()
        {
            if (scanning || closing || recycling) return;
            string folder = activeFolder;
            int generation = scanGeneration, interaction = interactionVersion, requested = requestVersion;
            ShotCleanupSession session = cleanup;
            bool protectedRead = firstScan;
            completedVersion = requested;
            lastFullScan = DateTime.UtcNow;
            if (!Directory.Exists(folder))
            {
                if (watcher != null) { watcher.Dispose(); watcher = null; }
                monitorMessage = "截图目录不存在，现有标记仅为历史记录。";
                UpdateStatus();
                return;
            }
            scanning = true;
            try
            {
                ShotCleanupStamp recycleStamp = null;
                PositionFix fix = await Task.Run(delegate
                {
                    DateTime stamp;
                    PositionFix candidate = ShotDirectory.Latest(folder, out stamp);
                    if (!protectedRead && candidate != null && session != null) session.TryCapture(candidate.ScreenshotPath, stamp, out recycleStamp);
                    return candidate;
                });
                if (closing || IsDisposed || generation != scanGeneration || interaction != interactionVersion) return;
                if (fix == null) { if (lastAutomaticFix == null) monitorMessage = "目录中尚无带坐标的截图。"; UpdateStatus(); return; }
                bool manualRead = manualDirectoryRead && protectedRead;
                if (protectedRead) { protectedScreenshotPath = fix.ScreenshotPath; firstScan = false; manualDirectoryRead = false; if (session != null) session.MarkInitialRead(); }
                monitorMessage = null;
                string fingerprint = fix.Source + "|" + fix.ObservedUtc.Ticks;
                if (lastAutomaticFix != null && (fix.ObservedUtc < lastAutomaticFix.ObservedUtc || (fix.ObservedUtc == lastAutomaticFix.ObservedUtc && String.CompareOrdinal(fix.Source, lastAutomaticFix.Source) < 0))) return;
                if (manualRead || fingerprint != lastFingerprint)
                {
                    lastFingerprint = fingerprint;
                    lastAutomaticFix = fix;
                    ApplyFix(fix, "目录最新");
                }
                if (!protectedRead && recycleStamp != null && !String.Equals(protectedScreenshotPath, fix.ScreenshotPath, StringComparison.OrdinalIgnoreCase) && current == lastAutomaticFix && lastFingerprint == fingerprint &&
                    displayedMap != null && displayedMap.Contains(fix) && String.IsNullOrEmpty(canvas.ImageError))
                    RecycleOnSta(session, recycleStamp, generation, folder, requested);
            }
            catch (Exception ex) { if (!closing && generation == scanGeneration) { monitorMessage = "读取目录失败：" + ex.Message; status.Text = monitorMessage; } }
            finally { scanning = false; }
        }

        private async void RecycleOnSta(ShotCleanupSession session, ShotCleanupStamp stamp, int generation, string folder, int requested)
        {
            if (recycling || closing) return;
            recycling = true;
            var done = new TaskCompletionSource<string>();
            var worker = new System.Threading.Thread(delegate()
            {
                try
                {
                    DateTime fileUtc;
                    PositionFix newest = ShotDirectory.Latest(folder, out fileUtc);
                    if (System.Threading.Volatile.Read(ref requestVersion) != requested || newest == null || fileUtc != stamp.LastWriteUtc || !String.Equals(newest.ScreenshotPath, stamp.FullPath, StringComparison.OrdinalIgnoreCase))
                    { done.SetResult(null); return; }
                    string reason;
                    bool moved = session.TryRecycle(stamp, out reason);
                    done.SetResult(moved ? "新截图已移入回收站" : reason);
                }
                catch (Exception ex) { done.SetResult("截图未回收：" + ex.Message); }
            });
            worker.IsBackground = false;
            try
            {
                worker.SetApartmentState(System.Threading.ApartmentState.STA);
                worker.Start();
                string message = await done.Task;
                if (!closing && !IsDisposed && generation == scanGeneration && !String.IsNullOrWhiteSpace(message)) { cleanupMessage = message; UpdateStatus(); }
            }
            catch (Exception ex) { if (!closing && generation == scanGeneration) { cleanupMessage = "截图未回收：" + ex.Message; UpdateStatus(); } }
            finally { recycling = false; }
        }

        private void SetCompact(bool value)
        {
            if (value == compact) return;
            if (WindowState == FormWindowState.Maximized) WindowState = FormWindowState.Normal;
            compact = value;
            canvas.Compact = value;
            if (value) fullSize = Size;
            FormBorderStyle = value ? FormBorderStyle.None : FormBorderStyle.Sizable;
            MinimumSize = value ? CompactMinimum : FullMinimum;
            if (value) { Size = new Size(380, 294); canvas.CenterPlayer(); }
            else { Size = fullSize; DesktopStyle.ApplyDarkChrome(this); }
            RefreshLayout();
            Rectangle work = Screen.FromControl(this).WorkingArea;
            Location = new Point(Math.Max(work.Left, Math.Min(Left, work.Right - Width)), Math.Max(work.Top, Math.Min(Top, work.Bottom - Height)));
        }

        private void RestoreWindow()
        {
            if (clickThrough) ToggleClickThrough();
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
        }

        private void ToggleVisible() { if (Visible && WindowState != FormWindowState.Minimized) Hide(); else RestoreWindow(); }

        private void ToggleClickThrough()
        {
            bool enabling = !clickThrough;
            bool canRestoreFromTray = tray.Visible && tray.ContextMenuStrip != null;
            if (enabling && !hotkeyClick && !canRestoreFromTray)
            {
                ShowOverlayNotice("暂未开启鼠标穿透", "恢复快捷键被占用，且通知区图标不可用。请先关闭占用快捷键的旧版窗口，再试一次。");
                return;
            }
            if (enabling && !hotkeyClick && !smoke)
            {
                MessageBox.Show(this, "恢复快捷键均被其他程序占用。本次可从 Windows 通知区右键 Field Atlas 图标，选择“关闭鼠标穿透并恢复窗口”。", "鼠标穿透恢复方式", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            clickThrough = enabling;
            if (!ApplyClickStyle()) { RefreshLayout(); return; }
            ShowOverlayNotice(clickThrough ? "鼠标穿透已开启" : "鼠标交互已恢复", RecoveryInstructions());
            RefreshLayout();
            UpdateStatus();
        }

        private void RegisterOverlayKeys()
        {
            if (registeredHandle != Handle)
            {
                UnregisterOverlayKeys();
                registeredHandle = Handle;
                hotkeyVisible = RegisterHotKey(Handle, 1, 0x4003, (uint)Keys.M);
                uint[] modifiers = { 0x4003, 0x4007, 0x4006 };
                Keys[] keys = { Keys.L, Keys.L, Keys.F10 };
                string[] names = { "Ctrl+Alt+L", "Ctrl+Alt+Shift+L", "Ctrl+Shift+F10" };
                for (int i = 0; i < keys.Length && !hotkeyClick; i++)
                    if (RegisterHotKey(Handle, 2, modifiers[i], (uint)keys[i])) { hotkeyClick = true; clickRecoveryKey = names[i]; }
            }
            if (clickThrough)
            {
                if (!hotkeyClick && !tray.Visible) clickThrough = false;
                ApplyClickStyle();
            }
            if (visibilityMenuItem != null) visibilityMenuItem.Text = "显示 / 隐藏" + (hotkeyVisible ? "  Ctrl+Alt+M" : "（快捷键被占用）");
            if (recoveryMenuItem != null) recoveryMenuItem.Text = "关闭鼠标穿透并恢复窗口" + (hotkeyClick ? "  " + clickRecoveryKey : "（托盘恢复）");
            tips.SetToolTip(compactBar, RecoveryInstructions());
            RefreshCompactBar();
        }

        private void UnregisterOverlayKeys()
        {
            if (registeredHandle != IntPtr.Zero)
            {
                UnregisterHotKey(registeredHandle, 1);
                UnregisterHotKey(registeredHandle, 2);
            }
            registeredHandle = IntPtr.Zero;
            hotkeyVisible = hotkeyClick = false;
            clickRecoveryKey = null;
        }

        private string RecoveryInstructions()
        {
            return (hotkeyClick ? clickRecoveryKey + " 解除穿透" : "通知区右键 Field Atlas → 关闭鼠标穿透并恢复窗口") +
                (hotkeyVisible ? "；Ctrl+Alt+M 显示/隐藏。" : "；显隐快捷键被占用，可使用通知区菜单。");
        }

        private void ShowOverlayNotice(string title, string message)
        {
            status.Text = message;
            if (smoke) return;
            if (tray.Visible)
            {
                tray.BalloonTipTitle = title;
                tray.BalloonTipText = message;
                tray.ShowBalloonTip(6000);
            }
            else if (compact) MessageBox.Show(this, message, title, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private bool ApplyClickStyle()
        {
            if (!IsHandleCreated) return false;
            bool desired = clickThrough;
            ClearNativeError(0);
            int style = GetWindowLong(Handle, -20);
            int error = Marshal.GetLastWin32Error();
            if (style == 0 && error != 0) return ClickStyleFailed(style, desired, error, false);
            int next = desired ? style | 0x80000 | 0x20 : style & ~0x20;
            ClearNativeError(0);
            int previous = SetWindowLong(Handle, -20, next);
            error = Marshal.GetLastWin32Error();
            if (previous == 0 && error != 0) return ClickStyleFailed(style, desired, error, false);
            if (desired && !SetLayeredWindowAttributes(Handle, 0, (byte)Math.Round(Opacity * 255), 2))
                return ClickStyleFailed(style, desired, Marshal.GetLastWin32Error(), true);
            if (!SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 0x0037))
                return ClickStyleFailed(style, desired, Marshal.GetLastWin32Error(), true);
            int actual = GetWindowLong(Handle, -20);
            if (((actual & 0x20) != 0) != desired) return ClickStyleFailed(style, desired, 0, true);
            return true;
        }

        private bool ClickStyleFailed(int oldStyle, bool desired, int error, bool restoreStyle)
        {
            if (restoreStyle)
            {
                SetWindowLong(Handle, -20, oldStyle);
                SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 0x0037);
            }
            clickThrough = (GetWindowLong(Handle, -20) & 0x20) != 0;
            ShowOverlayNotice("窗口交互样式未完成", (desired ? "鼠标穿透未开启。" : "鼠标穿透尚未解除。") + "Windows 错误 " + error + "。" + RecoveryInstructions());
            return false;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0312)
            {
                if (m.WParam.ToInt32() == 1) ToggleVisible();
                if (m.WParam.ToInt32() == 2) ToggleClickThrough();
                return;
            }
            if (m.Msg == 0x0084 && clickThrough) { m.Result = new IntPtr(-1); return; }
            base.WndProc(ref m);
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            UnregisterOverlayKeys();
            base.OnHandleDestroyed(e);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            closing = true;
            timer.Stop();
            if (watcher != null) watcher.Dispose();
            if (cleanup != null) cleanup.Stop();
            UnregisterOverlayKeys();
            tray.Visible = false;
            tray.Dispose();
            tips.Dispose();
            if (!smoke)
            {
                MapDefinition selected = mapSelect.SelectedItem as MapDefinition;
                settings.DirectoryPath = activeFolder ?? folderBox.Text;
                settings.MapId = selected == null ? null : selected.id;
                settings.AlwaysOnTop = top.Checked;
                settings.Follow = follow.Checked;
                settings.OpacityPercent = (int)Math.Round(Opacity * 100);
                settings.VisiblePointLayers = (int)visibleLayers;
                settings.ShowPointNames = layerNames.Checked;
                settings.ShowExtractNames = extractNames.Checked;
                settings.TaskPanelOpen = taskPanelOpen;
                settings.ActiveMissionId = activeMissionId;
                settings.SelectedTaskIds = new string[0];
                settings.RecycleNewScreenshots = recycleAfterFix.Checked;
                Rectangle bounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
                settings.WindowX = bounds.X;
                settings.WindowY = bounds.Y;
                settings.WindowWidth = compact ? fullSize.Width : bounds.Width;
                settings.WindowHeight = compact ? fullSize.Height : bounds.Height;
                try { Directory.CreateDirectory(Path.GetDirectoryName(settingsPath)); Storage.Save(settingsPath, settings); } catch { }
            }
            layerMenu.Dispose();
            windowMenu.Dispose();
            foreach (Image icon in layerIcons) icon.Dispose();
            base.OnFormClosing(e);
        }

        private void RunSmoke()
        {
            List<string> checks = new List<string>();
            Timer testTimer = new Timer { Interval = 400 };
            testTimer.Tick += async delegate
            {
                testTimer.Stop();
                string fixture = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ".smoke-" + Guid.NewGuid().ToString("N"));
                try
                {
                    mapSelect.SelectedItem = maps.First(m => m.id == "customs");
                    foreach (var layer in layerItems) layer.Value.Checked = false;
                    DrawSmokeCanvas();
                    if (canvas.RenderedPointCount != 0) throw new Exception("Hidden POIs remain in the canvas hit list");
                    var extracts = layerItems.First(kv => kv.Key.Flag == PointLayers.Extract);
                    extracts.Value.PerformClick(); DrawSmokeCanvas();
                    int expected = pointCatalog.ForMap("customs").Count(p => p.Layer.Flag == PointLayers.Extract);
                    if (expected == 0 || canvas.RenderedPointCount != expected) throw new Exception("Exit toggle did not render the expected points without a screenshot");
                    if (canvas.RenderedExtractLabelCount == 0) throw new Exception("Extract names not visible by default");
                    extractNames.PerformClick(); DrawSmokeCanvas();
                    if (canvas.RenderedLabelCount != 0) throw new Exception("Exit names did not turn off");
                    extractNames.PerformClick(); ApplyLayers(PointLayers.Landmark);
                    layerNames.PerformClick(); DrawSmokeCanvas();
                    if (canvas.RenderedLabelCount == 0) throw new Exception("Point names toggle did not render any labels");
                    layerNames.PerformClick();
                    ApplyLayers(PointLayers.All); DrawSmokeCanvas();
                    if (canvas.RenderedPointCount <= expected || canvas.RenderedTaskPointCount != 0) throw new Exception("Point layers or default task filtering mismatch");
                    checks.Add("PASS default exit names, names toggle, and hidden unselected tasks without location fix");

                    TaskOption task = missions.ForMap("customs").First(t => t.Name == "风火轮");
                    TaskOption replacement = missions.ForMap("customs").First(t => t.Id != task.Id);
                    TaskOption unavailable = missions.Options.First(t => t.PointCount == 0);
                    int baseMarkers = canvas.RenderedPointCount;
                    taskPicker.SetSearch("Hot Wheels");
                    if (taskPicker.MatchedCount == 0) throw new Exception("English alias search did not match a localized task");
                    taskPicker.SetSearch("");
                    taskPicker.SetSelected(task.Id); DrawSmokeCanvas();
                    int countOnMap = missions.For(task.Id).Count(p => p.Point.mapId == "customs");
                    if (countOnMap == 0 || canvas.RenderedPointCount != baseMarkers + countOnMap || canvas.RenderedTaskPointCount != countOnMap || canvas.RenderedExtractLabelCount == 0 || displayedMap.id != "customs") throw new Exception("Active task must overlay the current map without removing ordinary markers");
                    taskPicker.SetSearch("__no_matching_task_8dc324__"); DrawSmokeCanvas();
                    if (taskPicker.MatchedCount != 0 || canvas.RenderedTaskPointCount != countOnMap) throw new Exception("Search cleared active task");
                    taskPicker.SetSearch("");
                    taskPicker.SetSelected(replacement.Id); DrawSmokeCanvas();
                    if (taskPicker.SelectedId != replacement.Id || missionMapPoints.Length == 0 || missionMapPoints.Any(p => p.Point.taskId != replacement.Id) || canvas.RenderedTaskPointCount != missionMapPoints.Length) throw new Exception("Second task did not replace the first task overlay");
                    taskPicker.SetSelected(unavailable.Id); DrawSmokeCanvas();
                    if (taskPicker.SelectedId != replacement.Id) throw new Exception("A task without known coordinates appeared in the map catalog");
                    mapSelect.SelectedItem = maps.First(m => m.id == "factory"); DrawSmokeCanvas();
                    if (taskPicker.MatchedCount != missions.ForMap("factory").Length || taskPicker.MatchedCount == 0 || taskPicker.MatchedCount == missions.Options.Length) throw new Exception("Factory task list did not scope to this map");
                    TaskOption factoryTask = missions.ForMap("factory").First();
                    taskPicker.SetSelected(factoryTask.Id); DrawSmokeCanvas();
                    int sameFloorTasks = missionMapPoints.Count(p => !p.Point.y.HasValue || floorCatalog.RelativeLevel("factory", shownFloor, floorCatalog.Match("factory", p.Point.x.Value, p.Point.y.Value, p.Point.z.Value)) == 0);
                    if (displayedMap.id != "factory" || canvas.RenderedTaskPointCount != sameFloorTasks || canvas.RenderedPointCount <= sameFloorTasks) throw new Exception("Factory task did not overlay only the selected floor's full pins");
                    taskPicker.SetSelected(null); DrawSmokeCanvas();
                    if (canvas.RenderedTaskPointCount != 0 || displayedMap.id != "factory" || canvas.RenderedExtractLabelCount == 0) throw new Exception("Clearing task disturbed the current map");
                    checks.Add("PASS per-map results, no-coordinate exclusion, and a single task overlaid on the same Factory/Customs map");

                    mapSelect.SelectedItem = maps.First(m => m.id == "interchange");
                    ParseInput("0,30,0"); DrawSmokeCanvas();
                    if (shownFloor == null || shownFloor.id != "first") throw new Exception("Interchange screenshot did not select first mall floor");
                    ParseInput("0,38,0"); DrawSmokeCanvas();
                    if (shownFloor == null || shownFloor.id != "second") throw new Exception("Interchange screenshot did not select upper mall floor");
                    if (!String.IsNullOrWhiteSpace(previewPath)) using (Bitmap bitmap = new Bitmap(root.Width, root.Height))
                    { root.DrawToBitmap(bitmap, root.ClientRectangle); bitmap.Save(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(previewPath)), "TarkovLocator-v1.7-floors.png"), System.Drawing.Imaging.ImageFormat.Png); }
                    ParseInput("500,38,0"); DrawSmokeCanvas();
                    if (shownFloor.id != "ground") throw new Exception("Outdoor Interchange position was mistaken for mall floor");
                    manualFloorId = "second"; RefreshFloor(); ParseInput("0,20,0");
                    if (shownFloor.id != "second") throw new Exception("Manual floor was overwritten by a screenshot");
                    manualFloorId = null; RefreshFloor();
                    if (shownFloor.id != "ground") throw new Exception("Return to automatic floor failed");
                    checks.Add("PASS Interchange X/Y/Z indoor automatic floors, outdoor fallback and manual override");

                    RunFloorHintSmoke();
                    checks.Add("PASS other floors hide full markers, retain small directional hints, and preserve unknown heights");

                    mapSelect.SelectedItem = maps.First(m => m.id == "factory");
                    TaskOption pickup = missions.ForMap("factory").First(t => t.Id == "597a0e5786f77426d66c0636");
                    taskPicker.SetSelected(pickup.Id);
                    if (!guideButton.Visible || shownGuide == null) throw new Exception("Factory syringe text guide did not appear");
                    using (var guide = new PickupGuideForm(shownGuide, dataDir))
                    {
                        guide.Show();
                        using (Bitmap image = new Bitmap(guide.Width, guide.Height)) guide.DrawToBitmap(image, guide.ClientRectangle);
                        guide.Close();
                    }
                    taskPicker.SetSelected(null);
                    checks.Add("PASS reliable pickup objective shows optional text guide and opens without image");

                    if (!String.IsNullOrWhiteSpace(previewPath))
                    {
                        mapSelect.SelectedItem = maps.First(m => m.id == "customs");
                        TaskOption sample = missions.ForMap("customs").FirstOrDefault(t => t.Name == "化学品 - 1") ?? task;
                        taskPicker.SetSelected(sample.Id);
                        ParseInput("2026-09-04[18-33]_199.43,1.98,-101.84_0,0.42,0,0.91_21.87 (0).png");
                        using (Bitmap bitmap = new Bitmap(root.Width, root.Height))
                        {
                            root.DrawToBitmap(bitmap, root.ClientRectangle);
                            bitmap.Save(previewPath, System.Drawing.Imaging.ImageFormat.Png);
                        }
                        sourcePanelOpen = true; RefreshLayout();
                        using (Bitmap bitmap = new Bitmap(root.Width, root.Height))
                        {
                            root.DrawToBitmap(bitmap, root.ClientRectangle);
                            bitmap.Save(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(previewPath)), "TarkovLocator-v1.7-drawer.png"), System.Drawing.Imaging.ImageFormat.Png);
                        }
                        sourcePanelOpen = false; RefreshLayout();
                        taskPicker.SetSelected(null); ApplyLayers(PointLayers.All);
                        taskPicker.SetSearch("");
                    }

                    foreach (MapDefinition map in maps)
                    {
                        mapSelect.SelectedItem = map;
                        if (!String.IsNullOrEmpty(canvas.ImageError)) throw new Exception(canvas.ImageError);
                        string example = String.Format(CultureInfo.InvariantCulture, "sample_{0},0,{1}_0,0,0,1.png", (map.left + map.right) / 2, (map.top + map.bottom) / 2);
                        ParseInput(example);
                        if (current == null || !current.HasDirection || !map.Contains(current)) throw new Exception("Smoke parse/map projection mismatch");
                        DrawSmokeCanvas();
                        if (canvas.RenderedPointCount == 0 || canvas.RenderedExtractLabelCount == 0) throw new Exception("No visible map points/exit labels for " + map.id);
                        checks.Add("PASS load+render " + map.id);
                    }

                    mapSelect.SelectedIndex = 0; ParseInput("0,0,0");
                    if (displayedMap != null || String.IsNullOrEmpty(mapMessage)) throw new Exception("Ambiguous screenshot must not select a map");
                    checks.Add("PASS ambiguous automatic map selection");

                    Size before = Size; SetCompact(true);
                    if (folderRow.Visible || pasteRow.Visible || taskPicker.Visible || toolbar.Visible || !compactBar.Visible || Size == before || FormBorderStyle != FormBorderStyle.None) throw new Exception("Compact resize/controls mismatch");
                    mapSelect.SelectedItem = maps.First(m => m.id == "customs");
                    follow.Checked = false; canvas.ResetView(); ParseInput("450,5,-240"); DrawSmokeCanvas(); AssertCentered();
                    canvas.ZoomBy(0.7); ParseInput("620,5,-110"); DrawSmokeCanvas(); AssertCentered();
                    if (canvas.RenderedExtractLabelCount < 1 || canvas.RenderedExtractLabelCount > 10) throw new Exception("Compact extract labels were missing or too dense");
                    if (!String.IsNullOrWhiteSpace(previewPath)) using (Bitmap bitmap = new Bitmap(root.Width, root.Height))
                    { root.DrawToBitmap(bitmap, root.ClientRectangle); bitmap.Save(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(previewPath)), "TarkovLocator-v1.7-compact.png"), System.Drawing.Imaging.ImageFormat.Png); }
                    extractNames.Checked = false; DrawSmokeCanvas();
                    if (canvas.RenderedExtractLabelCount != 0) throw new Exception("Compact labels did not honor name toggle");
                    extractNames.Checked = true;
                    if (hotkeyClick) { ToggleClickThrough(); if ((GetWindowLong(Handle, -20) & 0x20) == 0) throw new Exception("Compact click-through missing"); ToggleClickThrough(); }
                    SetCompact(false); follow.Checked = true;
                    if (Size != before || FormBorderStyle != FormBorderStyle.Sizable) throw new Exception("Full window size not restored");
                    checks.Add("PASS minimal compact header, low-density extract names and toggle, click-through, and exact centering at two zoom levels");

                    canvas.ZoomBy(2); canvas.ResetView(); checks.Add("PASS zoom/reset");
                    WindowState = FormWindowState.Minimized; Hide(); RestoreWindow();
                    if (!Visible || WindowState == FormWindowState.Minimized) throw new Exception("Restore minimized failed");
                    checks.Add("PASS minimized/hidden restore");
                    if (hotkeyClick)
                    {
                        foreach (double alpha in new double[] { .5, .96, 1 })
                        {
                            Opacity = alpha; ToggleClickThrough();
                            if ((GetWindowLong(Handle, -20) & 0x20) == 0) throw new Exception("Click-through style missing");
                            ToggleClickThrough();
                            if ((GetWindowLong(Handle, -20) & 0x20) != 0) throw new Exception("Click-through style stuck");
                        }
                        checks.Add("PASS click-through/recovery at 50/96/100 percent opacity");
                    }
                    if (!TopMost || (GetWindowLong(Handle, -20) & 0x8) == 0) throw new Exception("Default TopMost mismatch (property=" + TopMost + ", checkbox=" + top.Checked + ", exstyle=" + GetWindowLong(Handle, -20).ToString("X") + ")");
                    top.Checked = false;
                    if (TopMost || (GetWindowLong(Handle, -20) & 0x8) != 0) throw new Exception("TopMost toggle mismatch");
                    top.Checked = true;
                    checks.Add("PASS native always-on-top default and toggle");
                    checks.Add("PASS window/controls instantiated; hotkeys " + hotkeyVisible + "/" + hotkeyClick + "; recovery=" + (clickRecoveryKey ?? "tray"));

                    Directory.CreateDirectory(fixture);
                    mapSelect.SelectedIndex = 0;
                    SetFolder(fixture);
                    if (watcher == null) throw new Exception("Screenshot watcher failed to start");
                    File.WriteAllBytes(Path.Combine(fixture, "2026-09-04[18-33]_0,2,-990_0,0,0,1_10 (0).png"), new byte[0]);
                    DateTime end = DateTime.UtcNow.AddSeconds(5);
                    while (DateTime.UtcNow < end && (current == null || current.Z != -990)) await Task.Delay(100);
                    if (current == null || current.Z != -990 || displayedMap == null || displayedMap.id != "lighthouse") throw new Exception("New screenshot was not detected or uniquely matched");
                    checks.Add("PASS watcher detects new screenshot and uniquely matches Lighthouse");
                    if (Environment.GetEnvironmentVariable("TARKOV_LOCATOR_TEST_RECYCLE") == "1")
                    {
                        await VerifyRecycleFixture(fixture);
                        checks.Add("PASS first screenshot preserved, " + (cleanupMessage.Contains("已移入") ? "new located screenshot recycled" : "Windows recycle refusal preserved the new screenshot") + ", no fallback to older location");
                    }
                }
                catch (Exception ex) { checks.Add("FAIL " + ex); }
                finally { if (watcher != null) { watcher.Dispose(); watcher = null; } if (Directory.Exists(fixture)) Directory.Delete(fixture, true); }
                SmokePassed = !checks.Any(s => s.StartsWith("FAIL"));
                File.WriteAllLines(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "smoke-results.txt"), checks.ToArray(), new System.Text.UTF8Encoding(false));
                testTimer.Dispose();
                Close();
            };
            testTimer.Start();
        }

        private void DrawSmokeCanvas()
        {
            using (Bitmap bitmap = new Bitmap(canvas.Width, canvas.Height)) canvas.DrawToBitmap(bitmap, canvas.ClientRectangle);
        }

        private void RunFloorHintSmoke()
        {
            MapDefinition map = displayedMap;
            PointLayer extract = PointLayer.All.First(layer => layer.Flag == PointLayers.Extract);
            var sample = new[] {
                new MapPoint { mapId = map.id, x = -170, y = 20, z = -160, name = "ground test" },
                new MapPoint { mapId = map.id, x = 100, y = 31, z = 95, name = "upper test" },
                new MapPoint { mapId = map.id, x = 100, z = -180, name = "unknown height test" }
            }.Select(p =>
            {
                double[] uv = map.ToUV(p.x.Value, p.z.Value);
                return new ProjectedPoint { Point = p, Layer = extract, U = uv[0], V = uv[1] };
            }).ToArray();
            canvas.SetPoints(sample); DrawSmokeCanvas();
            if (canvas.RenderedPointCount != 2 || canvas.RenderedExtractLabelCount != 2 || canvas.RenderedFloorHintCount != 1 || canvas.RenderedUpperHintCount != 1)
                throw new Exception("Ground mode drew a full upstairs marker, or failed to draw its arrow");
            PreviewFloor(floorCatalog.ForMap(map.id).floors.First(f => f.id == "first")); DrawSmokeCanvas();
            if (canvas.RenderedPointCount != 2 || canvas.RenderedFloorHintCount != 1 || canvas.RenderedUpperHintCount != 0)
                throw new Exception("Upper floor did not replace the ground marker with a down arrow");
            objectiveFloorPreview = false; RefreshFloor();
            canvas.SetPoints(pointCatalog.ForMap(map.id));
        }

        private void AssertCentered()
        {
            PointF? p = canvas.RenderedPlayerCenter;
            if (!p.HasValue || Math.Abs(p.Value.X - canvas.ClientSize.Width / 2f) > .1 || Math.Abs(p.Value.Y - canvas.ClientSize.Height / 2f) > .1)
                throw new Exception("Compact view did not center the latest position");
        }

        private async Task VerifyRecycleFixture(string parent)
        {
            string folder = Path.Combine(parent, "recycle"); Directory.CreateDirectory(folder);
            string initial = Path.Combine(folder, "2026-09-04[18-32]_420,5,-180_0,0,0,1_10 (0).png");
            string next = Path.Combine(folder, "2026-09-04[18-34]_440,5,-170_0,0,0,1_10 (0).png");
            File.WriteAllBytes(initial, new byte[] { 1, 2, 3, 4 });
            smokeRecycle = true; recycleAfterFix.Checked = true;
            mapSelect.SelectedItem = maps.First(m => m.id == "customs");
            SetFolder(folder, false);
            if (cleanup == null || watcher == null) throw new Exception("Recycle fixture could not start: " + cleanupMessage);
            DateTime deadline = DateTime.UtcNow.AddSeconds(5);
            while (DateTime.UtcNow < deadline && (firstScan || current == null || current.X != 420)) await Task.Delay(100);
            if (firstScan || current == null || current.X != 420 || !File.Exists(initial)) throw new Exception("Initial screenshot failed to get the read-only startup fix");
            await Task.Delay(150);
            File.WriteAllBytes(next, new byte[] { 5, 6, 7, 8 });
            deadline = DateTime.UtcNow.AddSeconds(8);
            while (DateTime.UtcNow < deadline && (cleanupMessage == null || recycling || current == null || current.X != 440)) await Task.Delay(100);
            if (recycling || current == null || current.X != 440 || !File.Exists(initial)) throw new Exception("Recycling did not preserve the startup screenshot");
            if (File.Exists(next))
            {
                if (String.IsNullOrWhiteSpace(cleanupMessage) || cleanupMessage.Contains("已移入")) throw new Exception("The recycle failure was not reported");
            }
            else if (cleanupMessage == null || !cleanupMessage.Contains("移入回收站")) throw new Exception("New screenshot gone without recycle confirmation: " + cleanupMessage);
            RequestScan(); await Task.Delay(1300);
            if (current == null || current.X != 440 || !File.Exists(initial)) throw new Exception("Clean-up fell back to the older screenshot");
        }
    }
}
