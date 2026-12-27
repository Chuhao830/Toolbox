#!/usr/bin/env bash
# ============================================================================
# 工具箱 Toolbox v1.5.10 —— Linux/macOS 交叉发布 win-x64 全部交付物
# 用法：bash build.sh
# 前提：已安装 .NET 8 SDK（https://dotnet.microsoft.com/download/dotnet/8.0）
# 产物（脚本所在目录）：
#   工具箱_v1.5.10.exe                 单文件自包含（约 64MB，免解压直接双击）
#   工具箱_v1.5.10_免解压便携版.zip     文件夹版（零系统盘临时解压，约 60MB）
#   工具箱_v1.5.10_源码.zip            源码 + 文档 + 打包脚本
# ============================================================================
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJ="$ROOT/CAPToolbox"
VER=1.6.8
NAME="工具箱_v${VER}"
# 构建标记：只写进 exe 的「详细信息 → 产品版本」，界面与版本号都不动，用来分辨同一版的不同构建
BUILDTAG="${VER}+build.$(date +%y%m%d-%H%M)"
export TOOLBOX_BUILDTAG="$BUILDTAG"

export PATH="$HOME/.dotnet:$PATH"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
export DOTNET_NOLOGO=1
export DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=1

command -v zip >/dev/null 2>&1 || { echo "缺少 zip 命令，请先安装（如 apt-get install zip）"; exit 1; }

rm -rf "$ROOT/.build"
mkdir -p "$ROOT/.build/single" "$ROOT/.build/folder"

echo "==> [1/4] 单文件自包含发布 win-x64 ..."
dotnet publish "$PROJ/CAPToolbox.csproj" -c Release -r win-x64 --self-contained true \
  -p:PublishSingleFile=true \
  -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:EnableCompressionInSingleFile=true \
  -p:InformationalVersion="$BUILDTAG" -p:IncludeSourceRevisionInInformationalVersion=false -o "$ROOT/.build/single" -v q

echo "==> [2/4] 文件夹版自包含发布 win-x64（不写 %TEMP% 解压缓存）..."
dotnet publish "$PROJ/CAPToolbox.csproj" -c Release -r win-x64 --self-contained true \
  -p:PublishSingleFile=false \
  -p:InformationalVersion="$BUILDTAG" -p:IncludeSourceRevisionInInformationalVersion=false -o "$ROOT/.build/folder" -v q

echo "==> [3/4] 组装便携文件夹 + 单文件 exe ..."
STAGE="$ROOT/.build/$NAME"
mkdir -p "$STAGE"
cp -a "$ROOT/.build/folder/." "$STAGE/"
# apphost 改名不影响加载同目录 Toolbox.dll（嵌入的是程序集名 Toolbox）
mv "$STAGE/Toolbox.exe" "$STAGE/工具箱.exe"
cp "$STAGE/工具箱.exe" "$STAGE/工具箱_诊断.exe"
cp "$STAGE/工具箱.exe" "$STAGE/Toolbox_diag.exe"   # 英文名副本，供纯 ASCII 的 bat 调用
cp "$ROOT/packaging/诊断-打不开请双击我.bat" "$STAGE/"
cp "$ROOT/packaging/打不开请先看我.txt" "$STAGE/"
cp "$ROOT/README.md" "$STAGE/README.md"
cp "$ROOT/.build/single/Toolbox.exe" "$ROOT/${NAME}.exe"
# 必须先用 rm 删掉旧包：zip -r 是"更新"语义，源里已删掉的文件会残留在旧条目里，
# 体积怎么优化都不会变小（本轮就踩到过：目录从 147MB 减到 97MB，zip 还停在 65MB）。
rm -f "$ROOT/${NAME}_免解压便携版.zip"
( cd "$ROOT/.build" && zip -qr "$ROOT/${NAME}_免解压便携版.zip" "$NAME" )

echo "==> [4/5] .NET Framework 4.8 小体积版（单 exe 约 900KB，Win7 SP1 及以上可用）..."
dotnet build "$ROOT/CAPToolbox48/CAPToolbox48.csproj" -c Release -v q
cp "$ROOT/CAPToolbox48/bin/Release/net48/Toolbox.exe" "$ROOT/${NAME}_net48.exe"
ls -l "$ROOT/${NAME}_net48.exe"

echo "==> [5/5] 打包源码 zip（排除 bin/obj/.build 与二进制）..."
SRC="$ROOT/.build/src/${NAME}_源码"
mkdir -p "$SRC"
if command -v rsync >/dev/null 2>&1; then
  rsync -a --exclude='bin/' --exclude='obj/' "$ROOT/CAPToolbox/" "$SRC/CAPToolbox/"
else
  cp -a "$ROOT/CAPToolbox" "$SRC/CAPToolbox"
  rm -rf "$SRC/CAPToolbox/bin" "$SRC/CAPToolbox/obj"
fi
cp -a "$ROOT/packaging" "$SRC/"
cp -a "$ROOT/docs" "$SRC/"
if [ -d "$ROOT/tests" ]; then
  if command -v rsync >/dev/null 2>&1; then
    rsync -a --exclude='bin/' --exclude='obj/' "$ROOT/tests/" "$SRC/tests/"
  else
    cp -a "$ROOT/tests" "$SRC/"
    find "$SRC/tests" -type d \( -name bin -o -name obj \) -prune -exec rm -rf {} + 2>/dev/null || true
  fi
fi
[ -d "$ROOT/.github" ] && cp -a "$ROOT/.github" "$SRC/"
cp "$ROOT/README.md" "$ROOT/build.ps1" "$ROOT/build.sh" "$ROOT/.gitignore" "$SRC/"
rm -f "$ROOT/${NAME}_源码.zip"
( cd "$ROOT/.build/src" && zip -qr "$ROOT/${NAME}_源码.zip" "${NAME}_源码" )

echo ""
echo "==> 全部完成，产物："
ls -lh "$ROOT/${NAME}.exe" "$ROOT/${NAME}_免解压便携版.zip" "$ROOT/${NAME}_源码.zip"
