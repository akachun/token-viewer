# Antigravity supplies the session JSON on stdin. Publish only its quota object.
$ErrorActionPreference = 'Stop'
[Console]::InputEncoding = [System.Text.Encoding]::UTF8
$payload = [Console]::In.ReadToEnd() | ConvertFrom-Json
if ($payload.quota -isnot [PSCustomObject]) { exit 0 }

$directory = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'TokenViewer'
[IO.Directory]::CreateDirectory($directory) | Out-Null
$destination = Join-Path $directory 'antigravity-status.json'
$temporary = Join-Path $directory ('.antigravity-status.' + [Guid]::NewGuid().ToString('N'))
try {
    [IO.File]::WriteAllText($temporary, ($payload.quota | ConvertTo-Json -Depth 10 -Compress))
    if ([IO.File]::Exists($destination)) {
        [IO.File]::Replace($temporary, $destination, [NullString]::Value)
    } else {
        [IO.File]::Move($temporary, $destination)
    }
} catch [IO.IOException] {
    # Another CLI session can publish at the same time. Its snapshot is already available.
} finally {
    [IO.File]::Delete($temporary)
}
