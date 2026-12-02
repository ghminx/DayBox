param([string]$MakeNsis = 'makensis.exe', [string]$Dotnet = 'dotnet.exe',
      [string]$PackageSource)
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot
$project = Join-Path $repo 'src/DayBox/DayBox.csproj'
$version = ([xml](Get-Content -Raw $project)).Project.PropertyGroup.Version
$output = Join-Path $repo "bin/releases/$version"
$work = Join-Path $output ("installer-build-" + [guid]::NewGuid().ToString('N'))
$payload = Join-Path $work 'payload'
$setup = Join-Path $output "DayBox-$version-x64-Setup.exe"
$zip = Join-Path $output "DayBox-$version-win-x64.zip"
$restore = @()
if ($PackageSource) { $restore = @('--source', $PackageSource) }
& $Dotnet publish $project -c Release -r win-x64 --self-contained true -o $payload -p:DebugType=None -p:DebugSymbols=false @restore
if ($LASTEXITCODE) { throw "dotnet publish ($LASTEXITCODE)" }
# 게시 SDK가 함께 복사하는 개발자용 WebView2 API 문서 제외
Get-ChildItem -LiteralPath $payload -Filter 'Microsoft.Web.WebView2.*.xml' | Remove-Item
$allowed = @('DayBox.exe','createdump.exe','DayBox.runtimeconfig.json','DayBox.deps.json',
    'LICENSE.txt','ThirdPartyNotices.txt','Assets/Fonts/NanumSquare-OFL.txt','runtimes/win-x64/native/WebView2Loader.dll')
foreach ($item in Get-ChildItem -LiteralPath $payload -Recurse -Force) {
    if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Linked payload: $item" }
    if ($item.PSIsContainer) { continue }
    $name = $item.FullName.Substring($payload.Length+1).Replace('\','/')
    if ($name -notin $allowed -and $name -notmatch '^(?:[a-zA-Z0-9.-]+/)?[a-zA-Z0-9_.-]+\.dll$|^Assets/Fonts/NanumSquare(R|B|EB)\.ttf$') {
        throw "Unexpected publish file: $name"
    }
}
$manifest = Start-Process -FilePath (Join-Path $payload 'DayBox.exe') -ArgumentList '--write-portable-manifest' -Wait -PassThru -WindowStyle Hidden
if ($manifest.ExitCode) { throw "DayBox manifest ($($manifest.ExitCode))" }
if ((Get-Content -Raw (Join-Path $payload 'DayBox.Portable.json') | ConvertFrom-Json).Version -ne $version) { throw 'Version mismatch' }

Add-Type -AssemblyName System.Drawing
$icon = New-Object Drawing.Icon((Join-Path $repo 'src/DayBox/Assets/daybox.ico'), 64, 64)
$logo = $icon.ToBitmap()
foreach ($art in @(@('panel',164,314,68),@('header',150,57,36))) {
    $bitmap = New-Object Drawing.Bitmap($art[1],$art[2],[Drawing.Imaging.PixelFormat]::Format24bppRgb)
    $graphics = [Drawing.Graphics]::FromImage($bitmap)
    $graphics.Clear([Drawing.ColorTranslator]::FromHtml('#262438'))
    $graphics.InterpolationMode = 'HighQualityBicubic'
    $graphics.DrawImage($logo, [int](($art[1]-$art[3])/2), [int](($art[2]-$art[3])/2), $art[3], $art[3])
    $bitmap.Save((Join-Path $work ($art[0]+'.bmp')), [Drawing.Imaging.ImageFormat]::Bmp)
    $graphics.Dispose(); $bitmap.Dispose()
}
$logo.Dispose(); $icon.Dispose()
& $MakeNsis /INPUTCHARSET UTF8 /V2 "/DVERSION=$version" "/DWORK=$work" "/DOUTFILE=$setup" (Join-Path $PSScriptRoot 'setup.nsi')
if ($LASTEXITCODE) { throw "makensis ($LASTEXITCODE)" }
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$stagedZip = Join-Path $work 'update.zip'
# Windows PowerShell에서도 업데이터가 요구하는 ZIP 경로 구분자 사용
$archive = [IO.Compression.ZipFile]::Open($stagedZip, [IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($file in Get-ChildItem -LiteralPath $payload -Recurse -File -Force) {
        $name = $file.FullName.Substring($payload.Length + 1).Replace('\','/')
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
            $archive, $file.FullName, $name, [IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
} finally {
    $archive.Dispose()
}
Move-Item -LiteralPath $stagedZip -Destination $zip -Force
foreach ($artifact in $setup,$zip) {
    $hash = (Get-FileHash -LiteralPath $artifact -Algorithm SHA256).Hash.ToLowerInvariant()
    [IO.File]::WriteAllText("$artifact.sha256", "$hash  $([IO.Path]::GetFileName($artifact))" + [Environment]::NewLine)
    Write-Output "$artifact  $hash"
}
