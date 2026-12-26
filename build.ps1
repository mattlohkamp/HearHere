<#
.SYNOPSIS
  Builds HearHere.exe, its installer and the portable zip into dist\. GitHub Actions runs this same script.
  The app is built with the C# compiler that ships in Windows. The installer needs Inno Setup, which is
  downloaded into tools\ the first time and not installed on your PC.
.PARAMETER NoInstaller
  Build only HearHere.exe and the portable zip.
.PARAMETER Vgm
  Put native\bin\vgmrender.exe next to HearHere.exe, for your own use, and build nothing to share.
  Never publish it: see native\README.md
#>
param([switch]$NoInstaller, [switch]$Vgm)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$dist = Join-Path $PSScriptRoot 'dist'
$exe = Join-Path $dist 'HearHere.exe'
New-Item -ItemType Directory -Force $dist | Out-Null
# Leftovers must not end up in a release.
Get-ChildItem $dist -File | Where-Object { $_.Name -like 'HearHere-*' -or $_.Name -eq 'vgmrender.exe' } | Remove-Item

Write-Host 'Building HearHere.exe...'
& $csc /nologo /optimize+ /platform:x64 /target:winexe "/out:$exe" "/win32icon:$PSScriptRoot\src\HearHere.ico" `
  /r:System.Windows.Forms.dll /r:System.Drawing.dll "$PSScriptRoot\src\*.cs"
if ($LASTEXITCODE -ne 0) { throw 'Compile failed' }
$version = (Get-Item $exe).VersionInfo.ProductVersion
$made = @($exe)

if ($Vgm) {
  Copy-Item (Join-Path $PSScriptRoot 'native\bin\vgmrender.exe') $dist
} else {
  Write-Host 'Packing the portable zip...'
  $zip = Join-Path $dist "HearHere-Portable-$version.zip"
  $folder = Join-Path $dist 'HearHere'            # so that it unzips into a folder of its own
  if (Test-Path $folder) { Remove-Item $folder -Recurse }
  New-Item -ItemType Directory $folder | Out-Null
  Copy-Item $exe $folder
  Copy-Item (Join-Path $PSScriptRoot 'LICENSE') (Join-Path $folder 'LICENSE.txt')
  Compress-Archive $folder $zip
  Remove-Item $folder -Recurse
  $made += $zip
}
if (-not $Vgm -and -not $NoInstaller) {
  $inno = Join-Path $PSScriptRoot 'tools\inno'
  $iscc = Join-Path $inno 'ISCC.exe'
  if (-not (Test-Path $iscc)) {
    Write-Host 'Getting Inno Setup...'
    $setup = Join-Path $PSScriptRoot 'tools\innosetup-6.7.4.exe'
    New-Item -ItemType Directory -Force (Split-Path $setup) | Out-Null
    [Net.ServicePointManager]::SecurityProtocol = 'Tls12'
    Invoke-WebRequest 'https://github.com/jrsoftware/issrc/releases/download/is-6_7_4/innosetup-6.7.4.exe' -OutFile $setup -UseBasicParsing
    if ((Get-FileHash $setup -Algorithm SHA256).Hash -ne 'A549929319F9120716677C685535CA4671E4B937B5FDC87E2585F32D8EB30E8C') {
      Remove-Item $setup
      throw 'The Inno Setup download is not the expected file'
    }
    # Portable: only unpacks, with no shortcuts and no entry in installed apps.
    $p = Start-Process $setup "/PORTABLE=1 /CURRENTUSER /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /DIR=`"$inno`"" -PassThru -Wait
    if ($p.ExitCode -ne 0 -or -not (Test-Path $iscc)) { throw "Inno Setup did not unpack (exit $($p.ExitCode))" }
    Remove-Item $setup
  }
  Write-Host 'Building the installer...'
  $info = Join-Path $PSScriptRoot 'tools\info.txt'
  (Get-Content (Join-Path $PSScriptRoot 'installer\intro.txt') -Raw) + (Get-Content (Join-Path $PSScriptRoot 'LICENSE') -Raw) |
    Set-Content $info -Encoding UTF8
  & $iscc /Qp "/DVersion=$version" "/DInfo=$info" (Join-Path $PSScriptRoot 'installer\HearHere.iss')
  if ($LASTEXITCODE -ne 0) { throw 'Installer build failed' }
  $made += Join-Path $dist "HearHere-Setup-$version.exe"
}
Write-Host "HearHere ${version}:"
$made | ForEach-Object { Write-Host "  $_" }
