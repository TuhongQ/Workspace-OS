# 分布式 Workspace 联邦索引协议（LAN NAS Hub 对接）

当多台设备（台式机、笔记本、Mac、NAS）各自维护一套标准同构根目录（`00_Inbox` ～ `99_Archive`）但存放不同文件子集时，**Workspace OS 2.0** 通过 `hub_sync.py` 将本地目录树与文件元数据摘要推送到 **LAN NAS Hub**，实现中心合并视图、离线位置检索与跨设备差异对比。

- **零第三方依赖**：仅使用 Python 3.11+ 标准库（`urllib.request`、`gzip`、`hashlib`、`json`）。
- **只上传索引不上文件正文**：不遵循符号链接/重解析点，默认排除 `.git`、`.DS_Store`、`._*`、`$RECYCLE.BIN`、`08_Indexes`、`09_System`。
- **凭据安全隔离**：配置与 Token 仅保存在用户本机配置目录（Windows 为 `%LOCALAPPDATA%\WorkspaceOS\hub-config.json`，macOS 为 `~/Library/Application Support/WorkspaceOS/hub-config.json`，Linux 为 `~/.config/workspace-os/hub-config.json`），绝不写入仓库或 Workspace 目录。

---

## CLI 命令

### 1. 保存 / 查看中心连接配置
```powershell
python macos/scripts/python/workspace_cli.py hub-config `
  --hub-url "http://192.168.1.98:8765" `
  --device-name "TUHOME" `
  --workspace "D:\Workspace"
```
查看当前配置（Token 自动脱敏）：
```powershell
python macos/scripts/python/workspace_cli.py hub-config
```

### 2. 扫描本地 Workspace 并推送索引
先预览扫描统计与压缩前后体积（不联网）：
```powershell
python macos/scripts/python/workspace_cli.py hub-push --workspace "D:\Workspace" --dry-run
```
实际推送（自动 `gzip` 压缩发送至 `POST /api/workspace/push-index`）：
```powershell
python macos/scripts/python/workspace_cli.py hub-push --workspace "D:\Workspace"
```
如需同时校验每个文件的 SHA-256，可追加 `--include-hash`。

### 3. 从中心检索跨设备文件位置与成员列表
```powershell
python macos/scripts/python/workspace_cli.py hub-locate "项目方案"
python macos/scripts/python/workspace_cli.py hub-members
```

---

## 平台快捷脚本

- **Windows PowerShell**：
  ```powershell
  .\windows\scripts\Sync-WorkspaceHubIndex.ps1 -Workspace "D:\Workspace" -HubUrl "http://192.168.1.98:8765" -DryRun
  .\windows\scripts\Sync-WorkspaceHubIndex.ps1 -Workspace "D:\Workspace" -HubUrl "http://192.168.1.98:8765"
  ```
- **macOS / Linux**：
  ```bash
  bash macos/scripts/macos/push-hub-index.sh --workspace "$HOME/Workspace" --hub-url "http://192.168.1.98:8765"
  ```

---

## 协议接口约定（`schema_version: "2.0"`）

| 接口 | 方法 | 说明 |
|---|---|---|
| `/api/workspace/push-index` | `POST` | 接收 gzip/plain JSON 索引载荷（含 `member_id`、`device_name`、`platform`、`workspace_root`、`directories`、`files`、`categories_summary`） |
| `/api/workspace/members` | `GET` | 返回已注册分布式设备列表与统计 |
| `/api/workspace/search` | `GET` | 支持 `q`、`member_id`、`category`、`limit` 跨设备定位文件 |

---

相关文档：[各平台 App 升级说明](releases/platform-upgrade-guide.md)
