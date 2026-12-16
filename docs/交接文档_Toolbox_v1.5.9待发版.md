# Toolbox（工具箱 / CAPToolbox）交接文档 — v1.5.9 待发版

> 最后更新：2026-12-16（新增 §7.1 设计词汇表）。本文档用于**新开会话无缝接续**。新会话先通读本文档，再动手。
> 用户已明确：**v1.5.9 三项改动均已截图确认认可，但「先不要发包」，等用户明确通知后才走发版 checklist。当前版本号仍为 1.5.8，未打 v1.5.9 tag、未发 Release。**

---

## 0. 一句话现状（最重要）

- 项目：CAPToolbox，中文名「工具箱」，命名空间 `Toolbox`，WinForms / .NET 8 单文件便携工具（数据不写系统盘/注册表）。
- GitHub：`https://github.com/Chuhao830/Toolbox`，分支 `main`。
- **v1.5.8 已发布**（勿重复发）；**v1.5.9 候选三项改动已全部获用户截图认可，代码已推 main、CI 全绿，但用户喊停发版，等通知。**
- 当前 main HEAD：`679ad6d`（ci.yml 补直角配合页截图）；功能代码 HEAD：`b0b7a20`。

---

## 1. 新会话如何接续（给用户的开场白）

在豆包「新建对话 / 新任务」后，直接粘贴：

> 读 GitHub `Chuhao830/Toolbox` 仓库 `docs/交接文档_Toolbox_v1.5.9待发版.md`（同机也可读 `/home/user/Doubao/chats/38460463256105986/交接文档_Toolbox_v1.5.9待发版.md`），接续 Toolbox（工具箱）项目。当前 v1.5.9 三项改动（Tab 卡片化、公称尺寸选中跳动、配合矩阵放大留白）我已截图确认认可，但明确**先不发包**；等我通知再走发版 checklist。先读文档，不要改代码、不要发版。

- 若新会话在**同一台云主机（vm）**：旧 chat 目录 `/home/user/Doubao/chats/38460463256105986/` 仍在磁盘，可用绝对路径直接读。
- 若换环境/新 chat 目录：以 **GitHub 上的 `docs/交接文档_Toolbox_v1.5.9待发版.md`** 为准（已 commit/push）。

---

## 2. 目录与仓库（两个本地目录，别搞混）

| 用途 | 路径 | 说明 |
|---|---|---|
| 权威源（**改代码在这里**） | `/home/user/Doubao/chats/38460463256105986/CAPToolbox/` | 主工程，改完 rsync 到发布仓库 |
| 发布仓库（独立 git） | `/home/user/Doubao/chats/38460463256105986/Toolbox/` | remote=`https://github.com/Chuhao830/Toolbox`，工程在 `CAPToolbox/`，CI 在 `.github/workflows/ci.yml`，打包 `build.sh`，ReleaseNotes 在 `docs/` |
| 验收截图 | `/home/user/Doubao/chats/38460463256105986/验收截图_v1.5.9_待确认/` | `01–04` Tab 卡片化；`05–07` 两个新修复（见 §6） |
| 本交接文档 | `/home/user/Doubao/chats/38460463256105986/交接文档_Toolbox_v1.5.9待发版.md` | 同时备份到 `Toolbox/docs/` |

**同步方向（单向）**：CAPToolbox → Toolbox/CAPToolbox，必须排除 `Diagrams.cs`（牙型虚线笔宽补偿用户说后面再修，**勿提交/覆盖**）：

```bash
cd /home/user/Doubao/chats/38460463256105986 && \
rsync -a --delete \
  --exclude='bin/' --exclude='obj/' --exclude='dist_portable/' \
  --exclude='Diagrams.cs' \
  CAPToolbox/ Toolbox/CAPToolbox/ && \
rm -rf Toolbox/CAPToolbox/bin Toolbox/CAPToolbox/obj
```

---

## 3. 环境与常用命令

```bash
# 环境变量（每个新 Bash 会话先设）
export PATH="$HOME/.dotnet:$PATH" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 LC_ALL=C.UTF-8 LANG=C.UTF-8
# dotnet 版本：/home/user/.dotnet/dotnet 8.0.428

# 快速编译（主工程）
cd /home/user/Doubao/chats/38460463256105986/CAPToolbox && dotnet build -c Release -v q
# 当前 0 error；2 个既有无关 warning：Ui.cs:271 TipBar.Text 隐藏继承 Panel.Text；WFAC010 high DPI manifest

# 84 项回归（发版前必跑，基线 84 passed / 0 failed）
cd /home/user/Doubao/chats/38460463256105986/Toolbox/tests/Regression && dotnet run -c Release

# git 身份（提交时带）
git -c user.name="CAP Toolbox Enhanced" -c user.email="cap-toolbox@local" commit -m "..."
```

### gh / CI 注意事项（踩过的坑）

- `gh api` **不支持** `--repo` / `-R`；在 `Toolbox/` 目录里跑，用 `repos/Chuhao830/Toolbox/...` 路径。
- 查最近 runs：
  ```bash
  gh api 'repos/Chuhao830/Toolbox/actions/runs?per_page=5' \
    --jq '.workflow_runs[]|"\(.head_sha[0:7]) \(.head_branch) \(.status) \(.conclusion // "-") \(.id)"'
  ```
- 下载 artifact：`gh run download <runid> -R Chuhao830/Toolbox -D <dir>`（在非 git 目录跑会把 shell 重置到工作区根，但文件仍下载成功，用绝对路径访问）。
- `gh release view --json id` 给的是 GraphQL node id；REST PATCH 要用**数字 release id**。当前 gh 无 `release edit` 子命令。
- **Bash 工具禁止长 sleep（>2s 会被 Blocked）**；等 CI 用 `Wait` 工具（time 秒）。
- `gh release upload` 必须在 Toolbox git 仓库目录内运行，大文件 timeout 设 300000。

---

## 4. v1.5.9 候选改动（均已用户认可，未发版）

| commit | 内容 | CI |
|---|---|---|
| `c726dcf` | **Tab 栏 Arous 卡片化**（MainForm.cs `TabBar/TabButton`）：4 张独立白卡，gap=10、cardH=34、x 从 18 起、Top=4；选中浅青底+Teal 描边，未选中白底+CardLine 边，hover 浅青底；圆点 18、文字三态。用户回复「4 个 Tab 认可方案了」。 | 49805009284 success |
| `b0b7a20` | **① 公称尺寸选中跳动修复**（ToleranceTab.cs `NominalField.SyncEditBounds`）；**② 配合矩阵动态列宽放大+留白对齐**（`FitMatrixBox`）。59 insertions / 24 deletions。 | 49812154535 success |
| `679ad6d` | 仅改 `.github/workflows/ci.yml`：直角态冒烟块新增配合页截图 `sq_02_fit`（UIA 切配合页写法复用主流程）。 | **49813729384 success（最新）** |

> 注意：`b0b7a20` 之后只改了 ci.yml（`679ad6d`），**功能代码未再变动**；84 回归在 `b0b7a20` 推送前已跑过（84 passed）。

### 4.1 公称尺寸跳动修复（问题①）

- 两处公称尺寸都是自绘控件 `NominalField`（ToleranceTab.cs，内部藏无边框 TextBox `_edit`，Name=`NominalValueEdit`，12pt Bold，左对齐）：
  - 极限页 `_nominalFieldLim`（字段 23 / 创建 204，Location(548,3)）
  - 配合页 `_nominalField`（字段 31 / 创建 398，Location(268,12)）
- **根因**：单行 TextBox 设 `Height=30/Top=0` 被系统按字体首选高度钳到约 20 高且贴行盒顶，文字中心偏上、顶部被裁（旧版上跳约 5px）。
- **修复**：删 `EditTop=0`；`SyncEditBounds` 先 `_ = _edit.Handle` 强制建句柄 → 设 `Bounds=(x,0,valW+6,30)` 后读回 `realH=_edit.Height`（≤0 或 >30 回退 `_edit.PreferredHeight`，再异常回退 30）→ `top=(30-realH)/2` → 第二次设 `Bounds=(x,top,valW+6,realH)`，使文字中心对齐 30 行盒中心。改一处即同时修好两页。
- **像素验证（run 49813729384）**：idle 黑字 y153–164 中心 **158.5**；edit 蓝块 y148–168 中心 **158.0**；差 **0.5px**（旧版蓝块中心 154 vs 黑字 159，上跳约 5px）。

### 4.2 配合矩阵放大 + 留白对齐（问题②）

- `FitMatrixBox`（ToleranceTab.cs 约 935–1275）。旧固定常量 `RH=42/CW=32/AH=22/CH=24/ZH=24/DH=56`，`TW=650、TH=462`（宽高比 1.41 偏瘦），OnPaint 统一 `scale=min((W-12)/TW,(H-12)/TH)`；CI 实测客户区约 963×477（比例 2.02），scale 被高度锁在 ≈1.006，矩阵物理宽仅 654、居中 ox≈154，两侧各空约 170px（用户真机约 1240 宽时各空约 240px）。
- **决策：动态列宽**（固定 CW 调参无法同时适配 CI clamp 1044 宽与用户约 1240 宽真机）：
  - 常量 `RH=42,AH=22,CH=24,ZH=24,DH=56`（行高固定，格子内部上下代号+横线布局不动），`MinCW=30f, MaxCW=74f`，实例字段 `_cw=32f`，`TW => RH+19*_cw`（属性），`TH=462 const`。
  - `_resultRect` 改为实例字段（初值 312,246,330,208），按 `jsX=RH+8*_cw`（js=index8，H9–H12 行在 index8 以右无数据，经 FitRows 逐行核对）动态定位 `(jsX+12,246,tw-jsX-20,208)`。
  - OnPaint 三分支：`scaleH=(Height-12)/TH` clamp[0.5,1.8]；`cwFill=((Width-12)/scaleH-RH)/19`；`cwFill≥MinCW` 时 `cw=min(cwFill,MaxCW)、scale=scaleH`，否则 `cw=MinCW、scale=(Width-12)/(RH+19*cw)`；`ox` 填满取 6 否则居中且 <6 取 6；`oy=8`。
  - 轴/列头/分区/cell 全部 `CW→_cw`；`DrawFitResult` 用 `var rc=_resultRect`。
- **像素验证（run 49813729384）**：配合矩阵新外框 **x46–998（宽 952）**、y227–692（高 465，scale≈1.006）；主卡 x24–1019；**左右边距 22/21px**。极限页主卡 x24–1019（内白 25–1018）、内容 x45–999，边距 21/20（从边框）或 20/19（从内白）。**两页对齐**。
- 底部结构（x=500 列扫描）：主卡底 y709–727、温馨提示条 y730–766、y780 起为 CI 黑边。顶部：配合页主卡顶 y203–205（y196–205 灰缝/边），极限页主卡顶 y212（筛选卡含图例 y184–198，比配合页高）。

---

## 5. v1.5.9 发版 checklist（**等用户明确通知后才执行**）

1. 升版本号到 **1.5.9**（三处版本链，注意行号会漂移，用符号/字符串 Grep）：
   - `Toolbox/CAPToolbox/*.csproj`（约 11–13 行 `<Version>`/`<AssemblyVersion>`/`<FileVersion>`）
   - `Toolbox/build.sh`
   - `SettingsTab.cs` 里「关于/版本」显示链（Grep `1.5.8`）
2. 新建 `Toolbox/docs/ReleaseNotes_v1.5.9.md`（Tab 卡片化 + 公称尺寸跳动 + 配合矩阵放大留白；中文，沿用 v1.5.8 格式）。
3. 主工程 `dotnet build -c Release -v q` 0 error；`cd Toolbox/tests/Regression && dotnet run -c Release` 确认 **84 passed/0 failed**。
4. rsync 同步（带 `--exclude='Diagrams.cs'`）→ 清 bin/obj → 在 Toolbox 仓库 commit（信息如 `release: v1.5.9`）并 `git push origin main`。
5. 打 **annotated tag** `v1.5.9` 并 `git push origin v1.5.9`（触发 tag CI 打包）。
6. tag CI 若出现 portable.zip 中文名乱码/缺诊断 bat（已知问题，见 §9），**用本地三包 `--clobber` 覆盖**（沿用 v1.5.8 做法）：
   - 本地构建三包到 `Toolbox/` 根（或 `/tmp/v159/` 英文副本）：`工具箱_v1.5.9.exe`、`工具箱_v1.5.9_免解压便携版.zip`、`工具箱_v1.5.9_源码.zip`。
   - `gh release upload v1.5.9 <三包> --clobber`（在 Toolbox 目录，timeout 300000）。
   - 若 Release 停在 draft（v1.5.8 曾遇 `Error updating policy`），用数字 release id `gh api -X PATCH repos/Chuhao830/Toolbox/releases/<id> -f draft=false`。
7. 验证三条直链均 **206**（`curl -sI` 或 `curl -r 0-0 -o /dev/null -w '%{http_code}'`）：
   - `https://github.com/Chuhao830/Toolbox/releases/download/v1.5.9/Toolbox_v1.5.9.exe`
   - `.../Toolbox_v1.5.9_portable.zip`
   - `.../Toolbox_v1.5.9_src.zip`
8. 交付：`present_files` 给本地三包 + RichMediaCard 给关键截图；**必须同时给 GitHub Release 直链**（用户硬性偏好，见 §7）。Release 页 `https://github.com/Chuhao830/Toolbox/releases/tag/v1.5.9`。
9. 发版后把任务 #61 标 completed；更新本交接文档状态（已发版）。

> 发版前若用户又提新修改：先改代码 → 本地编译+84 回归 → rsync/push → CI 真机截图 → **发用户确认** → 确认后再走上面 checklist。

---

## 6. 验收截图（已发用户、已认可）

目录 `/home/user/Doubao/chats/38460463256105986/验收截图_v1.5.9_待确认/`：

- `01_Tab卡片特写_圆角.png`、`02_Tab与筛选卡整体_圆角.png`、`03_Tab卡片特写_直角.png`、`04_切换到螺纹页_2选中.png`（Tab 卡片化，已认可）
- `05_配合矩阵放大_边距对齐极限页.png`（配合 vs 极限并排，绿线=主卡缘、红虚线=内容缘，边距 21–22 vs 20–21）
- `06_配合矩阵_直角态Win10.png`（CI 直角态 sq_02_fit，证明 Win10 跟随系统形态）
- `07_公称尺寸_选中不再上跳.png`（idle/edit 放大 5 倍 + 中心虚线，158.5 vs 158.0）

CI 原始截图：run `49813729384`（最新，含 `sq_02_fit.png`）。若 `/tmp/ci_v159c` 被清：
```bash
gh run download 49813729384 -R Chuhao830/Toolbox -D /tmp/ci_v159c
# 截图在 /tmp/ci_v159c/startup-screenshot/（15 张：00_launch、tab1_tolerance、tab1b_fit、tab2_thread、tab3_mass、tab4_settings、tab4b_settings_bottom、nom_idle、nom_edit、nom_idle2、hover_01/02/03、sq_00_tolerance、sq_01_settings、sq_02_fit）
```

---

## 7. 用户偏好（强制，新会话必读）

1. **每次必须先说明结论/方案，再动手执行，不许直接开干。**
2. **UI 修改必须先出截图给用户确认，确认后才继续/发版**；本次三项已确认，但用户喊停发版（先聊 → 新开任务）。
3. 最终回复**极简中文 ≤8 行、带链接**；截图用 `RichMediaCard`（本地绝对路径），文档/压缩包用 `present_files`。
4. **自建 GitHub 项目的便携包，每次除网盘/附件链接外，必须同时给 GitHub Release 直链**（长期记忆 `p1_AQFCG_CupiQ`）。
5. 像素极敏感：UI 结论必须有像素/代码证据，不能凭感觉。
6. 便携即用、**数据不写系统盘/注册表**；**不改算法**（只改 UI/布局/打包）；改完跑 84 回归。
7. 审美：全部圆角、直角跟随系统（圆角基准 **6** 非 12；Win10 Build19045 跟随=直角，Win11=圆角）；紧凑表格外框圆角+内部网格锐利；克制的 Arous 浅灰卡片风（灰底白卡 + 1px 细边 + 圆角）。
8. 全流程文档备份到 GitHub，便于后续跟进原作者更新。
9. 用户推测从事 CAD/CAM（Siemens UG、Mastercam）工程技术，具备 Windows 软件定制与 GitHub Actions 深度需求；偏好快速推进、少废话，但**发版前截图确认不可省**。

---

## 7.1 设计词汇表（统一口径，新会话必读）

> 2026-12-16 新增：用户询问「Arous 卡片化」的专业叫法，确认以此表为准；此后所有会话**统一说「Fluent 卡片」**，不再用「Arous 卡化」这类自造词。

- **一句话定义**：Toolbox / Arous 这类「灰底 + 白卡 + 1px 发丝边 + 小圆角 + 无阴影」的界面，专业名称是 **Fluent 2 的 SettingsCard（设置卡片）**；口语简称 **Fluent 卡片**；英文 **Fluent 2 Card (SettingsCard)**；对方听不懂时补一句「也就是 Win11 设置页那种卡片」。
- Arous（`https://github.com/Chuhao830/Arous`，Rust/GPUI 实现）即严格照 Windows 11 Fluent 规范做：Mica 云母、系统强调色、Segoe UI Variable、Fluent 移动曲线、48px 标题栏、46×32 窗口按钮（依据其 `docs/design/README.md`、`docs/design/window.md`）。

| 层次 | 术语 | 含义 |
|---|---|---|
| 设计系统 | Fluent Design System / **Fluent 2** | 微软官方，Win11 桌面规范 |
| 布局 | **Card-based settings layout**（分组设置 grouped settings） | 一项/一组一卡，卡间留缝 |
| 组件 | **Card / SettingsCard / SettingsExpander** | WinUI 3 + Community Toolkit 真实控件名 |
| 材质 | **Mica 云母 + Layering 层叠** | 靠底色差 + 描边分层，不用投影 |
| 分隔 | **Hairline border**（发丝边） | 1px 低透明度描边替代阴影 |
| 卡片档位 | Elevated / Filled / **Outlined** | Material 3 的分档；本项目属 Outlined 一路 |
| 圆角 | **Corner radius token**（圆角令牌） | 跟随系统 = DWM `DWMWA_WINDOW_CORNER_PREFERENCE` |
| 动效 | **Fluent motion curve** | 缓存出曲线，167ms / 250ms，非弹跳 |

- **勿混用**：Material Card、Bento Grid、Neumorphism、Glassmorphism —— 都不是这套。

### Toolbox 现状 vs Arous 真值（口径基准）

| 项 | Toolbox（`Ui.cs`） | Arous（`resources/theme.json`） |
|---|---|---|
| 页面底 | PageBg `0xF3F3F3` | `window-bg #f3f3f3` ✅ 一致 |
| 卡面 | 纯白 | `rgb(255 255 255 / 0.5)` 半透明白（叠在 Mica 上） |
| 描边 | CardLine `0xE6E7EA` | `rgba(0,0,0,0.075)`（更轻） |
| 圆角 | 6（RadiusCard） | Fluent 标准 4 / 8 |
| 阴影 | 无 | 无 ✅ 一致 |

> 是否把卡面改半透明、描边减淡、圆角对齐 Fluent 标准，**用户尚未决定**；真要做仍走「先出 CI 截图确认」流程。

---

## 7.2 直角化 + Fluent 卡片（A 方案，**待用户通知开工，勿擅自动手**）

> 2026-12-16 用户决策：整体设计风格 = **Fluent 卡片式**；控制方式 = **A 方案（集中样式令牌，等效 CSS 变量；WinForms 无真 CSS）**；**抛弃「跟随系统」**（不再按 Win11/Win10 自动分流）。用户原话：前面跟随系统那套「太多遗漏、修不过来」。
> **2026-12-16 二次修正（重要）**：**不是只保留直角一种 UI**——要 **直角 / 圆角两种形态，用户可手动互换**。即：去掉 `auto`（跟随系统）这一档，只留 `square` / `round` 两档手动切换；两态共用**同一套绘制路径 + 一个圆角令牌**（`radius=0` 即直角，`radius=6/4` 即圆角），**绝不做两套分支**（两套分支正是此前遗漏的根源）。
> **硬规则：未经用户明确说「开工」，不得改这块任何代码。用户不希望每次重复提醒。**


### 为什么这次是减法（实测清点，2026-12-16）

| 项 | 现状 | 结论 |
|---|---|---|
| 圆角绘制入口 | 只有 2 处手写 path：`Glyph.cs:319–322`、`ToleranceTab.cs:925–928` | 收敛成 1 个 helper |
| 半径来源 | `Ui.cs` 四档常量：`CornerRadius=6`（9 处用）、`RadiusCard=6`、`RadiusPanel=5`（7 处）、`RadiusControl=4`（4 处） | 全部改 0，单一令牌 |
| 系统圆角 | 仅 `Ui.cs:153–165` 一处 `DwmSetWindowAttribute(33)` | 固定 `DONOTROUND`，删判断 |
| 形态开关 | `AppConfig.RadiusMode`（auto/square/round，`AppConfig.cs:14/125/126`）+ `SettingsTab.cs:303/348/379/394` 三选 UI | 语义改为固定直角（开关去留待定，见 D6） |
| 输入控件收边 | `RoundInputs.Collect`（4 处） | 直角后可整体退役 |
| 命中规模 | 9 个 .cs，约 195 行命中（Ui 66 / ToleranceTab 44 / SettingsTab 44 / ThreadTab 13 / MainForm 10 / Glyph 6 / AppConfig 6 / MassTab 5 / Program 1） | 面小、集中，可一次做完 |

### 细节池（D1–D9，2026-12-16 已定稿 4 项）

| 编号 | 项 | 结论 |
|---|---|---|
| D1 | 直角锐度 | ✅ **纯 0**，不留 1–2px 微圆角；自绘关抗锯齿 + 整数坐标。圆角态令牌：**卡片 6 / 控件 4** |
| D2 | 直角范围 | ✅ **全 0**：卡片 / 输入框 / 按钮 / 下拉框 / 复选框 / 提示条 / 表格外框；**进度条也直角** |
| D3 | 卡面 | ✅ 定：保持**纯白 `#FFFFFF`**，不用 Arous 半透明白（无 Mica 会变 `#F9F9F9` 偏灰） |
| D4 | 描边 | ✅ 定：减淡到 `rgba(0,0,0,0.075)`（≈`#ECECEC`） |
| D5 | 阴影 | ✅ 定：**零阴影**（现状即如此，无改动） |
| D6 | 设置页「外观/圆角」开关 | ✅ 定：**保留，改为两选 直角 / 圆角**；删除「跟随系统」这一档 |
| D7 | 窗口外框 | ✅ 定：Win11 强发 `DWMWCP_DONOTROUND`（直角态）；圆角态按用户所选呈现，仍不按系统判断 |
| D8 | 圆点 / 图标 | ✅ **不受直角影响，不动** |
| D9 | CI 像素断言 | ✅ **同意**，与直角化同批做：截图后扫卡片角落 2×2 像素判直角，有圆弧则标红并输出坐标。**直角 / 圆角两态各跑一遍** |
| D10 | 默认形态 | ✅ 定：**出厂默认直角**（`RadiusMode="square"`） |
| D11 | 切换生效方式 | ✅ 定：**切换后立即重绘**，不提示重启（需同步重建输入控件边角与自绘路径） |
| D12 | 表格外框（圆角态） | ✅ 定：按**卡片 6**（不当控件） |
| D13 | 提示条 / 筛选条 | ✅ 定：归**控件档**（圆角态取下表 D16 的控件值） |
| D14 | 进度条 | ✅ 定：**直角态 0、圆角态 3**（跟随控件，圆角半径随 D16 联动） |
| D15 | 窗口外框（圆角态） | ✅ 定：**自绘 6**（`CreateRoundRectRgn` 裁 Region），与卡片统一，**接受硬边、不做 layered window**；两态都灭系统圆角，避免与 DWM 8px 叠成双圆角 |
| D16 | 控件圆角值 | ✅ 定：**4**（用户 2026-12-16 裁决，3 的说法作废） |
| D17 | 混合比例 | ✅ 定：**卡片 6 + 控件 4** |

> 未定项（D3/D4/D5/D6/D7）按建议值先做亦可，但**开工前须确认**。

### 执行流程（用户 2026-12-16 亲定的 6 步，开工后按此走）

1. **风格基线**：整体 Fluent 卡片式；细节一律以 §7.1 / §7.2（D1–D17）为准，不再临时发挥。
2. **统一与对齐**：字体、方框、间距、图标、基线全站统一；同类元素同一套尺寸与对齐规则。用户自述有强迫症，**对齐误差按像素算**（同类控件左右边距差 ≤1px）。
3. **自检**：改完后逐页看是否有不规范处。手段 = CI 真机截图逐张目视 + 像素断言（§D9）双查；**本机无 wine，不能跑 WinForms，一切结论以 CI 真机截图与像素证据为准**。
4. **动态测试**：所有可操作处逐个走一遍——悬停、按下、选中、展开、输入、下拉、翻页/切换 Tab、进度条变化、矩阵高亮；不得出现跳动、错位、残影、遮挡、闪烁、边角断裂。CI 用 UIA + 真实鼠标事件驱动（复用现有 hover/点选流程），每个状态单独出图。
5. **全景截图送审**：两态各出一套全页面截图——**直角一套 + 圆角一套**（4 个 Tab 全覆盖，含交互态）。两套同时发用户，不先只发一种。
6. **用户认可后才发版**：验收通过 → 才进 §5 发版 checklist；未认可**不许打包、不许 push tag**。

### 截图与测试管线（开工第 0 步，先于直角化）

> 用户 2026-12-16 确认：**GitHub 的 Windows runner 有完整可见桌面，无需再验证**（此前 probe 疑虑作废）。现 CI 截图差（右侧/下方黑）的根因是虚拟屏 1024×768 把窗口压到约 1044×788，而位图固定 1366×1400——不是截图逻辑写错。

改造三点：
1. runner 启动后先设分辨率 **1920×1080**（不够则 2560×1440），再启应用，窗口不再被 clamp。
2. `Save-Shot` 按**真实客户区**建位图，取消固定 1366×1400。
3. 改用**屏幕直采**（Graphics.CopyFromScreen），替代 `PrintWindow`，避免 Mica / 半透明区域发黑。

再加 **UIA 断言**（比肉眼硬）：读控件真实矩形判对齐、采样边框色、扫圆角像素判残留，异常直接输出坐标。

### 开工门槛（Gate）

用户明确说「开工」后，按 D1–D9 已确认项执行；未确认项按建议值（D1=0、D4 减淡、D5 零阴影、D7 强直角、D9 加断言）先做，改动后必须出 CI 真机截图待确认，再谈发版。

---

## 8. 关键代码地图（行号会漂移，用符号名 Grep）

- **ToleranceTab.cs**
  - `NominalField`（约 1340–1560）：`_edit`、`SyncEditBounds`、`BeginEdit`、`DrawCentered`、`OnPaint`；实例 `_nominalFieldLim`、`_nominalField`。
  - `FitMatrixBox`（935–1275）：常量/字段 948–958、`OnPaint` 969–1130（缩放 977–1000、matrixRect 1001、格子 1040–1110、命中区物理坐标约 1117）、`DrawFitResult` 1132–1275（`rc=_resultRect` 约 1134、公式内部 fit 上限 1.12 约 1224）、`OnMouseDown` 约 1274。
  - `BandMapBox`（774–842）：极限页公差带图，自有 `CW=40/CH=28/GX=6/GY=6`，scale=min 上限 1.2，ox 填满?8:居中。
  - `BuildFit` 339–378（wrap Padding(16,14,16,12)、mainCard Padding(16,14,16,14)、optCard Height54、gapTop/gapBottom 各 18、tipFit Height40）；`BuildLim` 107–158（mainCard Padding(12,10,12,10)）。
  - `FitRows` 67–76（H6 start f(index5) Cells f..t(5–15)；H7 f(5) f..x(5–18)；H8 e(4) e..u(4–16)；H9 c(2) c,d,e,f,h(2,3,4,5,7)；H10 c(2) 同；H11 a(0) a,b,c,d,h(0,1,2,3,7)；H12 b(1) b,c,d,e,f,g,h(1–7)）。
  - `FitLetters` 62：19 列 `a..x`，**js=index8**，H9–H12 在 index8 以右无数据。
- **MainForm.cs**：`TabBar` / `TabButton`（c726dcf 卡片化，勿重复改）。
- **Ui.cs**：Theme 色值 9–43（Teal `0x13A89A`、TealDark `0x0C7C72`、TealLl `0xF2FAF9`、Ink `0x22282E`、Sub `0x5F6A72`、Weak `0x98A2A9`、Line `0xDDE3E5`、PageBg `0xF3F3F3`、CardLine `0xE6E7EA`、CardLineStrong `0xD4D6DB`、HeadBg `0xF4F6F7`、ResultBg `0xF8FAF9`）；圆角 `CornerRadius=6 / RadiusCard=6 / RadiusPanel=5 / RadiusControl=4`（174–187）；`RoundInputs.Collect` 跳过 NominalField（535）。
- **Program.cs**：日志类名是 `DiagLog`（274），不是 Log。
- **.github/workflows/ci.yml**：PowerShell 纯 ASCII（中文用 `U 0x....` 码点构造）；应用以 `--shot-w=1366 --shot-h=1400` 启动，`Save-Shot` 固定建 1366×1400 位图、PrintWindow flag=2；CI 虚拟屏仅 1024×768，窗口被 clamp 到约 1044×788，有效内容只在左上约 1044 宽、右侧/下方为黑。主流程在 tab1_tolerance 后做公称尺寸测试（nom_idle → 真实鼠标点屏幕坐标 681,155 → nom_edit → 点标题栏 → nom_idle2），再用 UIA Name=`$tabFit`（`U 0x914D,0x5408,0x516C,0x5DEE`=「配合公差」）FindAll Descendants 取可见者 Invoke、等 2s、截 tab1b_fit。直角冒烟块（约 432–478）写 `.build/folder/config.json` 为 `{"RadiusMode":"square"}` 重启，截 `sq_00_tolerance`、`sq_01_settings`、`sq_02_fit`（679ad6d 新增）。

---

## 9. 已验证「做不通 / 勿重复」

- 本地**无 wine/wine64**，不能跑 WinForms，只能靠 CI 真机截图迭代。
- UIA 找不到 `Visible=false` 控件；ComboBox 无 FlatAppearance；真实鼠标滚轮需 BitConverter 补码发负 delta；`GetWindowRect/GetClientRect` 在 CI 都返回 clamp 尺寸，不能用来定位位图。
- WinForms 对 **Dock 控件忽略 Margin**（微软文档），Dock 间距必须用显式 spacer Panel 或容器 Padding。
- 单行 TextBox 设大于 PreferredHeight 的 Height 会被系统钳制（与 ComboBox IntegralHeight 同类），文字不会在任意高度内可靠垂直居中——这是 NominalField 跳动根因。
- CI 虚拟屏 1024×768 clamp 窗口到约 1044×788，`--shot-w=1366` 拿不到真正宽屏（位图固定 1366×1400 但有效内容仅左上约 1044 宽、右侧黑）；宽屏适配只能靠动态几何公式保证，或改 ci.yml 虚拟屏分辨率（未做）。
- `gh release view --json id` 给 GraphQL node id，REST PATCH 要用数字 release id；当前 gh 无 `release edit` 子命令。
- 日志类名 `DiagLog`（Program.cs:274）。
- Bash 工具禁止长 sleep（>2s Blocked），等 CI 用 `Wait` 工具。
- 在非 git 目录跑 `gh run download` 会把 shell 重置到工作区根，但文件仍下载成功，用绝对路径访问。

---

## 10. 非阻塞遗留（不影响 v1.5.9 发版）

- M8×0.75 / M8×0.5 细牙 4H/5H/6H 底孔暂显「—」，待 `research/thread_ref/攻牙表_底孔对照表.jpg` 复核。
- PT/Rc 与 PS/Rp、NPT E1 与 OD 口径差异已在 README / ReleaseNotes 披露。
- Release **v1.4.1** 的 `target_commitish` 仍停在 `cc5d8fc`（可 PATCH 修正）。
- CI tag 包 `portable.zip` 中文名乱码 / 缺诊断 bat（用本地包 `--clobber` 绕过，未修 workflow）。
- `Diagrams.cs` 牙型虚线笔宽补偿用户说后面再修，**勿 rsync / 勿提交**。

---

## 11. v1.5.8 已发布资产（勿重复发，仅备查）

- 本地三包（`Toolbox/` 根）：
  - `工具箱_v1.5.8.exe` 66,424,199 B，md5 `b7bfe81ccf2e41bff71689f4d262aec5`
  - `工具箱_v1.5.8_免解压便携版.zip` 65,049,518 B，md5 `baed0d78e640b83ff22f564482cebb93`
  - `工具箱_v1.5.8_源码.zip` 2,164,614 B，md5 `b1cd2cc81a5ebae1a4f807231dcf65a2`
- GitHub 直链（均 206）：
  - `https://github.com/Chuhao830/Toolbox/releases/download/v1.5.8/Toolbox_v1.5.8.exe`
  - `https://github.com/Chuhao830/Toolbox/releases/download/v1.5.8/Toolbox_v1.5.8_portable.zip`
  - `https://github.com/Chuhao830/Toolbox/releases/download/v1.5.8/Toolbox_v1.5.8_src.zip`
  - Release 页：`https://github.com/Chuhao830/Toolbox/releases/tag/v1.5.8`（release 数字 id 484802832，已 draft=false）
- 网盘：exe `https://aka.doubaocdn.com/s/H12K4CFbnM`、便携 `https://aka.doubaocdn.com/s/Q13cg1ZTez`、源码 `https://aka.doubaocdn.com/s/e3ntdo0JTc`。

---

## 12. 历史反馈演进（理解审美与验收口径）

- **v1.5.6**：筛选行文字/图标高低不一、下拉框底部无明显区分（已修）。
- **v1.5.7**：下拉框外框底边缺失（已修）。
- **v1.5.8**：未选中 Tab 与背景重合；用户批评「你改数字干嘛，不是说整个软件按 Arous 卡片化设计吗」→ `c726dcf` 重做 4 个 Tab 为独立白卡，**已认可**。
- **v1.5.9 候选**：① 公称尺寸选中数字上跳被遮挡（极限页+配合页两处）；② 配合公差矩阵整体偏小、两侧留白过大，要求放大且左右留白对齐极限偏差页 → `b0b7a20` 修复，**已认可**。
- 验收规律：用户像素极敏感，**每次 UI 改动必须先给 CI 真机截图确认，确认后才发版**；她曾因「只改数字没做卡片化」批评浪费时间，故方向要一次做对、截图要能直接看出效果。
