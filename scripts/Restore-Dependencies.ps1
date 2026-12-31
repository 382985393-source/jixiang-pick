# Restore missing dependencies from a local release ZIP, or verify an existing installation.
[CmdletBinding()]
param([string]$Archive)
$ErrorActionPreference = 'Stop'
$base = Split-Path -Parent $PSScriptRoot
$lock = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'dependencies.json') -Encoding UTF8 -Raw | ConvertFrom-Json
$missing = @()
$seen = @{}
if (!$lock -or $base -notmatch '^[D-Z]:\\') { throw '请在非系统盘运行。 Use a local non-system drive.' }
foreach ($item in $lock) {
    $name = $item.path
    if ($name -cnotmatch '^(runtime|vendor)/[^\\:]+$' -or $name -match '(^|/)\.{1,2}(/|$)' -or
        $seen[$name] -or $item.sha256 -cnotmatch '^[a-f0-9]{64}$' -or $item.size -lt 0) {
        throw '无效的依赖清单。 Invalid dependency manifest.'
    }
    $seen[$name] = $true
    $file = Join-Path $base $name
    for ($p = $file; $p -and $p -ne $base; $p = Split-Path -Parent $p) {
        if ((Test-Path -LiteralPath $p) -and ((Get-Item -Force -LiteralPath $p).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "拒绝链接。 Linked path rejected. $name"
        }
    }
    if (Test-Path -LiteralPath $file) {
        if (!(Test-Path -LiteralPath $file -PathType Leaf) -or (Get-FileHash -Algorithm SHA256 -LiteralPath $file).Hash -ne $item.sha256) {
            throw "依赖已改变，请在新目录恢复。 Modified dependency. Start in a clean directory. $name"
        }
    } else {
        $missing += $item
    }
}
foreach ($required in 'runtime/node.exe','runtime/playwright-core/index.mjs','vendor/impeccable/impeccable.exe') {
    if (!$seen[$required]) { throw "依赖清单不全。 Incomplete manifest. $required" }
}
if ($missing.Count -gt 0) {
    if (!$Archive) { throw '缺少运行文件。请先运行 scripts\Restore-Dependencies.ps1 -Archive <ZIP>。 Missing dependencies. Run scripts\Restore-Dependencies.ps1 -Archive <ZIP> first.' }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $Archive).Path)
    try {
        # Validate every missing entry before creating files. Never extract arbitrary ZIP paths.
        foreach ($item in $missing) {
            $entry = $zip.GetEntry($item.path)
            if (!$entry -or $entry.Length -ne $item.size) { throw "压缩包不匹配。 Unexpected archive. $($item.path)" }
            $stream = $entry.Open()
            try { $hash = (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash }
            finally { $stream.Dispose() }
            if ($hash -ne $item.sha256) { throw "文件校验失败。 Checksum mismatch. $($item.path)" }
        }
        foreach ($item in $missing) {
            $file = Join-Path $base $item.path
            [void][IO.Directory]::CreateDirectory((Split-Path -Parent $file))
            [IO.Compression.ZipFileExtensions]::ExtractToFile($zip.GetEntry($item.path), $file, $false)
            if ((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $item.sha256) {
                throw "恢复后校验失败。 Restored file mismatch. $($item.path)"
            }
        }
    } finally { $zip.Dispose() }
}
Write-Output "已验证运行文件。 Verified dependencies ($($lock.Count))."
