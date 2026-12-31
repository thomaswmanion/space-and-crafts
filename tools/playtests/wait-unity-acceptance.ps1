param(
    [Parameter(Mandatory = $true)][string]$MenuPath,
    [string]$ProjectPath = (Get-Location).Path,
    [string]$ResultPattern = '\[ArrivalLandBatch\] (PASS|FAIL):',
    [int]$TimeoutSeconds = 600
)

$ErrorActionPreference = 'Stop'
$log = Join-Path $ProjectPath 'Logs/Editor.log'
if (!(Test-Path -LiteralPath $log)) { throw "Unity log not found at $log" }
$offset = (Get-Item -LiteralPath $log).Length
$carry = ''
$deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
Push-Location $ProjectPath
try {
    & unity command editor invoke_menu --caller plugin --skill unity-pipeline -- --path $MenuPath --format json
    if ($LASTEXITCODE -ne 0) { throw 'Unity menu invocation failed.' }
    while ([DateTime]::UtcNow -lt $deadline) {
        Start-Sleep -Seconds 5
        $stream = [System.IO.File]::Open($log, [System.IO.FileMode]::Open,
            [System.IO.FileAccess]::Read, [System.IO.FileShare]::ReadWrite -bor [System.IO.FileShare]::Delete)
        try {
            if ($stream.Length -lt $offset) { $offset = 0; $carry = '' }
            $stream.Position = $offset
            $reader = [System.IO.StreamReader]::new($stream, [System.Text.Encoding]::UTF8, $true, 4096, $true)
            try { $chunk = $reader.ReadToEnd(); $offset = $stream.Position }
            finally { $reader.Dispose() }
        } finally { $stream.Dispose() }
        $carry += $chunk
        $lines = $carry -split "`n"
        $carry = $lines[-1]
        foreach ($line in $lines[0..([Math]::Max(0, $lines.Length - 2))]) {
            if ($line -match $ResultPattern) {
                Write-Output $line.Trim()
                if ($line -match '\bFAIL\b') { exit 2 }
                exit 0
            }
        }
        if ($carry.Length -gt 65536) { $carry = $carry.Substring($carry.Length - 65536) }
    }
    throw "Timed out waiting for a new Unity acceptance result after $TimeoutSeconds seconds."
} finally { Pop-Location }
