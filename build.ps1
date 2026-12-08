# 一键构建：产出 publish\SuitPet.exe（单文件、自带运行时）
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$proj = Join-Path $root 'src\SuitPet.csproj'
$out  = Join-Path $root 'publish'

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    Write-Host '找不到 dotnet。请先安装 .NET 8 SDK：https://dotnet.microsoft.com/download/dotnet/8.0' -ForegroundColor Yellow
    exit 1
}

Write-Host "构建中…（产物目录：$out）" -ForegroundColor Cyan
dotnet publish $proj -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -o $out

if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$exe = Join-Path $out 'SuitPet.exe'
Write-Host ''
Write-Host "完成：$exe" -ForegroundColor Green
Write-Host "双击即可运行；想放桌面就给它建个快捷方式。" -ForegroundColor DarkGray
