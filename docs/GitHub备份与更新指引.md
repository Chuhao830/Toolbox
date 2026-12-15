# GitHub 备份与后续更新指引 / GitHub Backup & Update Guide

> 仓库：**https://github.com/Chuhao830/Toolbox**（公开）
> 最新 Release：**https://github.com/Chuhao830/Toolbox/releases/tag/v1.2.1**
> 版本规则：`v1.0.1 → v1.1.1 → v1.2.1 → v1.3.1`（主版本 1 不变，次版本每次 +1，修订位固定 1）。

本仓库为「工具箱 / Toolbox」（原 CAPToolbox 增强重写版）的**干净源码仓库**：仅含源码、文档、效果图与打包脚本；
约 64MB 的 exe / 便携 zip 不入库，统一通过 **GitHub Releases 附件**分发。

---

## 一、下载成品（Release 直链）/ Download

- Release 页面：<https://github.com/Chuhao830/Toolbox/releases/tag/v1.2.1>
- 单文件免安装版（约 64MB，双击即用）：
  <https://github.com/Chuhao830/Toolbox/releases/download/v1.2.1/Toolbox_v1.2.1.exe>
- 免解压便携文件夹版 zip（约 60MB，零系统盘临时解压，推荐）：
  <https://github.com/Chuhao830/Toolbox/releases/download/v1.2.1/Toolbox_v1.2.1_portable.zip>
- 源码 zip：
  <https://github.com/Chuhao830/Toolbox/releases/download/v1.2.1/Toolbox_v1.2.1_src.zip>

> 若直链下载慢，可在 Release 页面右键“另存为”，或使用网盘/附件镜像（见交付说明）。

---

## 二、首次克隆 / 推送（中文）

```bash
# 1) 克隆（或在本目录 git init 后关联）
git clone https://github.com/Chuhao830/Toolbox.git
cd Toolbox

# 2) 以后改完代码提交
git add -A
git commit -m "feat: 说明本次改动"
git push origin main
```

若提示登录，用 GitHub Personal Access Token（勾选 `repo` 权限）当密码；
或安装 GitHub CLI 后执行 `gh auth login`。

### 用 gh 直接发 Release（推荐）

```bash
# 先在本地用 build.sh / build.ps1 产出三个文件，然后：
gh release create v1.2.1 \
  工具箱_v1.2.1.exe \
  工具箱_v1.2.1_免解压便携版.zip \
  工具箱_v1.2.1_源码.zip \
  --title "工具箱 v1.2.1" \
  --notes-file docs/ReleaseNotes_v1.2.1.md
```

---

## 三、如何重新构建 / Build

- **Windows**：安装 .NET 8 SDK 后，右键 `build.ps1` →“使用 PowerShell 运行”，自动产出单文件 exe、文件夹便携 zip、源码 zip。
- **Linux/macOS（交叉编译 win-x64）**：`bash build.sh`（需 `zip`、`rsync`，.NET 8 SDK）。

改版本号需同步 `CAPToolbox/CAPToolbox.csproj` 的 `Version`、`AssemblyVersion`、`FileVersion`；
窗口标题与“设置→关于”会自动读取程序集版本，无需改代码。

---

## 四、跟进原 CAP 工具箱（captools.cn）更新

原版「CAP 工具箱」是 UG/NX 外挂套件，三个小工具（公差查询 / 螺纹工具 / 质量计算）**源码未公开**。
本项目依据下列**公开标准独立重写**，数据全部内嵌、可自行核对：

- 公差：GB/T 1800.1-2020 / ISO 286-1（`CAPToolbox/ToleranceEngine.cs`）
- 螺纹：GB/T 196/197、GB/T 7307/7306、GB/T 5796、GB/T 24425.5、ISO 228/7-1、ASME B1.1/B1.20.1/B1.8、IEC 60061（`CAPToolbox/ThreadData.cs`）
- 材料密度：`CAPToolbox/MaterialData.cs`（来源见 `README.md` 数据来源一节）

跟进原作者更新时：
1. 打开官网 <https://captools.cn> 与 <https://capful.cn>，记录新版本号与更新日志。
2. 若原版新增螺纹规格 / 公差代号 / 材料，直接改对应数据文件，再用 `build.sh` / `build.ps1` 重新发布。
3. 公差数值可用 GB/T 1800.1-2020 官方文本核对；攻牙底孔以《螺絲攻牙鑽孔徑對照表》为准；
   数据多方核对过程与修正清单见 `docs/数据核对报告_v1.2.1.md`。

---

## 五、版本演进 / Changelog

- **v1.0.1**：三标签单窗口首版；修复启动布局崩溃；提供诊断版与启动日志。
- **v1.1.1**：按原版重做公差 / 螺纹 / 质量三页 UI；全类别螺纹数据补全（432 规格 + 47 牙套）；改名「工具箱 / Toolbox」。
- **v1.2.1**：按定稿效果图全面重做视觉（CAP 青绿配色、强选中对比、矢量螺栓图标、推荐底孔面板、等轴测质量图）；新增「设置」页（圆角跟随系统 Win10 直角 / Win11 圆角、5 主题色、托盘方案 B、便携配置）；修正 7 个公差硬错误与螺纹口径问题，补 34 条大规格底孔，材料扩至 48 项；数据回归 42/42 通过。

---

## English

- Repo: <https://github.com/Chuhao830/Toolbox>
- Release v1.2.1: <https://github.com/Chuhao830/Toolbox/releases/tag/v1.2.1>
- Build on Windows with `build.ps1`, or cross-build win-x64 on Linux/macOS with `bash build.sh`.
- Versioning: `v1.0.1 → v1.1.1 → v1.2.1 → v1.3.1` (minor +1, patch fixed at 1).
- Data is independently re-implemented from public standards (GB/T, ISO, ASME, IEC); see `docs/数据核对报告_v1.2.1.md` for the multi-source verification log.
