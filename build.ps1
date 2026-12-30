$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

$version = "3.6.3"
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$wpf = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF"
New-Item build\out, dist -ItemType Directory -Force | Out-Null

# Gzip TTF fonts once for compact embedded resource packaging
$fontRes = @()
foreach ($fn in @("hp-en.ttf", "hp-brush.ttf", "hp-cn.ttf", "hp-xiaowei.ttf")) {
  $srcTtf = Join-Path "build\fonts" $fn
  $gzTtf = "$srcTtf.gz"
  if (-not (Test-Path $gzTtf) -or ((Get-Item $srcTtf).LastWriteTime -gt (Get-Item $gzTtf).LastWriteTime)) {
    $inFs = [IO.File]::OpenRead($srcTtf)
    $outFs = [IO.File]::Create($gzTtf)
    $gz = New-Object IO.Compression.GZipStream($outFs, [IO.Compression.CompressionLevel]::Optimal)
    $inFs.CopyTo($gz)
    $gz.Dispose(); $outFs.Dispose(); $inFs.Dispose()
  }
  $fontRes += "/resource:$gzTtf,$fn.gz"
}

$mpvGz = "build\mpv\libmpv-2.dll.gz"
if (-not (Test-Path $mpvGz) -and (Test-Path "build\mpv\libmpv-2.dll")) {
  $inFs = [IO.File]::OpenRead("build\mpv\libmpv-2.dll")
  $outFs = [IO.File]::Create($mpvGz)
  $gz = New-Object IO.Compression.GZipStream($outFs, [IO.Compression.CompressionLevel]::Optimal)
  $inFs.CopyTo($gz); $gz.Dispose(); $outFs.Dispose(); $inFs.Dispose()
}

& $csc /nologo /target:winexe /platform:x64 /optimize+ `
  "/win32icon:build\icon.ico" `
  "/win32manifest:src\app.manifest" `
  "/resource:build\icon.ico,icon.ico" `
  "/resource:build\logo.png,logo.png" `
  "/resource:$mpvGz,libmpv-2.dll.gz" `
  @fontRes `
  "/out:build\out\yxLiveWallpaper.exe" `
  "/r:$wpf\PresentationFramework.dll" `
  "/r:$wpf\PresentationCore.dll" `
  "/r:$wpf\WindowsBase.dll" `
  "/r:$wpf\WindowsFormsIntegration.dll" `
  "/r:System.Xaml.dll" `
  "/r:System.Drawing.dll" `
  "/r:System.Windows.Forms.dll" `
  "/r:System.Web.Extensions.dll" `
  src\AssemblyInfo.cs src\Win32.cs src\Models.cs src\FingerprintHelper.cs src\VideoConverter.cs src\SlideshowTransition.cs src\GlowText.cs src\MpvPlayer.cs src\MediaCanvas.cs src\PreviewSlot.cs src\Managers.cs src\MainWindow.cs src\Program.cs
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Copy-Item build\out\yxLiveWallpaper.exe "dist\yxLiveWallpaper $version.exe" -Force

# Update Desktop shortcut to point to the newly built portable executable
try {
  $desktopDir = [Environment]::GetFolderPath("Desktop")
  if ($desktopDir -and (Test-Path $desktopDir)) {
    $portablePath = (Resolve-Path "dist\yxLiveWallpaper $version.exe").Path
    $lnkPath = Join-Path $desktopDir "yxLiveWallpaper.lnk"
    $ws = New-Object -ComObject WScript.Shell
    $sc = $ws.CreateShortcut($lnkPath)
    $sc.TargetPath = $portablePath
    $sc.WorkingDirectory = Split-Path -Parent $portablePath
    $sc.IconLocation = "$portablePath,0"
    $sc.Description = "yxLiveWallpaper v$version"
    $sc.Save()
    Write-Host "Updated Desktop shortcut -> $portablePath"
  }
} catch {
  Write-Warning "Failed to update Desktop shortcut: $_"
}

$makensis = Get-ChildItem "$env:LOCALAPPDATA\electron-builder\Cache\nsis" -Recurse -Filter makensis.exe -ErrorAction SilentlyContinue | Select -First 1 -ExpandProperty FullName
if ($makensis) {
  & $makensis /V2 build\installer.nsi
  if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
} else {
  Write-Warning "makensis.exe not found; skipped Setup installer"
}

Get-ChildItem dist | Select Name, Length
