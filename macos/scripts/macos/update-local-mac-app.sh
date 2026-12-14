#!/bin/zsh
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
BUILD_OUT="$(mktemp -d "${TMPDIR:-/tmp}/workspace-os-build.XXXXXX")"
rm -rf "$BUILD_OUT"

cleanup() {
  rm -rf "$BUILD_OUT"
}
trap cleanup EXIT

echo "==> 1. 构建新版 Workspace OS.app (v2.0.7)..."
zsh "$ROOT/scripts/macos/build-native-app.sh" "$BUILD_OUT"

NEW_APP="$BUILD_OUT/Workspace OS.app"
TARGET_APP="/Applications/Workspace OS.app"
BACKUP_APP="/Applications/Workspace OS.app.bak.$(date +%Y%m%d-%H%M%S)"

if [[ ! -d "$NEW_APP" ]]; then
  echo "构建产物不存在：$NEW_APP" >&2
  exit 1
fi

echo "==> 2. 停止正在运行的 Workspace OS..."
pkill -x "WorkspaceOS" >/dev/null 2>&1 || true
sleep 1

echo "==> 3. 替换安装至 $TARGET_APP..."
if [[ -d "$TARGET_APP" ]]; then
  mv "$TARGET_APP" "$BACKUP_APP"
fi

if ditto "$NEW_APP" "$TARGET_APP"; then
  rm -rf "$BACKUP_APP" 2>/dev/null || true
else
  echo "替换失败，正在回滚旧版本..." >&2
  rm -rf "$TARGET_APP" 2>/dev/null || true
  if [[ -d "$BACKUP_APP" ]]; then
    mv "$BACKUP_APP" "$TARGET_APP"
  fi
  exit 1
fi

xattr -dr com.apple.quarantine "$TARGET_APP" >/dev/null 2>&1 || true

echo "==> 4. 启动新版 Workspace OS.app..."
open "$TARGET_APP"
echo "完成：已更新并启动 $TARGET_APP"
