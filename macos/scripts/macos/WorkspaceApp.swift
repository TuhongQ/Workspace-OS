import AppKit
import WebKit
import SwiftUI

private enum Ink {
    static let base = Color(red: 0.047, green: 0.067, blue: 0.098)
    static let panel = Color(red: 0.082, green: 0.114, blue: 0.161)
    static let mint = Color(red: 0.388, green: 0.886, blue: 0.761)
    static let blue = Color(red: 0.54, green: 0.73, blue: 1)
    static let lilac = Color(red: 0.75, green: 0.68, blue: 1)
    static let muted = Color(red: 0.65, green: 0.71, blue: 0.79)
    static let line = Color.white.opacity(0.085)
}

private final class Hover: ObservableObject {
    @Published var inside = false
}

private struct Surface: ButtonStyle {
    var color: Color = .white.opacity(0.045)
    var radius: CGFloat = 11
    @StateObject private var hover = Hover()
    @Environment(\.isEnabled) private var enabled
    @Environment(\.accessibilityReduceMotion) private var reduce
    func makeBody(configuration: Configuration) -> some View {
        let shape = RoundedRectangle(cornerRadius: radius, style: .continuous)
        return configuration.label
            .contentShape(shape)
            .background(shape.fill(color))
            .background(shape.fill(hover.inside && enabled ? Color.white.opacity(0.08) : .clear))
            .overlay(shape.stroke(hover.inside && enabled ? Color.white.opacity(0.26) : Ink.line))
            .opacity(enabled ? (configuration.isPressed ? 0.66 : 1) : 0.48)
            .onHover { hover.inside = $0 }
            .animation(reduce ? nil : .easeOut(duration: 0.13), value: hover.inside)
    }
}

final class NavigationState: ObservableObject {
    @Published var selectedSegment = 0
    @Published var hubLoading = false
    @Published var hubPageStatus = ""
    @Published var message = "正在启动…"
    @Published var busy = false
}

private struct MainBar: View {
    @ObservedObject var model: NavigationState
    let action: (Int) -> Void
    let tabs = [("文件与 NAS","folder.fill"), ("分布式中心","point.3.connected.trianglepath.dotted"), ("控制中心","slider.horizontal.3")]
    let shortcuts = [("本地文件","folder"), ("NAS 文件","externaldrive"), ("连接 NAS","network"),
                     ("推送索引","arrow.up.circle.fill"), ("Hub 联邦设置","link"), ("设置","gearshape")]
    var body: some View {
        GeometryReader { proxy in
            let compact = proxy.size.width < 1080
            HStack(spacing: 8) {
                ForEach(tabs.indices, id: \.self) { i in
                    let chosen = model.selectedSegment == i
                    Button { action(i) } label: {
                        HStack(spacing: 9) {
                            Image(systemName: tabs[i].1).font(.system(size: 17, weight: .medium))
                            Text(tabs[i].0).font(.system(size: 14, weight: .semibold))
                        }
                        .foregroundStyle(chosen ? Ink.base : Color.white.opacity(0.88))
                        .frame(width: compact ? 130 : 150, height: 44)
                    }
                    .buttonStyle(Surface(color: chosen ? Ink.mint : Ink.panel, radius: 13))
                    .accessibilityAddTraits(chosen ? .isSelected : [])
                }
                Spacer(minLength: 4)
                let hub = model.selectedSegment == 1
                let info = hub ? model.hubPageStatus : model.message
                if proxy.size.width > 975 {
                    Text(info).font(.system(size: 12)).foregroundStyle(Ink.muted)
                        .lineLimit(1).truncationMode(.middle).help(info).padding(.trailing, 6)
                }
                if hub {
                    Button { action(9) } label: {
                        HStack(spacing: 7) {
                            if model.hubLoading {
                                ProgressView().controlSize(.small)
                            } else {
                                Image(systemName: "arrow.clockwise").font(.system(size: 15, weight: .semibold))
                            }
                            Text(model.hubLoading ? "刷新中…" : "刷新页面").font(.system(size: 13, weight: .semibold))
                        }.foregroundStyle(Ink.blue).frame(width: 110, height: 36)
                    }.buttonStyle(Surface(color: Ink.blue.opacity(0.12)))
                        .help("从服务器重新加载分布式中心（⌘R），不推送索引")
                        .disabled(model.hubLoading)
                }
                ForEach(Array(shortcuts.indices.dropFirst(hub ? 3 : 0)), id: \.self) { i in
                    if i == 3 { Divider().frame(height: 24).padding(.horizontal, 2) }
                    Button { action(i+3) } label: {
                        HStack(spacing: 6) {
                            Image(systemName: shortcuts[i].1).font(.system(size: 16, weight: .medium))
                            if i == 3 { Text("推送索引").font(.system(size: 13, weight: .semibold)) }
                        }
                        .foregroundStyle(i == 3 ? Ink.mint : Ink.muted)
                        .frame(width: i == 3 ? 106 : 36, height: 36)
                    }
                    .buttonStyle(Surface(color: i == 3 ? Ink.mint.opacity(0.12) : .clear))
                    .accessibilityLabel(shortcuts[i].0).help(shortcuts[i].0)
                    .disabled(model.busy && (i == 3 || i == 4))
                }
            }.padding(.horizontal, compact ? 16 : 24)
                .frame(width: proxy.size.width, height: proxy.size.height)
        }.background(Ink.base).overlay(alignment: .bottom) { Divider() }
    }
}

final class CenterState: ObservableObject {
    @Published var query = ""
    @Published var path = ""
    @Published var busy = false
    @Published var title = ""
    @Published var output = ""
    @Published var showingResult = false
}

private struct ToolGroup {
    let name: String
    let color: Color
    let items: [(String, String, String)]
}

private struct CenterView: View {
    @ObservedObject var state: CenterState
    let perform: (String, String) -> Void
    private let groups = [
        ToolGroup(name: "文件整理", color: Ink.mint, items: [
            ("预览整理","list.bullet.rectangle","查看收件箱分类建议"),
            ("整理收件箱","tray.and.arrow.down","确认后按分类移动文件"),
            ("更新搜索索引","text.magnifyingglass","收录新增和修改的内容"),
            ("初始化工作区","folder.badge.plus","补齐缺少的标准目录")]),
        ToolGroup(name: "备份与恢复", color: Ink.blue, items: [
            ("快照预览","doc.on.doc","查看本次备份范围"),
            ("创建快照","camera","保存当前工作区副本"),
            ("恢复状态","checkmark.shield","检查现有备份能否恢复"),
            ("恢复到新目录","arrow.uturn.backward.circle","从快照还原，保留原文件")]),
        ToolGroup(name: "检查与维护", color: Ink.lilac, items: [
            ("健康检查","waveform.path.ecg","检查工作区、备份与 NAS"),
            ("安全检查","lock.shield","查找敏感信息风险"),
            ("提醒与告警","bell","查看需要处理的问题"),
            ("打开日志","doc.text","在 Finder 中查看运行记录")])
    ]
    private let links = [("工作区设置","gearshape"), ("连接 NAS","network"),
                         ("QuickConnect","globe"), ("Hub 设置","link")]

    private func column(_ group: ToolGroup, compact: Bool, rowHeight: CGFloat) -> some View {
        VStack(alignment: .leading, spacing: 10) {
            HStack(spacing: 9) {
                Capsule().fill(group.color).frame(width: 4, height: 17)
                Text(group.name).font(.system(size: 16, weight: .semibold))
            }.padding(.vertical, 6)
            ForEach(group.items, id: \.0) { item in
                Button { perform(item.0, "") } label: {
                    HStack(spacing: compact ? 9 : 14) {
                        Image(systemName: item.1).font(.system(size: compact ? 17 : 20, weight: .medium))
                            .foregroundStyle(group.color)
                            .frame(width: compact ? 34 : 46, height: compact ? 34 : 46)
                            .background(group.color.opacity(0.11), in: RoundedRectangle(cornerRadius: 12))
                        VStack(alignment: .leading, spacing: 5) {
                            Text(item.0).font(.system(size: compact ? 15 : 16, weight: .semibold))
                            Text(item.2).font(.system(size: compact ? 12 : 13)).foregroundStyle(Ink.muted)
                                .lineLimit(2).fixedSize(horizontal: false, vertical: true)
                        }
                        Spacer(minLength: 0)
                        if !compact {
                            Image(systemName: "chevron.right").font(.system(size: 11, weight: .medium)).foregroundStyle(Ink.muted)
                        }
                    }.padding(.horizontal, compact ? 10 : 14)
                        .frame(maxWidth: .infinity, minHeight: rowHeight, alignment: .leading)
                }.buttonStyle(Surface(color: .white.opacity(0.038), radius: 13))
            }
        }
        .padding(compact ? 12 : 16).frame(maxWidth: .infinity)
        .background(LinearGradient(colors: [group.color.opacity(0.06), .clear], startPoint: .topLeading, endPoint: .center))
        .background(Ink.panel).clipShape(RoundedRectangle(cornerRadius: 19))
        .overlay(RoundedRectangle(cornerRadius: 19).stroke(Ink.line))
    }

    private var results: some View {
        VStack(alignment: .leading, spacing: 14) {
            HStack {
                Button { state.showingResult = false } label: {
                    Label("返回工具", systemImage: "chevron.left").padding(10)
                }.buttonStyle(Surface())
                if state.busy { ProgressView().controlSize(.small) }
                Text(state.title).font(.headline)
                Spacer()
                Button {
                    NSPasteboard.general.clearContents()
                    NSPasteboard.general.setString(state.output, forType: .string)
                } label: { Label("复制结果", systemImage: "doc.on.doc").padding(10) }
                    .buttonStyle(Surface()).disabled(state.busy)
            }
            Divider()
            ScrollView {
                Text(verbatim: state.output).font(.system(size: 13, design: .monospaced))
                    .textSelection(.enabled).frame(maxWidth: .infinity, alignment: .leading)
            }.id(state.title)
        }.padding(20).frame(maxWidth: .infinity, maxHeight: .infinity)
            .background(Ink.panel, in: RoundedRectangle(cornerRadius: 18))
    }

    var body: some View {
        GeometryReader { geometry in
            let compact = geometry.size.width < 1070 || geometry.size.height < 580
            let rowHeight = min(114, max(compact ? 62 : 70, (geometry.size.height - (compact ? 274 : 306)) / 4))
            VStack(spacing: 18) {
                HStack(spacing: 12) {
                    Image(systemName: "slider.horizontal.3").font(.system(size: 23, weight: .medium))
                        .foregroundStyle(Ink.mint).frame(width: 48, height: 48)
                        .background(Ink.mint.opacity(0.11), in: RoundedRectangle(cornerRadius: 14))
                    VStack(alignment: .leading, spacing: 4) {
                        Text("控制中心").font(.system(size: 23, weight: .bold))
                        Button { perform("打开工作区", "") } label: {
                            Label(state.path, systemImage: "folder").font(.system(size: 13))
                                .foregroundStyle(Ink.muted).lineLimit(1).truncationMode(.middle)
                        }.buttonStyle(.plain).help("在 Finder 中打开工作区")
                    }
                    Spacer(minLength: 8)
                    if !state.title.isEmpty && !state.showingResult {
                        Button { state.showingResult = true } label: {
                            Label(state.busy ? "执行中" : "上次结果", systemImage: "clock.arrow.circlepath").padding(10)
                        }.buttonStyle(Surface())
                    }
                    HStack(spacing: 9) {
                        Image(systemName: "magnifyingglass").foregroundStyle(Ink.muted)
                        TextField("搜索文件名或内容", text: $state.query)
                            .textFieldStyle(.plain).onSubmit { perform("搜索", state.query) }
                        Button { perform("搜索", state.query) } label: {
                            Text("搜索").fontWeight(.semibold).foregroundStyle(Ink.base).frame(width: 64, height: 34)
                        }.buttonStyle(Surface(color: Ink.mint, radius: 10))
                            .disabled(state.query.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty)
                    }.padding(.leading, 14).padding(.trailing, 6).frame(width: compact ? 290 : 380, height: 46)
                        .background(Ink.panel, in: RoundedRectangle(cornerRadius: 14))
                        .overlay(RoundedRectangle(cornerRadius: 14).stroke(Ink.line)).disabled(state.busy)
                }
                if state.showingResult { results } else {
                    ScrollView {
                        VStack(alignment: .leading, spacing: 20) {
                            HStack(alignment: .top, spacing: compact ? 12 : 18) {
                                ForEach(groups, id: \.name) { group in column(group, compact: compact, rowHeight: rowHeight) }
                            }
                            HStack(spacing: 12) {
                                Text("连接与设置").font(.system(size: 15, weight: .semibold)).padding(.trailing, 8)
                                ForEach(links, id: \.0) { entry in
                                    Button { perform(entry.0, "") } label: {
                                        HStack(spacing: 9) {
                                            Image(systemName: entry.1).foregroundStyle(Ink.blue)
                                            Text(entry.0).fontWeight(.medium)
                                        }.frame(maxWidth: .infinity, minHeight: 44)
                                    }.buttonStyle(Surface(color: Ink.panel))
                                }
                            }
                        }.padding(2).disabled(state.busy)
                    }
                }
            }.padding(compact ? 18 : 26)
        }.foregroundStyle(.white).tint(Ink.mint)
            .background(LinearGradient(colors: [Ink.blue.opacity(0.07), .clear], startPoint: .topTrailing, endPoint: .center))
            .background(Ink.base)
    }
}

func sameHub(_ url: URL, _ origin: URL) -> Bool {
    url.scheme == origin.scheme && url.host == origin.host && url.port == origin.port
}

func hubPageRequest(_ target: URL) -> URLRequest {
    var request = URLRequest(url: target, cachePolicy: .reloadIgnoringLocalCacheData, timeoutInterval: 20)
    request.setValue("no-cache", forHTTPHeaderField: "Cache-Control")
    return request
}

private final class HubTestAction: NSObject {
    let perform: () -> Void
    init(_ perform: @escaping () -> Void) { self.perform = perform }
    @objc func invoke() { perform() }
}

// Native, single-window host. The Python runtime is bundled; no system Python
// or browser extension is required on the installed Mac.
final class WorkspaceApp: NSObject, NSApplicationDelegate, WKNavigationDelegate, WKUIDelegate, WKDownloadDelegate {
    var window: NSWindow!
    var web: WKWebView!
    var hubWeb: WKWebView?
    var hubOrigin: URL?
    var hubLoadID = UUID()
    var hubNavigation: WKNavigation?
    let sections = NavigationState()
    var backend: Process?
    var readyTimer: Timer?
    var baseURL: URL?
    var launchTime = Date()
    var generation = UUID()
    let fm = FileManager.default
    let settingsURL = FileManager.default.homeDirectoryForCurrentUser.appendingPathComponent("Library/Application Support/WorkspaceOS/control-center-settings.json")
    var settings: [String: String] = [:]
    var logHandle: FileHandle?
    let center = CenterState()
    var centerView: NSView?
    var hubBusy = false
    var appVersion: String { Bundle.main.object(forInfoDictionaryKey: "CFBundleShortVersionString") as? String ?? "2.1.3" }
    var computer: String { settings["workspace_path"] ?? fm.homeDirectoryForCurrentUser.appendingPathComponent("Workspace").path }
    var nas: String { settings["nas_path"] ?? "/Volumes/Workspace" }
    var root: URL { Bundle.main.resourceURL!.appendingPathComponent("WorkspaceOS") }

    func applicationDidFinishLaunching(_ notification: Notification) {
        NSApp.appearance = NSAppearance(named: .darkAqua)
        if let data = try? Data(contentsOf: settingsURL),
           let saved = try? JSONDecoder().decode([String: String].self, from: data) { settings = saved }
        let main = NSMenu()
        let appItem = NSMenuItem(); main.addItem(appItem)
        let appMenu = NSMenu(); appItem.submenu = appMenu
        appMenu.addItem(withTitle: "关于 Workspace OS", action: #selector(about), keyEquivalent: "")
        appMenu.addItem(withTitle: "设置…", action: #selector(preferences), keyEquivalent: ",")
        appMenu.addItem(.separator())
        appMenu.addItem(withTitle: "退出 Workspace OS", action: #selector(NSApplication.terminate(_:)), keyEquivalent: "q")
        let editItem = NSMenuItem(); main.addItem(editItem)
        let edit = NSMenu(title: "编辑"); editItem.submenu = edit
        edit.addItem(withTitle: "剪切", action: #selector(NSText.cut(_:)), keyEquivalent: "x")
        edit.addItem(withTitle: "复制", action: #selector(NSText.copy(_:)), keyEquivalent: "c")
        edit.addItem(withTitle: "粘贴", action: #selector(NSText.paste(_:)), keyEquivalent: "v")
        edit.addItem(withTitle: "全选", action: #selector(NSText.selectAll(_:)), keyEquivalent: "a")
        let toolsItem = NSMenuItem(); main.addItem(toolsItem)
        let toolsMenu = NSMenu(title: "Workspace"); toolsItem.submenu = toolsMenu
        toolsMenu.addItem(withTitle: "刷新当前页面", action: #selector(refresh), keyEquivalent: "r")
        toolsMenu.addItem(withTitle: "连接 NAS（SMB）", action: #selector(connectNAS), keyEquivalent: "k")
        toolsMenu.addItem(withTitle: "QuickConnect 网页访问", action: #selector(quickConnect), keyEquivalent: "")
        let hubMenu = NSMenu(title: "Hub")
        let hubItem = NSMenuItem()
        main.addItem(hubItem)
        hubItem.submenu = hubMenu
        hubMenu.addItem(withTitle: "Hub 联邦设置…", action: #selector(hubSettings), keyEquivalent: "")
        hubMenu.addItem(withTitle: "推送预览", action: #selector(previewIndex), keyEquivalent: "")
        hubMenu.addItem(withTitle: "立即推送索引…", action: #selector(pushHubIndex), keyEquivalent: "u")
        hubMenu.addItem(withTitle: "全网设备", action: #selector(showMembers), keyEquivalent: "")
        hubMenu.addItem(withTitle: "定时推送…", action: #selector(scheduleIndex), keyEquivalent: "")
        hubMenu.addItem(withTitle: "在浏览器打开分布式中心", action: #selector(openHub), keyEquivalent: "")
        toolsMenu.addItem(.separator())
        toolsMenu.addItem(withTitle: "在浏览器中打开", action: #selector(openBrowser), keyEquivalent: "")
        toolsMenu.addItem(withTitle: "使用说明", action: #selector(help), keyEquivalent: "?")
        toolsMenu.addItem(withTitle: "控制中心（快照、搜索、恢复）", action: #selector(advanced), keyEquivalent: "")
        toolsMenu.addItem(withTitle: "查看运行日志", action: #selector(openLogs), keyEquivalent: "")
        toolsMenu.addItem(withTitle: "重新启动本地服务", action: #selector(retry), keyEquivalent: "")
        NSApp.mainMenu = main

        window = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 1280, height: 850),
                          styleMask: [.titled, .closable, .miniaturizable, .resizable], backing: .buffered, defer: false)
        window.title = "Workspace OS · NEXUS"
        window.minSize = NSSize(width: 900, height: 620)
        window.isReleasedWhenClosed = false
        window.setFrameAutosaveName("WorkspaceOSNativeWindow")
        window.titlebarAppearsTransparent = true
        window.backgroundColor = NSColor(srgbRed: 0.047, green: 0.067, blue: 0.098, alpha: 1)
        let config = WKWebViewConfiguration()
        web = WKWebView(frame: .zero, configuration: config)
        web.navigationDelegate = self; web.uiDelegate = self
        web.allowsBackForwardNavigationGestures = true
        if #available(macOS 13.3, *) { web.isInspectable = true }
        let bar = NSHostingView(rootView: MainBar(model: sections) { [weak self] index in
            guard let self else { return }
            switch index {
            case 0: self.showLocalView()
            case 1: self.switchSection()
            case 2: self.advanced()
            case 3: self.openLocal()
            case 4: self.openNAS()
            case 5: self.connectNAS()
            case 6: self.pushHubIndex()
            case 7: self.hubSettings()
            case 8: self.preferences()
            case 9: self.refresh()
            default: break
            }
        })
        let content = NSView()
        content.addSubview(bar); content.addSubview(web)
        bar.translatesAutoresizingMaskIntoConstraints = false
        web.translatesAutoresizingMaskIntoConstraints = false
        NSLayoutConstraint.activate([
            bar.leadingAnchor.constraint(equalTo: content.leadingAnchor),
            bar.trailingAnchor.constraint(equalTo: content.trailingAnchor),
            bar.topAnchor.constraint(equalTo: content.topAnchor),
            bar.heightAnchor.constraint(equalToConstant: 72),
            web.topAnchor.constraint(equalTo: bar.bottomAnchor),
            web.leadingAnchor.constraint(equalTo: content.leadingAnchor),
            web.trailingAnchor.constraint(equalTo: content.trailingAnchor),
            web.bottomAnchor.constraint(equalTo: content.bottomAnchor)
        ])
        window.contentView = content
        window.center(); window.makeKeyAndOrderFront(nil)
        NSApp.activate(ignoringOtherApps: true)
        startBackend()
    }

    func startBackend() {
        readyTimer?.invalidate()
        backend?.terminate()
        baseURL = nil; generation = UUID()
        let currentGeneration = generation
        launchTime = Date()
        sections.message = "正在读取本地索引 · 不自动同步"
        let ready = fm.temporaryDirectory.appendingPathComponent("workspaceos-ready-\(UUID().uuidString).json")
        let logs = fm.homeDirectoryForCurrentUser.appendingPathComponent("Library/Logs/WorkspaceOS")
        do {
            try fm.createDirectory(at: logs, withIntermediateDirectories: true)
            let logfile = logs.appendingPathComponent("native-app.log")
            if !fm.fileExists(atPath: logfile.path) { fm.createFile(atPath: logfile.path, contents: nil) }
            logHandle = try FileHandle(forWritingTo: logfile)
            try logHandle?.seekToEnd()
            let process = Process()
            process.executableURL = Bundle.main.bundleURL.appendingPathComponent("Contents/MacOS/WorkspaceOSHelper")
            process.arguments = ["desktop", "--computer", computer, "--nas", nas, "--ready-file", ready.path,
                                 "--parent-pid", String(ProcessInfo.processInfo.processIdentifier)]
            var env = ProcessInfo.processInfo.environment
            env["WORKSPACE_OS_ROOT"] = root.path
            env["PYTHONUNBUFFERED"] = "1"
            process.environment = env
            process.standardOutput = logHandle; process.standardError = logHandle
            process.terminationHandler = { [weak self] process in
                DispatchQueue.main.async {
                    guard let self = self, self.generation == currentGeneration else { return }
                    self.readyTimer?.invalidate()
                    self.baseURL = nil
                    self.sections.message = "服务已停止 · 可从 Workspace 菜单重新启动"
                    if process.terminationStatus != 0 {
                        self.alert("本地服务启动失败", "未执行自动同步。请检查设置中的目录，或通过 Workspace → 查看运行日志定位原因。")
                    }
                }
            }
            backend = process
            try process.run()
            readyTimer = Timer.scheduledTimer(withTimeInterval: 0.25, repeats: true) { [weak self] timer in
                guard let self = self else { timer.invalidate(); return }
                if let data = try? Data(contentsOf: ready),
                   let payload = try? JSONSerialization.jsonObject(with: data) as? [String: Int],
                   let port = payload["port"], let url = URL(string: "http://127.0.0.1:\(port)/dashboard") {
                    timer.invalidate()
                    try? self.fm.removeItem(at: ready)
                    self.baseURL = url
                    self.web.load(URLRequest(url: url))
                    self.sections.message = self.hubStatus
                } else if Date().timeIntervalSince(self.launchTime) > 60 {
                    timer.invalidate()
                    self.sections.message = "启动耗时较长 · 请查看日志或重新启动服务"
                }
            }
        } catch { alert("无法启动", error.localizedDescription) }
    }

    func requestJobs(_ completion: @escaping (Bool?) -> Void) {
        if backend?.isRunning != true { completion(false); return }
        guard let base = baseURL else { completion(false); return }
        let url = base.deletingLastPathComponent().appendingPathComponent("api/sync/jobs")
        var request = URLRequest(url: url); request.timeoutInterval = 5
        URLSession.shared.dataTask(with: request) { data, _, _ in
            let object = data.flatMap { try? JSONSerialization.jsonObject(with: $0) as? [String: Any] }
            let jobs = object?["jobs"] as? [[String: Any]]
            let active = jobs.map { object?["refreshing"] as? Bool == true || $0.contains { ["queued", "scanning", "running"].contains($0["status"] as? String ?? "") } }
            DispatchQueue.main.async { completion(active) }
        }.resume()
    }

    func whenIdle(_ action: @escaping () -> Void) {
        guard !center.busy else { alert("任务进行中", "请等待控制中心的任务完成。"); return }
        requestJobs { [weak self] active in
            guard active == false else {
                self?.alert("暂不能更改服务", active == true ? "还有传输任务，请等待完成后再操作。" : "尚未确认任务状态。请稍后重试，避免中断传输。")
                return
            }
            action()
        }
    }
    @objc func retry() { whenIdle { self.startBackend() } }
    @objc func refresh() {
        if sections.selectedSegment == 1 {
            reloadHubPage()
            return
        }
        showLocalView()
        guard baseURL != nil else { alert("服务尚未就绪", "请先等待启动完成。"); return }
        web.evaluateJavaScript("void refreshDirectories()") { [weak self] _, error in
            if let error = error { self?.alert("更新未启动", error.localizedDescription) }
        }
    }
    @objc func openLocal() { openFolder(computer) }
    @objc func openNAS() { openFolder(nas) }
    func openFolder(_ path: String) {
        var directory: ObjCBool = false
        guard fm.fileExists(atPath: path, isDirectory: &directory), directory.boolValue else {
            alert("目录不可读取", "NAS 尚未挂载时，请先点击“连接 NAS”。"); return
        }
        NSWorkspace.shared.open(URL(fileURLWithPath: path))
    }
    @objc func connectNAS() {
        let address = settings["smb_url"] ?? "smb://192.168.1.9/Workspace"
        guard let url = URL(string: address), url.scheme == "smb", url.user == nil, url.password == nil else {
            alert("SMB 地址无效", "请在设置中输入不含账号密码的 smb://主机/共享目录。"); return
        }
        NSWorkspace.shared.open(url)
    }
    @objc func quickConnect() {
        let dialog = NSAlert()
        dialog.messageText = "QuickConnect 网页访问"
        dialog.informativeText = "可重新输入 ID。QuickConnect 打开群晖网页，不等于 SMB 挂载；账号密码只在群晖页面输入。"
        dialog.addButton(withTitle: "打开"); dialog.addButton(withTitle: "取消")
        let input = NSTextField(string: settings["quickconnect_id"] ?? "")
        input.frame = NSRect(x: 0, y: 0, width: 340, height: 26)
        dialog.accessoryView = input
        guard dialog.runModal() == .alertFirstButtonReturn else { return }
        let id = input.stringValue.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !id.isEmpty, id.range(of: "^[A-Za-z0-9-]+$", options: .regularExpression) != nil,
              let url = URL(string: "https://quickconnect.to/\(id)") else {
            alert("ID 格式无效", "仅输入 QuickConnect ID，不要输入网址或密码。"); return
        }
        settings["quickconnect_id"] = id
        do { try saveSettings(); NSWorkspace.shared.open(url) }
        catch { alert("设置未保存", error.localizedDescription) }
    }
    @objc func preferences() {
        whenIdle { self.showPreferences() }
    }
    func showPreferences() {
        let dialog = NSAlert()
        dialog.messageText = "Workspace 设置"
        dialog.informativeText = "设置只保存路径和连接 ID，不保存密码。SMB 支持局域网或已配置的 VPN 地址；QuickConnect 不是挂载地址。"
        dialog.addButton(withTitle: "保存并重启服务"); dialog.addButton(withTitle: "取消")
        let rows = NSStackView(); rows.orientation = .vertical; rows.alignment = .leading; rows.spacing = 6
        var inputs: [String: NSTextField] = [:]
        for (key, title, value) in [
            ("workspace_path", "本地工作区", computer), ("nas_path", "NAS 挂载路径", nas),
            ("smb_url", "SMB 服务器", settings["smb_url"] ?? "smb://192.168.1.9/Workspace"),
            ("quickconnect_id", "QuickConnect ID", settings["quickconnect_id"] ?? "")
        ] {
            rows.addArrangedSubview(NSTextField(labelWithString: title))
            let input = NSTextField(string: value)
            input.widthAnchor.constraint(equalToConstant: 460).isActive = true
            rows.addArrangedSubview(input); inputs[key] = input
        }
        rows.frame = NSRect(x: 0, y: 0, width: 460, height: 220)
        dialog.accessoryView = rows
        guard dialog.runModal() == .alertFirstButtonReturn else { return }
        var candidate = settings
        for (key, field) in inputs { candidate[key] = field.stringValue.trimmingCharacters(in: .whitespacesAndNewlines) }
        let local = NSString(string: candidate["workspace_path"] ?? "").expandingTildeInPath
        let remote = NSString(string: candidate["nas_path"] ?? "").expandingTildeInPath
        let l = URL(fileURLWithPath: local).resolvingSymlinksInPath().path
        let n = URL(fileURLWithPath: remote).resolvingSymlinksInPath().path
        guard local.hasPrefix("/"), remote.hasPrefix("/"), l != n,
              !l.hasPrefix(n + "/"), !n.hasPrefix(l + "/"), fm.fileExists(atPath: local),
              let smb = URL(string: candidate["smb_url"] ?? ""), smb.scheme == "smb",
              smb.host != nil, smb.user == nil, smb.password == nil else {
            alert("设置未保存", "请检查绝对路径、本地目录、两端是否重叠，以及 SMB 地址是否不含账号密码。"); return
        }
        candidate["workspace_path"] = local; candidate["nas_path"] = remote
        let previous = settings; settings = candidate
        do { try saveSettings(); startBackend() } catch { settings = previous; alert("保存失败", error.localizedDescription) }
    }
    func saveSettings() throws {
        try fm.createDirectory(at: settingsURL.deletingLastPathComponent(), withIntermediateDirectories: true)
        center.path = computer
        try JSONEncoder().encode(settings).write(to: settingsURL, options: .atomic)
    }
    @objc func openBrowser() { if let url = baseURL { NSWorkspace.shared.open(url) } }
    struct HubMember: Codable {
        var member_id: String?
        var device_name: String?
        var total_files: Int?
        var platform: String?
    }

    struct HubResponse: Codable {
        var members: [HubMember]?
        var detail: String?
        var hub_url: String?
        var device_name: String?
        var workspace_path: String?
        var token_configured: Bool?
        var status: String?
        var total_dirs: Int?
        var total_files: Int?
        var target_url: String?
        var pushed_at: String?
        var total_members: Int?
        var error: String?
        var stderr: String?
    }

    func runHub(_ arguments: [String], token: String? = nil,
                completion: @escaping (HubResponse) -> Void) {
        guard !hubBusy else {
            alert("Hub 正在处理", "请等待当前操作完成。")
            return
        }
        hubBusy = true
        sections.busy = true
        let executable = Bundle.main.bundleURL.appendingPathComponent("Contents/MacOS/WorkspaceOSHelper")
        let resourcePath = root.path
        let cli = root.appendingPathComponent("scripts/python/workspace_cli.py")
        let homebrew = ["/opt/homebrew/bin/python3", "/usr/local/bin/python3"].first { fm.isExecutableFile(atPath: $0) }
        if arguments.first == "hub-push" {
            sections.message = arguments.contains("--dry-run") ? "正在扫描 Hub 索引…" : "正在推送 Hub 索引…"
        }
        DispatchQueue.global(qos: .userInitiated).async { [weak self] in
            let process = Process()
            if let homebrew {
                process.executableURL = URL(fileURLWithPath: homebrew)
                process.arguments = ["-B", cli.path] + arguments
            } else {
                process.executableURL = executable
                process.arguments = ["cli"] + arguments
            }
            var environment = ProcessInfo.processInfo.environment
            environment["WORKSPACE_OS_ROOT"] = resourcePath
            environment["PYTHONIOENCODING"] = "utf-8"
            process.environment = environment
            let output = Pipe()
            process.standardOutput = output
            let input = Pipe()
            if token != nil { process.standardInput = input }
            let fm = FileManager.default
            let errorFile = fm.temporaryDirectory.appendingPathComponent("workspace-hub-\(UUID().uuidString).stderr")
            var result: HubResponse?
            var diagnostics = ""
            defer { try? fm.removeItem(at: errorFile) }
            do {
                guard fm.createFile(atPath: errorFile.path, contents: nil, attributes: [.posixPermissions: 0o600]) else {
                    throw CocoaError(.fileWriteUnknown)
                }
                let errors = try FileHandle(forWritingTo: errorFile)
                defer { try? errors.close() }
                process.standardError = errors
                try process.run()
                if let token {
                    try input.fileHandleForWriting.write(contentsOf: Data(token.utf8))
                    try input.fileHandleForWriting.close()
                }
                let data = output.fileHandleForReading.readDataToEndOfFile()
                process.waitUntilExit()
                diagnostics = (try? String(contentsOf: errorFile, encoding: .utf8)) ?? ""
                result = try? JSONDecoder().decode(HubResponse.self, from: data)
                if process.terminationStatus != 0 && result?.status != "error" {
                    result = nil
                    if diagnostics.isEmpty { diagnostics = "退出码 \(process.terminationStatus)" }
                }
                result?.stderr = diagnostics.isEmpty ? nil : diagnostics
            } catch {
                try? input.fileHandleForWriting.close()
                let stderr = (try? String(contentsOf: errorFile, encoding: .utf8)) ?? ""
                diagnostics = stderr.isEmpty ? error.localizedDescription : stderr
            }
            let response = result
            let stderr = diagnostics
            DispatchQueue.main.async {
                guard let self else { return }
                self.hubBusy = false
                self.sections.busy = false
                if arguments.first == "hub-push" { self.sections.message = self.hubStatus }
                if let response {
                    completion(response)
                } else {
                    self.alertHubError("Hub 操作失败", detail: "无法完成 Hub 命令。", stderr: stderr)
                }
            }
        }
    }

    func alertHubError(_ title: String, detail: String, stderr: String?) {
        guard let stderr, !stderr.isEmpty else {
            alert(title, detail)
            return
        }
        let dialog = NSAlert()
        dialog.alertStyle = .warning
        dialog.messageText = title
        dialog.informativeText = detail
        let scroll = NSScrollView(frame: NSRect(x: 0, y: 0, width: 470, height: 135))
        scroll.hasVerticalScroller = true
        let output = NSTextView(frame: scroll.bounds)
        output.string = stderr
        output.isEditable = false
        output.isVerticallyResizable = true
        output.autoresizingMask = [.width]
        output.textContainer?.widthTracksTextView = true
        output.font = .monospacedSystemFont(ofSize: 11, weight: .regular)
        scroll.documentView = output
        dialog.accessoryView = scroll
        dialog.runModal()
    }

    var hubStatus: String {
        guard let data = UserDefaults.standard.data(forKey: "WorkspaceHubLastPush"),
              let result = try? JSONDecoder().decode(HubResponse.self, from: data),
              let timestamp = result.pushed_at, let count = result.total_files,
              let destination = result.target_url,
              let url = URL(string: destination), let host = url.host else {
            return "\(appVersion) · 手动传输"
        }
        let address = url.port.map { "\(host):\($0)" } ?? host
        let localTime = ISO8601DateFormatter().date(from: timestamp)?.formatted(date: .abbreviated, time: .shortened) ?? timestamp
        return "上次推送 \(localTime) · \(count) 文件 · \(address)"
    }

    func hubURL(_ address: String) -> URL? {
        guard let parts = URLComponents(string: address),
              ["http", "https"].contains(parts.scheme?.lowercased() ?? ""),
              let host = parts.host, !host.isEmpty, parts.user == nil, parts.password == nil,
              parts.query == nil, parts.fragment == nil,
              ["", "/"].contains(parts.percentEncodedPath) else { return nil }
        return parts.url
    }

    @objc func hubSettings() {
        runHub(["hub-config"]) { [weak self] settings in self?.showHubSettings(settings) }
    }

    func showHubSettings(_ settings: HubResponse) {
        let dialog = NSAlert()
        dialog.messageText = "Hub 联邦设置"
        dialog.informativeText = hubStatus
        dialog.addButton(withTitle: "保存")
        dialog.addButton(withTitle: "取消")
        let rows = NSStackView()
        rows.orientation = .vertical
        rows.alignment = .leading
        rows.spacing = 6
        let address = NSTextField(string: settings.hub_url ?? "")
        address.placeholderString = "http://192.168.1.98:8765"
        let savedDevice = settings.device_name ?? ""
        let device = NSTextField(string: savedDevice.isEmpty ? (Host.current().localizedName ?? "") : savedDevice)
        let savedPath = settings.workspace_path ?? ""
        let directory = NSTextField(string: savedPath.isEmpty ? computer : savedPath)
        let token = NSSecureTextField()
        token.placeholderString = settings.token_configured == true ? "留空保留当前中心的 Token" : "中心未启用 PIN 时可留空"
        for (label, input) in [("中心地址", address), ("设备名称", device), ("工作区目录", directory), ("Bearer Token", token)] {
            rows.addArrangedSubview(NSTextField(labelWithString: label))
            rows.addArrangedSubview(input)
            input.widthAnchor.constraint(equalToConstant: 450).isActive = true
        }
        let clear = NSButton(checkboxWithTitle: "清除已保存的 Token", target: nil, action: nil)
        if settings.token_configured == true { rows.addArrangedSubview(clear) }
        let testButton = NSButton(title: "测试连接", target: nil, action: nil)
        testButton.bezelStyle = .rounded
        let testAction = HubTestAction { [weak self] in
            guard let self else { return }
            let value = address.stringValue.trimmingCharacters(in: .whitespacesAndNewlines)
            guard self.hubURL(value) != nil else {
                self.alert("中心地址无效", "请只填写 HTTP(S) 根地址，不带 /mcp 或子路径。")
                return
            }
            let secret = token.stringValue.trimmingCharacters(in: .whitespacesAndNewlines)
            var arguments = ["hub-test", "--hub-url=\(value)"]
            if clear.state == .on { arguments.append("--without-token") }
            else if !secret.isEmpty { arguments.append("--token-stdin") }
            let currentToken = clear.state == .on || secret.isEmpty ? nil : secret
            self.runHub(arguments, token: currentToken) { [weak self] result in
                if result.status == "ok", let count = result.total_members {
                    self?.alert("连接成功", "Hub 成员接口可访问，当前登记 \(count) 台设备。")
                } else {
                    self?.alertHubError("连接失败", detail: result.error ?? "Hub 成员接口不可访问。", stderr: result.stderr)
                }
            }
        }
        testButton.target = testAction
        testButton.action = #selector(HubTestAction.invoke)
        rows.addArrangedSubview(testButton)
        rows.frame = NSRect(x: 0, y: 0, width: 450, height: rows.fittingSize.height)
        dialog.accessoryView = rows
        dialog.window.initialFirstResponder = address
        let selection = withExtendedLifetime(testAction) { dialog.runModal() }
        guard selection == .alertFirstButtonReturn else { return }

        let value = address.stringValue.trimmingCharacters(in: .whitespacesAndNewlines)
        let path = NSString(string: directory.stringValue.trimmingCharacters(in: .whitespacesAndNewlines)).expandingTildeInPath
        let name = device.stringValue.trimmingCharacters(in: .whitespacesAndNewlines)
        let secret = token.stringValue.trimmingCharacters(in: .whitespacesAndNewlines)
        var isDirectory: ObjCBool = false
        guard hubURL(value) != nil, !name.isEmpty, path.hasPrefix("/"),
              fm.fileExists(atPath: path, isDirectory: &isDirectory), isDirectory.boolValue else {
            alert("设置未保存", "请填写有效的 HTTP(S) 中心地址、设备名称和本地工作区目录。")
            return
        }
        var arguments = ["hub-config", "--hub-url=\(value)", "--device-name=\(name)", "--workspace=\(path)"]
        let changedAddress = value.trimmingCharacters(in: CharacterSet(charactersIn: "/")) !=
            (settings.hub_url ?? "").trimmingCharacters(in: CharacterSet(charactersIn: "/"))
        let clearToken = clear.state == .on || (changedAddress && secret.isEmpty && settings.token_configured == true)
        if clearToken { arguments.append("--clear-token") }
        else if !secret.isEmpty { arguments.append("--token-stdin") }
        runHub(arguments, token: clearToken || secret.isEmpty ? nil : secret) { [weak self] _ in
            if changedAddress, self?.sections.selectedSegment == 1, let url = self?.hubURL(value) {
                self?.hubOrigin = url
                self?.reloadHubPage(home: true)
            }
            self?.alert("Hub 设置已保存", "可在 Workspace 菜单预览并推送索引。")
        }
    }

    @objc func showLocalView() {
        centerView?.isHidden = true
        hubWeb?.isHidden = true
        web.isHidden = false
        sections.selectedSegment = 0
    }

    func switchSection() {
        if sections.selectedSegment == 1 { reloadHubPage(); return }
        runHub(["hub-config"]) { [weak self] config in
            guard let self else { return }
            guard let url = self.hubURL(config.hub_url ?? "") else {
                self.showHubSettings(config)
                return
            }
            if self.hubWeb == nil {
                let browser = WKWebView(frame: .zero)
                browser.navigationDelegate = self
                browser.uiDelegate = self
                browser.translatesAutoresizingMaskIntoConstraints = false
                browser.allowsBackForwardNavigationGestures = true
                self.web.superview?.addSubview(browser)
                NSLayoutConstraint.activate([
                    browser.leadingAnchor.constraint(equalTo: self.web.leadingAnchor),
                    browser.trailingAnchor.constraint(equalTo: self.web.trailingAnchor),
                    browser.topAnchor.constraint(equalTo: self.web.topAnchor),
                    browser.bottomAnchor.constraint(equalTo: self.web.bottomAnchor)
                ])
                self.hubWeb = browser
            }
            self.centerView?.isHidden = true
            self.sections.selectedSegment = 1
            self.web.isHidden = true
            self.hubWeb?.isHidden = false
            let changed = self.hubOrigin != url
            self.hubOrigin = url
            self.reloadHubPage(home: changed)
        }
    }

    // Reload only the Hub document. Do not call the local scanner or push an index.
    func reloadHubPage(home: Bool = false) {
        guard let browser = hubWeb, let origin = hubOrigin,
              home || !sections.hubLoading else { return }
        let id = UUID()
        hubLoadID = id
        hubNavigation = nil
        browser.stopLoading()
        sections.hubLoading = true
        sections.hubPageStatus = "正在从服务器加载…"
        let target = home ? origin : (browser.url.flatMap { sameHub($0, origin) ? $0 : nil } ?? origin)
        let store = browser.configuration.websiteDataStore
        // Evict stale CSS and JavaScript for this host, retaining cookies and local storage.
        let types: Set<String> = [WKWebsiteDataTypeDiskCache, WKWebsiteDataTypeMemoryCache]
        let load = { [weak self, weak browser] in
            guard let self, let browser, self.hubLoadID == id else { return }
            self.hubNavigation = browser.load(hubPageRequest(target))
            if self.hubNavigation == nil { self.hubFailure("无法开始加载页面。") }
        }
        DispatchQueue.main.asyncAfter(deadline: .now() + 30) { [weak self] in
            guard let self, self.hubLoadID == id, self.sections.hubLoading else { return }
            self.hubNavigation = nil
            self.hubWeb?.stopLoading()
            self.hubFailure("服务器响应超时。")
        }
        store.fetchDataRecords(ofTypes: types) { records in
            let matches = records.filter { $0.displayName.lowercased() == origin.host?.lowercased() }
            if matches.isEmpty { load() }
            else { store.removeData(ofTypes: types, for: matches, completionHandler: load) }
        }
    }

    func hubFailure(_ reason: String) {
        hubLoadID = UUID()
        hubNavigation = nil
        sections.hubLoading = false
        sections.hubPageStatus = "刷新失败 · 请重试"
        if sections.selectedSegment == 1 {
            alert("分布式中心刷新失败", reason + "\n请检查 Hub 地址与网络，再点击“刷新页面”重试。")
        }
    }

    func webView(_ webView: WKWebView, decidePolicyFor response: WKNavigationResponse,
                 decisionHandler: @escaping (WKNavigationResponsePolicy) -> Void) {
        if webView === hubWeb, response.isForMainFrame,
           let http = response.response as? HTTPURLResponse, http.statusCode >= 400 {
            hubNavigation = nil
            decisionHandler(.cancel)
            hubFailure("HTTP \(http.statusCode) · \(HTTPURLResponse.localizedString(forStatusCode: http.statusCode))")
            return
        }
        decisionHandler(.allow)
    }

    func webView(_ webView: WKWebView, didFinish navigation: WKNavigation!) {
        guard webView === hubWeb, navigation === hubNavigation else { return }
        hubNavigation = nil
        sections.hubLoading = false
        sections.hubPageStatus = "页面已刷新 · " + Date().formatted(date: .omitted, time: .standard)
    }

    func webView(_ webView: WKWebView, didFail navigation: WKNavigation!, withError error: Error) {
        if webView === hubWeb, let current = hubNavigation, navigation === current { hubFailure(error.localizedDescription) }
    }

    func webViewWebContentProcessDidTerminate(_ webView: WKWebView) {
        if webView === hubWeb { hubFailure("网页进程已停止。") }
    }

    @objc func showMembers() {
        runHub(["hub-members"]) { [weak self] result in
            guard let self else { return }
            guard let members = result.members, result.status != "error" else {
                self.alertHubError("无法读取设备", detail: result.detail ?? "请先测试 Hub 连接。", stderr: result.stderr)
                return
            }
            let rows = members.map { member in
                let count = member.total_files.map { $0.formatted() + " 个文件" } ?? "尚无统计"
                return [member.device_name ?? member.member_id ?? "未命名设备", member.platform, count]
                    .compactMap { $0 }.joined(separator: "   ·   ")
            }
            self.alert("全网设备（\(members.count)）", rows.isEmpty ? "中心尚未登记设备。" : rows.joined(separator: "\n\n"))
        }
    }

    @objc func previewIndex() { prepareIndex(previewOnly: true) }

    @objc func scheduleIndex() {
        let id = "local.workspaceos.hub-index"
        let file = fm.homeDirectoryForCurrentUser.appendingPathComponent("Library/LaunchAgents/\(id).plist")
        let enabled = fm.fileExists(atPath: file.path)
        let dialog = NSAlert()
        dialog.messageText = enabled ? "关闭定时推送？" : "启用定时推送？"
        dialog.informativeText = enabled ? "关闭后可以继续手动推送。" : "每次登录和每天 08:30，按 Hub 联邦设置推送工作区的文件名、目录和属性。启用后会立即推送一次。"
        dialog.addButton(withTitle: "取消")
        dialog.addButton(withTitle: enabled ? "关闭定时推送" : "启用并推送")
        guard dialog.runModal() == .alertSecondButtonReturn else { return }
        let domain = "gui/\(getuid())"
        func launchctl(_ args: [String]) throws -> Int32 {
            let task = Process()
            task.executableURL = URL(fileURLWithPath: "/bin/launchctl")
            task.arguments = args
            try task.run()
            task.waitUntilExit()
            return task.terminationStatus
        }
        do {
            if enabled {
                if try launchctl(["print", "\(domain)/\(id)"]) == 0 {
                    guard try launchctl(["bootout", domain, file.path]) == 0 else {
                        alert("无法停止定时推送", "请稍后重试。")
                        return
                    }
                }
                try fm.removeItem(at: file)
                alert("定时推送已关闭", "可随时通过 Hub 菜单重新启用。")
                return
            }
            let configURL = settingsURL.deletingLastPathComponent().appendingPathComponent("hub-config.json")
            guard let data = try? Data(contentsOf: configURL),
                  let config = try? JSONDecoder().decode(HubResponse.self, from: data),
                  let address = config.hub_url, hubURL(address) != nil,
                  let folder = config.workspace_path, folder.hasPrefix("/"), fm.fileExists(atPath: folder) else {
                alert("请先配置 Hub", "请保存中心地址和有效的工作区路径。")
                return
            }
            guard Bundle.main.bundlePath == "/Applications/Workspace OS.app" else {
                alert("请先安装客户端", "请从应用程序目录启动后启用定时推送。")
                return
            }
            let helper = Bundle.main.bundleURL.appendingPathComponent("Contents/MacOS/WorkspaceOSHelper")
            let job: [String: Any] = [
                "Label": id, "ProgramArguments": [helper.path, "cli", "hub-push", "--timeout", "90"],
                "EnvironmentVariables": ["WORKSPACE_OS_ROOT": root.path],
                "RunAtLoad": true, "StartCalendarInterval": ["Hour": 8, "Minute": 30],
                "ProcessType": "Background"
            ]
            let plist = try PropertyListSerialization.data(fromPropertyList: job, format: .xml, options: 0)
            try fm.createDirectory(at: file.deletingLastPathComponent(), withIntermediateDirectories: true)
            try plist.write(to: file, options: .withoutOverwriting)
            do {
                guard try launchctl(["bootstrap", domain, file.path]) == 0 else { throw CocoaError(.executableLoad) }
            } catch {
                try? fm.removeItem(at: file)
                throw error
            }
            alert("已启用定时推送", "登录时及每天 08:30 运行，可在 Hub 菜单关闭。")
        } catch { alert("定时推送设置失败", error.localizedDescription) }
    }


    @objc func pushHubIndex() { prepareIndex(previewOnly: false) }

    func prepareIndex(previewOnly: Bool) {
        runHub(["hub-config"]) { [weak self] config in
            guard let self else { return }
            guard let address = config.hub_url, self.hubURL(address) != nil else {
                self.alert("请先配置 Hub", "在 Workspace → Hub 联邦设置中填写中心地址。")
                return
            }
            let workspace = config.workspace_path.flatMap { $0.isEmpty ? nil : $0 } ?? self.computer
            var command = ["hub-push", "--workspace=\(workspace)", "--hub-url=\(address)"]
            if let device = config.device_name, !device.isEmpty { command.append("--device-name=\(device)") }
            self.runHub(command + ["--dry-run"]) { preview in
                guard preview.status == "dry_run", let files = preview.total_files, let dirs = preview.total_dirs else {
                    self.alertHubError("无法预览索引", detail: preview.error ?? "请检查本地工作区目录。", stderr: preview.stderr)
                    return
                }
                if previewOnly {
                    self.alert("推送预览", "\(address)\n\(workspace)\n\(dirs) 个目录，\(files) 个文件。")
                    return
                }
                let dialog = NSAlert()
                dialog.messageText = "推送工作区索引"
                dialog.informativeText = "中心：\(address)\n目录：\(dirs) 个 · 文件：\(files) 个\n将上传目录、文件名和文件属性。"
                dialog.addButton(withTitle: "取消")
                dialog.addButton(withTitle: "立即推送")
                guard dialog.runModal() == .alertSecondButtonReturn else { return }
                self.runHub(command) { result in
                    guard result.status == "pushed", let count = result.total_files else {
                        self.alertHubError("推送失败", detail: result.error ?? "请测试 Hub 连接。", stderr: result.stderr)
                        return
                    }
                    if let data = try? JSONEncoder().encode(result) {
                        UserDefaults.standard.set(data, forKey: "WorkspaceHubLastPush")
                    }
                    self.sections.message = self.hubStatus
                    self.alert("推送完成", "已向 \(address) 推送 \(count) 个文件的索引。")
                }
            }
        }
    }

    @objc func openHub() {
        runHub(["hub-config"]) { [weak self] config in
            guard let self, let address = config.hub_url, let url = self.hubURL(address) else {
                self?.alert("请先配置 Hub", "在 Workspace → Hub 联邦设置中填写中心地址。")
                return
            }
            NSWorkspace.shared.open(url)
        }
    }

    @objc func advanced() {
        if centerView == nil {
            let view = NSHostingView(rootView: CenterView(state: center) { [weak self] name, query in
                self?.performTool(name, query)
            })
            view.translatesAutoresizingMaskIntoConstraints = false
            web.superview?.addSubview(view)
            NSLayoutConstraint.activate([
                view.leadingAnchor.constraint(equalTo: web.leadingAnchor),
                view.trailingAnchor.constraint(equalTo: web.trailingAnchor),
                view.topAnchor.constraint(equalTo: web.topAnchor),
                view.bottomAnchor.constraint(equalTo: web.bottomAnchor)
            ])
            centerView = view
        }
        center.path = computer
        sections.selectedSegment = 2
        web.isHidden = true
        hubWeb?.isHidden = true
        centerView?.isHidden = false
    }

    func performTool(_ name: String, _ query: String) {
        guard !center.busy else { return }
        let folder = URL(fileURLWithPath: computer, isDirectory: true)
        let snapshots = folder.deletingLastPathComponent().appendingPathComponent("WorkspaceSnapshots")
        let modern = ["02_The-Wisdom-Playbook", "09_System"].allSatisfy {
            fm.fileExists(atPath: folder.appendingPathComponent($0).path)
        }
        let indexes = folder.appendingPathComponent(modern ? "09_System/RuntimeLogs/WorkspaceOS/Indexes" : "08_Indexes")
        let db = indexes.appendingPathComponent("Search/workspace-search.db")
        let workspace = ["--workspace", computer]
        var args: [String]
        var confirmation: String?
        switch name {
        case "打开工作区": openLocal(); return
        case "工作区设置": preferences(); return
        case "连接 NAS": connectNAS(); return
        case "QuickConnect": quickConnect(); return
        case "Hub 设置": hubSettings(); return
        case "打开日志": openLogs(); return
        case "初始化工作区":
            args = ["init", "--path", computer]
            confirmation = "在 \(computer) 中补齐工作区目录。"
        case "预览整理", "整理收件箱":
            args = ["scan-inbox"] + workspace
            if name == "整理收件箱" {
                args.append("--apply")
                confirmation = "将按分类规则移动 \(computer)/00_Inbox 中的文件。建议先预览整理。"
            }
        case "更新搜索索引": args = ["search-maintain", "--content"] + workspace
        case "搜索":
            let text = query.trimmingCharacters(in: .whitespacesAndNewlines)
            guard !text.isEmpty else { return }
            let legacy = indexes.appendingPathComponent("workspace-search.db")
            let database = fm.fileExists(atPath: db.path) ? db : legacy
            guard fm.fileExists(atPath: database.path) else {
                center.showingResult = true; center.title = name; center.output = "请先更新搜索索引。"; return
            }
            args = ["search", "--database", database.path, "--limit", "50", "--", text]
        case "快照预览", "创建快照":
            args = ["snapshot", "--destination", snapshots.path, "--exclude-rebuildable-cache"] + workspace
            if name == "创建快照" {
                args.append("--apply")
                confirmation = "快照将保存到 \(snapshots.path)。"
            }
        case "恢复到新目录":
            let picker = NSOpenPanel()
            picker.canChooseFiles = false; picker.canChooseDirectories = true
            picker.directoryURL = snapshots; picker.message = "选择要恢复的快照"
            guard picker.runModal() == .OK, let source = picker.url else { return }
            let target = NSSavePanel()
            target.title = "指定新目录名称"; target.nameFieldStringValue = "Workspace-Restored"
            target.directoryURL = folder.deletingLastPathComponent()
            guard target.runModal() == .OK, let destination = target.url else { return }
            guard !fm.fileExists(atPath: destination.path) else { alert("目标已存在", "请选择新目录。"); return }
            args = ["restore", source.path, "--destination", destination.path, "--apply"]
            confirmation = "从 \(source.path) 恢复到 \(destination.path)，保留原工作区。"
        case "恢复状态": args = ["recovery-readiness", "--snapshots", snapshots.path] + workspace
        case "健康检查": args = ["doctor", "--snapshots", snapshots.path, "--nas", nas, "--output", indexes.appendingPathComponent("Health/workspace-health.json").path] + workspace
        case "安全检查": args = ["security-audit"] + workspace
        case "提醒与告警": args = ["alerts"] + workspace
        default: return
        }
        if let message = confirmation {
            let dialog = NSAlert()
            dialog.messageText = name; dialog.informativeText = message
            dialog.addButton(withTitle: "取消"); dialog.addButton(withTitle: "继续")
            guard dialog.runModal() == .alertSecondButtonReturn else { return }
        }
        let command = args
        whenIdle { [weak self] in
            guard let self, !self.center.busy, URL(fileURLWithPath: self.computer, isDirectory: true) == folder else { return }
            self.center.showingResult = true
            self.center.busy = true; self.center.title = name
            self.center.output = "正在执行…"
            let resource = self.root.path
            DispatchQueue.global(qos: .userInitiated).async {
                let process = Process(), pipe = Pipe()
                process.executableURL = Bundle.main.bundleURL.appendingPathComponent("Contents/MacOS/WorkspaceOSHelper")
                process.arguments = ["cli"] + command
                var env = ProcessInfo.processInfo.environment
                env["WORKSPACE_OS_ROOT"] = resource
                process.environment = env
                process.standardOutput = pipe; process.standardError = pipe
                let result: (Bool, String)
                do {
                    try process.run()
                    let data = pipe.fileHandleForReading.readDataToEndOfFile()
                    process.waitUntilExit()
                    var text = String(decoding: data, as: UTF8.self)
                    if name == "搜索", let json = try? JSONSerialization.jsonObject(with: data) as? [String: Any],
                       let rows = json["results"] as? [[String: Any]] {
                        text = rows.isEmpty ? "没有匹配的文件。" : rows.compactMap { $0["path"] as? String }.joined(separator: "\n\n")
                    }
                    result = (process.terminationStatus == 0, text)
                } catch { result = (false, error.localizedDescription) }
                DispatchQueue.main.async {
                    self.center.title = name + (result.0 ? " · 已完成" : " · 失败")
                    self.center.output = result.1
                    self.center.busy = false
                }
            }
        }
    }
    @objc func openLogs() { NSWorkspace.shared.open(fm.homeDirectoryForCurrentUser.appendingPathComponent("Library/Logs/WorkspaceOS")) }
    @objc func help() {
        showLocalView()
        web.evaluateJavaScript("document.querySelector('[data-page=usage]').click()")
    }
    @objc func about() { alert("Workspace OS \(appVersion) · Mac", "NEXUS 原生单入口\n本机内置 Python 服务 · 手动传输\n定时推送可在 Hub 菜单配置。") }
    func alert(_ title: String, _ message: String) {
        let dialog = NSAlert(); dialog.messageText = title; dialog.informativeText = message; dialog.runModal()
    }
    func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows flag: Bool) -> Bool {
        window.makeKeyAndOrderFront(nil); return true
    }
    func applicationShouldTerminate(_ sender: NSApplication) -> NSApplication.TerminateReply {
        if hubBusy {
            alert("Hub 正在处理", "请等待当前操作完成后再退出。")
            return .terminateCancel
        }
        if center.busy {
            alert("高级工具仍在运行", "请等待控制中心的任务结束后再退出。")
            return .terminateCancel
        }
        requestJobs { [weak self] active in
            guard let self = self else { sender.reply(toApplicationShouldTerminate: true); return }
            if active == true {
                self.alert("传输仍在进行", "请等待任务完成后再退出。关闭窗口不会中断任务。")
                sender.reply(toApplicationShouldTerminate: false)
            } else if active == nil {
                self.alert("尚未确认任务状态", "请等待服务就绪后再退出，避免中断文件传输。")
                sender.reply(toApplicationShouldTerminate: false)
            } else {
                self.generation = UUID(); self.backend?.terminate()
                sender.reply(toApplicationShouldTerminate: true)
            }
        }
        return .terminateLater
    }
    func webView(_ webView: WKWebView, decidePolicyFor action: WKNavigationAction, decisionHandler: @escaping (WKNavigationActionPolicy) -> Void) {
        guard let url = action.request.url else { decisionHandler(.cancel); return }
        if webView === hubWeb {
            guard let origin = hubOrigin, sameHub(url, origin) else {
                if action.navigationType == .linkActivated && ["https", "http"].contains(url.scheme ?? "") {
                    NSWorkspace.shared.open(url)
                }
                decisionHandler(.cancel)
                return
            }
            decisionHandler(.allow)
            return
        }
        if action.shouldPerformDownload { decisionHandler(.download); return }
        if url.scheme == "http", url.host == "127.0.0.1", url.port == baseURL?.port {
            decisionHandler(.allow)
        } else {
            if ["https", "http"].contains(url.scheme ?? ""), action.navigationType == .linkActivated {
                NSWorkspace.shared.open(url)
            }
            decisionHandler(.cancel)
        }
    }
    func webView(_ webView: WKWebView, didFailProvisionalNavigation navigation: WKNavigation!, withError error: Error) {
        if webView === hubWeb {
            if let current = hubNavigation, navigation === current { hubFailure(error.localizedDescription) }
            return
        }
        sections.message = "页面加载失败 · 可重新启动本地服务"
    }
    func webView(_ webView: WKWebView, runJavaScriptAlertPanelWithMessage message: String, initiatedByFrame frame: WKFrameInfo, completionHandler: @escaping () -> Void) {
        alert("NEXUS", message); completionHandler()
    }
    func webView(_ webView: WKWebView, runJavaScriptConfirmPanelWithMessage message: String, initiatedByFrame frame: WKFrameInfo, completionHandler: @escaping (Bool) -> Void) {
        let dialog = NSAlert(); dialog.messageText = "确认操作"; dialog.informativeText = message
        dialog.addButton(withTitle: "取消"); dialog.addButton(withTitle: "确认")
        completionHandler(dialog.runModal() == .alertSecondButtonReturn)
    }
    func webView(_ webView: WKWebView, navigationAction: WKNavigationAction, didBecome download: WKDownload) { download.delegate = self }
    func download(_ download: WKDownload, decideDestinationUsing response: URLResponse, suggestedFilename: String, completionHandler: @escaping (URL?) -> Void) {
        let panel = NSSavePanel(); panel.nameFieldStringValue = suggestedFilename
        panel.beginSheetModal(for: window) { result in completionHandler(result == .OK ? panel.url : nil) }
    }
    func download(_ download: WKDownload, didFailWithError error: Error, resumeData: Data?) { alert("导出失败", error.localizedDescription) }
}

let app = NSApplication.shared
let delegate = WorkspaceApp()
app.setActivationPolicy(.regular)
app.delegate = delegate
app.run()
