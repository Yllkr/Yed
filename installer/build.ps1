# Builds dist\Yed-Setup-<version>.exe (self-contained, no .NET needed on the target PC).
# Needs the .NET SDK and Inno Setup 6: winget install JRSoftware.InnoSetup
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$project = Join-Path $root 'src\Yad\Yad.csproj'
$version = ([xml](Get-Content $project -Raw)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
$iscc = "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe" |
    Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 was not found.' }

dotnet publish $project -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o (Join-Path $root 'dist\app')
if ($LASTEXITCODE) { throw 'Publish failed.' }
& $iscc /Qp "/DAppVersion=$version" (Join-Path $PSScriptRoot 'Yed.iss')
if ($LASTEXITCODE) { throw 'Setup build failed.' }
Get-Item (Join-Path $root "dist\Yed-Setup-$version.exe")
