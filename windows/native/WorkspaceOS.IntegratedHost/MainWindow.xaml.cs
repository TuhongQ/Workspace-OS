using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Microsoft.Win32;

namespace WorkspaceOS.IntegratedHost;

public partial class MainWindow : Window {
 readonly string root = AppContext.BaseDirectory;
 readonly string data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WorkspaceOS", "Integrated");
 readonly string hubConfigPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WorkspaceOS", "hub-config.json");
 readonly string settings = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WorkspaceOS", "control-center-settings.json");
 readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(5) };

 readonly TextBox workspace = new(), nas = new();
 readonly TextBox log = new() { IsReadOnly = true, Height = 165, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
 readonly TextBlock hubStatus = new() { Foreground = Brush("#A0AABF"), FontSize = 12, Margin = new Thickness(0, 0, 0, 12), TextWrapping = TextWrapping.Wrap };
 readonly StackPanel controls = new() { Margin = new Thickness(24, 20, 24, 28) };
 readonly WebView2 hubBrowser = new() { Visibility = Visibility.Collapsed };
 readonly Dictionary<string, (Button Btn, Border Indicator)> navButtons = new();

 ScrollViewer panel = new();
 CoreWebView2Environment? webEnv;
 Process? server;
 string? origin, hubOrigin;
 bool busy, checkingClose, allowClose, sidebarPinned, sidebarExpanded;
 readonly System.Windows.Threading.DispatcherTimer heartbeat = new() { Interval = TimeSpan.FromSeconds(5) };
 readonly System.Windows.Threading.DispatcherTimer sidebarHideTimer = new() { Interval = TimeSpan.FromMilliseconds(350) };

 static SolidColorBrush Brush(string hex) {
  var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
  b.Freeze();
  return b;
 }

 public MainWindow() {
  InitializeComponent();
  Directory.CreateDirectory(data);
  BuildShell();
  RefreshStatusDock();
  var icon = Path.Combine(root, "WorkspaceOS-NEXUS.ico");
  if (File.Exists(icon)) Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri(icon));

  Loaded += async (_, _) => {
   if (Directory.Exists(workspace.Text) && nas.Text.Length > 0) await StartAsync();
  };
  heartbeat.Tick += async (_, _) => {
   if (origin != null) try { await http.GetAsync(origin + "/api/health"); } catch { StatusText.Text = "本地服务连接断开"; }
  };
  Closing += async (_, e) => {
   if (allowClose) return;
   e.Cancel = true;
   if (checkingClose) return;
   checkingClose = true;
   try {
    if (busy || await Transferring()) {
     MessageBox.Show(this, "请等待当前操作和文件传输完成后再退出。", "Workspace OS");
     return;
    }
    StopServer();
    Browser.Dispose();
    hubBrowser.Dispose();
    allowClose = true;
    Close();
   } catch (Exception ex) {
    Log(ex.Message);
   } finally {
    checkingClose = false;
   }
  };
 }

 void BuildShell() {
  // Sidebar Auto-Hide & Pin Setup
  PinSidebarButton.Template = FlatTemplate(new CornerRadius(6), "#1A2030");
  ToggleSidebarButton.Template = FlatTemplate(new CornerRadius(7), "#1F2536");
  SidebarRoot.MouseEnter += (_, _) => {
   sidebarHideTimer.Stop();
   if (!sidebarExpanded) SetSidebarExpanded(true);
  };
  SidebarRoot.MouseLeave += (_, _) => {
   if (!sidebarPinned) sidebarHideTimer.Start();
  };
  sidebarHideTimer.Tick += (_, _) => {
   sidebarHideTimer.Stop();
   if (!sidebarPinned && !SidebarRoot.IsMouseOver) SetSidebarExpanded(false);
  };
  ToggleSidebarButton.Click += (_, _) => {
   sidebarHideTimer.Stop();
   if (sidebarPinned) {
    sidebarPinned = false;
    SaveSidebarPinnedSetting();
    SetSidebarExpanded(false);
   } else {
    SetSidebarExpanded(!sidebarExpanded);
   }
  };
  PinSidebarButton.Click += (_, _) => {
   sidebarHideTimer.Stop();
   sidebarPinned = !sidebarPinned;
   SaveSidebarPinnedSetting();
   SetSidebarExpanded(sidebarPinned);
  };

  // Left Rail Tabs
  void AddNav(string key, string label, string iconGlyph, Action onClick) {
   var row = new DockPanel { LastChildFill = true };
   var indicator = new Border {
    Width = 3, Height = 18, CornerRadius = new CornerRadius(2),
    Background = Brushes.Transparent, Margin = new Thickness(0, 0, 10, 0),
    VerticalAlignment = VerticalAlignment.Center
   };
   var txt = new TextBlock {
    Text = $"{iconGlyph}   {label}", FontSize = 13, FontWeight = FontWeights.SemiBold,
    VerticalAlignment = VerticalAlignment.Center
   };
   row.Children.Add(indicator);
   row.Children.Add(txt);
   var btn = new Button {
    Content = row, HorizontalContentAlignment = HorizontalAlignment.Left,
    Height = 38, Margin = new Thickness(0, 0, 0, 4), Padding = new Thickness(10, 0, 10, 0),
    Foreground = Brush("#A0AABF"), Background = Brushes.Transparent,
    BorderThickness = new Thickness(0), Cursor = System.Windows.Input.Cursors.Hand
   };
   btn.Template = FlatTemplate(new CornerRadius(8), "#161B26");
   btn.Click += (_, _) => {
    onClick();
    if (!sidebarPinned) SetSidebarExpanded(false);
   };
   NavStack.Children.Add(btn);
   navButtons[key] = (btn, indicator);
  }

  AddNav("files", "文件与 NAS", "◫", () => {
   if (origin != null) ShowView(Browser, "files", "文件与 NAS", "实时目录扫描、双端差异对比与高速同步");
   else Log("请先配置工作区与 NAS 并点击保存连接。");
  });
  AddNav("hub", "分布式中心", "◈", async () => await OpenHubTabAsync());
  AddNav("control", "控制中心", "⚙", () => ShowView(panel, "control", "控制中心", "工作区连接、2026 目录维护与联邦索引同步"));

  // Top Context Actions
  var rescanBtn = ActionButton("重新扫描", primary: false);
  rescanBtn.Height = 30; rescanBtn.Margin = new Thickness(0, 0, 8, 0);
  rescanBtn.Click += async (_, _) => await TriggerRescanAsync();
  var hubCfgBtn = ActionButton("中心设置", primary: false);
  hubCfgBtn.Height = 30; hubCfgBtn.Margin = new Thickness(0);
  hubCfgBtn.Click += (_, _) => OpenHubConfigDialog();
  TopActions.Children.Add(rescanBtn);
  TopActions.Children.Add(hubCfgBtn);

  // ContentHost layering
  ContentHost.Children.Add(hubBrowser);
  controls.MaxWidth = 1180;
  controls.HorizontalAlignment = HorizontalAlignment.Stretch;
  panel = new ScrollViewer {
   Content = controls,
   VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
   Background = Brush("#090B10")
  };
  ContentHost.Children.Add(panel);

  // Control Center Bento Header
  var hero = new StackPanel { Margin = new Thickness(0, 0, 0, 18) };
  hero.Children.Add(new TextBlock { Text = "控制中心", FontSize = 22, FontWeight = FontWeights.SemiBold, Foreground = Brush("#F4F6FA") });
  hero.Children.Add(new TextBlock { Text = "统一管理本地工作区、NAS 存储与 LAN NAS Hub 联邦索引，所有危险操作均需显式确认。", FontSize = 12.5, Foreground = Brush("#8B95A7"), Margin = new Thickness(0, 4, 0, 0) });
  controls.Children.Add(hero);

  // Row 1: 2-Column Bento (Connection + Federation Hub)
  var row1 = new Grid { Margin = new Thickness(0, 0, 0, 14) };
  row1.ColumnDefinitions.Add(new ColumnDefinition());
  row1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
  row1.ColumnDefinitions.Add(new ColumnDefinition());
  controls.Children.Add(row1);

  Border BentoCard(string title, string subtitle, out StackPanel body) {
   body = new StackPanel();
   var head = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
   head.Children.Add(new TextBlock { Text = title, FontSize = 14.5, FontWeight = FontWeights.SemiBold, Foreground = Brush("#F4F6FA") });
   if (!string.IsNullOrEmpty(subtitle))
    head.Children.Add(new TextBlock { Text = subtitle, FontSize = 11.5, Foreground = Brush("#8B95A7"), Margin = new Thickness(0, 2, 0, 0) });
   body.Children.Add(head);
   return new Border {
    CornerRadius = new CornerRadius(12), Padding = new Thickness(18),
    Background = Brush("#11141C"), BorderBrush = Brush("#1F2533"), BorderThickness = new Thickness(1),
    Child = body
   };
  }

  var connCard = BentoCard("工作区与 NAS 连接", "本地工作区路径与群晖 / SMB 映射目录", out var connBody);
  Grid.SetColumn(connCard, 0);
  row1.Children.Add(connCard);

  void FieldLabel(StackPanel p, string text) => p.Children.Add(new TextBlock {
   Text = text, Foreground = Brush("#8B95A7"), FontSize = 11.5, Margin = new Thickness(0, 2, 0, 5)
  });
  void StyleInput(TextBox box) {
   box.Background = Brush("#0B0D12");
   box.Foreground = Brush("#F4F6FA");
   box.CaretBrush = Brush("#22D3EE");
   box.BorderBrush = Brush("#23293A");
   box.BorderThickness = new Thickness(1);
   box.Padding = new Thickness(10, 8, 10, 8);
   box.Height = 36;
   box.FontSize = 12.5;
  }
  StyleInput(workspace);
  StyleInput(nas);
  workspace.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Workspace");
  try {
   if (File.Exists(settings)) {
    var o = JsonNode.Parse(File.ReadAllText(settings));
    workspace.Text = (string?)o?["workspace_path"] ?? workspace.Text;
    nas.Text = (string?)o?["nas_path"] ?? "";
    sidebarPinned = (bool?)o?["sidebar_pinned"] ?? false;
   }
  } catch (Exception ex) { Log(ex.Message); }
  SetSidebarExpanded(sidebarPinned);

  FieldLabel(connBody, "电脑工作区");
  var pathRow = new Grid { Margin = new Thickness(0, 0, 0, 10) };
  pathRow.ColumnDefinitions.Add(new ColumnDefinition());
  pathRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(88) });
  pathRow.Children.Add(workspace);
  workspace.Margin = new Thickness(0, 0, 8, 0);
  var choose = ActionButton("浏览目录");
  choose.Height = 36; choose.Margin = new Thickness(0);
  choose.Click += (_, _) => {
   var d = new OpenFolderDialog();
   if (d.ShowDialog(this) == true) { workspace.Text = d.FolderName; RefreshStatusDock(); }
  };
  Grid.SetColumn(choose, 1);
  pathRow.Children.Add(choose);
  connBody.Children.Add(pathRow);

  FieldLabel(connBody, "NAS 共享路径或映射盘");
  nas.Margin = new Thickness(0, 0, 0, 12);
  connBody.Children.Add(nas);

  var connBtns = new UniformGrid { Columns = 2, Margin = new Thickness(-3, 0, -3, 6) };
  var testBtn = ActionButton("测试连接");
  testBtn.Click += async (_, _) => await TestConnection(testBtn);
  var reconBtn = ActionButton("重新连接");
  reconBtn.Click += async (_, _) => await StartAsync();
  connBtns.Children.Add(testBtn);
  connBtns.Children.Add(reconBtn);
  connBody.Children.Add(connBtns);

  var saveBtn = ActionButton("保存并进入工作台", primary: true);
  saveBtn.Height = 38;
  saveBtn.Margin = new Thickness(0, 0, 0, 8);
  saveBtn.Click += async (_, _) => {
   if (busy) return;
   try {
    if (await Transferring()) throw new Exception("请先等待传输完成。");
    var o = File.Exists(settings) ? JsonNode.Parse(File.ReadAllText(settings)) as JsonObject : new JsonObject();
    o ??= new();
    o["workspace_path"] = Path.GetFullPath(workspace.Text);
    o["nas_path"] = nas.Text.Trim();
    Directory.CreateDirectory(Path.GetDirectoryName(settings)!);
    File.WriteAllText(settings, o.ToJsonString());
    RefreshStatusDock();
    await StartAsync();
   } catch (Exception ex) { Log(ex.Message); }
  };
  connBody.Children.Add(saveBtn);

  var quickRow = new UniformGrid { Columns = 2, Margin = new Thickness(-3, 0, -3, 0) };
  foreach (var pair in new[] { ("打开本地目录", false), ("打开 NAS 目录", true) }) {
   var b = ActionButton(pair.Item1);
   b.Click += (_, _) => {
    try {
     var psi = new ProcessStartInfo("explorer.exe") { UseShellExecute = true };
     psi.ArgumentList.Add(pair.Item2 ? nas.Text : workspace.Text);
     Process.Start(psi);
    } catch (Exception ex) { Log(ex.Message); }
   };
   quickRow.Children.Add(b);
  }
  connBody.Children.Add(quickRow);

  // Right Bento: Federation Hub
  var hubCard = BentoCard("分布式联邦 · LAN NAS Hub", "跨设备目录与文件索引同步，仅上传元数据", out var hubBody);
  Grid.SetColumn(hubCard, 2);
  row1.Children.Add(hubCard);
  var hubStatusBox = new Border {
   Background = Brush("#0B0D12"), BorderBrush = Brush("#1E222D"), BorderThickness = new Thickness(1),
   CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 10, 12, 10), Margin = new Thickness(0, 0, 0, 12),
   Child = hubStatus
  };
  hubStatus.Margin = new Thickness(0);
  hubBody.Children.Add(hubStatusBox);

  var hubGrid = new UniformGrid { Columns = 3, Margin = new Thickness(-3, 0, -3, 0) };
  void AddHubBtn(string title, Func<Task> handler, bool primary = false) {
   var b = ActionButton(title, primary: primary);
   b.Click += async (_, _) => await handler();
   hubGrid.Children.Add(b);
  }
  AddHubBtn("中心设置", () => { OpenHubConfigDialog(); return Task.CompletedTask; });
  AddHubBtn("推送预览", () => RunHubPreviewAsync());
  AddHubBtn("推送索引", () => RunHubPushAsync(), primary: true);
  AddHubBtn("全网设备", () => RunHubMembersAsync());
  AddHubBtn("打开中心", () => OpenHubTabAsync());
  AddHubBtn("定时推送", () => RegisterHubScheduledTaskAsync());
  hubBody.Children.Add(hubGrid);

  // Row 2: 3-Column Bento (Daily | Snapshots | Health)
  var row2 = new Grid { Margin = new Thickness(0, 0, 0, 14) };
  row2.ColumnDefinitions.Add(new ColumnDefinition());
  row2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
  row2.ColumnDefinitions.Add(new ColumnDefinition());
  row2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
  row2.ColumnDefinitions.Add(new ColumnDefinition());
  controls.Children.Add(row2);

  var cDaily = BentoCard("工作区日常", "2026 标准结构与收件箱整理", out var bDaily);
  Grid.SetColumn(cDaily, 0); row2.Children.Add(cDaily);
  var cSnap = BentoCard("快照与恢复", "仅手动执行，隔离恢复不覆盖", out var bSnap);
  Grid.SetColumn(cSnap, 2); row2.Children.Add(cSnap);
  var cCheck = BentoCard("健康与审计", "工作区自检与只读安全审计", out var bCheck);
  Grid.SetColumn(cCheck, 4); row2.Children.Add(cCheck);

  var gDaily = new UniformGrid { Columns = 2, Margin = new Thickness(-3, 0, -3, 0) };
  var gSnap = new UniformGrid { Columns = 2, Margin = new Thickness(-3, 0, -3, 0) };
  var gCheck = new UniformGrid { Columns = 2, Margin = new Thickness(-3, 0, -3, 0) };
  bDaily.Children.Add(gDaily); bSnap.Children.Add(gSnap); bCheck.Children.Add(gCheck);

  var commands = new Dictionary<string, string> {
   { "初始化工作区", "init" }, { "收件箱预览", "inbox" }, { "执行整理", "inbox-apply" }, { "更新搜索索引", "index" },
   { "快照预览", "snapshot" }, { "手动快照", "snapshot-apply" }, { "恢复状态", "recovery-readiness" }, { "恢复到新目录", "restore" },
   { "系统健康", "doctor" }, { "安全检查", "security-audit" }, { "提醒与告警", "alerts" }
  };
  foreach (var pair in commands) {
   var b = ActionButton(pair.Key);
   b.Click += async (_, _) => await RunAction(pair.Key, pair.Value);
   var target = pair.Value is "doctor" or "security-audit" or "alerts" ? gCheck
    : pair.Value is "snapshot" or "snapshot-apply" or "restore" or "recovery-readiness" ? gSnap : gDaily;
   target.Children.Add(b);
  }
  var helpBtn = ActionButton("使用说明");
  helpBtn.Click += (_, _) => Log("选择工作区与 NAS 路径后点击「保存并进入工作台」；首次连接若 NAS 未缓存会自动在顶部实时扫描。");
  gCheck.Children.Add(helpBtn);

  // Row 3: Terminal Console
  var logCard = BentoCard("活动日志", "", out var logBody);
  var logHeader = new DockPanel { Margin = new Thickness(0, -30, 0, 10) };
  var clearBtn = ActionButton("清空");
  clearBtn.Width = 64; clearBtn.Height = 26; clearBtn.Margin = new Thickness(0); clearBtn.FontSize = 11;
  clearBtn.Click += (_, _) => log.Clear();
  DockPanel.SetDock(clearBtn, Dock.Right);
  logHeader.Children.Add(clearBtn);
  logHeader.Children.Add(new TextBlock());
  logBody.Children.Add(logHeader);

  log.Background = Brush("#07090D");
  log.Foreground = Brush("#D1FAE5");
  log.BorderBrush = Brush("#1E222D");
  log.BorderThickness = new Thickness(1);
  log.Padding = new Thickness(12);
  log.FontFamily = new FontFamily("Consolas");
  log.FontSize = 11.5;
  logBody.Children.Add(log);
  controls.Children.Add(logCard);

  ShowView(panel, "control", "控制中心", "工作区连接、2026 目录维护与联邦索引同步");
 }

 void SetSidebarExpanded(bool expanded) {
  sidebarExpanded = expanded || sidebarPinned;
  SidebarCol.Width = new GridLength(sidebarExpanded ? 224 : 6);
  SidebarPanel.Visibility = sidebarExpanded ? Visibility.Visible : Visibility.Collapsed;
  SidebarEdge.Visibility = sidebarExpanded ? Visibility.Collapsed : Visibility.Visible;
  PinSidebarButton.Foreground = sidebarPinned ? Brush("#22D3EE") : Brush("#6B7486");
  PinSidebarButton.ToolTip = sidebarPinned ? "已固定左侧导航栏（点击取消固定并自动隐藏）" : "自动隐藏中（点击固定左侧导航栏）";
  ToggleSidebarButton.ToolTip = sidebarExpanded ? "收起左侧导航栏" : "展开左侧导航栏";
 }

 void SaveSidebarPinnedSetting() {
  try {
   var o = File.Exists(settings) ? JsonNode.Parse(File.ReadAllText(settings)) as JsonObject : new JsonObject();
   o ??= new();
   o["sidebar_pinned"] = sidebarPinned;
   Directory.CreateDirectory(Path.GetDirectoryName(settings)!);
   File.WriteAllText(settings, o.ToJsonString());
  } catch (Exception ex) { Log(ex.Message); }
 }

 static ControlTemplate FlatTemplate(CornerRadius radius, string hoverHex) {
  var border = new FrameworkElementFactory(typeof(Border));
  border.Name = "Bd";
  border.SetValue(Border.CornerRadiusProperty, radius);
  border.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = new(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
  border.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = new(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
  border.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness") { RelativeSource = new(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
  border.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = new(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
  var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
  presenter.SetBinding(ContentPresenter.HorizontalAlignmentProperty, new System.Windows.Data.Binding("HorizontalContentAlignment") { RelativeSource = new(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
  presenter.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
  border.AppendChild(presenter);

  var template = new ControlTemplate(typeof(Button)) { VisualTree = border };
  var hover = new Trigger { Property = IsMouseOverProperty, Value = true };
  hover.Setters.Add(new Setter(Border.BackgroundProperty, Brush(hoverHex), "Bd"));
  template.Triggers.Add(hover);
  var disabled = new Trigger { Property = IsEnabledProperty, Value = false };
  disabled.Setters.Add(new Setter(OpacityProperty, 0.45));
  template.Triggers.Add(disabled);
  return template;
 }

 static Button ActionButton(string title, bool primary = false) {
  var b = new Button {
   Content = title, HorizontalAlignment = HorizontalAlignment.Stretch,
   HorizontalContentAlignment = HorizontalAlignment.Center,
   Height = 35, MinWidth = 0, FontSize = 12, FontWeight = FontWeights.SemiBold,
   Foreground = primary ? Brushes.White : Brush("#E2E8F0"),
   Background = primary
    ? new LinearGradientBrush(Color.FromRgb(99, 102, 241), Color.FromRgb(79, 70, 229), 0)
    : Brush("#171B26"),
   BorderBrush = primary ? Brush("#6366F1") : Brush("#23293A"),
   BorderThickness = new Thickness(1),
   Padding = new Thickness(10, 0, 10, 0),
   Margin = new Thickness(3, 0, 3, 6),
   Cursor = System.Windows.Input.Cursors.Hand,
   ToolTip = title
  };
  b.Template = FlatTemplate(new CornerRadius(8), primary ? "#4F46E5" : "#1F2536");
  return b;
 }

 void ShowView(UIElement target, string activeNavKey, string title, string subtitle) {
  panel.Visibility = target == panel ? Visibility.Visible : Visibility.Collapsed;
  Browser.Visibility = target == Browser ? Visibility.Visible : Visibility.Collapsed;
  hubBrowser.Visibility = target == hubBrowser ? Visibility.Visible : Visibility.Collapsed;
  PageTitle.Text = title;
  PageSubtitle.Text = subtitle;
  foreach (var kv in navButtons) {
   bool active = kv.Key == activeNavKey;
   kv.Value.Btn.Background = active ? Brush("#161B26") : Brushes.Transparent;
   kv.Value.Btn.Foreground = active ? Brush("#F4F6FA") : Brush("#8B95A7");
   kv.Value.Indicator.Background = active
    ? new LinearGradientBrush(Color.FromRgb(99, 102, 241), Color.FromRgb(34, 211, 238), 90)
    : Brushes.Transparent;
  }
 }

 JsonObject ReadHubConfig() {
  try {
   if (File.Exists(hubConfigPath)) {
    var parsed = JsonNode.Parse(File.ReadAllText(hubConfigPath, Encoding.UTF8)) as JsonObject;
    if (parsed != null) return parsed;
   }
  } catch { }
  return new JsonObject();
 }

 void RefreshStatusDock() {
  bool localOk = Directory.Exists(workspace.Text);
  LocalDot.Fill = localOk ? Brush("#10B981") : Brush("#F59E0B");
  LocalDockText.Text = localOk ? $"本地：{Path.GetFileName(workspace.Text.TrimEnd('\\', '/'))}" : "本地：路径不存在";

  bool nasSet = !string.IsNullOrWhiteSpace(nas.Text);
  NasDot.Fill = nasSet ? Brush("#10B981") : Brush("#6B7486");
  NasDockText.Text = nasSet ? $"NAS：{nas.Text.Trim()}" : "NAS：未配置";

  var cfg = ReadHubConfig();
  string url = ((string?)cfg["hub_url"] ?? "").Trim();
  string dev = ((string?)cfg["device_name"] ?? "").Trim();
  string ws = ((string?)cfg["workspace_path"] ?? "").Trim();
  bool hasTok = !string.IsNullOrWhiteSpace((string?)cfg["token"]);

  HubDot.Fill = string.IsNullOrEmpty(url) ? Brush("#6B7486") : Brush("#22D3EE");
  HubDockText.Text = string.IsNullOrEmpty(url) ? "中心：未配置" : $"中心：{(string.IsNullOrEmpty(dev) ? Environment.MachineName : dev)}";

  hubStatus.Text = string.IsNullOrEmpty(url)
   ? "当前未配置中心地址。点击「中心设置」填写 LAN NAS Hub 地址（例如 http://192.168.1.98:8765）即可推送本地目录与文件索引。"
   : $"Hub：{url}   |   设备：{(string.IsNullOrEmpty(dev) ? Environment.MachineName : dev)}   |   Token：{(hasTok ? "已配置" : "未设置")}{(string.IsNullOrEmpty(ws) ? "" : $"   |   工作区：{ws}")}";
 }

 async Task<CoreWebView2Environment> EnsureWebEnvAsync() {
  webEnv ??= await CoreWebView2Environment.CreateAsync(null, Path.Combine(data, "WebView2"));
  return webEnv;
 }

 bool OpenHubConfigDialog() {
  var cfg = ReadHubConfig();
  string curUrl = ((string?)cfg["hub_url"] ?? "").Trim();
  string curDev = ((string?)cfg["device_name"] ?? "").Trim();
  string curWs = ((string?)cfg["workspace_path"] ?? "").Trim();
  bool hasTok = !string.IsNullOrWhiteSpace((string?)cfg["token"]);

  var dlg = new Window {
   Title = "分布式中心设置 · LAN NAS Hub", Owner = this, Width = 560, Height = 460,
   WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize,
   Background = Brush("#090B10"), Foreground = Brush("#F4F6FA")
  };
  var card = new Border {
   Margin = new Thickness(18), Padding = new Thickness(20), CornerRadius = new CornerRadius(12),
   Background = Brush("#11141C"), BorderBrush = Brush("#1F2533"), BorderThickness = new Thickness(1)
  };
  var stack = new StackPanel();
  card.Child = stack;
  dlg.Content = card;

  TextBox StyledBox(string val) => new() {
   Text = val, Height = 36, Padding = new Thickness(10, 7, 10, 7),
   Background = Brush("#0B0D12"), Foreground = Brush("#F4F6FA"), CaretBrush = Brush("#22D3EE"),
   BorderBrush = Brush("#23293A"), BorderThickness = new Thickness(1), Margin = new Thickness(0, 4, 0, 10)
  };
  void AddLbl(string t) => stack.Children.Add(new TextBlock { Text = t, Foreground = Brush("#8B95A7"), FontSize = 11.5, Margin = new Thickness(0, 2, 0, 2) });

  AddLbl("Hub 地址（例如 http://192.168.1.98:8765）");
  var urlBox = StyledBox(string.IsNullOrEmpty(curUrl) ? "http://192.168.1.98:8765" : curUrl);
  stack.Children.Add(urlBox);

  AddLbl("设备名称");
  var devBox = StyledBox(string.IsNullOrEmpty(curDev) ? Environment.MachineName : curDev);
  stack.Children.Add(devBox);

  AddLbl("Workspace 路径");
  var wsRow = new Grid { Margin = new Thickness(0, 4, 0, 10) };
  wsRow.ColumnDefinitions.Add(new ColumnDefinition());
  wsRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(86) });
  var wsBox = StyledBox(string.IsNullOrEmpty(curWs) ? workspace.Text : curWs);
  wsBox.Margin = new Thickness(0, 0, 8, 0);
  var pickBtn = ActionButton("浏览");
  pickBtn.Height = 36; pickBtn.Margin = new Thickness(0);
  pickBtn.Click += (_, _) => { var d = new OpenFolderDialog(); if (d.ShowDialog(dlg) == true) wsBox.Text = d.FolderName; };
  Grid.SetColumn(pickBtn, 1); wsRow.Children.Add(wsBox); wsRow.Children.Add(pickBtn); stack.Children.Add(wsRow);

  AddLbl(hasTok ? "Bearer Token（已配置，留空保持不变）" : "Bearer Token（可选，未开启 PIN 留空即可）");
  var tokBox = new PasswordBox {
   Height = 36, Padding = new Thickness(10, 7, 10, 7),
   Background = Brush("#0B0D12"), Foreground = Brush("#F4F6FA"), CaretBrush = Brush("#22D3EE"),
   BorderBrush = Brush("#23293A"), BorderThickness = new Thickness(1), Margin = new Thickness(0, 4, 0, 8)
  };
  stack.Children.Add(tokBox);

  var clearChk = new CheckBox { Content = "清除已保存的 Token", Foreground = Brush("#8B95A7"), Margin = new Thickness(0, 2, 0, 14) };
  stack.Children.Add(clearChk);

  var btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
  var cancelBtn = ActionButton("取消"); cancelBtn.Width = 90; cancelBtn.Click += (_, _) => { dlg.DialogResult = false; };
  var saveBtn = ActionButton("保存配置", primary: true); saveBtn.Width = 110;
  btnRow.Children.Add(cancelBtn); btnRow.Children.Add(saveBtn); stack.Children.Add(btnRow);

  bool saved = false;
  saveBtn.Click += async (_, _) => {
   var u = urlBox.Text.Trim().TrimEnd('/');
   if (string.IsNullOrEmpty(u) || !Uri.TryCreate(u, UriKind.Absolute, out var parsed) || (parsed.Scheme != "http" && parsed.Scheme != "https")) {
    MessageBox.Show(dlg, "请输入有效的 http:// 或 https:// Hub 地址。", "中心设置");
    return;
   }
   saveBtn.IsEnabled = false;
   try {
    var cliArgs = new List<string> { "hub-config", "--hub-url", u, "--device-name", devBox.Text.Trim(), "--workspace", wsBox.Text.Trim() };
    if (clearChk.IsChecked == true) cliArgs.Add("--clear-token");
    else if (!string.IsNullOrWhiteSpace(tokBox.Password)) cliArgs.AddRange(new[] { "--token", tokBox.Password.Trim() });
    await Execute(cliArgs.ToArray());
    RefreshStatusDock();
    saved = true;
    dlg.DialogResult = true;
    Log("分布式中心配置已保存：" + u);
   } catch (Exception ex) {
    MessageBox.Show(dlg, ex.Message, "保存失败");
   } finally {
    saveBtn.IsEnabled = true;
   }
  };

  dlg.ShowDialog();
  return saved;
 }

 async Task TriggerRescanAsync() {
  if (origin == null) {
   await StartAsync();
   return;
  }
  ShowView(Browser, "files", "文件与 NAS", "正在扫描本地与 NAS 目录…");
  try {
   if (Browser.CoreWebView2 != null) {
    await Browser.CoreWebView2.ExecuteScriptAsync("if(typeof refreshDirectories==='function')refreshDirectories({live:true});");
   } else {
    await RefreshServerSnapshotAsync(liveNas: true);
   }
  } catch (Exception ex) {
   Log("触发扫描失败：" + ex.Message);
  }
 }

 async Task RefreshServerSnapshotAsync(bool liveNas) {
  if (origin == null) return;
  try {
   Log(liveNas ? "正在后台扫描本地与 NAS 目录…" : "正在刷新本地工作区目录…");
   var resp = await http.PostAsync($"{origin}/api/refresh?live={(liveNas ? "1" : "0")}&async=1", null);
   if (!resp.IsSuccessStatusCode) return;
   for (int i = 0; i < 180; i++) {
    await Task.Delay(700);
    var statusStr = await http.GetStringAsync($"{origin}/api/refresh/status");
    var st = JsonNode.Parse(statusStr);
    bool running = (bool?)st?["running"] ?? false;
    int dirs = (int?)st?["dirs_scanned"] ?? 0;
    int files = (int?)st?["files_scanned"] ?? 0;
    if (running) {
     if (dirs > 0 || files > 0) StatusText.Text = $"扫描中：{dirs} 目录 / {files} 文件";
     continue;
    }
    string err = (string?)st?["error"] ?? "";
    if (!string.IsNullOrEmpty(err)) {
     Log("目录刷新失败：" + err);
    } else {
     int totalF = (int?)st?["files"] ?? 0;
     int totalD = (int?)st?["directories"] ?? 0;
     Log($"目录已刷新：共 {totalD} 目录 / {totalF} 文件");
     Browser.CoreWebView2?.Reload();
    }
    return;
   }
  } catch (Exception ex) {
   Log("刷新目录异常：" + ex.Message);
  }
 }

 async Task OpenHubTabAsync() {
  if (busy) return;
  var cfg = ReadHubConfig();
  string url = ((string?)cfg["hub_url"] ?? "").Trim();
  if (string.IsNullOrEmpty(url)) {
   if (!OpenHubConfigDialog()) return;
   cfg = ReadHubConfig();
   url = ((string?)cfg["hub_url"] ?? "").Trim();
   if (string.IsNullOrEmpty(url)) return;
  }
  if (!Uri.TryCreate(url, UriKind.Absolute, out var targetUri)) { Log("中心地址无效：" + url); return; }
  hubOrigin = targetUri.GetLeftPart(UriPartial.Authority);
  try {
   if (hubBrowser.CoreWebView2 == null) {
    var env = await EnsureWebEnvAsync();
    await hubBrowser.EnsureCoreWebView2Async(env);
    var cw = hubBrowser.CoreWebView2!;
    cw.NavigationStarting += (_, e) => {
     var uri = e.Uri ?? "";
     if (uri == "about:blank") return;
     if (hubOrigin != null && (uri.StartsWith(hubOrigin + "/", StringComparison.OrdinalIgnoreCase) || string.Equals(uri, hubOrigin, StringComparison.OrdinalIgnoreCase))) return;
     e.Cancel = true;
     Log("已拦截分布式中心外部跳转：" + uri);
    };
    cw.NewWindowRequested += (_, e) => {
     e.Handled = true;
     var uri = e.Uri ?? "";
     if (!string.IsNullOrEmpty(uri) && Uri.TryCreate(uri, UriKind.Absolute, out var ext) && (ext.Scheme == "http" || ext.Scheme == "https")) {
      try { Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true }); } catch (Exception ex) { Log(ex.Message); }
     }
    };
    cw.NavigationCompleted += async (_, e) => {
     if (!e.IsSuccess || hubOrigin == null) return;
     var cur = cw.Source ?? "";
     if (cur.StartsWith(hubOrigin, StringComparison.OrdinalIgnoreCase) && Uri.TryCreate(cur, UriKind.Absolute, out var cu) && (cu.AbsolutePath == "/" || string.IsNullOrEmpty(cu.AbsolutePath))) {
      try { await cw.ExecuteScriptAsync("(function(){var b=document.querySelector('[data-view=\"workspace\"]');if(b&&!b.classList.contains('active'))b.click();})();"); } catch { }
     }
    };
    cw.Settings.IsStatusBarEnabled = false;
   }
   hubBrowser.Source = targetUri;
   ShowView(hubBrowser, "hub", "分布式中心", $"LAN NAS Hub · {url}");
   Log("已打开分布式中心：" + url);
  } catch (Exception ex) {
   Log("打开分布式中心失败：" + ex.Message);
  }
 }

 async Task RunHubPreviewAsync() {
  if (busy) return;
  busy = true;
  try {
   if (!Directory.Exists(workspace.Text)) throw new Exception("请先选择或初始化电脑工作区。");
   Log("正在生成分布式索引推送预览（Dry-Run）…");
   var text = await Execute("hub-push", "--workspace", workspace.Text, "--dry-run");
   var node = JsonNode.Parse(text);
   var summary = $"中心目标：{node?["target_url"]}\n设备：{node?["device_name"]} ({node?["member_id"]})\n工作区：{node?["workspace_root"]}\n目录数：{node?["total_dirs"]}，文件数：{node?["total_files"]}\n原始 JSON：{node?["raw_bytes"]} 字节，gzip 压缩后：{node?["compressed_bytes"]} 字节\n\n仅本地扫描预览，未上传任何数据。";
   Log($"推送预览完成：{node?["total_dirs"]} 目录 / {node?["total_files"]} 文件（gzip {node?["compressed_bytes"]} 字节）");
   ShowTextDialog("分布式索引推送预览", summary);
  } catch (Exception ex) { Log(ex.Message); } finally { busy = false; }
 }

 async Task RunHubPushAsync() {
  if (busy) return;
  var cfg = ReadHubConfig();
  string url = ((string?)cfg["hub_url"] ?? "").Trim();
  if (string.IsNullOrEmpty(url)) {
   if (!OpenHubConfigDialog()) return;
   cfg = ReadHubConfig();
   url = ((string?)cfg["hub_url"] ?? "").Trim();
   if (string.IsNullOrEmpty(url)) return;
  }
  if (!Directory.Exists(workspace.Text)) { Log("请先选择或初始化电脑工作区。"); return; }
  if (MessageBox.Show(this, $"确认将本地工作区索引推送到分布式中心？\n\n工作区：{workspace.Text}\n中心地址：{url}\n\n仅上传目录和文件元数据索引，不上传正文、不改本地文件。", "Workspace OS · 推送索引", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
  busy = true;
  try {
   Log("正在推送工作区索引到中心…");
   var text = await Execute("hub-push", "--workspace", workspace.Text);
   var node = JsonNode.Parse(text);
   Log($"索引推送成功：{node?["total_files"]} 个文件已同步至 {node?["target_url"]}");
  } catch (Exception ex) { Log(ex.Message); } finally { busy = false; }
 }

 async Task RunHubMembersAsync() {
  if (busy) return;
  var cfg = ReadHubConfig();
  string url = ((string?)cfg["hub_url"] ?? "").Trim();
  if (string.IsNullOrEmpty(url)) {
   if (!OpenHubConfigDialog()) return;
  }
  busy = true;
  try {
   Log("正在获取全网设备列表…");
   var text = await Execute("hub-members");
   var node = JsonNode.Parse(text);
   var members = node?["members"] as JsonArray ?? new JsonArray();
   var sb = new StringBuilder($"中心地址：{node?["target_url"]}\n已接入设备数：{members.Count}\n\n");
   foreach (var m in members) {
    sb.AppendLine($"• {m?["device_name"]}  ({m?["member_id"]})");
    sb.AppendLine($"  平台：{m?["platform"]} | 文件数：{m?["total_files"]} | 最后同步：{m?["last_pushed_at"] ?? m?["updated_at"]}");
    sb.AppendLine($"  工作区：{m?["workspace_root"]}\n");
   }
   Log($"已获取 {members.Count} 台全网设备");
   ShowTextDialog("全网已接入设备 · LAN NAS Hub", sb.ToString());
  } catch (Exception ex) { Log(ex.Message); } finally { busy = false; }
 }

 async Task RegisterHubScheduledTaskAsync() {
  if (busy) return;
  if (MessageBox.Show(this, $"确认注册 Windows 定时推送任务？\n\n任务名：WorkspaceOS-HubIndexSync\n触发时间：每日 08:30 及用户登录时\n工作区：{workspace.Text}\n\n说明：仅执行只读索引推送（Sync-WorkspaceHubIndex.ps1），不会修改或删除任何本地文件。", "Workspace OS · 定时推送任务", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
  busy = true;
  try {
   var script = Path.Combine(root, "scripts", "windows", "Register-WorkspaceOSMaintenance.ps1");
   var psi = new ProcessStartInfo("powershell.exe") {
    UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = root,
    RedirectStandardOutput = true, RedirectStandardError = true,
    StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
   };
   psi.ArgumentList.Add("-NoProfile"); psi.ArgumentList.Add("-ExecutionPolicy"); psi.ArgumentList.Add("Bypass");
   psi.ArgumentList.Add("-File"); psi.ArgumentList.Add(script);
   psi.ArgumentList.Add("-WorkspacePath"); psi.ArgumentList.Add(workspace.Text);
   psi.ArgumentList.Add("-EnableHubSync"); psi.ArgumentList.Add("-HubSyncOnly"); psi.ArgumentList.Add("-Replace");
   using var p = Process.Start(psi) ?? throw new Exception("无法启动计划任务注册脚本");
   var stdout = p.StandardOutput.ReadToEndAsync();
   var stderr = p.StandardError.ReadToEndAsync();
   await p.WaitForExitAsync();
   var outText = await stdout;
   var errText = await stderr;
   if (p.ExitCode != 0) throw new Exception($"注册失败（{p.ExitCode}）：{errText}\n{outText}");
   Log("已注册定时推送任务 WorkspaceOS-HubIndexSync（每日 08:30 与登录时自动同步索引）。");
  } catch (Exception ex) { Log(ex.Message); } finally { busy = false; }
 }

 void ShowTextDialog(string title, string content) {
  var box = new TextBox {
   Text = content, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
   Padding = new Thickness(18), BorderThickness = new Thickness(1), BorderBrush = Brush("#1F2533"),
   Background = Brush("#11141C"), Foreground = Brush("#F4F6FA"), FontFamily = new FontFamily("Microsoft YaHei UI"), FontSize = 13.5
  };
  var wrap = new Border { Background = Brush("#090B10"), Padding = new Thickness(16), Child = box };
  new Window { Title = title, Owner = this, Width = 760, Height = 540, WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Brush("#090B10"), Content = wrap }.ShowDialog();
 }

 async Task TestConnection(Button button) {
  if (busy) return;
  var path = nas.Text.Trim();
  if (string.IsNullOrEmpty(path)) { Log("请先填写 NAS 路径。"); return; }
  button.IsEnabled = false; button.Content = "正在测试…";
  try {
   var psi = new ProcessStartInfo(Path.Combine(root, "runtime", "python", "python.exe")) {
    UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
   };
   psi.ArgumentList.Add("-c");
   psi.ArgumentList.Add("import os,sys; sys.exit(0 if os.path.isdir(sys.argv[1]) else 1)");
   psi.ArgumentList.Add(path);
   using var probe = Process.Start(psi) ?? throw new Exception("无法启动连接测试");
   using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
   try { await probe.WaitForExitAsync(timeout.Token); } catch (OperationCanceledException) { probe.Kill(true); throw new Exception("连接超时，请检查网络或 NAS 登录状态。"); }
   Log(probe.ExitCode == 0 ? "NAS 连接成功：共享目录可以访问（未写入文件）。" : "NAS 目录无法访问，请先在资源管理器登录后重试。");
  } catch (Exception ex) { Log(ex.Message); } finally { button.Content = "测试连接"; button.IsEnabled = true; }
 }

 void Log(string message) {
  StatusText.Text = message.Split('\n')[0];
  log.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}\n");
  log.ScrollToEnd();
 }

 Process Launch(string script, IEnumerable<string> args, bool capture = true) {
  var psi = new ProcessStartInfo(Path.Combine(root, "runtime", "python", "python.exe")) {
   UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = root,
   RedirectStandardOutput = capture, RedirectStandardError = capture
  };
  if (capture) { psi.StandardOutputEncoding = Encoding.UTF8; psi.StandardErrorEncoding = Encoding.UTF8; }
  psi.Environment["PYTHONIOENCODING"] = "utf-8";
  psi.Environment["PYTHONUTF8"] = "1";
  psi.ArgumentList.Add(Path.Combine(root, "scripts", "python", script));
  foreach (var a in args) psi.ArgumentList.Add(a);
  return Process.Start(psi) ?? throw new Exception("启动核心服务失败");
 }

 async Task<string> Execute(params string[] args) {
  using var p = Launch("workspace_cli.py", args);
  var output = p.StandardOutput.ReadToEndAsync();
  var error = p.StandardError.ReadToEndAsync();
  await p.WaitForExitAsync();
  var text = await output;
  var stderr = await error;
  if (text.Length > 0 && args[0] is not ("doctor" or "security-audit" or "alerts" or "hub-push" or "hub-members"))
   Log(text.Length > 16000 ? text[^16000..] : text);
  if (p.ExitCode != 0) throw new Exception($"操作失败（{p.ExitCode}）：{stderr}\n{text}");
  if (!string.IsNullOrWhiteSpace(stderr)) Log(stderr);
  return text;
 }

 void ShowCheckResult(string title, string key, string text) {
  var report = JsonNode.Parse(text);
  var items = (report?["findings"] ?? report?["alerts"]) as JsonArray ?? new JsonArray();
  var description = key switch {
   "doctor" => "检查工作区目录、磁盘空间、缓存及备份状态。本按钮未检测 NAS；NAS 请使用测试连接。",
   "security-audit" => "检查疑似明文凭据和越界链接等风险；不是杀毒软件，不会自动删除或修复文件。",
   _ => "汇总已有健康、审计、备份与索引报告；不是重新扫描，旧报告可能产生过期提醒。"
  };
  var lines = new StringBuilder(description + "\n\n检查已完成；执行成功不代表没有风险。\n");
  foreach (var severity in new[] { "CRITICAL", "ERROR", "WARNING", "INFO" }) {
   var count = items.Count(x => (string?)x?["severity"] == severity);
   var label = severity switch { "CRITICAL" => "严重", "ERROR" => "错误", "WARNING" => "提醒", _ => "信息" };
   lines.AppendLine($"{label}：{count}");
  }
  if (items.Count == 0) lines.AppendLine("当前检查范围内未发现问题。");
  foreach (var item in items) lines.AppendLine($"\n[{item?["severity"]}] {item?["message"]}\n{item?["path"]}");
  var outputs = (report?["outputs"] ?? report?["reports"]) as JsonArray;
  if (outputs != null) { lines.AppendLine("\n报告保存位置："); foreach (var output in outputs) lines.AppendLine(output?.ToString()); }
  Log(title + "：发现 " + items.Count + " 项，详情见检查结果窗口。");
  ShowTextDialog(title + " · 检查结果", lines.ToString());
 }

 async Task<bool> Transferring() {
  if (server == null || server.HasExited || origin == null) return false;
  var o = JsonNode.Parse(await http.GetStringAsync(origin + "/api/sync/jobs"));
  return o?["jobs"]?.AsArray().Any(j => new[] { "queued", "scanning", "running" }.Contains((string?)j?["status"])) == true;
 }

 void StopServer() {
  heartbeat.Stop();
  try {
   if (server != null && !server.HasExited) { server.Kill(true); server.WaitForExit(3000); }
  } finally { server?.Dispose(); server = null; origin = null; }
 }

 async Task StartAsync() {
  if (busy) return;
  busy = true;
  try {
   if (await Transferring()) throw new Exception("请等待传输完成后重新连接。");
   if (!Directory.Exists(workspace.Text)) throw new Exception("请先选择或初始化电脑工作区。");
   if (string.IsNullOrWhiteSpace(nas.Text)) throw new Exception("请填写 NAS 路径。");
   StopServer();
   Log("正在准备工作台…");
   var dash = Path.Combine(data, "file-locations.html");
   await Execute("locations", "--computer", workspace.Text, "--nas", nas.Text, "--output", dash, "--refresh-nas-capacity");
   var l = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
   l.Start();
   var port = ((System.Net.IPEndPoint)l.LocalEndpoint).Port;
   l.Stop();
   server = Launch("dashboard_sync_server.py", new[] { "--computer", workspace.Text, "--nas", nas.Text, "--dashboard", dash, "--port", port.ToString() }, false);
   origin = $"http://127.0.0.1:{port}";
   bool ready = false;
   for (int i = 0; i < 40; i++) {
    if (server.HasExited) throw new Exception("同步服务已退出。");
    try { ready = (await http.GetAsync(origin + "/api/health")).IsSuccessStatusCode; } catch { }
    if (ready) break;
    await Task.Delay(100);
   }
   if (!ready) throw new Exception("同步服务启动超时。");
   if (Browser.CoreWebView2 == null) {
    var env = await EnsureWebEnvAsync();
    await Browser.EnsureCoreWebView2Async(env);
    var cw = Browser.CoreWebView2!;
    cw.NavigationStarting += (_, e) => { var uri = e.Uri ?? ""; if (uri != "about:blank" && !uri.StartsWith(origin + "/", StringComparison.Ordinal)) e.Cancel = true; };
    cw.NewWindowRequested += (_, e) => { e.Handled = true; Log("请使用页面中的打开目录按钮。"); };
    cw.Settings.IsStatusBarEnabled = false;
   }
   Browser.Source = new Uri(origin + "/dashboard");
   heartbeat.Start();
   RefreshStatusDock();
   ShowView(Browser, "files", "文件与 NAS", "实时目录扫描、双端差异对比与高速同步");
   Log("工作台已连接");
  } catch (Exception ex) {
   Log(ex.Message);
   ShowView(panel, "control", "控制中心", "工作区连接、2026 目录维护与联邦索引同步");
  } finally {
   busy = false;
  }
 }

 async Task RunAction(string title, string key) {
  if (busy) return;
  busy = true;
  try {
   if (await Transferring()) throw new Exception("请先等待文件传输完成。");
   if (key.EndsWith("-apply") && MessageBox.Show(this, "确认执行：" + title + "？", "Workspace OS", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
   string w = workspace.Text, s = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(w))!, "WorkspaceSnapshots");
   string indexes = Path.Combine(w, "09_System", "RuntimeLogs", "WorkspaceOS", "Indexes");
   string[] a = key switch {
    "init" => new[] { "init", "--path", w },
    "doctor" => new[] { "doctor", "--workspace", w, "--output", Path.Combine(indexes, "Health", "workspace-health.json") },
    "inbox" => new[] { "scan-inbox", "--workspace", w },
    "inbox-apply" => new[] { "scan-inbox", "--workspace", w, "--apply" },
    "index" => new[] { "search-maintain", "--workspace", w, "--database", Path.Combine(indexes, "Search", "workspace-search.db"), "--content" },
    "snapshot" => new[] { "snapshot", "--workspace", w, "--destination", s, "--exclude-rebuildable-cache" },
    "snapshot-apply" => new[] { "snapshot", "--workspace", w, "--destination", s, "--exclude-rebuildable-cache", "--apply" },
    "recovery-readiness" => new[] { key, "--workspace", w, "--snapshots", s },
    _ => new[] { key, "--workspace", w }
   };
   if (key == "restore") {
    var d = new OpenFolderDialog { Title = "选择快照目录" };
    if (d.ShowDialog(this) != true) return;
    var t = new SaveFileDialog { Title = "指定尚不存在的恢复目录", FileName = "Workspace-Restored", CheckFileExists = false };
    if (t.ShowDialog(this) != true) return;
    a = new[] { "restore", d.FolderName, "--destination", t.FileName, "--apply" };
   }
   Log("正在执行：" + title);
   var result = await Execute(a);
   Log(title + "完成");
   RefreshStatusDock();
   if (key is "doctor" or "security-audit" or "alerts") ShowCheckResult(title, key, result);
   if (key is "init" or "inbox-apply" or "restore" && origin != null) {
    await RefreshServerSnapshotAsync(liveNas: false);
   }
  } catch (Exception ex) { Log(ex.Message); } finally { busy = false; }
 }
}
