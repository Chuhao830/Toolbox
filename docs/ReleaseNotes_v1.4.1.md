# 工具箱 v1.4.1 更新说明（2026-12-15）

> 本版针对 **v1.3.1 真机验收反馈的 12 类问题**逐项修复，**数据算法零改动**（公差 / 螺纹 / 材料三个引擎未改一行），新增 **84 项自动化回归全部通过**，并接入 **GitHub Actions（windows-latest）** 真实 Windows 编译、回归与启动截图冒烟；推送 `v*` 标签自动发布 Release。

## 下载（GitHub Release 直链）

- 单文件版（约 64MB，首次运行解压到 `%TEMP%`）：<https://github.com/Chuhao830/Toolbox/releases/download/v1.4.1/Toolbox_v1.4.1.exe>
- 免解压便携版（推荐，零系统盘临时解压）：<https://github.com/Chuhao830/Toolbox/releases/download/v1.4.1/Toolbox_v1.4.1_portable.zip>
- 源码包：<https://github.com/Chuhao830/Toolbox/releases/download/v1.4.1/Toolbox_v1.4.1_src.zip>
- Release 页：<https://github.com/Chuhao830/Toolbox/releases/tag/v1.4.1>

## 一、P0 启动崩溃根治

- 真机截图的 `System.ArgumentException: Parameter is not valid`（堆栈 `BandMapBox.RoundRect → RoundPanel.OnPaint`）根因是：控件尚未布局时宽 / 高为负，`GraphicsPath.AddArc` 收到非法半径。
- `ToleranceTab.BandMapBox.RoundRect` 与 `Glyph.RoundedRect` 均增加尺寸防护：宽高 ≤ 0 时直接画矩形返回；圆角直径 `d = clamp(radius*2, 0, min(w,h))`，`d ≤ 0.01` 画直角。
- `RoundPanel` 整体重写为**自管 Region**（`OnHandleCreated` / `OnResize` 时 `ApplyRegion`，半径 ≤ 0 清除 Region），`OnPaint` 增加尺寸防护与直角分支，一处根治所有圆角面板的同类崩溃。

## 二、全局圆角跟随系统且实时生效

- 统一 `Theme.CornerRadius`（跟随系统：Win10 直角 / Win11 圆角；设置可强制），新增 `Theme.ApplyRadius(root)` 递归刷新全部 `RoundPanel`；主窗口 `OnLoad` 与外观切换回调均接线，**设置页切换后即时生效**。
- 所有硬编码 `Radius=8/10` 的面板改为 `Radius=-1`（跟随全局）；删除螺纹页 3 处 `ClipRound` 硬编码 Region 调用，消除双重 Region 冲突。

## 三、图标重做（解决“锯齿严重 / 单 exe 无图标”）

- 用超采样（4×）生成 **16 / 20 / 24 / 32 / 48 / 64 / 128 / 256 共 8 尺寸** `Assets/app.ico`（青绿渐变圆角方块 + 白色工具箱）。
- csproj 同时挂载 `<ApplicationIcon>`（写入 PE 资源，决定 exe / 任务栏 / 文件资源管理器图标）与 `<EmbeddedResource>`（运行时窗口 / 托盘图标，逻辑名 `Toolbox.Assets.app.ico`）。
- `Glyph.Make` 改为按 **DPI 物理像素**渲染（新增 `CurrentDpiScale` / `dpiScale` 参数、`HighQuality` 插值），`MakeAppIcon` 优先从嵌入 ico 流 `new Icon(ms)` 加载，失败回退 256 高清矢量工具箱，彻底消除放大锯齿。
- 新增 `GlyphKind.Coil`（套筒 + 三条斜螺纹线），替换钢丝螺套页那个被用户误认成“异常箭头”的简陋扳手图标。

## 四、公差查询页（对照原版放大、拉开间隙、结果卡归位）

- 公差带格子由 33×27 放大到 **40×28**、间距 4→6、字号 12→13；按原版拉开大组之间的空白（cd 前 26、js 前 14、k 前 26、y 前 26）。
- 缩放公式改为按可用宽高自适应并 clamp 到 0.5–1.15，宽度不足时左对齐优先，避免格子被压缩。
- **默认只画 a–x 共 22 列**对齐原版大格；左卡新增复选框「显示 y/z 等全部代号」，勾选后展开 28 列（`ShowAllColumns` / `ActiveCols()` / `RecalcSize()` / `SetShowAll()`）。
- 右下浮动结果卡由 322×98 放大到 **404×132**，代号字号 36、偏差 22、极限尺寸 24，绿色描边、复制按钮加大到 42，定位到右下留白（边距 12/10）。
- 左参数卡加宽 246→258、输入宿主 135→146，mm 单位框宽度 22→34 修复单位裁切，左卡字号整体放大。

## 五、螺纹查询页（牙型随选择变化 + 布局重排去遮挡 / 空白）

- `Diagrams.ThreadProfileBox` 不再把 60° 三角牙型写死：按所选规格 `Spec.Profile` 分支重画几何——**0/1 三角（60°/55°）、2/3 梯形（宽顶宽底斜腰）、4 锯齿（单边斜）**；H/H1/H8/H4 标注仅三角牙型显示，角度标注随牙型联动（60°/55°+30°/27.5°；30°/29°+15°/14.5° 并标注“梯形牙型”；锯齿牙型文字）。
- 布局重排：牙型图由固定 `Top=228` 改为 **Dock=Fill 填满中间区域**；参数表 `dimRow` 改为贴底 `Bottom=224`，内部行高由绝对像素改为百分比（16/20/16/30/18）填满；推荐底孔面板紧凑化（标题 30 / 标准径 54 / 范围 54 / 附加 34 / 脚注 34）；脚注贴底 `Bottom=28`。Add 顺序按 WinForms Dock 逆序修正，**消除推荐面板遮挡参数表、以及下方大片空白未利用**的问题。
- 标签名去掉冗余后缀「（全标准 + 牙套）」，只保留「螺纹查询」；Tab 按钮文字加 `NoWrap` 防止折行，统一字重，解决“字体粗细不一致”。

## 六、质量计算页（材质行大小协调）

- 材质行的下拉框与铅笔编辑按钮由 Dock 拉伸改为**绝对定位等高 30px**：下拉框 `(0,3,262×30)`、铅笔按钮 `(267,3,34×30)`、图标 16px、边框用主题线色、hover 浅青，解决“大小不协调”。
- 高 H 单位下拉出现的蓝底为 ComboBox 焦点选中态（系统标准行为），非布局缺陷，未改码。

## 七、头部精简

- 去掉顶部超长功能副标题（“公差查询（GB/T 1800.1…）· 螺纹查询（…）· 质量计算（…）”），`HeaderPanel` 高度 64→52；副标题为空时主标题垂直居中，字重 / 字号统一。

## 八、工程化与质量保障

- 新增 **`tests/Regression`**：纯 net8.0 控制台，通过 `<Compile Include>` 链接仓库内 `ToleranceEngine.cs` / `ThreadData.cs` / `MaterialData.cs`（不依赖 WinForms），**84 项断言**覆盖：
  - 公差 / 配合 31 项：Φ100 h6/H7/f6、Φ35 u6/zc7、Φ40 e7/d7/f7/g7、30–40 段 u/v/x/y/z/za/zb/zc 基本偏差 ei、v/y@10 不外推、H7/f6 间隙 +93/+36、H7/u6 过盈 76/35；
  - 螺纹 47 项：10 类计数 99/62/29/45/77/0/26/32/11/51 合计 **432**、牙套 **47**，M1×0.25、M39×3、G1/2、PT2、R1/2、R2、1/2-14 NPT、2-11-1/2 NPT 关键径 / 底孔 / 攻牙范围；
  - 材料 / 质量 6 项：48 种材料、碳钢 7.85、黄铜 8.50、168×100×60 → 1008 cm³ → 7.9128 kg → ¥67.2588。
- 新增 **`.github/workflows/ci.yml`**：`windows-latest` 上跑回归 → 编译 WinForms → 发布单文件 / 文件夹版 → 启动 18 秒桌面截图冒烟（检测“启动错误”窗口 / 进程提前退出，截图上传 artifact）；推送 `v*` 标签时自动组装中 / 英文名三附件并发布到 GitHub Release。
- `build.sh` / `build.ps1` 版本同步 1.4.1，源码包纳入 `tests/` 与 `.github/`。

## 九、已知限制与后续

- 云端构建环境为 Linux（无 WinForms / wine），**本版像素级视觉效果（间距、字号、Dock 留白、图标实际渲染）仍需在 Windows 真机截图验收**；若个别位置需微调，将出 **v1.4.2** 精修。
- 公制细牙 M8×0.75 / M8×0.5 的 4H/5H/6H 底孔暂显「—」，攻牙钻约 7.30 mm 待权威攻牙表图片复核后补入（不影响主流程）。
- 管螺纹 PT/Rc 与 PS/Rp、NPT E1 基准平面与 OD 口径差异仍按既有说明透明披露，生产前请以现行标准与刀具厂商样本为准。
- 版本号规则固定：`v1.0.1 → v1.1.1 → v1.2.1 → v1.3.1 → v1.4.1`（主版本 1 不变、次版本 +1、修订位恒为 1）。
