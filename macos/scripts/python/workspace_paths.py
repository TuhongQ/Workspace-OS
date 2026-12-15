"""Canonical Workspace OS 2026 directory profile."""
from __future__ import annotations

from dataclasses import dataclass
from pathlib import Path

LEGACY_LAYOUT = {
    "00_Inbox": ["Downloads", "WeChat", "Email", "AirDrop", "Mobile", "ToSort", "Quarantine"],
    "01_Projects": ["Work", "Work/Active", "Work/Paused", "Work/Completed",
                    "Personal", "Personal/Active", "Personal/Paused", "Personal/Completed"],
    "02_Knowledge": ["Programming", "AI", "Automation", "Video", "NAS", "Devices", "Workflows", "Notes"],
    "03_Assets": ["Video", "Images", "Audio", "Fonts", "Icons", "Templates", "Stock", "Brand"],
    "04_AI": ["Prompts", "Workflows", "Agents", "Models", "Datasets", "Generated", "Conversations", "Evaluations"],
    "05_Media": ["YouTube", "Bilibili", "Douyin", "Xiaohongshu", "Courses", "ProductDemo", "Internal"],
    "06_Release": ["Apps", "Installers", "Documents", "Videos", "Packages", "Checksums"],
    "07_Admin": ["Contracts", "Finance", "Licenses", "Devices", "Accounts", "Certificates", "Private"],
    "08_Indexes": ["ProjectIndex", "AssetIndex", "ReleaseIndex", "DeviceIndex", "ArchiveIndex"],
    "09_Templates": ["Project", "Document", "Media", "AI", "README"],
    "99_Archive": ["Projects", "Assets", "Releases", "Legacy", "ByYear"],
}

MODERN_LAYOUT = {
    "00_Inbox": ["Mobile", "ToSort"],
    "01_Projects": ["Work", "Work/Active", "Work/Paused", "Work/Completed",
                    "Personal", "Personal/Active", "Personal/Paused", "Personal/Completed"],
    "02_The-Wisdom-Playbook": ["21_LifeAtlas", "22_Knowledge", "23_Assets"],
    "03_Files": ["视频照片", "工具软件"],
    "09_System": ["Backups", "Bridge-Core", "Copilot-Prompts", "LifeOS",
                   "Repository-Maintenance", "RuntimeLogs", "SystemLog"],
    "99_Archive": [],
}


def is_modern_workspace(root: str | Path) -> bool:
    path = Path(root).expanduser()
    return (path / "02_The-Wisdom-Playbook").is_dir() and (path / "09_System").is_dir()


def layout_for(root: str | Path) -> dict[str, list[str]]:
    return MODERN_LAYOUT if is_modern_workspace(root) else LEGACY_LAYOUT


@dataclass(frozen=True)
class WorkspacePaths:
    root: Path
    modern: bool = True

    @property
    def system(self) -> Path:
        return self.root / "09_System" if self.modern else self.root / "07_Admin" / "WorkspaceOS"

    @property
    def indexes(self) -> Path:
        if not self.modern:
            return self.root / "08_Indexes"
        return self.system / "RuntimeLogs" / "WorkspaceOS" / "Indexes"

    @property
    def logs(self) -> Path:
        if not self.modern:
            return self.system / "logs"
        return self.system / "SystemLog" / "WorkspaceOS"

    @property
    def backups(self) -> Path:
        return self.system / "Backups" / "WorkspaceOS" if self.modern else self.system

    @property
    def knowledge(self) -> Path:
        if not self.modern:
            return self.root / "02_Knowledge" / "ObsidianVault"
        return self.root / "02_The-Wisdom-Playbook" / "22_Knowledge"


def paths_for(root: str | Path) -> WorkspacePaths:
    path = Path(root).expanduser().resolve()
    return WorkspacePaths(path, is_modern_workspace(path))
