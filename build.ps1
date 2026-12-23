param([switch]$SkipInstaller, [switch]$ToolsOnly)
# Biên dịch công cụ, dựng dữ liệu, đóng gói bộ cài và ghi SHA-256
$ErrorActionPreference = 'Stop'
$d = $PSScriptRoot
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $SkipInstaller -and -not $ToolsOnly -and -not $iscc) { throw 'Can cai Inno Setup 6: https://jrsoftware.org/isdl.php' }

New-Item -ItemType Directory -Force "$d\bin" | Out-Null
& "$fw\csc.exe" /nologo /optimize /nowarn:649 "/out:$d\bin\UnityBundle.exe" "/r:$fw\WPF\PresentationCore.dll" "/r:$fw\WPF\WindowsBase.dll" /r:System.Xaml.dll "$d\tools\UnityBundle.cs" "$d\tools\TypeTree.cs" "$d\tools\FontGen.cs"
if ($LASTEXITCODE -ne 0) { throw 'csc that bai' }
& "$fw\csc.exe" /nologo /optimize "/out:$d\bin\Review.exe" "$d\tools\Review.cs"
if ($LASTEXITCODE -ne 0) { throw 'csc that bai' }
Copy-Item "$d\tools\commonstrings.txt" "$d\bin" -Force
if ($ToolsOnly) { return }

& "$d\tools\btd6.ps1" check
& "$d\tools\btd6.ps1" build

if ($SkipInstaller) { return }
& $iscc /Q "$d\installer\BTD6_VietHoa.iss"
if ($LASTEXITCODE -ne 0) { throw 'ISCC that bai' }
$exe = "$d\dist\BTD6_VietHoa_Setup.exe"
$hash = (Get-FileHash $exe -Algorithm SHA256).Hash.ToLower()
[IO.File]::WriteAllText("$exe.sha256", "$hash  BTD6_VietHoa_Setup.exe`n")
"$hash  BTD6_VietHoa_Setup.exe"
