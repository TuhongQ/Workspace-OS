using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Microsoft.Win32;
using WpfPath = System.Windows.Shapes.Path;
using IOPath = System.IO.Path;

namespace WorkspaceOS.IntegratedHost;

public partial class MainWindow : Window {
 const string AppVersion = "2.2.3";
 const int DwmwaUseImmersiveDarkMode = 20;
 const int DwmwaCaptionColor = 35;
 const int DwmwaTextColor = 36;

 [DllImport("dwmapi.dll")]
 static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

 // Design tokens aligned with Workspace OS 2.1.2/2.2.2 visual specification
 static readonly SolidColorBrush BgBase = Brush("#0C1119");
 static readonly SolidColorBrush BgPanel = Brush("#151D29");
 static readonly SolidColorBrush BgCard = Brush("#1A2332");
 static readonly SolidColorBrush BgCardHover = Brush("#222E41");
 static readonly SolidColorBrush BgInput = Brush("#0E141E");
 static readonly SolidColorBrush BorderSubtle = Brush("#222E40");
 static readonly SolidColorBrush BorderHover = Brush("#364A66");
 static readonly SolidColorBrush InkPrimary = Brush("#F4F7FB");
 static readonly SolidColorBrush InkSecondary = Brush("#DCE6F2");
 static readonly SolidColorBrush InkMuted = Brush("#94A4BA");
 static readonly SolidColorBrush InkDark = Brush("#091418");
 static readonly SolidColorBrush AccentMint = Brush("#63E2C2");
 static readonly SolidColorBrush AccentBlue = Brush("#6BA8FF");
 static readonly SolidColorBrush AccentLilac = Brush("#B39DFF");
 static readonly SolidColorBrush AccentWarn = Brush("#F59E0B");
 static readonly SolidColorBrush AccentDanger = Brush("#F43F5E");

 // Geometric 24x24 vector icon paths (crisp at 100%/125%/150%/200% DPI)
 static class Icons {
  public const string Folder = "M3 6.5A2 2 0 0 1 5 4.5H9.3L11.2 6.5H19A2 2 0 0 1 21 8.5V17.5A2 2 0 0 1 19 19.5H5A2 2 0 0 1 3 17.5Z";
  public const string FolderPlus = "M3 6.5A2 2 0 0 1 5 4.5H9.3L11.2 6.5H19A2 2 0 0 1 21 8.5V17.5A2 2 0 0 1 19 19.5H5A2 2 0 0 1 3 17.5Z M12 10.5V16.5 M9 13.5H15";
  public const string HubNodes = "M6 7A2.2 2.2 0 1 0 6 11.4A2.2 2.2 0 1 0 6 7Z M18 5A2.2 2.2 0 1 0 18 9.4A2.2 2.2 0 1 0 18 5Z M15 15.6A2.2 2.2 0 1 0 15 20A2.2 2.2 0 1 0 15 15.6Z M8 8.7L15.8 7.5 M7.7 10.7L13.3 16.5 M17.3 9.3L15.8 15.6";
  public const string Sliders = "M4 6H20 M4 12H20 M4 18H20 M8 4V8 M16 10V14 M11 16V20";
  public const string Drive = "M4 13L6.2 6.6A2 2 0 0 1 8.1 5.2H15.9A2 2 0 0 1 17.8 6.6L20 13 M4 13H20V17.5A1.5 1.5 0 0 1 18.5 19H5.5A1.5 1.5 0 0 1 4 17.5Z M16.5 16H17.5";
  public const string Globe = "M12 3A9 9 0 1 0 12 21A9 9 0 1 0 12 3Z M3.6 9H20.4 M3.6 15H20.4 M12 3C14.8 6.2 14.8 17.8 12 21 M12 3C9.2 6.2 9.2 17.8 12 21";
  public const string UploadCircle = "M12 3A9 9 0 1 0 12 21A9 9 0 1 0 12 3Z M12 16V8.5 M8.8 11.5L12 8.3L15.2 11.5";
  public const string Link = "M10 13.8A4.2 4.2 0 0 0 15.9 13.8L18.2 11.5A4.2 4.2 0 0 0 12.3 5.6L10.8 7 M14 10.2A4.2 4.2 0 0 0 8.1 10.2L5.8 12.5A4.2 4.2 0 0 0 11.7 18.4L13.2 17";
  public const string Gear = "M12 8.8A3.2 3.2 0 1 0 12 15.2A3.2 3.2 0 1 0 12 8.8Z M19.4 13.4L21 12L19.4 10.6L19.8 8.5L17.8 7.8L17.2 5.7L15.1 6.1L13.7 4.5L12 5.4L10.3 4.5L8.9 6.1L6.8 5.7L6.2 7.8L4.2 8.5L4.6 10.6L3 12L4.6 13.4L4.2 15.5L6.2 16.2L6.8 18.3L8.9 17.9L10.3 19.5L12 18.6L13.7 19.5L15.1 17.9L17.2 18.3L17.8 16.2L19.8 15.5Z";
  public const string ListCard = "M4 6A2 2 0 0 1 6 4H18A2 2 0 0 1 20 6V18A2 2 0 0 1 18 20H6A2 2 0 0 1 4 18Z M8 9H16 M8 12.5H16 M8 16H13";
  public const string InboxDown = "M4 13V17.5A1.5 1.5 0 0 0 5.5 19H18.5A1.5 1.5 0 0 0 20 17.5V13 M4 13H8.5L10 15.2H14L15.5 13H20 M12 4.5V11.5 M9 8.8L12 11.8L15 8.8";
  public const string SearchDoc = "M10.5 5A5.5 5.5 0 1 0 10.5 16A5.5 5.5 0 1 0 10.5 5Z M19.5 19.5L14.7 14.7 M8.3 9.5H12.7 M8.3 12H11.5";
  public const string CopyDocs = "M9 4.5H16.5A1.5 1.5 0 0 1 18 6V15.5A1.5 1.5 0 0 1 16.5 17H9A1.5 1.5 0 0 1 7.5 15.5V6A1.5 1.5 0 0 1 9 4.5Z M6 8H5.5A1.5 1.5 0 0 0 4 9.5V18A1.5 1.5 0 0 0 5.5 19.5H13.5A1.5 1.5 0 0 0 15 18V17";
  public const string Camera = "M4 8.5A2 2 0 0 1 6 6.5H8L9.5 4.8H14.5L16 6.5H18A2 2 0 0 1 20 8.5V17.5A2 2 0 0 1 18 19.5H6A2 2 0 0 1 4 17.5Z M12 9.8A3.2 3.2 0 1 0 12 16.2A3.2 3.2 0 1 0 12 9.8Z";
  public const string ShieldCheck = "M12 3.5L19 6.3V11.8C19 16.2 16 19.4 12 20.8C8 19.4 5 16.2 5 11.8V6.3Z M9 12.2L11.1 14.3L15.3 10.1";
  public const string UndoCircle = "M12 3.8A8.2 8.2 0 1 0 20.2 12A8.2 8.2 0 0 0 12 3.8Z M9.5 10.5H13.3A2.7 2.7 0 0 1 13.3 15.9H10.5 M11.5 8.5L9.3 10.5L11.5 12.5";
  public const string Pulse = "M3 12H7L9.5 6.5L13.5 17.5L16 12H21";
  public const string LockShield = "M12 3.5L19 6.3V11.8C19 16.2 16 19.4 12 20.8C8 19.4 5 16.2 5 11.8V6.3Z M9.5 12H14.5V15.5H9.5Z M10.5 12V10.5A1.5 1.5 0 0 1 13.5 10.5V12";
  public const string Bell = "M18 15.5V11A6 6 0 1 0 6 11V15.5L4.5 17.5H19.5Z M10 19.5A2 2 0 0 0 14 19.5";
  public const string DocLog = "M6.5 4H14.5L18.5 8V18.5A1.5 1.5 0 0 1 17 20H6.5A1.5 1.5 0 0 1 5 18.5V5.5A1.5 1.5 0 0 1 6.5 4Z M14 4V8.5H18.5 M8.5 12H15 M8.5 15.5H13.5";
  public const string ChevronRight = "M9 6L15 12L9 18";
  public const string ChevronLeft = "M15 6L9 12L15 18";
  public const string Clock = "M12 4A8 8 0 1 0 12 20A8 8 0 1 0 12 4Z M12 8V12.2L15 14";
  public const string Copy = "M9 5H17.5A1.5 1.5 0 0 1 19 6.5V15A1.5 1.5 0 0 1 17.5 16.5H9A1.5 1.5 0 0 1 7.5 15V6.5A1.5 1.5 0 0 1 9 5Z M6 9H5.5A1.5 1.5 0 0 0 4 10.5V18A1.5 1.5 0 0 0 5.5 19.5H13A1.5 1.5 0 0 0 14.5 18V17";
  public const string Refresh = "M20 11A8 8 0 1 0 17.6 16.7 M20 5V11H14";
 }

 sealed record ToolItem(string Name, string IconData, string Description);
 sealed record ToolGroup(string Name, SolidColorBrush Accent, Color GlowColor, ToolItem[] Items);

 readonly string root = AppContext.BaseDirectory;
 readonly string data = IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WorkspaceOS", "Integrated");
 readonly string hubConfigPath = IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WorkspaceOS", "hub-config.json");
 readonly string hubLastPushPath = IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WorkspaceOS", "hub-last-push.json");
 readonly string settingsPath = IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WorkspaceOS", "control-center-settings.json");
 readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(5) };

 readonly WebView2 hubBrowser = new() { Visibility = Visibility.Collapsed };
 readonly Dictionary<int, (Button Btn, WpfPath IconPath, TextBlock Label)> navTabs = new();
 readonly List<(Button Btn, Border IconBox, WpfPath Chevron, TextBlock Title, TextBlock Desc)> toolCardRefs = new();
 readonly List<Border> groupPanelRefs = new();

 CoreWebView2Environment? webEnv;
 Process? server;
 string? origin, hubOrigin;

 string workspacePath = IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Workspace");
 string nasPath = "";
 string smbUrl = "";
 string quickConnectId = "";

 int selectedSection = 2; // 0 = Files & NAS, 1 = Distributed Hub, 2 = Control Center
 bool serverStarting, centerBusy, hubBusy, showingResult, checkingClose, allowClose;
 string lastResultTitle = "";
 string lastResultOutput = "";
 bool lastResultOk = true;
 string? topStatusOverride;
 string hubPendingView = "workspace";

 Button? pushIndexButton;
 Button? hubSettingsTopButton;
 Button? refreshViewButton;

 readonly System.Windows.Threading.DispatcherTimer heartbeat = new() { Interval = TimeSpan.FromSeconds(5) };

 static SolidColorBrush Brush(string hex) {
  var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
  b.Freeze();
  return b;
 }

 static SolidColorBrush AlphaBrush(Color c, byte alpha) {
  var b = new SolidColorBrush(Color.FromArgb(alpha, c.R, c.G, c.B));
  b.Freeze();
  return b;
 }

 static void ApplyDarkTitleBar(Window w) {
  w.SourceInitialized += (_, _) => {
   try {
    var hwnd = new WindowInteropHelper(w).Handle;
    if (hwnd == IntPtr.Zero) return;
    int dark = 1;
    DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkMode, ref dark, sizeof(int));
    int captionBgr = 0x0019110C; // #0C1119
    DwmSetWindowAttribute(hwnd, DwmwaCaptionColor, ref captionBgr, sizeof(int));
    int textBgr = 0x00FBF7F4; // #F4F7FB
    DwmSetWindowAttribute(hwnd, DwmwaTextColor, ref textBgr, sizeof(int));
   } catch { }
  };
 }

 static WpfPath MakeIcon(string data, Brush stroke, double size = 17, double thickness = 1.85) {
  var p = new WpfPath {
   Data = Geometry.Parse(data),
   Stroke = stroke,
   StrokeThickness = thickness,
   StrokeStartLineCap = PenLineCap.Round,
   StrokeEndLineCap = PenLineCap.Round,
   StrokeLineJoin = PenLineJoin.Round,
   Fill = Brushes.Transparent,
   Width = size,
   Height = size,
   Stretch = Stretch.Uniform,
   SnapsToDevicePixels = false
  };
  return p;
 }

 static ControlTemplate SurfaceTemplate(CornerRadius radius, Brush hoverBg, Brush? hoverBorder = null, double pressedOpacity = 0.72) {
  var border = new FrameworkElementFactory(typeof(Border));
  border.Name = "Bd";
  border.SetValue(Border.CornerRadiusProperty, radius);
  border.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = new(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
  border.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = new(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
  border.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness") { RelativeSource = new(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
  border.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = new(System.Windows.Data.RelativeSourceMode.TemplatedParent) });

  var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
  presenter.SetBinding(ContentPresenter.HorizontalAlignmentProperty, new System.Windows.Data.Binding("HorizontalContentAlignment") { RelativeSource = new(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
  presenter.SetBinding(ContentPresenter.VerticalAlignmentProperty, new System.Windows.Data.Binding("VerticalContentAlignment") { RelativeSource = new(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
  border.AppendChild(presenter);

  var template = new ControlTemplate(typeof(Button)) { VisualTree = border };

  var hover = new Trigger { Property = IsMouseOverProperty, Value = true };
  hover.Setters.Add(new Setter(Border.BackgroundProperty, hoverBg, "Bd"));
  if (hoverBorder != null) hover.Setters.Add(new Setter(Border.BorderBrushProperty, hoverBorder, "Bd"));
  template.Triggers.Add(hover);

  var pressed = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
  pressed.Setters.Add(new Setter(OpacityProperty, pressedOpacity));
  template.Triggers.Add(pressed);

  var disabled = new Trigger { Property = IsEnabledProperty, Value = false };
  disabled.Setters.Add(new Setter(OpacityProperty, 0.44));
  template.Triggers.Add(disabled);

  return template;
 }

 public MainWindow() {
  InitializeComponent();
  ApplyDarkTitleBar(this);
  Directory.CreateDirectory(data);

  var bgColor = System.Drawing.Color.FromArgb(255, 12, 17, 25);
  Browser.DefaultBackgroundColor = bgColor;
  hubBrowser.DefaultBackgroundColor = bgColor;
  ContentHost.Children.Insert(1, hubBrowser);

  LoadSettings();
  BuildTopBar();
  BuildControlCenter();
  BindShortcuts();

  var icon = IOPath.Combine(root, "WorkspaceOS-NEXUS.ico");
  if (File.Exists(icon)) Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri(icon));

  UpdateWorkspacePathDisplay();
  UpdateTopStatus();
  ShowSection(2);

  SizeChanged += (_, _) => UpdateResponsiveLayout();
  Loaded += async (_, _) => {
   UpdateResponsiveLayout();
   if (Directory.Exists(workspacePath) && !string.IsNullOrWhiteSpace(nasPath)) {
    await StartBackendAsync(switchToFiles: true);
   }
  };

  heartbeat.Tick += async (_, _) => {
   if (origin != null) {
    try { await http.GetAsync(origin + "/api/health"); } catch { SetTopStatus("本地服务连接断开 · 可重新连接", warning: true); }
   }
  };

  Closing += async (_, e) => {
   if (allowClose) return;
   e.Cancel = true;
   if (checkingClose) return;
   checkingClose = true;
   try {
    if (hubBusy) {
     ShowDarkAlert("Hub 正在处理", "请等待当前 Hub 操作完成后再退出。");
     return;
    }
    if (centerBusy) {
     ShowDarkAlert("任务仍在运行", "请等待控制中心的任务结束后再退出。");
     return;
    }
    if (await TransferringAsync()) {
     ShowDarkAlert("传输仍在进行", "请等待文件传输或目录扫描完成后再退出。");
     return;
    }
    StopServer();
    Browser.Dispose();
    hubBrowser.Dispose();
    allowClose = true;
    Close();
   } catch (Exception ex) {
    ShowDarkAlert("退出检查异常", ex.Message);
   } finally {
    checkingClose = false;
   }
  };
 }

 void BindShortcuts() {
  PreviewKeyDown += async (_, e) => {
   if (e.Key == Key.Escape && selectedSection == 2 && showingResult) {
    SetResultVisible(false);
    e.Handled = true;
    return;
   }
   if (e.Key == Key.F5 && selectedSection is 0 or 1) {
    e.Handled = true;
    await RefreshActiveSectionAsync();
    return;
   }
   if ((Keyboard.Modifiers & ModifierKeys.Control) == 0) return;
   switch (e.Key) {
    case Key.D1: e.Handled = true; await NavigateToFilesAsync(); break;
    case Key.D2: e.Handled = true; await OpenHubTabAsync(); break;
    case Key.D3: e.Handled = true; ShowSection(2); break;
    case Key.R: e.Handled = true; await RefreshActiveSectionAsync(); break;
    case Key.U: e.Handled = true; await RunHubPushFlowAsync(previewOnly: false); break;
    case Key.OemComma: e.Handled = true; await OpenWorkspaceSettingsDialogAsync(); break;
    case Key.K:
     e.Handled = true;
     if (selectedSection == 2 && !showingResult) SearchBox.Focus();
     else ConnectNas();
     break;
   }
  };
 }

 void LoadSettings() {
  try {
   if (File.Exists(settingsPath)) {
    var o = JsonNode.Parse(File.ReadAllText(settingsPath, Encoding.UTF8)) as JsonObject;
    workspacePath = ((string?)o?["workspace_path"])?.Trim() is { Length: > 0 } wp ? wp : workspacePath;
    nasPath = ((string?)o?["nas_path"])?.Trim() ?? "";
    smbUrl = ((string?)o?["smb_url"])?.Trim() ?? "";
    quickConnectId = ((string?)o?["quickconnect_id"])?.Trim() ?? "";
   }
  } catch { }
 }

 void SaveSettings(string newWorkspace, string newNas, string newSmb, string newQc) {
  var o = new JsonObject();
  try {
   if (File.Exists(settingsPath)) {
    var existing = JsonNode.Parse(File.ReadAllText(settingsPath, Encoding.UTF8)) as JsonObject;
    if (existing != null) o = existing;
   }
  } catch { }
  o["workspace_path"] = newWorkspace;
  o["nas_path"] = newNas;
  o["smb_url"] = newSmb;
  o["quickconnect_id"] = newQc;
  Directory.CreateDirectory(IOPath.GetDirectoryName(settingsPath)!);
  var tmp = settingsPath + ".tmp";
  File.WriteAllText(tmp, o.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8);
  File.Move(tmp, settingsPath, overwrite: true);
  workspacePath = newWorkspace;
  nasPath = newNas;
  smbUrl = newSmb;
  quickConnectId = newQc;
  UpdateWorkspacePathDisplay();
 }

 void BuildTopBar() {
  var tabSpecs = new (int Id, string Title, string IconData, Func<Task> Action)[] {
   (0, "文件与 NAS", Icons.Folder, () => NavigateToFilesAsync()),
   (1, "分布式中心", Icons.HubNodes, () => OpenHubTabAsync()),
   (2, "控制中心", Icons.Sliders, () => { ShowSection(2); return Task.CompletedTask; })
  };

  foreach (var spec in tabSpecs) {
   var icon = MakeIcon(spec.IconData, InkSecondary, 16.5, 1.85);
   var label = new TextBlock {
    Text = spec.Title, FontSize = 14, FontWeight = FontWeights.SemiBold,
    Foreground = InkSecondary, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(9, 0, 0, 0)
   };
   var content = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
   content.Children.Add(icon);
   content.Children.Add(label);

   var btn = new Button {
    Content = content, Width = 148, Height = 44, Margin = new Thickness(0, 0, 8, 0),
    Background = BgPanel, BorderBrush = BorderSubtle, BorderThickness = new Thickness(1),
    HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
    Cursor = Cursors.Hand, FocusVisualStyle = (Style)Application.Current.Resources["MintFocusVisual"],
    ToolTip = $"{spec.Title} (Ctrl+{spec.Id + 1})"
   };
   btn.Template = SurfaceTemplate(new CornerRadius(12), BgCardHover, BorderHover);
   btn.Click += async (_, _) => await spec.Action();
   NavTabsPanel.Children.Add(btn);
   navTabs[spec.Id] = (btn, icon, label);
  }

  // Right icon shortcuts: Open Local, Open NAS, Connect NAS | Push Index, Hub Settings, Workspace Settings
  Button MakeIconShortcut(string iconData, string tip, Action onClick) {
   var btn = new Button {
    Content = MakeIcon(iconData, InkMuted, 16, 1.8),
    Width = 36, Height = 36, Margin = new Thickness(0, 0, 6, 0),
    Background = Brushes.Transparent, BorderBrush = BorderSubtle, BorderThickness = new Thickness(1),
    HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
    Cursor = Cursors.Hand, ToolTip = tip, FocusVisualStyle = (Style)Application.Current.Resources["MintFocusVisual"]
   };
   btn.Template = SurfaceTemplate(new CornerRadius(10), BgCard, BorderHover);
   btn.Click += (_, _) => onClick();
   return btn;
  }

  TopShortcutsPanel.Children.Add(MakeIconShortcut(Icons.Folder, "打开本地工作区", () => OpenFolderInExplorer(workspacePath, "本地工作区不可访问，请先在工作区设置中检查目录。")));
  TopShortcutsPanel.Children.Add(MakeIconShortcut(Icons.Drive, "打开 NAS 目录", () => OpenFolderInExplorer(nasPath, "NAS 目录暂不可访问，请先点击「连接 NAS」或在设置中核对路径。")));
  TopShortcutsPanel.Children.Add(MakeIconShortcut(Icons.Globe, "连接 NAS", ConnectNas));

  refreshViewButton = MakeIconShortcut(Icons.Refresh, "强制刷新当前页面（忽略缓存 · F5 / Ctrl+R）", async () => await RefreshActiveSectionAsync());
  refreshViewButton.Visibility = Visibility.Collapsed;
  TopShortcutsPanel.Children.Add(refreshViewButton);

  TopShortcutsPanel.Children.Add(new Border {
   Width = 1, Height = 22, Background = BorderSubtle, Margin = new Thickness(4, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center
  });

  // Highlighted mint-tinted "推送索引" pill
  var pushRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
  pushRow.Children.Add(MakeIcon(Icons.UploadCircle, AccentMint, 15.5, 1.9));
  pushRow.Children.Add(new TextBlock {
   Text = "推送索引", FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = AccentMint,
   Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center
  });
  pushIndexButton = new Button {
   Content = pushRow, Height = 36, Padding = new Thickness(13, 0, 13, 0), Margin = new Thickness(0, 0, 6, 0),
   Background = AlphaBrush(Color.FromRgb(99, 226, 194), 30), BorderBrush = Brush("#22564E"), BorderThickness = new Thickness(1),
   HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
   Cursor = Cursors.Hand, ToolTip = "预览并推送工作区索引到 LAN NAS Hub (Ctrl+U)",
   FocusVisualStyle = (Style)Application.Current.Resources["MintFocusVisual"]
  };
  pushIndexButton.Template = SurfaceTemplate(new CornerRadius(10), AlphaBrush(Color.FromRgb(99, 226, 194), 48), AccentMint);
  pushIndexButton.Click += async (_, _) => await RunHubPushFlowAsync(previewOnly: false);
  TopShortcutsPanel.Children.Add(pushIndexButton);

  hubSettingsTopButton = MakeIconShortcut(Icons.Link, "Hub 联邦设置", async () => await OpenHubSettingsDialogAsync());
  TopShortcutsPanel.Children.Add(hubSettingsTopButton);

  var settingsBtn = MakeIconShortcut(Icons.Gear, "工作区设置 (Ctrl+,)", async () => await OpenWorkspaceSettingsDialogAsync());
  settingsBtn.Margin = new Thickness(0);
  TopShortcutsPanel.Children.Add(settingsBtn);
 }

 void BuildControlCenter() {
  // Clickable workspace path header link
  WorkspacePathButton.Template = SurfaceTemplate(new CornerRadius(6), AlphaBrush(Colors.White, 12));
  WorkspacePathButton.Padding = new Thickness(4, 2, 6, 2);
  WorkspacePathButton.Click += (_, _) => OpenFolderInExplorer(workspacePath, "本地工作区目录不存在，可在「工作区设置」中修改或执行「初始化工作区」。");

  // Last result pill button
  LastResultButton.Template = SurfaceTemplate(new CornerRadius(11), BgCardHover, BorderHover);
  LastResultButton.Click += (_, _) => SetResultVisible(true);
  UpdateLastResultButton();

  // Search box interactions
  SearchSubmitButton.Template = SurfaceTemplate(new CornerRadius(10), Brush("#86EED4"));
  SearchBox.TextChanged += (_, _) => {
   bool hasText = !string.IsNullOrWhiteSpace(SearchBox.Text);
   SearchPlaceholder.Visibility = string.IsNullOrEmpty(SearchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
   SearchSubmitButton.IsEnabled = hasText && !centerBusy;
  };
  SearchBox.GotFocus += (_, _) => SearchContainer.BorderBrush = AccentMint;
  SearchBox.LostFocus += (_, _) => SearchContainer.BorderBrush = BorderSubtle;
  SearchBox.KeyDown += async (_, e) => {
   if (e.Key == Key.Enter && !string.IsNullOrWhiteSpace(SearchBox.Text) && !centerBusy) {
    e.Handled = true;
    await PerformToolAsync("搜索", SearchBox.Text);
   }
  };
  SearchSubmitButton.Click += async (_, _) => {
   if (!string.IsNullOrWhiteSpace(SearchBox.Text) && !centerBusy) {
    await PerformToolAsync("搜索", SearchBox.Text);
   }
  };

  // Result view buttons
  var backRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
  backRow.Children.Add(MakeIcon(Icons.ChevronLeft, InkSecondary, 14, 2.0));
  backRow.Children.Add(new TextBlock { Text = "返回工具", FontSize = 13, FontWeight = FontWeights.SemiBold, Margin = new Thickness(5, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
  BackToToolsButton.Content = backRow;
  BackToToolsButton.Template = SurfaceTemplate(new CornerRadius(10), BgCardHover, BorderHover);
  BackToToolsButton.Click += (_, _) => SetResultVisible(false);

  CopyResultButton.Template = SurfaceTemplate(new CornerRadius(10), BgCardHover, BorderHover);
  SetCopyButtonLabel("复制结果");
  CopyResultButton.Click += async (_, _) => {
   try {
    Clipboard.SetText(ResultOutputBox.Text ?? "");
    SetCopyButtonLabel("已复制 ✓");
    await Task.Delay(1500);
    SetCopyButtonLabel("复制结果");
   } catch { }
  };

  // 3-Column Tool Groups (matching macOS 2.1.2 layout & order)
  var groups = new[] {
   new ToolGroup("文件整理", AccentMint, Color.FromRgb(99, 226, 194), new[] {
    new ToolItem("预览整理", Icons.ListCard, "查看收件箱分类建议"),
    new ToolItem("整理收件箱", Icons.InboxDown, "确认后按分类移动文件"),
    new ToolItem("更新搜索索引", Icons.SearchDoc, "收录新增和修改的内容"),
    new ToolItem("初始化工作区", Icons.FolderPlus, "补齐缺少的标准目录")
   }),
   new ToolGroup("备份与恢复", AccentBlue, Color.FromRgb(107, 168, 255), new[] {
    new ToolItem("快照预览", Icons.CopyDocs, "查看本次备份范围"),
    new ToolItem("创建快照", Icons.Camera, "保存当前工作区副本"),
    new ToolItem("恢复状态", Icons.ShieldCheck, "检查现有备份能否恢复"),
    new ToolItem("恢复到新目录", Icons.UndoCircle, "从快照还原，保留原文件")
   }),
   new ToolGroup("检查与维护", AccentLilac, Color.FromRgb(179, 157, 255), new[] {
    new ToolItem("健康检查", Icons.Pulse, "检查工作区、备份与 NAS"),
    new ToolItem("安全检查", Icons.LockShield, "查找敏感信息风险"),
    new ToolItem("提醒与告警", Icons.Bell, "查看需要处理的问题"),
    new ToolItem("打开日志", Icons.DocLog, "在资源管理器中查看运行记录")
   })
  };

  for (int col = 0; col < groups.Length; col++) {
   var group = groups[col];
   var colStack = new StackPanel();

   // Group Header
   var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 2, 0, 14), VerticalAlignment = VerticalAlignment.Center };
   head.Children.Add(new Border { Width = 4, Height = 17, CornerRadius = new CornerRadius(2), Background = group.Accent, Margin = new Thickness(0, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center });
   head.Children.Add(new TextBlock { Text = group.Name, FontSize = 15.5, FontWeight = FontWeights.SemiBold, Foreground = InkPrimary, VerticalAlignment = VerticalAlignment.Center });
   colStack.Children.Add(head);

   // 4 Action Cards
   for (int i = 0; i < group.Items.Length; i++) {
    var item = group.Items[i];
    var iconBox = new Border {
     Width = 44, Height = 44, CornerRadius = new CornerRadius(12),
     Background = AlphaBrush(group.GlowColor, 28), BorderBrush = AlphaBrush(group.GlowColor, 46), BorderThickness = new Thickness(1),
     Margin = new Thickness(0, 0, 13, 0), VerticalAlignment = VerticalAlignment.Center,
     Child = MakeIcon(item.IconData, group.Accent, 19, 1.8)
    };

    var textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
    var titleText = new TextBlock { Text = item.Name, FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = InkPrimary };
    var descText = new TextBlock {
     Text = item.Description, FontSize = 12.5, Foreground = InkMuted,
     Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap
    };
    textStack.Children.Add(titleText);
    textStack.Children.Add(descText);

    var chevron = MakeIcon(Icons.ChevronRight, InkMuted, 13, 1.8);
    chevron.VerticalAlignment = VerticalAlignment.Center;
    chevron.Margin = new Thickness(8, 0, 0, 0);

    var grid = new Grid();
    grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
    grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
    grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
    Grid.SetColumn(iconBox, 0);
    Grid.SetColumn(textStack, 1);
    Grid.SetColumn(chevron, 2);
    grid.Children.Add(iconBox);
    grid.Children.Add(textStack);
    grid.Children.Add(chevron);

    var cardBtn = new Button {
     Content = grid,
     MinHeight = 84,
     Padding = new Thickness(14, 12, 14, 12),
     Margin = new Thickness(0, 0, 0, i == group.Items.Length - 1 ? 0 : 10),
     Background = BgCard, BorderBrush = BorderSubtle, BorderThickness = new Thickness(1),
     HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Center,
     Cursor = Cursors.Hand, ToolTip = $"{item.Name} — {item.Description}",
     FocusVisualStyle = (Style)Application.Current.Resources["MintFocusVisual"]
    };
    cardBtn.Template = SurfaceTemplate(new CornerRadius(13), BgCardHover, AlphaBrush(group.GlowColor, 115));
    var itemName = item.Name;
    cardBtn.Click += async (_, _) => await PerformToolAsync(itemName, "");
    colStack.Children.Add(cardBtn);
    toolCardRefs.Add((cardBtn, iconBox, chevron, titleText, descText));
   }

   // Group container with subtle top-left tinted glow
   var grad = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0.52, 0.44) };
   grad.GradientStops.Add(new GradientStop(Color.FromArgb(16, group.GlowColor.R, group.GlowColor.G, group.GlowColor.B), 0));
   grad.GradientStops.Add(new GradientStop(Color.FromRgb(21, 29, 41), 1));
   grad.Freeze();

   var groupPanel = new Border {
    CornerRadius = new CornerRadius(18),
    Padding = new Thickness(16),
    Background = grad,
    BorderBrush = BorderSubtle,
    BorderThickness = new Thickness(1),
    Child = colStack
   };
   Grid.SetColumn(groupPanel, col * 2);
   GroupsGrid.Children.Add(groupPanel);
   groupPanelRefs.Add(groupPanel);
  }

  // Bottom Connections & Settings Strip
  var bottomLinks = new (string Label, string IconData, Func<Task> Action)[] {
   ("工作区设置", Icons.Gear, () => OpenWorkspaceSettingsDialogAsync()),
   ("连接 NAS", Icons.Globe, () => { ConnectNas(); return Task.CompletedTask; }),
   ("QuickConnect", Icons.Globe, () => OpenQuickConnectDialogAsync()),
   ("Hub 设置", Icons.Link, () => OpenHubSettingsDialogAsync())
  };

  for (int i = 0; i < bottomLinks.Length; i++) {
   var entry = bottomLinks[i];
   var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
   row.Children.Add(MakeIcon(entry.IconData, AccentBlue, 15.5, 1.8));
   row.Children.Add(new TextBlock { Text = entry.Label, FontSize = 13.5, FontWeight = FontWeights.Medium, Foreground = InkPrimary, Margin = new Thickness(9, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });

   var btn = new Button {
    Content = row, Height = 44,
    Margin = new Thickness(i == 0 ? 0 : 6, 0, i == bottomLinks.Length - 1 ? 0 : 6, 0),
    Background = BgPanel, BorderBrush = BorderSubtle, BorderThickness = new Thickness(1),
    HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
    Cursor = Cursors.Hand, ToolTip = entry.Label,
    FocusVisualStyle = (Style)Application.Current.Resources["MintFocusVisual"]
   };
   btn.Template = SurfaceTemplate(new CornerRadius(12), BgCardHover, BorderHover);
   var action = entry.Action;
   btn.Click += async (_, _) => await action();
   ConnectionsGrid.Children.Add(btn);
  }
 }

 void SetCopyButtonLabel(string label) {
  var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
  row.Children.Add(MakeIcon(Icons.Copy, InkSecondary, 14, 1.8));
  row.Children.Add(new TextBlock { Text = label, FontSize = 13, FontWeight = FontWeights.SemiBold, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
  CopyResultButton.Content = row;
 }

 void UpdateLastResultButton() {
  if (string.IsNullOrEmpty(lastResultTitle) || showingResult) {
   LastResultButton.Visibility = Visibility.Collapsed;
   return;
  }
  var iconBrush = centerBusy ? AccentMint : (lastResultOk ? InkMuted : Brush("#FDA4AF"));
  var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
  row.Children.Add(MakeIcon(Icons.Clock, iconBrush, 14.5, 1.85));
  row.Children.Add(new TextBlock {
   Text = centerBusy ? "执行中…" : (lastResultOk ? "上次结果" : "上次失败"),
   FontSize = 13, FontWeight = FontWeights.SemiBold,
   Foreground = centerBusy ? AccentMint : (lastResultOk ? InkSecondary : Brush("#FDA4AF")),
   Margin = new Thickness(7, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center
  });
  LastResultButton.Content = row;
  LastResultButton.BorderBrush = centerBusy ? Brush("#245850") : (lastResultOk ? BorderSubtle : Brush("#6D2534"));
  LastResultButton.Visibility = Visibility.Visible;
 }

 void SetResultVisible(bool visible) {
  showingResult = visible;
  ToolsScroll.Visibility = visible ? Visibility.Collapsed : Visibility.Visible;
  ResultPanel.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
  UpdateLastResultButton();
 }

 void UpdateWorkspacePathDisplay() {
  int maxChars = ActualWidth > 0 && ActualWidth < 1070 ? 34 : 58;
  WorkspacePathText.Text = MiddleEllipsis(workspacePath, maxChars);
  WorkspacePathButton.ToolTip = $"在资源管理器中打开工作区：{workspacePath}";
 }

 static string MiddleEllipsis(string text, int maxLen) {
  if (string.IsNullOrEmpty(text) || text.Length <= maxLen || maxLen < 12) return text;
  int keep = (maxLen - 1) / 2;
  return text[..keep] + "…" + text[^keep..];
 }

 void UpdateResponsiveLayout() {
  double w = ActualWidth > 0 ? ActualWidth : Width;
  double h = ActualHeight > 0 ? ActualHeight : Height;
  bool compact = w < 1070 || h < 650;

  TopBar.Padding = new Thickness(compact ? 14 : 24, 0, compact ? 14 : 24, 0);
  double tabW = w < 1060 ? 128 : 148;
  foreach (var kv in navTabs) kv.Value.Btn.Width = tabW;
  TopStatusPanel.Visibility = w >= 980 ? Visibility.Visible : Visibility.Collapsed;

  double pad = compact ? 16 : 26;
  CenterHeader.Margin = new Thickness(pad, compact ? 14 : 22, pad, compact ? 12 : 18);
  ToolsScroll.Padding = new Thickness(pad, 0, pad, compact ? 14 : 24);
  ResultPanel.Margin = new Thickness(pad, 0, pad, compact ? 14 : 24);
  SearchContainer.Width = compact ? 268 : 370;

  Gutter1.Width = new GridLength(compact ? 10 : 18);
  Gutter2.Width = new GridLength(compact ? 10 : 18);

  foreach (var gp in groupPanelRefs) gp.Padding = new Thickness(compact ? 12 : 16);

  double rowH = Math.Clamp((h - (compact ? 290 : 326)) / 4.0, compact ? 62 : 72, 108);
  foreach (var card in toolCardRefs) {
   card.Btn.MinHeight = rowH;
   card.Btn.Padding = new Thickness(compact ? 10 : 14, compact ? 8 : 11, compact ? 10 : 14, compact ? 8 : 11);
   card.IconBox.Width = compact ? 36 : 44;
   card.IconBox.Height = compact ? 36 : 44;
   card.IconBox.Margin = new Thickness(0, 0, compact ? 9 : 13, 0);
   card.Title.FontSize = compact ? 14 : 15;
   card.Desc.FontSize = compact ? 11.5 : 12.5;
   card.Chevron.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
  }

  UpdateWorkspacePathDisplay();
 }

 void ShowSection(int section) {
  selectedSection = section;
  Browser.Visibility = section == 0 ? Visibility.Visible : Visibility.Collapsed;
  hubBrowser.Visibility = section == 1 ? Visibility.Visible : Visibility.Collapsed;
  ControlCenterRoot.Visibility = section == 2 ? Visibility.Visible : Visibility.Collapsed;

  if (refreshViewButton != null) {
   refreshViewButton.Visibility = section is 0 or 1 ? Visibility.Visible : Visibility.Collapsed;
   refreshViewButton.ToolTip = section == 1
    ? "强制刷新分布式中心（清除缓存 · F5 / Ctrl+R）"
    : "刷新目录与看板（F5 / Ctrl+R）";
  }

  foreach (var kv in navTabs) {
   bool active = kv.Key == section;
   kv.Value.Btn.Background = active ? AccentMint : BgPanel;
   kv.Value.Btn.BorderBrush = active ? AccentMint : BorderSubtle;
   kv.Value.IconPath.Stroke = active ? InkDark : InkSecondary;
   kv.Value.Label.Foreground = active ? InkDark : InkSecondary;
   kv.Value.Btn.Template = SurfaceTemplate(
    new CornerRadius(12),
    active ? Brush("#7CEAD0") : BgCardHover,
    active ? Brush("#7CEAD0") : BorderHover
   );
  }
 }

 void SetTopStatus(string? message, bool activeDot = false, bool warning = false) {
  topStatusOverride = message;
  UpdateTopStatus(activeDot, warning);
 }

 void UpdateTopStatus(bool activeDot = false, bool warning = false) {
  string text = topStatusOverride ?? FormatHubLastPushStatus();
  TopStatusText.Text = text;
  TopStatusText.ToolTip = text;
  TopStatusText.Foreground = warning ? AccentWarn : activeDot ? AccentMint : InkMuted;
  TopStatusDot.Visibility = (activeDot || warning) ? Visibility.Visible : Visibility.Collapsed;
  TopStatusDot.Fill = warning ? AccentWarn : AccentMint;
 }

 string FormatHubLastPushStatus() {
  try {
   if (File.Exists(hubLastPushPath)) {
    var o = JsonNode.Parse(File.ReadAllText(hubLastPushPath, Encoding.UTF8)) as JsonObject;
    var pushedAt = (string?)o?["pushed_at"];
    var totalFiles = (int?)o?["total_files"];
    var targetUrl = (string?)o?["target_url"];
    if (!string.IsNullOrEmpty(pushedAt) && totalFiles.HasValue && Uri.TryCreate(targetUrl, UriKind.Absolute, out var uri)) {
     string timeStr = DateTimeOffset.TryParse(pushedAt, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dt)
      ? dt.ToLocalTime().ToString("MM-dd HH:mm")
      : pushedAt;
     string host = uri.IsDefaultPort ? uri.Host : $"{uri.Host}:{uri.Port}";
     return $"上次推送 {timeStr} · {totalFiles.Value:N0} 文件 · {host}";
    }
   }
  } catch { }
  return $"{AppVersion} · 手动传输";
 }

 void SetCenterBusy(bool value) {
  centerBusy = value;
  ToolsContainer.IsEnabled = !value;
  SearchBox.IsEnabled = !value;
  SearchSubmitButton.IsEnabled = !value && !string.IsNullOrWhiteSpace(SearchBox.Text);
  ResultProgress.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
  CopyResultButton.IsEnabled = !value;
  UpdateLastResultButton();
 }

 void SetHubBusy(bool value) {
  hubBusy = value;
  if (pushIndexButton != null) pushIndexButton.IsEnabled = !value;
  if (hubSettingsTopButton != null) hubSettingsTopButton.IsEnabled = !value;
 }

 // --- Navigation & Local Dashboard Backend ---

 async Task NavigateToFilesAsync() {
  if (origin != null && server != null && !server.HasExited) {
   ShowSection(0);
   return;
  }
  if (!Directory.Exists(workspacePath) || string.IsNullOrWhiteSpace(nasPath)) {
   await OpenWorkspaceSettingsDialogAsync();
   return;
  }
  await StartBackendAsync(switchToFiles: true);
 }

 async Task TriggerDashboardRefreshAsync() {
  await NavigateToFilesAsync();
  if (origin == null || Browser.CoreWebView2 == null) return;
  try {
   await Browser.CoreWebView2.ExecuteScriptAsync("if(typeof refreshDirectories==='function')void refreshDirectories({live:true});");
  } catch { }
 }

 async Task<CoreWebView2Environment> EnsureWebEnvAsync() {
  webEnv ??= await CoreWebView2Environment.CreateAsync(null, IOPath.Combine(data, "WebView2"));
  return webEnv;
 }

 async Task<bool> TransferringAsync() {
  if (server == null || server.HasExited || origin == null) return false;
  try {
   var json = await http.GetStringAsync(origin + "/api/sync/jobs");
   var o = JsonNode.Parse(json);
   if ((bool?)o?["refreshing"] == true) return true;
   return o?["jobs"]?.AsArray().Any(j => new[] { "queued", "scanning", "running" }.Contains((string?)j?["status"])) == true;
  } catch {
   return false;
  }
 }

 void StopServer() {
  heartbeat.Stop();
  try {
   if (server != null && !server.HasExited) { server.Kill(true); server.WaitForExit(3000); }
  } catch { } finally {
   server?.Dispose();
   server = null;
   origin = null;
  }
 }

 async Task StartBackendAsync(bool switchToFiles) {
  if (serverStarting) return;
  serverStarting = true;
  try {
   if (await TransferringAsync()) {
    ShowDarkAlert("暂不能重启服务", "仍有文件传输或目录扫描任务在执行，请等待完成后重试。");
    return;
   }
   if (!Directory.Exists(workspacePath)) {
    ShowDarkAlert("本地工作区不存在", $"未找到工作区目录：\n{workspacePath}\n\n请在「工作区设置」中选择有效路径，或点击「初始化工作区」。");
    ShowSection(2);
    return;
   }
   if (string.IsNullOrWhiteSpace(nasPath)) {
    ShowDarkAlert("未配置 NAS 路径", "请先在「工作区设置」中填写 NAS 共享路径或映射盘（例如 W:\\）。");
    ShowSection(2);
    return;
   }

   StopServer();
   SetTopStatus("正在读取本地索引 · 不自动同步", activeDot: true);

   var dash = IOPath.Combine(data, "file-locations.html");
   var res = await RunCliAsync(new[] { "locations", "--computer", workspacePath, "--nas", nasPath, "--output", dash, "--refresh-nas-capacity" });
   if (res.ExitCode != 0) {
    throw new Exception(string.IsNullOrWhiteSpace(res.Stderr) ? res.Stdout : res.Stderr);
   }

   var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
   listener.Start();
   var port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
   listener.Stop();

   server = LaunchPython("dashboard_sync_server.py", new[] {
    "--computer", workspacePath, "--nas", nasPath, "--dashboard", dash, "--port", port.ToString()
   }, capture: false);
   origin = $"http://127.0.0.1:{port}";

   bool ready = false;
   for (int i = 0; i < 60; i++) {
    if (server.HasExited) throw new Exception("本地同步服务异常退出，请查看日志。");
    try { ready = (await http.GetAsync(origin + "/api/health")).IsSuccessStatusCode; } catch { }
    if (ready) break;
    await Task.Delay(120);
   }
   if (!ready) throw new Exception("本地同步服务启动超时。");

   if (Browser.CoreWebView2 == null) {
    var env = await EnsureWebEnvAsync();
    await Browser.EnsureCoreWebView2Async(env);
    var cw = Browser.CoreWebView2!;
    cw.NavigationStarting += (_, e) => {
     var uri = e.Uri ?? "";
     if (uri == "about:blank" || (origin != null && uri.StartsWith(origin + "/", StringComparison.OrdinalIgnoreCase))) return;
     e.Cancel = true;
     if (Uri.TryCreate(uri, UriKind.Absolute, out var ext) && (ext.Scheme == "http" || ext.Scheme == "https")) {
      OpenExternalUrl(uri);
     }
    };
    cw.NewWindowRequested += (_, e) => {
     e.Handled = true;
     if (!string.IsNullOrEmpty(e.Uri) && Uri.TryCreate(e.Uri, UriKind.Absolute, out var ext) && (ext.Scheme == "http" || ext.Scheme == "https")) {
      OpenExternalUrl(e.Uri);
     }
    };
    cw.Settings.IsStatusBarEnabled = false;
   }

   Browser.Source = new Uri(origin + "/dashboard");
   heartbeat.Start();
   SetTopStatus(null);
   if (switchToFiles) ShowSection(0);
  } catch (Exception ex) {
   SetTopStatus("本地服务启动失败", warning: true);
   ShowDarkAlert("本地服务启动失败", "未能连接到文件与 NAS 看板，未执行任何自动同步。", ex.Message);
   ShowSection(2);
  } finally {
   serverStarting = false;
  }
 }

 async Task RefreshLocalDashboardSilentAsync() {
  if (origin == null || server == null || server.HasExited) return;
  try {
   var resp = await http.PostAsync($"{origin}/api/refresh?live=0&async=1", null);
   if (!resp.IsSuccessStatusCode) return;
   for (int i = 0; i < 60; i++) {
    await Task.Delay(500);
    var st = JsonNode.Parse(await http.GetStringAsync($"{origin}/api/refresh/status"));
    if ((bool?)st?["running"] != true) {
     if (Browser.CoreWebView2 != null) {
      await Browser.CoreWebView2.ExecuteScriptAsync("if(typeof reloadDirectoryData==='function')void reloadDirectoryData();");
     }
     return;
    }
   }
  } catch { }
 }

 // --- Distributed Center (Hub WebView2) ---

 async Task OpenHubTabAsync() {
  var cfg = await LoadHubConfigViaCliAsync();
  string url = (cfg?.HubUrl ?? "").Trim();
  if (!TryNormalizeHubUrl(url, out var targetUri)) {
   bool saved = await OpenHubSettingsDialogAsync(cfg);
   if (!saved) return;
   cfg = await LoadHubConfigViaCliAsync();
   url = (cfg?.HubUrl ?? "").Trim();
   if (!TryNormalizeHubUrl(url, out targetUri)) return;
  }

  hubOrigin = targetUri!.GetLeftPart(UriPartial.Authority);
  try {
   if (hubBrowser.CoreWebView2 == null) {
    var env = await EnsureWebEnvAsync();
    await hubBrowser.EnsureCoreWebView2Async(env);
    var cw = hubBrowser.CoreWebView2!;
    try {
     await cw.CallDevToolsProtocolMethodAsync("Network.enable", "{}");
     await cw.CallDevToolsProtocolMethodAsync("Network.setCacheDisabled", "{\"cacheDisabled\":true}");
    } catch { }
    cw.NavigationStarting += (_, e) => {
     var uri = e.Uri ?? "";
     if (uri == "about:blank") return;
     if (hubOrigin != null && (uri.StartsWith(hubOrigin + "/", StringComparison.OrdinalIgnoreCase) || string.Equals(uri, hubOrigin, StringComparison.OrdinalIgnoreCase))) return;
     e.Cancel = true;
     if (Uri.TryCreate(uri, UriKind.Absolute, out var ext) && (ext.Scheme == "http" || ext.Scheme == "https")) {
      OpenExternalUrl(uri);
     }
    };
    cw.NewWindowRequested += (_, e) => {
     e.Handled = true;
     if (!string.IsNullOrEmpty(e.Uri) && Uri.TryCreate(e.Uri, UriKind.Absolute, out var ext) && (ext.Scheme == "http" || ext.Scheme == "https")) {
      OpenExternalUrl(e.Uri);
     }
    };
    cw.NavigationCompleted += async (_, e) => {
     if (!e.IsSuccess || hubOrigin == null) return;
     var cur = cw.Source ?? "";
     if (cur.StartsWith(hubOrigin, StringComparison.OrdinalIgnoreCase) && Uri.TryCreate(cur, UriKind.Absolute, out var cu) && (cu.AbsolutePath == "/" || string.IsNullOrEmpty(cu.AbsolutePath))) {
      var targetView = string.IsNullOrWhiteSpace(hubPendingView) ? "workspace" : hubPendingView;
      var safeView = Regex.IsMatch(targetView, "^[a-zA-Z0-9_-]+$") ? targetView : "workspace";
      try { await cw.ExecuteScriptAsync($"(function(){{var b=document.querySelector('[data-view=\"{safeView}\"]');if(b&&!b.classList.contains('active'))b.click();}})();"); } catch { }
     }
    };
    cw.Settings.IsStatusBarEnabled = false;
   }
   if (hubBrowser.Source == null || !string.Equals(hubBrowser.Source.GetLeftPart(UriPartial.Authority), hubOrigin, StringComparison.OrdinalIgnoreCase)) {
    hubPendingView = "workspace";
    hubBrowser.Source = targetUri;
   }
   ShowSection(1);
  } catch (Exception ex) {
   ShowDarkAlert("分布式中心加载失败", "无法打开 LAN NAS Hub 页面，请检查中心地址和网络连接。", ex.Message);
  }
 }

 async Task RefreshActiveSectionAsync() {
  if (selectedSection == 1) {
   await HardRefreshHubAsync();
  } else if (selectedSection == 0) {
   await TriggerDashboardRefreshAsync();
  }
 }

 async Task HardRefreshHubAsync() {
  if (hubBrowser.CoreWebView2 == null) {
   await OpenHubTabAsync();
   return;
  }
  try {
   SetTopStatus("正在强制刷新分布式中心…", activeDot: true);
   // Preserve whichever Hub sub-view the user is currently on (e.g. sync, workspace, memory)
   try {
    var raw = await hubBrowser.CoreWebView2.ExecuteScriptAsync("(function(){var el=document.querySelector('.nav-item.active, .mobile-nav-item.active');return el&&el.dataset?el.dataset.view:'';})();");
    var parsed = JsonSerializer.Deserialize<string>(raw);
    if (!string.IsNullOrWhiteSpace(parsed)) hubPendingView = parsed;
   } catch { }

   try {
    await hubBrowser.CoreWebView2.CallDevToolsProtocolMethodAsync("Network.enable", "{}");
    await hubBrowser.CoreWebView2.CallDevToolsProtocolMethodAsync("Network.setCacheDisabled", "{\"cacheDisabled\":true}");
    await hubBrowser.CoreWebView2.CallDevToolsProtocolMethodAsync("Page.reload", "{\"ignoreCache\":true}");
   } catch {
    hubBrowser.Reload();
   }
   await Task.Delay(1400);
   SetTopStatus(null);
  } catch (Exception ex) {
   SetTopStatus("刷新分布式中心失败", warning: true);
   ShowDarkAlert("刷新失败", "未能重新加载分布式中心页面。", ex.Message);
  }
 }

 // --- Control Center Tools ---

 bool IsModernWorkspace(string rootPath) =>
  Directory.Exists(IOPath.Combine(rootPath, "02_The-Wisdom-Playbook")) &&
  Directory.Exists(IOPath.Combine(rootPath, "09_System"));

 string ResolveIndexesDir(string rootPath) =>
  IsModernWorkspace(rootPath)
   ? IOPath.Combine(rootPath, "09_System", "RuntimeLogs", "WorkspaceOS", "Indexes")
   : IOPath.Combine(rootPath, "08_Indexes");

 string ResolveLogsDir(string rootPath) {
  var modern = IOPath.Combine(rootPath, "09_System", "SystemLog", "WorkspaceOS");
  if (Directory.Exists(modern)) return modern;
  var legacy = IOPath.Combine(rootPath, "07_Admin", "WorkspaceOS", "logs");
  if (Directory.Exists(legacy)) return legacy;
  return data;
 }

 async Task PerformToolAsync(string name, string query) {
  if (centerBusy) return;

  if (name == "打开日志") {
   OpenFolderInExplorer(ResolveLogsDir(workspacePath), "日志目录尚未生成，可先执行任意维护操作。");
   return;
  }

  if (await TransferringAsync()) {
   ShowDarkAlert("暂不能执行任务", "文件传输或目录扫描正在进行，请等待完成后再运行控制中心工具。");
   return;
  }

  string w = workspacePath;
  if (name != "初始化工作区" && !Directory.Exists(w)) {
   ShowDarkAlert("工作区不存在", $"未找到工作区目录：\n{w}\n\n请先点击「初始化工作区」或在「工作区设置」中重新选择目录。");
   return;
  }

  string parentDir = IOPath.GetDirectoryName(IOPath.GetFullPath(w)) ?? w;
  string snapshotsDir = IOPath.Combine(parentDir, "WorkspaceSnapshots");
  string indexesDir = ResolveIndexesDir(w);
  string searchDb = IOPath.Combine(indexesDir, "Search", "workspace-search.db");

  string[] args;
  string? confirmMessage = null;

  switch (name) {
   case "预览整理":
    args = new[] { "scan-inbox", "--workspace", w };
    break;
   case "整理收件箱":
    args = new[] { "scan-inbox", "--workspace", w, "--apply" };
    confirmMessage = $"将按分类规则移动以下收件箱中的文件：\n{IOPath.Combine(w, "00_Inbox")}\n\n建议先运行「预览整理」核对分类建议。确认继续吗？";
    break;
   case "更新搜索索引":
    args = new[] { "search-maintain", "--workspace", w, "--content" };
    break;
   case "初始化工作区":
    args = new[] { "init", "--path", w };
    confirmMessage = $"将在以下目录补齐标准工作区结构（已有文件不会被覆盖）：\n{w}";
    break;
   case "搜索": {
    var trimmed = query.Trim();
    if (string.IsNullOrEmpty(trimmed)) return;
    string legacyDb = IOPath.Combine(indexesDir, "workspace-search.db");
    string db = File.Exists(searchDb) ? searchDb : legacyDb;
    if (!File.Exists(db)) {
     ShowInlineResult(name, ok: false, "尚未建立搜索索引数据库。\n\n请先点击「更新搜索索引」，索引完成后即可按文件名或正文内容快速检索。");
     return;
    }
    args = new[] { "search", "--database", db, "--limit", "50", "--", trimmed };
    break;
   }
   case "快照预览":
    args = new[] { "snapshot", "--workspace", w, "--destination", snapshotsDir, "--exclude-rebuildable-cache" };
    break;
   case "创建快照":
    args = new[] { "snapshot", "--workspace", w, "--destination", snapshotsDir, "--exclude-rebuildable-cache", "--apply" };
    confirmMessage = $"将在以下快照目录创建当前工作区的完整只读副本：\n{snapshotsDir}\n\n不会修改或删除原工作区文件。确认创建快照吗？";
    break;
   case "恢复状态":
    args = new[] { "recovery-readiness", "--workspace", w, "--snapshots", snapshotsDir };
    break;
   case "恢复到新目录": {
    var srcPicker = new OpenFolderDialog {
     Title = "选择要恢复的快照目录",
     InitialDirectory = Directory.Exists(snapshotsDir) ? snapshotsDir : parentDir
    };
    if (srcPicker.ShowDialog(this) != true) return;
    var dstPicker = new SaveFileDialog {
     Title = "指定尚不存在的新恢复目录名称",
     InitialDirectory = parentDir,
     FileName = "Workspace-Restored",
     CheckFileExists = false,
     OverwritePrompt = false
    };
    if (dstPicker.ShowDialog(this) != true) return;
    if (Directory.Exists(dstPicker.FileName) || File.Exists(dstPicker.FileName)) {
     ShowDarkAlert("目标目录已存在", "为确保原资料安全，恢复目标必须是一个尚不存在的新目录。请重新指定名称。");
     return;
    }
    args = new[] { "restore", srcPicker.FolderName, "--destination", dstPicker.FileName, "--apply" };
    confirmMessage = $"将从快照完整校验并还原到新目录：\n\n快照源：{srcPicker.FolderName}\n目标目录：{dstPicker.FileName}\n\n原工作区内容将保持完全不变。确认恢复吗？";
    break;
   }
   case "健康检查": {
    var healthArgs = new List<string> {
     "doctor", "--workspace", w, "--snapshots", snapshotsDir,
     "--output", IOPath.Combine(indexesDir, "Health", "workspace-health.json")
    };
    if (!string.IsNullOrWhiteSpace(nasPath)) {
     healthArgs.Add("--nas");
     healthArgs.Add(nasPath);
    }
    args = healthArgs.ToArray();
    break;
   }
   case "安全检查":
    args = new[] { "security-audit", "--workspace", w };
    break;
   case "提醒与告警":
    args = new[] { "alerts", "--workspace", w };
    break;
   default:
    return;
  }

  if (confirmMessage != null && !ShowDarkConfirm(name, confirmMessage, confirmLabel: "继续执行")) {
   return;
  }

  // Enter busy state and switch inline to Result view
  lastResultTitle = name;
  lastResultOutput = "正在执行，请稍候…";
  ResultTitleText.Text = name;
  ResultBadge.Background = AlphaBrush(Color.FromRgb(99, 226, 194), 28);
  ResultBadge.BorderBrush = Brush("#22564E");
  ResultBadgeText.Foreground = AccentMint;
  ResultBadgeText.Text = "执行中";
  ResultOutputBox.Text = lastResultOutput;
  SetCenterBusy(true);
  SetResultVisible(true);

  try {
   var res = await RunCliAsync(args);
   bool ok = res.ExitCode == 0;
   string formatted = FormatToolOutput(name, res.Stdout, res.Stderr, ok);
   ShowInlineResult(name, ok, formatted);

   if (ok && name is "初始化工作区" or "整理收件箱" or "恢复到新目录") {
    _ = RefreshLocalDashboardSilentAsync();
   }
  } catch (Exception ex) {
   ShowInlineResult(name, ok: false, $"执行异常：\n{ex.Message}");
  } finally {
   SetCenterBusy(false);
  }
 }

 void ShowInlineResult(string name, bool ok, string text) {
  lastResultTitle = name;
  lastResultOk = ok;
  lastResultOutput = text;
  ResultTitleText.Text = name;
  ResultBadgeText.Text = ok ? "已完成" : "失败";
  ResultBadge.Background = ok ? AlphaBrush(Color.FromRgb(99, 226, 194), 28) : AlphaBrush(Color.FromRgb(244, 63, 94), 32);
  ResultBadge.BorderBrush = ok ? Brush("#22564E") : Brush("#6D2534");
  ResultBadgeText.Foreground = ok ? AccentMint : Brush("#FDA4AF");
  ResultOutputBox.Text = text;
  ResultOutputBox.ScrollToHome();
  SetResultVisible(true);
 }

 static string FormatToolOutput(string name, string stdout, string stderr, bool ok) {
  string raw = string.IsNullOrWhiteSpace(stdout) ? stderr : (string.IsNullOrWhiteSpace(stderr) ? stdout : $"{stdout.TrimEnd()}\n\n--- 诊断信息 ---\n{stderr}");
  if (!ok) return string.IsNullOrWhiteSpace(raw) ? "命令执行失败（无输出）。" : raw;

  try {
   var node = JsonNode.Parse(stdout);
   if (node == null) return raw;

   if (name == "搜索") {
    var rows = node["results"] as JsonArray;
    if (rows == null || rows.Count == 0) return "没有找到匹配的文件或内容。";
    var sb = new StringBuilder($"找到 {rows.Count} 条匹配结果：\n\n");
    int idx = 1;
    foreach (var row in rows) {
     sb.AppendLine($"{idx++}. {row?["path"]}");
     var snippet = (string?)row?["snippet"];
     if (!string.IsNullOrWhiteSpace(snippet)) sb.AppendLine($"   {snippet.Trim()}");
     sb.AppendLine();
    }
    return sb.ToString().TrimEnd();
   }

   if (name is "健康检查" or "安全检查" or "提醒与告警") {
    var items = (node["findings"] ?? node["alerts"]) as JsonArray ?? new JsonArray();
    string desc = name switch {
     "健康检查" => "检查工作区结构、磁盘空间、搜索索引、快照备份与 NAS 状态。",
     "安全检查" => "检查疑似明文凭据、高风险文件与越界链接（只读检测，不会自动删除文件）。",
     _ => "汇总最近健康检查、安全审计、备份与索引状态。"
    };
    var sb = new StringBuilder(desc + "\n\n");
    foreach (var sev in new[] { "CRITICAL", "ERROR", "WARNING", "INFO" }) {
     int count = items.Count(x => string.Equals((string?)x?["severity"], sev, StringComparison.OrdinalIgnoreCase));
     string label = sev switch { "CRITICAL" => "严重", "ERROR" => "错误", "WARNING" => "提醒", _ => "信息" };
     sb.Append($"{label}：{count}    ");
    }
    sb.AppendLine("\n");
    if (items.Count == 0) {
     sb.AppendLine("当前检查范围内未发现需要处理的问题。");
    } else {
     foreach (var item in items) {
      sb.AppendLine($"[{item?["severity"]}] {item?["message"]}");
      var path = (string?)item?["path"];
      if (!string.IsNullOrWhiteSpace(path)) sb.AppendLine($"  路径：{path}");
      sb.AppendLine();
     }
    }
    var outputs = (node["outputs"] ?? node["reports"]) as JsonArray;
    if (outputs != null && outputs.Count > 0) {
     sb.AppendLine("报告文件：");
     foreach (var o in outputs) sb.AppendLine($"  • {o}");
    }
    return sb.ToString().TrimEnd();
   }
  } catch { }

  return raw;
 }

 // --- Hub Federation (2.1.2 Parity: Root URL validation, No-Token / Stdin Token, Dry-Run Preview, Members, Scheduled Task) ---

 sealed class HubConfigData {
  public string HubUrl { get; set; } = "";
  public string DeviceName { get; set; } = "";
  public string WorkspacePath { get; set; } = "";
  public bool TokenConfigured { get; set; }
 }

 static bool TryNormalizeHubUrl(string input, out Uri? uri) {
  uri = null;
  var trimmed = (input ?? "").Trim();
  if (string.IsNullOrEmpty(trimmed)) return false;
  if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var parsed)) return false;
  if (parsed.Scheme is not ("http" or "https")) return false;
  if (string.IsNullOrWhiteSpace(parsed.Host)) return false;
  if (!string.IsNullOrEmpty(parsed.UserInfo) || !string.IsNullOrEmpty(parsed.Query) || !string.IsNullOrEmpty(parsed.Fragment)) return false;
  if (parsed.AbsolutePath is not ("" or "/")) return false;
  uri = new Uri(parsed.GetLeftPart(UriPartial.Authority));
  return true;
 }

 async Task<HubConfigData?> LoadHubConfigViaCliAsync() {
  try {
   var res = await RunCliAsync(new[] { "hub-config" });
   if (res.ExitCode == 0) {
    var o = JsonNode.Parse(res.Stdout) as JsonObject;
    if (o != null) {
     return new HubConfigData {
      HubUrl = ((string?)o["hub_url"] ?? "").Trim(),
      DeviceName = ((string?)o["device_name"] ?? "").Trim(),
      WorkspacePath = ((string?)o["workspace_path"] ?? "").Trim(),
      TokenConfigured = (bool?)o["token_configured"] == true
     };
    }
   }
  } catch { }
  // Fallback read if CLI unavailable
  try {
   if (File.Exists(hubConfigPath)) {
    var o = JsonNode.Parse(File.ReadAllText(hubConfigPath, Encoding.UTF8)) as JsonObject;
    return new HubConfigData {
     HubUrl = ((string?)o?["hub_url"] ?? "").Trim(),
     DeviceName = ((string?)o?["device_name"] ?? "").Trim(),
     WorkspacePath = ((string?)o?["workspace_path"] ?? "").Trim(),
     TokenConfigured = !string.IsNullOrWhiteSpace((string?)o?["token"])
    };
   }
  } catch { }
  return new HubConfigData();
 }

 async Task RunHubPushFlowAsync(bool previewOnly) {
  if (hubBusy) {
   ShowDarkAlert("Hub 正在处理", "请等待当前 Hub 操作完成。");
   return;
  }
  var cfg = await LoadHubConfigViaCliAsync();
  if (cfg == null || !TryNormalizeHubUrl(cfg.HubUrl, out var hubUri)) {
   bool saved = await OpenHubSettingsDialogAsync(cfg);
   if (!saved) return;
   cfg = await LoadHubConfigViaCliAsync();
   if (cfg == null || !TryNormalizeHubUrl(cfg.HubUrl, out hubUri)) return;
  }

  string ws = !string.IsNullOrWhiteSpace(cfg.WorkspacePath) ? cfg.WorkspacePath : workspacePath;
  if (!Directory.Exists(ws)) {
   ShowDarkAlert("本地工作区不存在", $"无法扫描工作区目录：\n{ws}");
   return;
  }

  var baseArgs = new List<string> { "hub-push", $"--workspace={ws}", $"--hub-url={hubUri!.GetLeftPart(UriPartial.Authority)}" };
  if (!string.IsNullOrWhiteSpace(cfg.DeviceName)) baseArgs.Add($"--device-name={cfg.DeviceName}");

  SetHubBusy(true);
  SetTopStatus("正在扫描 Hub 索引…", activeDot: true);
  JsonNode? previewNode = null;
  string previewErr = "";
  try {
   var previewArgs = new List<string>(baseArgs) { "--dry-run" };
   var previewRes = await RunCliAsync(previewArgs);
   if (previewRes.ExitCode != 0) {
    previewErr = !string.IsNullOrWhiteSpace(previewRes.Stderr) ? previewRes.Stderr : previewRes.Stdout;
   } else {
    previewNode = JsonNode.Parse(previewRes.Stdout);
    if ((string?)previewNode?["status"] != "dry_run") {
     previewErr = (string?)previewNode?["error"] ?? previewRes.Stdout;
     previewNode = null;
    }
   }
  } catch (Exception ex) {
   previewErr = ex.Message;
  } finally {
   SetHubBusy(false);
   SetTopStatus(null);
  }

  if (previewNode == null) {
   ShowDarkAlert("无法预览索引", "请检查本地工作区目录及 Hub 设置。", previewErr);
   return;
  }

  int dirs = (int?)previewNode["total_dirs"] ?? 0;
  int files = (int?)previewNode["total_files"] ?? 0;
  long rawBytes = (long?)previewNode["raw_bytes"] ?? 0;
  long gzBytes = (long?)previewNode["compressed_bytes"] ?? 0;
  string targetAddr = hubUri.GetLeftPart(UriPartial.Authority);

  if (previewOnly) {
   ShowDarkAlert("推送预览（未上传）",
    $"中心地址：{targetAddr}\n工作区：{ws}\n扫描统计：{dirs:N0} 个目录 · {files:N0} 个文件\n索引体积：原始 {FormatBytes(rawBytes)} / Gzip 压缩后 {FormatBytes(gzBytes)}\n\n仅在本机完成统计预览，未发送任何数据。");
   return;
  }

  bool confirmed = ShowDarkConfirm(
   "推送工作区索引",
   $"中心地址：{targetAddr}\n工作区：{ws}\n统计范围：{dirs:N0} 个目录 · {files:N0} 个文件（Gzip {FormatBytes(gzBytes)}）\n\n仅上传目录、文件名和文件元数据，不上传文件内容，不修改本地文件。",
   confirmLabel: "立即推送"
  );
  if (!confirmed) return;

  SetHubBusy(true);
  SetTopStatus("正在推送 Hub 索引…", activeDot: true);
  try {
   var pushRes = await RunCliAsync(baseArgs);
   JsonNode? node = null;
   try { node = JsonNode.Parse(pushRes.Stdout); } catch { }
   if (pushRes.ExitCode == 0 && (string?)node?["status"] == "pushed") {
    int count = (int?)node["total_files"] ?? files;
    try {
     Directory.CreateDirectory(IOPath.GetDirectoryName(hubLastPushPath)!);
     File.WriteAllText(hubLastPushPath, node.ToJsonString(), Encoding.UTF8);
    } catch { }
    SetTopStatus(null);
    ShowDarkAlert("推送完成", $"已向 {targetAddr} 成功推送 {count:N0} 个文件的索引。");
   } else {
    string errMsg = (string?)node?["error"] ?? "请先在 Hub 设置中测试连接。";
    string diag = !string.IsNullOrWhiteSpace(pushRes.Stderr) ? pushRes.Stderr : pushRes.Stdout;
    SetTopStatus(null);
    ShowDarkAlert("推送失败", errMsg, diag);
   }
  } catch (Exception ex) {
   SetTopStatus(null);
   ShowDarkAlert("推送失败", "执行推送命令时发生异常。", ex.Message);
  } finally {
   SetHubBusy(false);
  }
 }

 async Task ShowHubMembersAsync() {
  if (hubBusy) return;
  SetHubBusy(true);
  try {
   var res = await RunCliAsync(new[] { "hub-members" });
   JsonNode? node = null;
   try { node = JsonNode.Parse(res.Stdout); } catch { }
   var members = node?["members"] as JsonArray;
   if (res.ExitCode != 0 || members == null || (string?)node?["status"] == "error") {
    ShowDarkAlert("无法读取全网设备", (string?)node?["error"] ?? (string?)node?["detail"] ?? "请先测试 Hub 连接。",
     string.IsNullOrWhiteSpace(res.Stderr) ? res.Stdout : res.Stderr);
    return;
   }
   var sb = new StringBuilder();
   if (members.Count == 0) {
    sb.AppendLine("中心尚未登记任何设备。");
   } else {
    foreach (var m in members) {
     string dev = (string?)m?["device_name"] ?? (string?)m?["member_id"] ?? "未命名设备";
     string plat = (string?)m?["platform"] ?? "unknown";
     int? fc = (int?)m?["total_files"];
     string fstr = fc.HasValue ? $"{fc.Value:N0} 个文件" : "尚无统计";
     string last = (string?)m?["last_pushed_at"] ?? (string?)m?["updated_at"] ?? "";
     sb.AppendLine($"• {dev}   ·   {plat}   ·   {fstr}");
     if (!string.IsNullOrEmpty(last)) sb.AppendLine($"  最近同步：{last}");
     sb.AppendLine();
    }
   }
   ShowDarkAlert($"全网设备（{members.Count}）", sb.ToString().TrimEnd());
  } finally {
   SetHubBusy(false);
  }
 }

 async Task<bool> IsHubScheduledTaskInstalledAsync() {
  try {
   var psi = new ProcessStartInfo("schtasks.exe", "/Query /TN WorkspaceOS-HubIndexSync") {
    UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
   };
   using var p = Process.Start(psi);
   if (p == null) return false;
   await p.WaitForExitAsync();
   return p.ExitCode == 0;
  } catch { return false; }
 }

 async Task ToggleHubScheduledTaskAsync(Window owner) {
  bool installed = await IsHubScheduledTaskInstalledAsync();
  if (installed) {
   if (!ShowDarkConfirm("关闭定时推送？", "将移除 Windows 计划任务 WorkspaceOS-HubIndexSync。\n关闭后仍可随时手动点击顶部「推送索引」。", "关闭定时推送", owner)) return;
   var psi = new ProcessStartInfo("schtasks.exe", "/Delete /TN WorkspaceOS-HubIndexSync /F") {
    UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
   };
   using var p = Process.Start(psi);
   if (p != null) {
    var err = await p.StandardError.ReadToEndAsync();
    await p.WaitForExitAsync();
    if (p.ExitCode == 0) ShowDarkAlert("定时推送已关闭", "已移除计划任务，可随时在 Hub 设置中重新启用。", owner: owner);
    else ShowDarkAlert("无法关闭定时推送", "移除计划任务失败。", err, owner: owner);
   }
   return;
  }

  var cfg = await LoadHubConfigViaCliAsync();
  if (cfg == null || !TryNormalizeHubUrl(cfg.HubUrl, out _)) {
   ShowDarkAlert("请先保存 Hub 设置", "启用定时推送前，请先保存有效的中心地址和工作区目录。", owner: owner);
   return;
  }
  string ws = !string.IsNullOrWhiteSpace(cfg.WorkspacePath) ? cfg.WorkspacePath : workspacePath;
  if (!Directory.Exists(ws)) {
   ShowDarkAlert("工作区目录无效", $"目录不存在：{ws}", owner: owner);
   return;
  }
  if (!ShowDarkConfirm("启用定时推送？",
   $"将注册 Windows 计划任务 WorkspaceOS-HubIndexSync：\n\n工作区：{ws}\n运行频率：用户登录时及每日 08:30\n模式：仅只读推送索引，不修改本地文件。\n\n启用后将自动执行一次索引推送。",
   "启用并推送", owner)) return;

  var script = IOPath.Combine(root, "scripts", "windows", "Register-WorkspaceOSMaintenance.ps1");
  var ps = new ProcessStartInfo("powershell.exe") {
   UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = root,
   RedirectStandardOutput = true, RedirectStandardError = true,
   StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
  };
  ps.ArgumentList.Add("-NoProfile");
  ps.ArgumentList.Add("-ExecutionPolicy"); ps.ArgumentList.Add("Bypass");
  ps.ArgumentList.Add("-File"); ps.ArgumentList.Add(script);
  ps.ArgumentList.Add("-WorkspacePath"); ps.ArgumentList.Add(ws);
  ps.ArgumentList.Add("-EnableHubSync"); ps.ArgumentList.Add("-HubSyncOnly"); ps.ArgumentList.Add("-Replace");
  using var proc = Process.Start(ps);
  if (proc == null) { ShowDarkAlert("注册失败", "无法启动计划任务注册脚本。", owner: owner); return; }
  var outTask = proc.StandardOutput.ReadToEndAsync();
  var errTask = proc.StandardError.ReadToEndAsync();
  await proc.WaitForExitAsync();
  var outStr = await outTask;
  var errStr = await errTask;
  if (proc.ExitCode != 0) {
   ShowDarkAlert("定时推送设置失败", $"退出码：{proc.ExitCode}", $"{errStr}\n{outStr}", owner: owner);
   return;
  }
  ShowDarkAlert("已启用定时推送", "计划任务已创建（登录时及每日 08:30 自动同步索引）。", owner: owner);
  _ = RunHubPushFlowAsync(previewOnly: false);
 }

 // --- Sleek Dark Native Dialogs ---

 Window CreateDarkDialog(string title, double width, double height, Window? owner = null) {
  var dlg = new Window {
   Title = title,
   Owner = owner ?? this,
   Width = width,
   MinHeight = height,
   SizeToContent = SizeToContent.Height,
   WindowStartupLocation = WindowStartupLocation.CenterOwner,
   ResizeMode = ResizeMode.NoResize,
   Background = BgBase,
   Foreground = InkPrimary,
   FontFamily = FontFamily,
   UseLayoutRounding = true,
   SnapsToDevicePixels = true
  };
  ApplyDarkTitleBar(dlg);
  return dlg;
 }

 static TextBox MakeDarkInput(string text, string placeholder = "") {
  var box = new TextBox {
   Text = text, Height = 38, Padding = new Thickness(11, 8, 11, 8),
   Background = BgInput, Foreground = InkPrimary, CaretBrush = AccentMint,
   BorderBrush = BorderSubtle, BorderThickness = new Thickness(1),
   FontSize = 13, VerticalContentAlignment = VerticalAlignment.Center,
   ToolTip = string.IsNullOrEmpty(placeholder) ? null : placeholder
  };
  box.GotFocus += (_, _) => box.BorderBrush = AccentMint;
  box.LostFocus += (_, _) => box.BorderBrush = BorderSubtle;
  return box;
 }

 static Button MakeDialogButton(string text, bool primary = false, bool danger = false) {
  var bg = primary ? AccentMint : danger ? AlphaBrush(Color.FromRgb(244, 63, 94), 38) : BgCard;
  var hover = primary ? Brush("#82EED2") : danger ? AlphaBrush(Color.FromRgb(244, 63, 94), 60) : BgCardHover;
  var fg = primary ? InkDark : danger ? Brush("#FDA4AF") : InkPrimary;
  var border = primary ? AccentMint : danger ? Brush("#782838") : BorderSubtle;
  var btn = new Button {
   Content = text, Height = 36, MinWidth = 84, Padding = new Thickness(14, 0, 14, 0),
   Background = bg, Foreground = fg, BorderBrush = border, BorderThickness = new Thickness(1),
   FontSize = 13, FontWeight = FontWeights.SemiBold, Cursor = Cursors.Hand,
   HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center
  };
  btn.Template = SurfaceTemplate(new CornerRadius(10), hover, primary ? hover : BorderHover);
  return btn;
 }

 void ShowDarkAlert(string title, string message, string? diagnostics = null, Window? owner = null) {
  var dlg = CreateDarkDialog(title, string.IsNullOrWhiteSpace(diagnostics) ? 460 : 540, 180, owner);
  var card = new Border {
   Margin = new Thickness(16), Padding = new Thickness(20), CornerRadius = new CornerRadius(14),
   Background = BgPanel, BorderBrush = BorderSubtle, BorderThickness = new Thickness(1)
  };
  var stack = new StackPanel();
  stack.Children.Add(new TextBlock { Text = title, FontSize = 16.5, FontWeight = FontWeights.Bold, Foreground = InkPrimary, Margin = new Thickness(0, 0, 0, 10) });
  stack.Children.Add(new TextBlock { Text = message, FontSize = 13, Foreground = InkSecondary, TextWrapping = TextWrapping.Wrap, LineHeight = 20 });

  if (!string.IsNullOrWhiteSpace(diagnostics)) {
   var diagBox = new TextBox {
    Text = diagnostics, IsReadOnly = true, Height = 128, TextWrapping = TextWrapping.Wrap,
    VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 12, 0, 0),
    Padding = new Thickness(10), Background = BgInput, Foreground = InkMuted,
    BorderBrush = BorderSubtle, BorderThickness = new Thickness(1),
    FontFamily = new FontFamily("Cascadia Mono, Consolas"), FontSize = 11.5
   };
   stack.Children.Add(diagBox);
  }

  var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
  if (!string.IsNullOrWhiteSpace(diagnostics)) {
   var copyBtn = MakeDialogButton("复制诊断");
   copyBtn.Margin = new Thickness(0, 0, 8, 0);
   copyBtn.Click += (_, _) => { try { Clipboard.SetText(diagnostics); copyBtn.Content = "已复制 ✓"; } catch { } };
   row.Children.Add(copyBtn);
  }
  var okBtn = MakeDialogButton("知道了", primary: true);
  okBtn.IsDefault = true;
  okBtn.IsCancel = true;
  okBtn.Click += (_, _) => dlg.Close();
  row.Children.Add(okBtn);
  stack.Children.Add(row);

  card.Child = stack;
  dlg.Content = card;
  dlg.ShowDialog();
 }

 bool ShowDarkConfirm(string title, string message, string confirmLabel = "确认", Window? owner = null) {
  var dlg = CreateDarkDialog(title, 480, 190, owner);
  var card = new Border {
   Margin = new Thickness(16), Padding = new Thickness(20), CornerRadius = new CornerRadius(14),
   Background = BgPanel, BorderBrush = BorderSubtle, BorderThickness = new Thickness(1)
  };
  var stack = new StackPanel();
  stack.Children.Add(new TextBlock { Text = title, FontSize = 16.5, FontWeight = FontWeights.Bold, Foreground = InkPrimary, Margin = new Thickness(0, 0, 0, 10) });
  stack.Children.Add(new TextBlock { Text = message, FontSize = 13, Foreground = InkSecondary, TextWrapping = TextWrapping.Wrap, LineHeight = 20 });

  bool accepted = false;
  var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 20, 0, 0) };
  var cancelBtn = MakeDialogButton("取消");
  cancelBtn.IsCancel = true;
  cancelBtn.Margin = new Thickness(0, 0, 8, 0);
  cancelBtn.Click += (_, _) => { accepted = false; dlg.Close(); };
  var okBtn = MakeDialogButton(confirmLabel, primary: true);
  okBtn.IsDefault = true;
  okBtn.Click += (_, _) => { accepted = true; dlg.Close(); };
  row.Children.Add(cancelBtn);
  row.Children.Add(okBtn);
  stack.Children.Add(row);

  card.Child = stack;
  dlg.Content = card;
  dlg.ShowDialog();
  return accepted;
 }

 async Task OpenWorkspaceSettingsDialogAsync() {
  if (centerBusy || await TransferringAsync()) {
   ShowDarkAlert("暂不能更改设置", "请等待当前任务或文件传输完成后再修改工作区设置。");
   return;
  }

  var dlg = CreateDarkDialog("工作区设置", 560, 420);
  var card = new Border {
   Margin = new Thickness(16), Padding = new Thickness(22), CornerRadius = new CornerRadius(16),
   Background = BgPanel, BorderBrush = BorderSubtle, BorderThickness = new Thickness(1)
  };
  var stack = new StackPanel();
  stack.Children.Add(new TextBlock { Text = "工作区与 NAS 连接", FontSize = 17, FontWeight = FontWeights.Bold, Foreground = InkPrimary });
  stack.Children.Add(new TextBlock {
   Text = "仅保存目录路径与连接 ID，绝不保存账号或密码。SMB 支持局域网、Tailscale 或映射盘；QuickConnect 仅用于网页访问。",
   FontSize = 12, Foreground = InkMuted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 16)
  });

  void AddLabel(string t) => stack.Children.Add(new TextBlock { Text = t, FontSize = 12, FontWeight = FontWeights.Medium, Foreground = InkMuted, Margin = new Thickness(0, 6, 0, 5) });

  AddLabel("本地工作区目录");
  var wsRow = new Grid { Margin = new Thickness(0, 0, 0, 8) };
  wsRow.ColumnDefinitions.Add(new ColumnDefinition());
  wsRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
  var wsBox = MakeDarkInput(workspacePath);
  var wsPick = MakeDialogButton("浏览");
  wsPick.Height = 38; wsPick.Margin = new Thickness(8, 0, 0, 0);
  wsPick.Click += (_, _) => { var d = new OpenFolderDialog { InitialDirectory = Directory.Exists(wsBox.Text) ? wsBox.Text : null }; if (d.ShowDialog(dlg) == true) wsBox.Text = d.FolderName; };
  Grid.SetColumn(wsPick, 1);
  wsRow.Children.Add(wsBox); wsRow.Children.Add(wsPick);
  stack.Children.Add(wsRow);

  AddLabel("NAS 映射盘或共享路径（如 W:\\ 或 \\\\192.168.100.110\\Workspace）");
  var nasRow = new Grid { Margin = new Thickness(0, 0, 0, 8) };
  nasRow.ColumnDefinitions.Add(new ColumnDefinition());
  nasRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
  nasRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
  var nasBox = MakeDarkInput(nasPath);
  var nasPick = MakeDialogButton("浏览");
  nasPick.Height = 38; nasPick.Margin = new Thickness(8, 0, 0, 0);
  nasPick.Click += (_, _) => { var d = new OpenFolderDialog(); if (d.ShowDialog(dlg) == true) nasBox.Text = d.FolderName; };
  var nasTest = MakeDialogButton("测试连接");
  nasTest.Height = 38; nasTest.Margin = new Thickness(8, 0, 0, 0);
  nasTest.Click += async (_, _) => await TestNasPathAsync(nasBox.Text.Trim(), nasTest, dlg);
  Grid.SetColumn(nasPick, 1); Grid.SetColumn(nasTest, 2);
  nasRow.Children.Add(nasBox); nasRow.Children.Add(nasPick); nasRow.Children.Add(nasTest);
  stack.Children.Add(nasRow);

  AddLabel("SMB 服务器地址（可选，供「连接 NAS」一键打开）");
  var smbBox = MakeDarkInput(smbUrl, @"例如 \\192.168.100.110\Workspace");
  smbBox.Margin = new Thickness(0, 0, 0, 8);
  stack.Children.Add(smbBox);

  AddLabel("QuickConnect ID（可选，仅填写 ID）");
  var qcBox = MakeDarkInput(quickConnectId, "例如 my-nas-id");
  qcBox.Margin = new Thickness(0, 0, 0, 18);
  stack.Children.Add(qcBox);

  bool saved = false;
  var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
  var cancelBtn = MakeDialogButton("取消");
  cancelBtn.IsCancel = true; cancelBtn.Margin = new Thickness(0, 0, 8, 0);
  cancelBtn.Click += (_, _) => dlg.Close();
  var saveBtn = MakeDialogButton("保存并重启服务", primary: true);
  saveBtn.IsDefault = true;
  saveBtn.Click += (_, _) => {
   string newWs = wsBox.Text.Trim();
   string newNas = nasBox.Text.Trim();
   string newSmb = smbBox.Text.Trim();
   string newQc = qcBox.Text.Trim();
   if (string.IsNullOrEmpty(newWs) || !IOPath.IsPathRooted(newWs)) {
    ShowDarkAlert("工作区路径无效", "请填写完整的本地工作区绝对路径。", owner: dlg);
    return;
   }
   if (!string.IsNullOrEmpty(newNas)) {
    string normL = IOPath.GetFullPath(newWs).TrimEnd('\\', '/') + "\\";
    string normN = IOPath.GetFullPath(newNas).TrimEnd('\\', '/') + "\\";
    if (normL.StartsWith(normN, StringComparison.OrdinalIgnoreCase) || normN.StartsWith(normL, StringComparison.OrdinalIgnoreCase)) {
     ShowDarkAlert("路径重叠", "本地工作区与 NAS 路径不能相同或互相包含。", owner: dlg);
     return;
    }
   }
   if (!string.IsNullOrEmpty(newQc) && !Regex.IsMatch(newQc, "^[A-Za-z0-9-]+$")) {
    ShowDarkAlert("QuickConnect ID 无效", "仅填写 QuickConnect ID（字母、数字和连字符），不要输入网址或密码。", owner: dlg);
    return;
   }
   try {
    SaveSettings(IOPath.GetFullPath(newWs), newNas, newSmb, newQc);
    saved = true;
    dlg.Close();
   } catch (Exception ex) {
    ShowDarkAlert("保存失败", ex.Message, owner: dlg);
   }
  };
  footer.Children.Add(cancelBtn);
  footer.Children.Add(saveBtn);
  stack.Children.Add(footer);

  card.Child = stack;
  dlg.Content = card;
  dlg.ShowDialog();

  if (saved && Directory.Exists(workspacePath) && !string.IsNullOrWhiteSpace(nasPath)) {
   await StartBackendAsync(switchToFiles: selectedSection == 0);
  }
 }

 async Task TestNasPathAsync(string path, Button btn, Window owner) {
  if (string.IsNullOrWhiteSpace(path)) {
   ShowDarkAlert("请填写 NAS 路径", "请输入 NAS 映射盘符或 SMB 共享路径后再测试。", owner: owner);
   return;
  }
  btn.IsEnabled = false;
  btn.Content = "测试中…";
  try {
   var psi = new ProcessStartInfo(IOPath.Combine(root, "runtime", "python", "python.exe")) {
    UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
   };
   psi.ArgumentList.Add("-c");
   psi.ArgumentList.Add("import os,sys; sys.exit(0 if os.path.isdir(sys.argv[1]) else 1)");
   psi.ArgumentList.Add(path);
   using var probe = Process.Start(psi) ?? throw new Exception("无法启动连接探测");
   using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(8));
   try {
    await probe.WaitForExitAsync(cts.Token);
   } catch (OperationCanceledException) {
    try { probe.Kill(true); } catch { }
    throw new Exception("连接超时（8 秒），请检查局域网、VPN 或 NAS 登录状态。");
   }
   if (probe.ExitCode == 0) ShowDarkAlert("NAS 连接成功", $"共享目录可以正常访问（只读检查，未写入文件）：\n{path}", owner: owner);
   else ShowDarkAlert("NAS 暂不可访问", $"目录当前不可读取：\n{path}\n\n请先点击「连接 NAS」在资源管理器中完成 SMB 登录。", owner: owner);
  } catch (Exception ex) {
   ShowDarkAlert("连接测试失败", ex.Message, owner: owner);
  } finally {
   btn.Content = "测试连接";
   btn.IsEnabled = true;
  }
 }

 async Task OpenQuickConnectDialogAsync() {
  var dlg = CreateDarkDialog("QuickConnect 网页访问", 470, 220);
  var card = new Border {
   Margin = new Thickness(16), Padding = new Thickness(20), CornerRadius = new CornerRadius(16),
   Background = BgPanel, BorderBrush = BorderSubtle, BorderThickness = new Thickness(1)
  };
  var stack = new StackPanel();
  stack.Children.Add(new TextBlock { Text = "QuickConnect 网页访问", FontSize = 16.5, FontWeight = FontWeights.Bold, Foreground = InkPrimary });
  stack.Children.Add(new TextBlock {
   Text = "QuickConnect 在浏览器中打开群晖网页，不等同于 SMB 挂载；账号密码仅在群晖页面输入。",
   FontSize = 12, Foreground = InkMuted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 14)
  });

  var idBox = MakeDarkInput(quickConnectId, "输入 QuickConnect ID");
  stack.Children.Add(idBox);

  var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
  var cancelBtn = MakeDialogButton("取消");
  cancelBtn.IsCancel = true; cancelBtn.Margin = new Thickness(0, 0, 8, 0);
  cancelBtn.Click += (_, _) => dlg.Close();
  var openBtn = MakeDialogButton("打开网页", primary: true);
  openBtn.IsDefault = true;
  openBtn.Click += (_, _) => {
   string id = idBox.Text.Trim();
   if (string.IsNullOrEmpty(id) || !Regex.IsMatch(id, "^[A-Za-z0-9-]+$")) {
    ShowDarkAlert("ID 格式无效", "仅输入 QuickConnect ID（字母、数字和连字符），不要输入网址或密码。", owner: dlg);
    return;
   }
   try {
    SaveSettings(workspacePath, nasPath, smbUrl, id);
    OpenExternalUrl($"https://quickconnect.to/{id}");
    dlg.Close();
   } catch (Exception ex) {
    ShowDarkAlert("保存失败", ex.Message, owner: dlg);
   }
  };
  row.Children.Add(cancelBtn); row.Children.Add(openBtn);
  stack.Children.Add(row);

  card.Child = stack;
  dlg.Content = card;
  dlg.ShowDialog();
  await Task.CompletedTask;
 }

 async Task<bool> OpenHubSettingsDialogAsync(HubConfigData? preloaded = null) {
  if (hubBusy) {
   ShowDarkAlert("Hub 正在处理", "请等待当前 Hub 操作完成。");
   return false;
  }
  var cfg = preloaded ?? await LoadHubConfigViaCliAsync() ?? new HubConfigData();
  bool taskInstalled = await IsHubScheduledTaskInstalledAsync();

  var dlg = CreateDarkDialog("Hub 联邦设置 · LAN NAS Hub", 580, 480);
  var card = new Border {
   Margin = new Thickness(16), Padding = new Thickness(22), CornerRadius = new CornerRadius(16),
   Background = BgPanel, BorderBrush = BorderSubtle, BorderThickness = new Thickness(1)
  };
  var stack = new StackPanel();
  stack.Children.Add(new TextBlock { Text = "Hub 联邦设置", FontSize = 17, FontWeight = FontWeights.Bold, Foreground = InkPrimary });
  stack.Children.Add(new TextBlock {
   Text = $"{FormatHubLastPushStatus()} · 定时推送：{(taskInstalled ? "已启用（登录及每日 08:30）" : "未开启")}",
   FontSize = 12, Foreground = InkMuted, Margin = new Thickness(0, 4, 0, 14)
  });

  void AddLabel(string t) => stack.Children.Add(new TextBlock { Text = t, FontSize = 12, FontWeight = FontWeights.Medium, Foreground = InkMuted, Margin = new Thickness(0, 6, 0, 5) });

  AddLabel("中心地址（仅填写 HTTP/HTTPS 根地址，例如 http://192.168.1.98:8765）");
  var urlBox = MakeDarkInput(string.IsNullOrEmpty(cfg.HubUrl) ? "http://192.168.1.98:8765" : cfg.HubUrl);
  stack.Children.Add(urlBox);

  AddLabel("设备名称");
  var devBox = MakeDarkInput(string.IsNullOrEmpty(cfg.DeviceName) ? Environment.MachineName : cfg.DeviceName);
  stack.Children.Add(devBox);

  AddLabel("工作区目录");
  var wsRow = new Grid();
  wsRow.ColumnDefinitions.Add(new ColumnDefinition());
  wsRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
  var wsBox = MakeDarkInput(string.IsNullOrEmpty(cfg.WorkspacePath) ? workspacePath : cfg.WorkspacePath);
  var wsPick = MakeDialogButton("浏览");
  wsPick.Height = 38; wsPick.Margin = new Thickness(8, 0, 0, 0);
  wsPick.Click += (_, _) => { var d = new OpenFolderDialog(); if (d.ShowDialog(dlg) == true) wsBox.Text = d.FolderName; };
  Grid.SetColumn(wsPick, 1);
  wsRow.Children.Add(wsBox); wsRow.Children.Add(wsPick);
  stack.Children.Add(wsRow);

  AddLabel(cfg.TokenConfigured ? "Bearer Token（已配置，留空保留当前中心的 Token）" : "Bearer Token（中心未启用 PIN 时可留空）");
  var tokBox = new PasswordBox {
   Height = 38, Padding = new Thickness(11, 8, 11, 8),
   Background = BgInput, Foreground = InkPrimary, CaretBrush = AccentMint,
   BorderBrush = BorderSubtle, BorderThickness = new Thickness(1), FontSize = 13
  };
  tokBox.GotFocus += (_, _) => tokBox.BorderBrush = AccentMint;
  tokBox.LostFocus += (_, _) => tokBox.BorderBrush = BorderSubtle;
  stack.Children.Add(tokBox);

  var clearChk = new CheckBox {
   Content = "清除已保存的 Token", Foreground = InkMuted, FontSize = 12.5,
   Margin = new Thickness(0, 10, 0, 4), Visibility = cfg.TokenConfigured ? Visibility.Visible : Visibility.Collapsed
  };
  stack.Children.Add(clearChk);

  // Quick Hub utility row: Test Connection, Preview, Members, Scheduled Task
  var utilGrid = new UniformGrid { Columns = 4, Margin = new Thickness(-3, 12, -3, 0) };
  var testBtn = MakeDialogButton("测试连接");
  var prevBtn = MakeDialogButton("推送预览");
  var memBtn = MakeDialogButton("全网设备");
  var schedBtn = MakeDialogButton(taskInstalled ? "关闭定时" : "定时推送");
  foreach (var b in new[] { testBtn, prevBtn, memBtn, schedBtn }) {
   b.Height = 34; b.FontSize = 12; b.Margin = new Thickness(3, 0, 3, 0); b.MinWidth = 0;
   utilGrid.Children.Add(b);
  }
  stack.Children.Add(utilGrid);

  testBtn.Click += async (_, _) => {
   string val = urlBox.Text.Trim();
   if (!TryNormalizeHubUrl(val, out var parsed)) {
    ShowDarkAlert("中心地址无效", "请只填写 HTTP(S) 根地址，不带 /mcp 或其他子路径。", owner: dlg);
    return;
   }
   string secret = tokBox.Password.Trim();
   var args = new List<string> { "hub-test", $"--hub-url={parsed!.GetLeftPart(UriPartial.Authority)}" };
   string? stdinTok = null;
   if (clearChk.IsChecked == true) args.Add("--without-token");
   else if (!string.IsNullOrEmpty(secret)) { args.Add("--token-stdin"); stdinTok = secret; }

   testBtn.IsEnabled = false;
   testBtn.Content = "测试中…";
   try {
    var res = await RunCliAsync(args, stdinText: stdinTok);
    JsonNode? node = null;
    try { node = JsonNode.Parse(res.Stdout); } catch { }
    if (res.ExitCode == 0 && (string?)node?["status"] == "ok") {
     int count = (int?)node["total_members"] ?? 0;
     ShowDarkAlert("连接成功", $"Hub 成员接口可正常访问，当前共登记 {count} 台设备。", owner: dlg);
    } else {
     ShowDarkAlert("连接失败", (string?)node?["error"] ?? "Hub 成员接口不可访问。",
      string.IsNullOrWhiteSpace(res.Stderr) ? res.Stdout : res.Stderr, owner: dlg);
    }
   } finally {
    testBtn.Content = "测试连接";
    testBtn.IsEnabled = true;
   }
  };

  prevBtn.Click += async (_, _) => await RunHubPushFlowAsync(previewOnly: true);
  memBtn.Click += async (_, _) => await ShowHubMembersAsync();
  schedBtn.Click += async (_, _) => {
   await ToggleHubScheduledTaskAsync(dlg);
   bool nowInstalled = await IsHubScheduledTaskInstalledAsync();
   schedBtn.Content = nowInstalled ? "关闭定时" : "定时推送";
  };

  bool saved = false;
  var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
  var cancelBtn = MakeDialogButton("取消");
  cancelBtn.IsCancel = true; cancelBtn.Margin = new Thickness(0, 0, 8, 0);
  cancelBtn.Click += (_, _) => dlg.Close();
  var saveBtn = MakeDialogButton("保存配置", primary: true);
  saveBtn.IsDefault = true;
  saveBtn.Click += async (_, _) => {
   string val = urlBox.Text.Trim();
   string dev = devBox.Text.Trim();
   string ws = wsBox.Text.Trim();
   string secret = tokBox.Password.Trim();
   if (!TryNormalizeHubUrl(val, out var parsed) || string.IsNullOrEmpty(dev) || string.IsNullOrEmpty(ws) || !Directory.Exists(ws)) {
    ShowDarkAlert("设置未保存", "请填写有效的 HTTP(S) 中心根地址、设备名称和已存在的本地工作区目录。", owner: dlg);
    return;
   }
   string normUrl = parsed!.GetLeftPart(UriPartial.Authority);
   var args = new List<string> { "hub-config", $"--hub-url={normUrl}", $"--device-name={dev}", $"--workspace={ws}" };
   bool changedAddr = !string.Equals(normUrl, cfg.HubUrl.TrimEnd('/'), StringComparison.OrdinalIgnoreCase);
   bool clearTok = clearChk.IsChecked == true || (changedAddr && string.IsNullOrEmpty(secret) && cfg.TokenConfigured);
   string? stdinTok = null;
   if (clearTok) args.Add("--clear-token");
   else if (!string.IsNullOrEmpty(secret)) { args.Add("--token-stdin"); stdinTok = secret; }

   saveBtn.IsEnabled = false;
   try {
    var res = await RunCliAsync(args, stdinText: stdinTok);
    if (res.ExitCode != 0) throw new Exception(string.IsNullOrWhiteSpace(res.Stderr) ? res.Stdout : res.Stderr);
    saved = true;
    UpdateTopStatus();
    dlg.Close();
   } catch (Exception ex) {
    ShowDarkAlert("保存失败", "无法保存 Hub 联邦配置。", ex.Message, owner: dlg);
   } finally {
    saveBtn.IsEnabled = true;
   }
  };
  footer.Children.Add(cancelBtn); footer.Children.Add(saveBtn);
  stack.Children.Add(footer);

  card.Child = stack;
  dlg.Content = card;
  dlg.ShowDialog();
  return saved;
 }

 // --- Shell & Process Helpers ---

 void OpenFolderInExplorer(string path, string emptyMessage) {
  if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path)) {
   ShowDarkAlert("目录不可访问", emptyMessage);
   return;
  }
  try {
   var psi = new ProcessStartInfo("explorer.exe") { UseShellExecute = true };
   psi.ArgumentList.Add(path);
   Process.Start(psi);
  } catch (Exception ex) {
   ShowDarkAlert("无法打开目录", ex.Message);
  }
 }

 void ConnectNas() {
  string target = !string.IsNullOrWhiteSpace(smbUrl) ? smbUrl.Trim() : nasPath.Trim();
  if (string.IsNullOrWhiteSpace(target)) {
   _ = OpenWorkspaceSettingsDialogAsync();
   return;
  }
  // Convert smb://host/share to Windows UNC \\host\share if user entered macOS style URL
  if (target.StartsWith("smb://", StringComparison.OrdinalIgnoreCase)) {
   if (Uri.TryCreate(target, UriKind.Absolute, out var u) && string.IsNullOrEmpty(u.UserInfo)) {
    string share = u.AbsolutePath.Trim('/').Replace('/', '\\');
    target = string.IsNullOrEmpty(share) ? $"\\\\{u.Host}" : $"\\\\{u.Host}\\{share}";
   } else {
    ShowDarkAlert("SMB 地址无效", "请在工作区设置中填写不含账号密码的 UNC 路径（如 \\\\192.168.100.110\\Workspace）。");
    return;
   }
  }
  try {
   var psi = new ProcessStartInfo("explorer.exe") { UseShellExecute = true };
   psi.ArgumentList.Add(target);
   Process.Start(psi);
  } catch (Exception ex) {
   ShowDarkAlert("无法连接 NAS", $"尝试打开 {target} 失败：{ex.Message}");
  }
 }

 void OpenExternalUrl(string url) {
  try {
   Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
  } catch (Exception ex) {
   ShowDarkAlert("无法打开浏览器", ex.Message);
  }
 }

 Process LaunchPython(string script, IEnumerable<string> args, bool capture = true, bool redirectStdin = false) {
  var psi = new ProcessStartInfo(IOPath.Combine(root, "runtime", "python", "python.exe")) {
   UseShellExecute = false,
   CreateNoWindow = true,
   WorkingDirectory = root,
   RedirectStandardOutput = capture,
   RedirectStandardError = capture,
   RedirectStandardInput = redirectStdin
  };
  if (capture) {
   psi.StandardOutputEncoding = Encoding.UTF8;
   psi.StandardErrorEncoding = Encoding.UTF8;
  }
  psi.Environment["PYTHONIOENCODING"] = "utf-8";
  psi.Environment["PYTHONUTF8"] = "1";
  psi.ArgumentList.Add("-B");
  psi.ArgumentList.Add(IOPath.Combine(root, "scripts", "python", script));
  foreach (var a in args) psi.ArgumentList.Add(a);
  return Process.Start(psi) ?? throw new Exception("启动核心 Python 服务失败");
 }

 async Task<(int ExitCode, string Stdout, string Stderr)> RunCliAsync(IEnumerable<string> args, string? stdinText = null) {
  using var p = LaunchPython("workspace_cli.py", args, capture: true, redirectStdin: stdinText != null);
  if (stdinText != null) {
   await p.StandardInput.WriteAsync(stdinText);
   p.StandardInput.Close();
  }
  var stdoutTask = p.StandardOutput.ReadToEndAsync();
  var stderrTask = p.StandardError.ReadToEndAsync();
  await p.WaitForExitAsync();
  return (p.ExitCode, await stdoutTask, await stderrTask);
 }

 static string FormatBytes(long bytes) {
  if (bytes < 1024) return $"{bytes} B";
  double val = bytes;
  string[] units = { "B", "KB", "MB", "GB", "TB" };
  int u = 0;
  while (val >= 1024 && u < units.Length - 1) { val /= 1024; u++; }
  return $"{val:0.##} {units[u]}";
 }
}
