$ErrorActionPreference = 'Stop'
$source = $PSScriptRoot
$target = $env:TARGET_DIR
$context = $source

try {
    if (!$target) {
        $candidates = @()
        if (Test-Path -LiteralPath (Join-Path $source 'coreclr.dll')) { $candidates += $source }
        $key = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{D1A3961E-745B-4C6A-914F-94B5E8BC2901}_is1'
        foreach ($root in 'HKCU:', 'HKLM:') {
            $installed = (Get-ItemProperty -LiteralPath "$root\$key" -ErrorAction SilentlyContinue).InstallLocation
            if ($installed) { $candidates += $installed }
        }
        $candidates += "$env:LOCALAPPDATA\Programs\LuxPresenter", "$env:ProgramFiles\LuxPresenter", "${env:ProgramFiles(x86)}\LuxPresenter", 'E:\LuxPresenter\Build', 'E:\LuxPresenter\Portable'
        $target = $candidates | Where-Object { [IO.File]::Exists((Join-Path $_ 'LuxPresenter.exe')) } | Select-Object -First 1
        if (!$target) { $target = (Read-Host 'LuxPresenter installation folder').Trim('"') }
    }
    if (!$target -or ![IO.File]::Exists((Join-Path $target 'LuxPresenter.exe'))) { throw "LuxPresenter.exe was not found in '$target'." }
    Write-Host "Installation folder: $target"
    $context = Join-Path $source 'LuxPresenter.dll'
    $version = [Diagnostics.FileVersionInfo]::GetVersionInfo($context).ProductVersion.Split('+')[0]
    $pending = [Collections.Generic.List[object]]::new()

    function Get-PatchHash($path) {
        $stream = [IO.File]::OpenRead($path)
        try {
            $sha = [Security.Cryptography.SHA256]::Create()
            try { [Convert]::ToBase64String($sha.ComputeHash($stream)) }
            finally { $sha.Dispose() }
        } finally { $stream.Dispose() }
    }

    function Compare-PatchFile($file, $destination) {
        try {
            if ([IO.File]::Exists($destination) -and
                (Get-PatchHash $file) -eq (Get-PatchHash $destination)) { return }
            $pending.Add(@{ Source = $file; Destination = $destination })
        } catch {
            throw "Checking '$file' against '$destination': $($_.Exception.GetBaseException().Message)"
        }
    }

    $context = "Checking patch files"
    foreach ($file in Get-ChildItem -LiteralPath $source -File) {
        if ($file.Extension -in '.dll','.json','.pdb' -or
            $file.Name -in 'LuxPresenter.exe','impress_bridge.py','Update.bat','ApplyPatch.ps1') {
            Compare-PatchFile $file.FullName (Join-Path $target $file.Name)
        }
    }
    $engine = Join-Path $source 'Engines\LibreOffice'
    if ([IO.Directory]::Exists($engine)) {
        foreach ($file in Get-ChildItem -LiteralPath $engine -File -Recurse) {
            Compare-PatchFile $file.FullName (Join-Path $target $file.FullName.Substring($source.Length + 1))
        }
    }
    $bible = Join-Path $source 'Data\bibles.json'
    if ([IO.File]::Exists($bible)) {
        Compare-PatchFile $bible (Join-Path $target 'Data\bibles.json')
        $profileData = Join-Path $env:APPDATA 'LuxPresenter\Data'
        if ([IO.Directory]::Exists($profileData)) { Compare-PatchFile $bible (Join-Path $profileData 'bibles.json') }
    }
    if (!$pending.Count) {
        Write-Host "LuxPresenter $version is already up to date. All patch files match."
        exit 0
    }
    if (Get-Process -Name LuxPresenter -ErrorAction SilentlyContinue) {
        Write-Host 'Close LuxPresenter before applying this patch.'
        exit 1
    }
    foreach ($item in $pending) {
        $context = "Copying '$($item.Source)' to '$($item.Destination)'"
        $dir = [IO.Path]::GetDirectoryName($item.Destination)
        [void][IO.Directory]::CreateDirectory($dir)
        $temp = Join-Path $dir ([IO.Path]::GetRandomFileName())
        try {
            [IO.File]::Copy($item.Source, $temp)
            if ([IO.File]::Exists($item.Destination)) {
                [IO.File]::Replace($temp, $item.Destination, [System.Management.Automation.Language.NullString]::Value)
            } else {
                [IO.File]::Move($temp, $item.Destination)
            }
        } finally {
            if ([IO.File]::Exists($temp)) { [IO.File]::Delete($temp) }
        }
    }
    Write-Host "Update successful. LuxPresenter $version is up to date."
} catch {
    [Console]::Error.WriteLine("[ERROR] $context - $($_.Exception.GetBaseException().Message)")
    exit 1
}
