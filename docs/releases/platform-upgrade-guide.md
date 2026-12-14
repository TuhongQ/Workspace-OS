# 各平台 App 对接分布式 Workspace 中心升级说明

本文档用于指导 **Windows / macOS / Android / iPad** 四个客户端 App 逐步更新，使所有设备上的客户端都能接入 **LAN NAS Hub 分布式 Workspace 联邦索引中心**。

---

## 1. 当前各端同步状态总览

| 端 / 模块 | 当前状态 | 当前版本 / 基线 | 建议升级目标版本 | 说明 |
|---|---|---|---|---|
| **Python 共用内核 & CLI** | ✅ 已更新（`hub_sync.py` / `workspace_cli.py`） | commit `711194a` | - | 已支持 `hub-config`、`hub-push`、`hub-locate`、`hub-members` |
| **Windows / macOS CLI 脚本** | ✅ 已更新 | `Sync-WorkspaceHubIndex.ps1` / `push-hub-index.sh` | - | 拉取最新源码即可直接运行 |
| **Windows 桌面软件** | ✅ 已更新 (`windows-v2.2.1`) | `2.2.1` | `windows-v2.2.1` | 已在 WPF 集成主机与控制中心接入分布式中心、定时推送、并行扫描与 Obsidian Atelier UI |
| **macOS 桌面 App** | ✅ 源码已更新 (`macos-v2.0.7`，待本机打包) | `2.0.7` | `macos-v2.0.7` | 已补充 Hub 联邦设置/推送索引/打开中心及 Obsidian Atelier 界面；在 Mac 运行 `update-local-mac-app.sh` 即可本地编译更新 |
| **Android 手机端** | ⏳ 待更新 APK | `0.5.4` | `android-v0.5.5` | 需新增中心 API 客户端，实现跨设备文件定位与合并目录查看 |
| **iPad 端** | ⏳ 待更新 IPA | `1.0.0-preview.1` | `ipad-v1.0.1-preview.1` | 需在 SwiftUI 预览版新增中心网页入口或原生只读检索页 |

---

## 2. 统一联邦协议与安全边界（所有端共用）

### 2.1 中心服务端接口约定（`schema_version: "2.0"`）

中心基准地址示例：`http://<HUB_IP>:8765`（局域网或 ZeroTier 组网 IP）。

| 接口 | 方法 | 用途 | 关键参数 / 载荷 |
|---|---|---|---|
| `/api/workspace/push-index` | `POST` | 上传设备本地索引（支持 `Content-Encoding: gzip`） | `schema_version`, `member_id`, `device_name`, `platform`, `workspace_root`, `directories[]`, `files[]`, `categories_summary` |
| `/api/workspace/members` | `GET` | 列出已接入设备及统计摘要 | 返回 `members[]`, `count` |
| `/api/workspace/tree` | `GET` | 获取合并目录树（Union Tree） | `path`, `member_id`, `filter_mode` (`all` / `single` / `diff`) |
| `/api/workspace/search` | `GET` | 跨设备检索文件分布位置 | `q`, `member_id`, `category`, `filter_mode`, `limit` |
| `/api/workspace/diff` | `GET` | 两端对比或全网单副本/差异汇总 | `left`, `right`, `category`, `limit` |
| `/api/workspace/sync-file` | `POST` | 在线挂载节点间单文件安全复制 | `rel_path`, `source_member_id`, `target_member_id`, `allow_overwrite`（默认 `false`） |

### 2.2 鉴权与凭据保存原则
- 中心未开启 Web PIN 锁时，局域网内免密调用上述 `/api/workspace/*` 接口；如客户端显式附带 `Authorization: Bearer <token>`（或在中心开启了 PIN 保护），中心将严格校验 Bearer API Token。
- **凭据只存本机受保护存储**：
  - Windows：`%LOCALAPPDATA%\WorkspaceOS\hub-config.json`（不进仓库、不进 Workspace 目录）。
  - macOS：`~/Library/Application Support/WorkspaceOS/hub-config.json`（权限 `0600`）或 macOS Keychain。
  - Android：复用现有 `SecureSettings.kt`（Android Keystore AES-GCM 加密保存 Hub URL 与 Token）。
  - iPad：macOS/iOS Keychain，严禁写入代码或公共目录。

### 2.3 安全红线
1. 所有设备严格共用同构目录（`00_Inbox` ～ `99_Archive`）。
2. 扫描索引时 **不跟随符号链接 / Windows 重解析点**，默认排除 `.git`、`.DS_Store`、`._*`、`$RECYCLE.BIN`、`08_Indexes`、`09_System`。
3. 所有端遵循 **默认不自动同步、不静默覆盖、不自动删除**；执行跨设备复制前必须由用户确认，遇同名冲突禁止静默覆盖。

---

## 3. 各平台 App 升级改造步骤

### 3.1 Windows 桌面端（目标：`windows-v2.2.1`）

**涉及源码**：
- `windows/native/WorkspaceOS.IntegratedHost/MainWindow.xaml`
- `windows/native/WorkspaceOS.IntegratedHost/MainWindow.xaml.cs`
- `windows/scripts/WorkspaceOS-ControlCenter-WPF.ps1`（同步更新 `macos/scripts/windows/WorkspaceOS-ControlCenter-WPF.ps1`）
- `windows/scripts/Register-WorkspaceOSMaintenance.ps1`（同步更新 `macos/scripts/windows/Register-WorkspaceOSMaintenance.ps1`）
- 已有脚本依赖：`windows/scripts/Sync-WorkspaceHubIndex.ps1`、`macos/scripts/python/hub_sync.py`

**改造清单**：
1. 在桌面控制中心新增 **「中心设置」** 弹窗：输入 `Hub URL`、`设备名称`、`Workspace 路径`、可选 `Bearer Token`，调用 `workspace_cli.py hub-config` 保存到本地 `%LOCALAPPDATA%\WorkspaceOS\hub-config.json`。
2. 在控制中心主操作区新增 **「推送索引到中心」** 按钮（默认先支持 `--dry-run` 预览，确认后执行 `Sync-WorkspaceHubIndex.ps1`）。
3. 在 `MainWindow`（WebView2 集成主机）增加 **「分布式中心」** 标签页：可一键切换打开 `http://<HUB_IP>:8765` 的分布式工作区视图，与本地 NEXUS 看板互补。
4. 在 `Register-WorkspaceOSMaintenance.ps1` 中增加可选开关，支持注册每日/登录时自动运行 `Sync-WorkspaceHubIndex.ps1` 的 Windows 计划任务（只推索引、不改文件）。

**构建与验收**：
- 更新 `windows/scripts/` 时同步镜像到 `macos/scripts/windows/`，保持相对路径兼容。
- 验收测试：`Sync-WorkspaceHubIndex.ps1 -DryRun` 与实推成功、PowerShell 全部脚本通过 AST 解析、WPF 主程序可在干净目录启动并读写 `%LOCALAPPDATA%\WorkspaceOS\hub-config.json`、卸载/重装不覆盖用户数据。
- 按 `docs/releases/README.md` 打包 Draft Release，生成 `.sha256` 并记录未签名状态。

---

### 3.2 macOS 桌面端（目标：`macos-v2.0.7`）

**涉及源码**：
- `macos/scripts/macos/WorkspaceApp.swift`
- `macos/scripts/macos/workspace_os_control_center.py`
- `macos/scripts/macos/build-native-app.sh` / `build-standalone-app.sh`
- 已有脚本依赖：`macos/scripts/macos/push-hub-index.sh`、`macos/scripts/python/hub_sync.py`

**改造清单**：
1. 确保打包脚本（`build-native-app.sh` 与 `build-standalone-app.sh`）将最新的 `hub_sync.py` 与 `push-hub-index.sh` 完整打入 `.app/Contents/Resources/`。
2. 在 `WorkspaceApp.swift` / `workspace_os_control_center.py` 中增加 **「Hub 联邦设置」** 与 **「立即推送索引」** 菜单/按钮：调用 `workspace_cli.py hub-config` 与 `push-hub-index.sh`，并在界面显示上次推送时间、文件数和目标中心地址。
3. 增加 **「在浏览器打开分布式中心」** 快捷按钮，直接跳转到 `http://<HUB_IP>:8765`。
4. 可选：提供 LaunchAgent plist 模板（默认关闭，用户手动勾选后才安装定时推送）。

**构建与验收**：
- 在 macOS 执行：`python3 -m unittest discover -s macos/tests -p "test_*.py"`（重点通过 `test_hub_sync.py`）和 `bash macos/scripts/macos/build-native-app.sh`。
- 真机启动 `.app` 验证：`hub-config` 写入 `~/Library/Application Support/WorkspaceOS/hub-config.json`、推送中文路径不乱码、生成 `.dmg`/`.zip` 及 `SHA256SUMS.txt`。

---

### 3.3 Android 手机端（目标：`android-v0.5.5`）

**涉及源码**：
- `android/app/src/main/java/com/workspaceos/mobile/SecureSettings.kt`
- `android/app/src/main/java/com/workspaceos/mobile/WorkspaceViewModel.kt`
- `android/app/src/main/java/com/workspaceos/mobile/MainActivity.kt`
- `android/app/src/main/java/com/workspaceos/mobile/SmbRepository.kt`
- 新增建议：`android/app/src/main/java/com/workspaceos/mobile/HubApiRepository.kt`

**改造清单**：
1. 在 `SecureSettings.kt` 中扩展安全配置项：保存中心 `hubUrl`（如 `http://<HUB_IP>:8765`）及加密后的可选 `hubToken`（复用现有 Android Keystore AES-GCM 封装）。
2. 新增 `HubApiRepository.kt`（使用标准 `HttpURLConnection` 或项目现有 HTTP 客户端，避免引入过大依赖）：对接 `GET /api/workspace/members`、`GET /api/workspace/tree`、`GET /api/workspace/search`。
3. 在 `MainActivity.kt` 新增 **「全网索引」** Tab（沿用现有深色 NEXUS Material 3 风格）：
   - 展示全网所有设备状态卡与各设备文件统计；
   - 支持关键词搜索文件在哪些设备上（如「仅 TUHOME」「TUHOME + 群晖 · 一致」）；
   - 当命中当前已配置的 NAS SMB 连接档上的文件时，支持一键跳转到对应的 SMB 目录浏览或下载。
4. 保持现有 `09_System/SystemLog/WorkspaceOS/` 日志写入与双端目录浏览逻辑完全兼容。

**构建与验收**：
```bash
cd android
./gradlew :app:lintDebug :app:assembleDebug
# 准备好本地 keystore.properties 后构建签名包
./gradlew :app:assembleRelease
```
- 验收项：`lintDebug` 零报错、明文 Token 不落盘且不出现在 Logcat、弱网/离线时降级提示、在真机验证 ZeroTier 与局域网两种地址切换。

---

### 3.4 iPad 端（目标：`ipad-v1.0.1-preview.1`）

**涉及源码**：
- `ipad/Sources/WorkspacePad.swift`
- `ipad/Info.plist`
- `ipad/build.sh`

**改造清单**：
1. 在 `WorkspacePad.swift` 中新增只读「中心索引」页面（使用原生 `URLSession` + `Codable` 调用 `/api/workspace/members`、`GET /api/workspace/tree` 与 `GET /api/workspace/search`），并保留跳转 Safari / `WKWebView` 打开完整网页版中心控制台的入口。
2. Hub 地址与可选 Token 存入 Keychain 或显式只保留内存，不在公开配置中固化个人 IP；与 `docs/architecture/platforms.md` 一致，定位为轻量只读查看端。

**构建与验收**：
```bash
cd ipad
bash build.sh
```
- 验收项：检查 `arm64` / `iOS 16.5` 元数据与签名，在真机（TrollStore）确认局域网/ZeroTier 请求正常；若未完成真机验收，发布时仍标记为 `prerelease`。

---

## 4. 现阶段过渡配置指南（无需等待客户端发新包）

在各端新版 App 尚未打包前，所有设备今天即可按下面方式接入分布式工作区：
1. **NAS 与已挂载节点**（群晖、飞牛、小米 NAS、已挂 WebDAV 桥接的 PC）：直接在 `http://<HUB_IP>:8765` 的 **「🗂️ 分布式工作区 → + 绑定存储节点」** 绑定子路径并扫描，即可支持中心合并查看与端到端安全复制。
2. **其他 Windows / macOS / Linux 电脑**：拉取本仓库 `main` 最新代码后，运行一次 `hub-config`，以后执行 `hub-push`（或 `Sync-WorkspaceHubIndex.ps1` / `push-hub-index.sh`）推送索引。
3. **Android 手机与 iPad**：直接用浏览器访问 `http://<HUB_IP>:8765` 的 **「🗂️ 工作区」** 页面即可全网检索与查看设备分布。

---

## 5. 发布前通用检查清单（对齐 `docs/releases/README.md`）

- [ ] 对应平台的自动化测试或手动冒烟测试全部通过并记录边界。
- [ ] 检查无个人 `Workspace` 数据、无私密 IP/账号密码/Bearer Token、无签名私钥混入源码或压缩包。
- [ ] 使用独立平台 Tag（如 `windows-v2.2.1`、`macos-v2.0.7`、`android-v0.5.5`、`ipad-v1.0.1-preview.1`），先建 Draft Release 上传产物和 `.sha256` 校验，核对后再公开。
- [ ] 同步更新根目录 [README.md](../../README.md) 的平台下载表与版本号。
