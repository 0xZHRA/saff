# Builds Saff.exe and packs Saff.zip for a release. Run: powershell -ExecutionPolicy Bypass -File release\pack.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
cmd /c "`"$root\build.bat`" <nul"
if ($LASTEXITCODE) { exit 1 }
$tmp = Join-Path $env:TEMP ('saff-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $tmp | Out-Null
Copy-Item "$root\Saff.exe" $tmp
Copy-Item "$root\LICENSE" "$tmp\LICENSE.txt"
Copy-Item "$root\fonts\OFL.txt" $tmp
# UTF-8 with a mark at the start, so Notepad always shows the Arabic
[IO.File]::WriteAllText("$tmp\README.txt", [IO.File]::ReadAllText("$PSScriptRoot\README.txt"), (New-Object Text.UTF8Encoding $true))
Compress-Archive "$tmp\*" "$root\Saff.zip" -Force
Remove-Item $tmp -Recurse
Get-Item "$root\Saff.exe", "$root\Saff.zip" | ForEach-Object { '{0}  {1} bytes  SHA-256 {2}' -f $_.Name, $_.Length, (Get-FileHash $_.FullName).Hash }
