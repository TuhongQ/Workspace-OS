# Workspace OS · macOS 2.1.2

2026-12-15 · Apple Silicon · macOS 13 及以上

这次提交包含 macOS 客户端源码、自动化测试和界面参考图。首页下载栏仍指向此前发布的安装包。本次没有发布新的 GitHub Release。

![macOS 2.1.2 主导航与控制中心，使用示例工作区渲染](macos-2.1.2.png)

## 使用变化

- **主导航**　文件与 NAS、分布式中心、控制中心在同一窗口切换。左侧保留图标和文字，右侧集中放置文件夹、NAS、推送和设置快捷操作。
- **控制中心**　搜索框移到右上角。文件整理、备份与恢复、检查与维护各有四个操作。选择操作后显示结果，返回工具后可重看上次结果。整理、创建快照和恢复前需要确认，恢复目标须为新目录。
- **文件与 NAS**　侧栏支持悬停展开和固定。容量独立刷新，区分已连接但容量不可读与连接待确认。点击刷新目录后并行扫描并显示进度。保留旧工作区索引、知识库和日志路径。
- **Hub 联邦**　填写服务根地址，无 PIN 时可留空 Token。测试连接使用 `GET /api/workspace/members`。预览仅在本机统计，确认后才向 `POST /api/workspace/push-index` 发送索引。定时推送默认关闭，启用时立即执行一次，之后在登录时及每日 08:30 运行。
- **兼容修复**　读取 Hub 配置或只修改设备名时不再解析空工作区路径。原生客户端优先使用 Homebrew Python，保留内置后端及失败诊断信息。

## 构建与验证

从仓库根目录运行以下命令。原生构建需要 Xcode 工具链及 PyInstaller，具体路径见[构建脚本](../../macos/scripts/macos/build-native-app.sh)。

```sh
(cd macos && python3 -B -m unittest discover -s tests)
node macos/tests/dashboard_frontend.test.cjs
/bin/zsh macos/scripts/macos/build-native-app.sh "$(mktemp -d)/payload"
```

本次 Python 测试通过 110 项、跳过 4 项，前端测试通过。已检查两种窗口尺寸的原生渲染及本地覆盖安装包内容。Hub 请求流程已用模拟服务验证，飞牛局域网实机推送和定时执行仍需复测。

## Windows 下一版适配清单

以本页截图和 [SwiftUI 实现](../../macos/scripts/macos/WorkspaceApp.swift) 为参考，在 [WPF 主窗口](../../windows/native/WorkspaceOS.IntegratedHost/MainWindow.xaml) 和[交互逻辑](../../windows/native/WorkspaceOS.IntegratedHost/MainWindow.xaml.cs) 中核对以下项目。保留已有 WebView2、SMB、凭据管理和计划任务逻辑。

- [ ] 顶部三入口等高，主按钮参考宽 130–150、高 44 DIP，图标配文字。选中项用薄荷绿底和深色文字，次级操作集中靠右，保留悬停提示、焦点和键盘操作。
- [ ] 控制中心留在主窗口，按截图顺序排布三列，每项提供图标、标题和用途说明。路径入口在 Windows 中打开资源管理器。搜索在顶部，连接与设置置于底部。
- [ ] 背景、分组面板、强调色分别参考 `#0C1119`、`#151D29`、`#63E2C2`。备份和维护分别用蓝色与淡紫色区分，使用 Windows 原生等义图标。
- [ ] 运行任务时禁止重复触发。跨页切换后保留进度与结果，支持复制错误信息。预览不得移动文件，恢复不得覆盖原资料。
- [ ] 测试 900 × 620、1280 × 850 窗口和 100%、125%、150% 缩放。长路径中间省略，窄窗口优先保留主入口，底部操作可滚动访问。
- [ ] 回归无 Token 探活、空工作区配置、推送预览、成员回读、NAS 容量查询失败及新旧目录兼容。Windows 独立维护版本号和安装包。

本清单供 Windows 后续开发使用，本次未修改 Windows 客户端。
