# 工具箱 v1.6.8

这一版只做一件事：**让程序真正变小，并且不要求用户装任何运行时**。

本版只提供 **.NET Framework 4.8 小体积单文件**（约 900KB）。需要 .NET 8 自包含大版本的用户，请到 **v1.6.3** 下载 `Toolbox_v1.6.3.exe`，那份原样保留、不做改动。

## 两种形态

| 产物 | 体积 | 运行要求 |
|---|---|---|
| `Toolbox_v1.6.8_net48.exe` | **约 900KB** | Windows 自带 .NET Framework 4.8（Win10 1903+ / Win11 内置；Win7 SP1 可装 4.8） |
| `Toolbox_v1.6.8_src.zip` | 约 3.7MB | 源码（含 net8 与 net48 两个工程） |

功能、界面、数值表与 v1.6.3 完全一致——同一份 `CAPToolbox` 源码，只是换了运行时编译。

## 为什么 4.8 版只有 900KB

.NET Framework 4.8 的运行时（CLR、基础类库、WinForms、GDI+）由 Windows 提供并共享给所有程序，exe 里只装程序自己的代码；.NET 8 的运行时不在系统里，自包含版只能把它整个打进 exe（约 44MB）。

## 这一版做了什么

- 新增 `CAPToolbox48` 工程：目标 `net48`，与主工程共用同一份源码，不复制不分支。
- 新增 `AppEnv` 兼容层：把四处"只有 .NET Core 之后才有"的 API 收在一起（`Environment.ProcessPath`、`Environment.TickCount64`、`Math.Cbrt`、`Application.SetHighDpiMode`），net8 分支原样转发、行为不变。
- 新增 `MathF48` 垫片：4.8 没有 `System.MathF`，只在 net48 编译时补一个同名的 `MathF.Round`，源码 9 处调用一个字没改。
- 用 Costura.Fody 把 System.Text.Json 等依赖编进 exe 资源，产物仍是**单个 exe**，旁边不散落 dll。
- 高 DPI：4.8 版由 `app.manifest` 的 dpiAwareness 生效，net8 版仍走 `SetHighDpiMode`。

## 验证

CI 在 Windows 真机上：编译 net48 → 断言单文件（旁边无 dll、≤3MB）→ 真实启动 → 断言主窗口存在且尺寸正常 → 实拍截图 → 在截图上按像素找青绿主色，全白/全黑直接判失败；同时 net8 线的九页三档截图、右键复制自检、性能探针、151 项数据回归继续全跑（两条线同一份源码，布局等价）。

## 已知限制

- 本版不考虑再引入需要 .NET Core 才有的 API；以后新功能如果用到，会在 `AppEnv` 补兼容层。
- Win7 需要 SP1 + 系统补丁 + VC++ 运行库，且 .NET Framework 4.8 自 2019 年起只修安全漏洞、不再加新特性。
