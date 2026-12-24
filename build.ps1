# Builds IcueAuraBridge with the C# compiler that ships with Windows (.NET Framework 4.x). No SDK needed.
#   .\build.ps1            -> bin\IcueAuraBridge.dll and bin\IcueAuraBridge-Setup.exe (the DLL is inside the setup)
#   .\build.ps1 -Package   -> also dist\IcueAuraBridge-Setup.exe and dist\IcueAuraBridge-Setup.exe.sha256
#   Upload both to the release under exactly these names: the README button links to
#   releases/latest/download/IcueAuraBridge-Setup.exe, so a renamed file (e.g. with a version) breaks it.
param([switch]$Package)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot

$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $fw 'csc.exe'
$bin = Join-Path $root 'bin'
$obj = Join-Path $root 'obj'
New-Item -ItemType Directory -Force $bin, $obj | Out-Null

# 1. The bridge DLL that iCUE loads.
$dll = Join-Path $bin 'IcueAuraBridge.dll'
& $csc /nologo /target:library /platform:anycpu /optimize+ /warn:4 "/out:$dll" (Join-Path $root 'src\*.cs')
if ($LASTEXITCODE) { throw "csc failed with exit code $LASTEXITCODE (DLL)" }
Write-Host "Built $dll"

# 2. The setup. It shares the version and the hardware lists with the DLL and carries the DLL inside.
$refs = 'System.dll', 'System.Core.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll', 'Microsoft.VisualBasic.dll',
        'System.Management.dll', 'System.ServiceProcess.dll' | ForEach-Object { '/reference:' + (Join-Path $fw $_) }
$sources = @((Get-ChildItem -LiteralPath "$root\setup" -Filter '*.cs').FullName) +
           @('Version.cs', 'Hid.cs', 'GpuList.cs' | ForEach-Object { Join-Path $root "src\$_" })
$exe = Join-Path $bin 'IcueAuraBridge-Setup.exe'
$ico = Join-Path $root 'setup\logo.ico'     # the logo (also used for the window icon, embedded as a resource)

$cscArgs = @('/nologo', '/codepage:65001', '/target:winexe', '/platform:anycpu', '/optimize+',
             "/win32manifest:$root\setup\App.manifest", "/win32icon:$ico", "/resource:$ico,logo.ico",
             "/resource:$dll,IcueAuraBridge.dll", "/out:$exe") + $refs
& $csc @cscArgs $sources
if ($LASTEXITCODE) { throw "csc failed with exit code $LASTEXITCODE (setup)" }
Write-Host "Built $exe ($((Get-Item $exe).VersionInfo.FileVersion))"

if ($Package) {
    $dist = Join-Path $root 'dist'
    New-Item -ItemType Directory -Force $dist | Out-Null
    $setup = Join-Path $dist 'IcueAuraBridge-Setup.exe'
    Copy-Item $exe $setup -Force
    $hash = (Get-FileHash $setup -Algorithm SHA256).Hash.ToLowerInvariant()
    Set-Content -LiteralPath "$setup.sha256" -Value "$hash  IcueAuraBridge-Setup.exe" -Encoding ascii -NoNewline
    Write-Host "Packaged $setup"
    Write-Host "SHA256: $hash"
}
