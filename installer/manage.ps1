param([ValidateSet('Check','Install','Remove')][string]$Action, [string]$Folder, [version]$Version, [switch]$KeepBluetoothBridge)
$ErrorActionPreference = 'Stop'
$env:PSModulePath = "$PSHOME\Modules"
$key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\DayBox'
$runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$linkDir = Join-Path ([Environment]::GetFolderPath('Programs')) 'DayBox'
$link = Join-Path $linkDir 'DayBox.lnk'
$root = [IO.Path]::GetFullPath($Folder).TrimEnd('\')
$app = Join-Path $root 'DayBox'
$exe = Join-Path $app 'DayBox.exe'
$uninstaller = Join-Path $root 'Uninstall.exe'
$manifestName = 'DayBox.Portable.json'
$data = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'DayBox'

function Assert-PlainPath([string]$path) {
    for ($current = [IO.DirectoryInfo]$path; $null -ne $current; $current = $current.Parent) {
        $item = Get-Item -LiteralPath $current.FullName -Force -ErrorAction SilentlyContinue
        if ($item -and ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw "Linked path: $current" }
    }
}
function Read-Inventory([string]$directory) {
    $file = Join-Path $directory $manifestName
    Assert-PlainPath $file
    $inventory = Get-Content -LiteralPath $file -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($inventory.Format -ne 1 -or !$inventory.Files.'DayBox.exe' -or !$inventory.Files.'DayBox.dll') { throw 'Missing package inventory' }
    return $inventory
}
function Check-Files([string]$directory, $inventory, [switch]$AllowOther) {
    $known = @{}
    foreach ($entry in $inventory.Files.PSObject.Properties) {
        $name = $entry.Name
        if ($name -notmatch '^[\w.-]+(/[\w.-]+)*$' -or $name -match '(^|/)(\.{1,2}|[^/]*\.)(/|$)' -or $entry.Value -notmatch '^[a-f0-9]{64}$') { throw 'Invalid inventory entry' }
        $path = [IO.Path]::GetFullPath((Join-Path $directory $name))
        if (!$path.StartsWith("$directory\", [StringComparison]::OrdinalIgnoreCase)) { throw 'Invalid package path' }
        $known[$path] = $entry.Value
    }
    # 목록에 없는 디렉터리를 따라가지 않도록 연결점은 열거 시점에 검사
    $pending = [System.Collections.Generic.Stack[string]]::new()
    $pending.Push($directory)
    $owned = @()
    while ($pending.Count) {
        foreach ($item in Get-ChildItem -LiteralPath $pending.Pop() -Force) {
            if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Linked entry: $item" }
            if ($item.PSIsContainer) {
                if (!$AllowOther -and !($known.Keys | Where-Object { $_.StartsWith($item.FullName+'\',[StringComparison]::OrdinalIgnoreCase) } | Select-Object -First 1)) { throw "Unknown directory: $item" }
                $pending.Push($item.FullName); continue
            }
            if ($item.FullName -eq (Join-Path $directory $manifestName)) { continue }
            if ($known.ContainsKey($item.FullName) -and (Get-FileHash -LiteralPath $item.FullName).Hash -eq $known[$item.FullName]) {
                $owned += $item.FullName
            } elseif (!$AllowOther) { throw "Unknown or modified file: $item" }
        }
    }
    if (!$AllowOther -and $owned.Count -ne $known.Count) { throw 'Incomplete package' }
    return $owned
}
function Remove-Owned([string]$directory, $files) {
    $folders = @{}
    foreach ($file in $files) {
        for ($p = [IO.Directory]::GetParent($file).FullName; $p -ne $directory; $p = [IO.Directory]::GetParent($p).FullName) { $folders[$p] = $true }
        [IO.File]::Delete($file)
    }
    [IO.File]::Delete((Join-Path $directory $manifestName))
    foreach ($p in @($folders.Keys | Sort-Object Length -Descending) + @($directory)) {
        if (![IO.Directory]::EnumerateFileSystemEntries($p).GetEnumerator().MoveNext()) { [IO.Directory]::Delete($p) }
    }
}
function Check-Unlocked($files) {
    foreach ($file in $files) {
        $s = [IO.File]::Open($file,'Open','ReadWrite','None'); $s.Dispose()
    }
}
$gate = New-Object Threading.Mutex($false, 'Local\DayBox.WindowsInstaller')
try {
    try { $held = $gate.WaitOne(0) } catch [Threading.AbandonedMutexException] { $held = $true }
    if (!$held) { throw 'Another installation is running' }
    if ($root -notmatch '^[A-Za-z]:\\.+' -or ([IO.DriveInfo]([IO.Path]::GetPathRoot($root))).DriveType -ne 'Fixed' -or
        $root -eq $data -or $root.StartsWith("$data\",[StringComparison]::OrdinalIgnoreCase) -or $data.StartsWith("$root\",[StringComparison]::OrdinalIgnoreCase)) { throw 'Choose a separate local installation folder' }
    Assert-PlainPath $root
    Assert-PlainPath $link
    $registered = Get-ItemProperty -LiteralPath $key -ErrorAction SilentlyContinue
    if ($registered -and $registered.InstallLocation -ne $root) { throw 'Use the registered installation folder' }
    $shell = New-Object -ComObject WScript.Shell
    $ownLink = (Test-Path -LiteralPath $link) -and $shell.CreateShortcut($link).TargetPath -eq $exe
    if ($Action -ne 'Remove' -and (Test-Path -LiteralPath $link) -and !$ownLink) { throw 'Start menu shortcut already exists' }
    if ($registered) {
        Assert-PlainPath $uninstaller
        if ((Get-FileHash -LiteralPath $uninstaller).Hash -ne $registered.UninstallerHash) { throw 'Uninstaller ownership mismatch' }
        Assert-PlainPath $app
        $old = Read-Inventory $app
        if ($Action -ne 'Remove' -and ([version]$old.Version -gt $Version)) { throw 'A newer version is installed' }
    } elseif ($Action -eq 'Remove' -or ((Test-Path -LiteralPath $root) -and @(Get-ChildItem -LiteralPath $root -Force | Where-Object {
        $_.Name -ne 'BluetoothBridge' -or !$_.PSIsContainer -or ($_.Attributes -band [IO.FileAttributes]::ReparsePoint)
    }).Count)) { throw 'Choose an empty folder' }
    if ($Action -eq 'Check') { return }
    if ($registered) {
        if (Get-ChildItem -LiteralPath $root -Force -Filter '.daybox-update-*') { throw 'Finish the active app update first' }
        $files = @(Check-Files $app $old -AllowOther:($Action -eq 'Remove'))
        Check-Unlocked ($files + @(Join-Path $app $manifestName))
    }
    $startup = (Get-ItemProperty -LiteralPath $runKey -ErrorAction SilentlyContinue).DayBox
    if ($Action -eq 'Remove') {
        if (!$KeepBluetoothBridge -and (Test-Path -LiteralPath (Join-Path $root 'BluetoothBridge'))) {
            if ($files -notcontains $exe -or $files -notcontains (Join-Path $app 'DayBox.dll')) { throw 'Cannot verify the installed bridge removal program' }
            $bridgeRemoval = Start-Process -FilePath $exe -ArgumentList '--remove-bluetooth-bridge' -WindowStyle Hidden -Wait -PassThru
            if ($bridgeRemoval.ExitCode -ne 0) { throw 'Bluetooth 브리지와 방화벽 규칙을 제거하지 못했습니다. 관리자 승인과 브리지 상태를 확인하세요.' }
        }
        Remove-Owned $app $files
        if ($ownLink) { [IO.File]::Delete($link); if (!(Get-ChildItem -LiteralPath $linkDir -Force)) { [IO.Directory]::Delete($linkDir) } }
        if ($startup -eq ('"'+$exe+'"')) { Remove-ItemProperty -LiteralPath $runKey -Name DayBox }
        Remove-Item -LiteralPath $key
        return
    }
    [void][IO.Directory]::CreateDirectory($root)
    $stage = Join-Path $root ('.install-' + [guid]::NewGuid().ToString('N'))
    $next = Join-Path $stage 'next'
    $previous = Join-Path $stage 'previous'
    [void][IO.Directory]::CreateDirectory($stage)
    try {
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'payload') -Destination $next -Recurse
        $new = Read-Inventory $next
        if ([version]$new.Version -ne $Version) { throw 'Package version mismatch' }
        $null = Check-Files $next $new
        if ($registered) { [IO.Directory]::Move($app,$previous); [IO.File]::Move($uninstaller,(Join-Path $stage 'old-uninstall.exe')) }
        [IO.Directory]::Move($next,$app)
        $swapped = $true
        [IO.File]::Copy((Join-Path $PSScriptRoot 'Uninstall.exe'),$uninstaller)
        [void][IO.Directory]::CreateDirectory($linkDir)
        $shortcut = $shell.CreateShortcut($link); $shortcut.TargetPath = $exe; $shortcut.WorkingDirectory = $app; $shortcut.IconLocation = "$exe,0"; $shortcut.Save()
        if (!$registered) { $null = New-Item $key -Force }
        $values = @{DisplayName='DayBox'; Publisher='ghmin'; DisplayVersion=$Version.ToString(); InstallLocation=$root; DisplayIcon=$exe; UninstallString=('"'+$uninstaller+'"'); UninstallerHash=(Get-FileHash -LiteralPath $uninstaller).Hash}
        foreach ($name in $values.Keys) { Set-ItemProperty -LiteralPath $key -Name $name -Value $values[$name] }
        if ($startup -match '^"[^"]+\\DayBox\.exe"$') { Set-ItemProperty -LiteralPath $runKey -Name DayBox -Value ('"'+$exe+'"') }
        $complete = $true
    } catch {
        if ($swapped) { [IO.Directory]::Move($app,$next); [IO.File]::Delete($uninstaller) }
        if (Test-Path -LiteralPath $previous) { [IO.Directory]::Move($previous,$app) }
        if (Test-Path -LiteralPath (Join-Path $stage 'old-uninstall.exe')) { [IO.File]::Move((Join-Path $stage 'old-uninstall.exe'),$uninstaller) }
        if (!$registered) {
            if (!$ownLink -and (Test-Path -LiteralPath $link) -and $shell.CreateShortcut($link).TargetPath -eq $exe) { [IO.File]::Delete($link) }
            if (Test-Path -LiteralPath $key) { Remove-Item -LiteralPath $key }
        } else {
            foreach ($name in $values.Keys) { Set-ItemProperty -LiteralPath $key -Name $name -Value $registered.$name }
        }
        throw
    } finally {
        # 검증된 기존 패키지 또는 이번 작업에서 생성한 임시 파일만 정리
        if ((Split-Path $stage) -eq $root -and (Split-Path -Leaf $stage) -match '^\.install-[a-f0-9]{32}$' -and
            (!(Test-Path -LiteralPath $previous) -or $complete) -and (!(Test-Path -LiteralPath (Join-Path $stage 'old-uninstall.exe')) -or $complete)) {
            Assert-PlainPath $stage
            Remove-Item -LiteralPath $stage -Force -Recurse
        }
    }
} catch {
    [Console]::Error.WriteLine($_.Exception.Message)
    exit 2
} finally {
    if ($held) { $gate.ReleaseMutex() }; $gate.Dispose()
}
