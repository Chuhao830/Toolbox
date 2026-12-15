# ============================================================================
# 工具箱 Toolbox v1.4.1 —— Windows 一键发布脚本（单文件 + 文件夹便携版 + 源码包）
# 用法：在本目录右键“使用 PowerShell 运行”，或在 PowerShell 中执行 ./build.ps1
# 前提：已安装 .NET 8 SDK（https://dotnet.microsoft.com/download/dotnet/8.0）
# ============================================================================
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root
$ver  = "1.4.1"
$name = "工具箱_v$ver"

Write-Host "==> [1/4] 单文件自包含发布 win-x64 ..." -ForegroundColor Cyan
dotnet publish "$root\CAPToolbox\CAPToolbox.csproj" -c Release -r win-x64 `
  --self-contained true -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
  -o "$root\.build\single" -v q
if ($LASTEXITCODE -ne 0) { throw "单文件发布失败" }

Write-Host "==> [2/4] 文件夹版自包含发布 win-x64 ..." -ForegroundColor Cyan
dotnet publish "$root\CAPToolbox\CAPToolbox.csproj" -c Release -r win-x64 `
  --self-contained true -p:PublishSingleFile=false `
  -o "$root\.build\folder" -v q
if ($LASTEXITCODE -ne 0) { throw "文件夹版发布失败" }

Write-Host "==> [3/4] 组装便携文件夹 + 单文件 exe ..." -ForegroundColor Cyan
$stage = "$root\.build\$name"
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Path $stage | Out-Null
Copy-Item "$root\.build\folder\*" $stage -Recurse -Force
Rename-Item "$stage\Toolbox.exe" "工具箱.exe"
Copy-Item "$stage\工具箱.exe" "$stage\工具箱_诊断.exe"
Copy-Item "$stage\工具箱.exe" "$stage\Toolbox_diag.exe"
Copy-Item "$root\packaging\诊断-打不开请双击我.bat" $stage
Copy-Item "$root\packaging\打不开请先看我.txt" $stage
Copy-Item "$root\README.md" $stage
Copy-Item "$root\.build\single\Toolbox.exe" "$root\$name.exe" -Force
Compress-Archive -Path $stage -DestinationPath "$root\$name`_免解压便携版.zip" -Force

Write-Host "==> [4/4] 打包源码 zip ..." -ForegroundColor Cyan
$src = "$root\.build\src\$name`_源码"
if (Test-Path $src) { Remove-Item $src -Recurse -Force }
New-Item -ItemType Directory -Path $src | Out-Null
Copy-Item "$root\CAPToolbox" "$src\CAPToolbox" -Recurse -Force
Remove-Item "$src\CAPToolbox\bin","$src\CAPToolbox\obj" -Recurse -Force -ErrorAction SilentlyContinue
Copy-Item "$root\packaging" "$src\packaging" -Recurse -Force
Copy-Item "$root\docs" "$src\docs" -Recurse -Force
if (Test-Path "$root\tests") {
  Copy-Item "$root\tests" "$src\tests" -Recurse -Force
  Get-ChildItem "$src\tests" -Recurse -Directory | Where-Object { $_.Name -in 'bin','obj' } |
    Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
}
if (Test-Path "$root\.github") { Copy-Item "$root\.github" "$src\.github" -Recurse -Force }
Copy-Item "$root\README.md","$root\build.ps1","$root\build.sh","$root\.gitignore" $src
Compress-Archive -Path "$src\*" -DestinationPath "$root\$name`_源码.zip" -Force

Write-Host ""
Write-Host "==> 完成！产物：" -ForegroundColor Green
Get-ChildItem "$root\$name.exe","$root\$name`_免解压便携版.zip","$root\$name`_源码.zip" |
  ForEach-Object { Write-Host ("    {0}  {1:N1} MB" -f $_.Name, ($_.Length/1MB)) -ForegroundColor Green }
