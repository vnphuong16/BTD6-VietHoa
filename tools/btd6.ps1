param([ValidateSet('extract','export','remap','ids','review','check','build','install','restore')][string]$Cmd, [int]$PartSize = 400, [string]$ViDir = '',
    [string]$Game = 'C:\Program Files (x86)\Steam\steamapps\common\BloonsTD6')
# Công cụ Việt hóa BTD6
#  extract: chép bundle + catalog gốc từ game vào backup\, giải nén ra extracted\ (chạy đầu tiên và sau mỗi lần game cập nhật)
#  export : xuất English/FrontierEnglish -> translate\en\partNN.tsv  (key \t id \t text)
#  remap  : sau khi game cập nhật (đã chạy extract): ghép bản dịch cũ vào mã câu mới theo id,
#           câu mới / câu đổi nội dung ghi ra work\todo.tsv
#  ids    : ghi lại chỉ mục translate\ids.tsv (mã \t id \t dấu vân tay câu tiếng Anh)
#  review : rà soát thuật ngữ không thống nhất -> work\review.txt
#  check  : kiểm tra translate\vi\partNN.tsv (thiếu key, sai placeholder)
#  build  : tạo output\English.xml, output\FrontierEnglish.xml và 2 bundle (Full/Half) trong output\
#  install: chép bundle đã build vào game (game phải tắt)
#  restore: chép bundle gốc từ backup\ vào game
$ErrorActionPreference = 'Stop'
$d = Split-Path $PSScriptRoot -Parent
$aa = "$Game\BloonsTD6_Data\StreamingAssets\aa\StandaloneWindows64"
$utf8 = New-Object System.Text.UTF8Encoding($false)
$rxT = [regex]'(?s)<T id="([^"]*)">(.*?)</T>'
$files = [ordered]@{ E = 'English'; F = 'FrontierEnglish' }

function Unx([string]$s) { $s.Replace('&lt;', '<').Replace('&gt;', '>').Replace('&quot;', '"').Replace('&apos;', "'").Replace('&amp;', '&') }
function Enx([string]$s) { $s.Replace('&', '&amp;').Replace('<', '&lt;').Replace('>', '&gt;') }
function Esc([string]$s) { $s.Replace('\', '\\').Replace("`r", '\r').Replace("`n", '\n').Replace("`t", '\t') }
function UnEsc([string]$s) { [regex]::Replace($s, '\\(.)', { param($m) switch ($m.Groups[1].Value) { 'n' { "`n" } 'r' { "`r" } 't' { "`t" } default { $m.Groups[1].Value } } }) }

function Get-Bundle { (Get-ChildItem "$d\backup\Full" -Filter 'localization_assets_all_*.bundle' | Select-Object -First 1).Name }

function Read-Vi {
    $vi = New-Object 'System.Collections.Generic.Dictionary[string,string]'
    foreach ($f in Get-ChildItem $(if ($ViDir) { "$ViDir\part*.tsv" } else { "$d\translate\vi\part*.tsv" }) -ErrorAction SilentlyContinue | Sort-Object Name) {
        foreach ($line in [IO.File]::ReadAllLines($f.FullName, $utf8)) {
            if ($line -eq '') { continue }
            $i = $line.IndexOf("`t"); if ($i -lt 0) { continue }
            $vi[$line.Substring(0, $i)] = $line.Substring($i + 1)
        }
    }
    return , $vi
}

function Get-Entries {
    $list = New-Object System.Collections.Generic.List[object]
    foreach ($p in $files.GetEnumerator()) {
        $raw = [IO.File]::ReadAllText("$d\extracted\Full\$($p.Value)", $utf8)
        $i = 0
        foreach ($m in $rxT.Matches($raw)) { $i++; $list.Add([pscustomobject]@{ Key = ('{0}{1:D5}' -f $p.Key, $i); Id = $m.Groups[1].Value; Text = (Esc (Unx $m.Groups[2].Value)) }) }
    }
    return , $list
}

$sha = [Security.Cryptography.SHA1]::Create()
function Fp([string]$s) { [BitConverter]::ToString($sha.ComputeHash($utf8.GetBytes($s)), 0, 5).Replace('-', '').ToLower() }
function Save-Ids($e) { [IO.File]::WriteAllLines("$d\translate\ids.tsv", [string[]]@($e | ForEach-Object { "$($_.Key)`t$($_.Id)`t$(Fp $_.Text)" }), $utf8) }

$ph = '\{[^}]*\}|\[[A-Za-z_ ]+ Slot\]|\[[a-z_]+\]|<[^>]+>|\\n'
function PhSig([string]$s) { (([regex]::Matches($s, $ph) | ForEach-Object { $_.Value } | Where-Object { $_ -ne '\n' } | Sort-Object) -join '|') }

switch ($Cmd) {
    'extract' {
        # Game đang cài bản Việt hóa thì lấy bản gốc mà bộ cài đã sao lưu
        $vh = "$Game\_viethoa\backup"
        if (Test-Path "$vh\catalog.bin") { $src = $vh; $cat = "$vh\catalog.bin" } else { $src = $aa; $cat = "$(Split-Path $aa -Parent)\catalog.bin" }
        foreach ($q in 'Full', 'Half') {
            New-Item -ItemType Directory -Force "$d\backup\$q" | Out-Null
            Remove-Item "$d\backup\$q\*.bundle"
            Copy-Item "$src\$q\localization_assets_all_*.bundle" "$d\backup\$q"
        }
        Copy-Item $cat "$d\backup\catalog.bin" -Force
        & "$d\bin\UnityBundle.exe" extract "$d\backup\Full\$(Get-Bundle)" "$d\extracted\Full"
        if ($LASTEXITCODE -ne 0) { throw 'UnityBundle extract failed' }
        "Extracted from $src"
    }
    'export' {
        $e = Get-Entries
        New-Item -ItemType Directory -Force "$d\translate\en", "$d\translate\vi" | Out-Null
        $n = 0; $part = 0; $buf = New-Object System.Collections.Generic.List[string]; $chars = 0
        foreach ($x in $e) {
            $buf.Add("$($x.Key)`t$($x.Id)`t$($x.Text)"); $chars += $x.Text.Length
            if ($buf.Count -ge $PartSize -or $chars -ge 18000) { $part++; [IO.File]::WriteAllLines(("$d\translate\en\part{0:D2}.tsv" -f $part), $buf, $utf8); $buf.Clear(); $chars = 0 }
        }
        if ($buf.Count) { $part++; [IO.File]::WriteAllLines(("$d\translate\en\part{0:D2}.tsv" -f $part), $buf, $utf8) }
        "Exported $($e.Count) entries into $part parts"
    }
    'ids' { $e = Get-Entries; Save-Ids $e; "ids=$($e.Count)" }
    'remap' {
        $e = Get-Entries; $vi = Read-Vi
        if (-not (Test-Path "$d\translate\ids.tsv")) { throw 'Thieu translate\ids.tsv' }
        $old = New-Object 'System.Collections.Generic.Dictionary[string,object]'
        foreach ($l in [IO.File]::ReadAllLines("$d\translate\ids.tsv", $utf8)) { $p = $l.Split("`t"); $old["$($p[0][0])$($p[1])"] = $p }
        New-Item -ItemType Directory -Force "$d\work", "$d\translate\en" | Out-Null
        Remove-Item "$d\translate\en\part*.tsv", "$d\translate\vi\part*.tsv"
        $todo = New-Object System.Collections.Generic.List[string]
        $be = New-Object System.Collections.Generic.List[string]; $bv = New-Object System.Collections.Generic.List[string]
        $part = 0; $chars = 0; $n = 0; $new = 0; $chg = 0; $hit = New-Object 'System.Collections.Generic.HashSet[string]'
        foreach ($x in $e) {
            $n++; $k = "$($x.Key[0])$($x.Id)"; $v = $null
            if ($old.ContainsKey($k)) {
                [void]$hit.Add($k); $o = $old[$k]
                if ($vi.ContainsKey($o[0])) { $v = $vi[$o[0]] }
                if ($null -ne $v -and $o[2] -ne (Fp $x.Text)) { $chg++; $todo.Add("DOI`t$($x.Key)`t$($x.Id)`t$($x.Text)`t$v") }
            }
            if ($null -eq $v) { $new++; $todo.Add("MOI`t$($x.Key)`t$($x.Id)`t$($x.Text)`t") } else { $bv.Add("$($x.Key)`t$v") }
            $be.Add("$($x.Key)`t$($x.Id)`t$($x.Text)"); $chars += $x.Text.Length
            if ($be.Count -ge $PartSize -or $chars -ge 18000 -or $n -eq $e.Count) {
                $part++; $f = 'part{0:D2}.tsv' -f $part
                [IO.File]::WriteAllLines("$d\translate\en\$f", $be, $utf8); [IO.File]::WriteAllLines("$d\translate\vi\$f", $bv, $utf8)
                $be.Clear(); $bv.Clear(); $chars = 0
            }
        }
        [IO.File]::WriteAllLines("$d\work\todo.tsv", $todo, $utf8)
        Save-Ids $e
        "entries=$n moi=$new doi=$chg bo=$($old.Count - $hit.Count) -> work\todo.tsv"
    }
    'review' {
        $e = Get-Entries; $vi = Read-Vi; New-Item -ItemType Directory -Force "$d\work" | Out-Null
        [IO.File]::WriteAllLines("$d\work\merged.tsv", [string[]]@($e | Where-Object { $vi.ContainsKey($_.Key) } | ForEach-Object { "$($_.Key)`t$($_.Text)`t$($vi[$_.Key])" }), $utf8)
        & "$d\bin\Review.exe" "$d\work\merged.tsv" "$d\work\review.txt"
        if ($LASTEXITCODE -ne 0) { throw 'Review failed' }
        'Xem work\review.txt'
    }
    'check' {
        $e = Get-Entries; $vi = Read-Vi; $miss = 0; $bad = 0
        $missParts = @{}
        foreach ($x in $e) {
            if (-not $vi.ContainsKey($x.Key)) { $miss++; continue }
            if ((PhSig $x.Text) -ne (PhSig $vi[$x.Key])) { $bad++; if ($bad -le 60) { "PH [$($x.Key)] en=$(PhSig $x.Text) vi=$(PhSig $vi[$x.Key])" } }
        }
        "entries=$($e.Count) translated=$($vi.Count) missing=$miss placeholder_mismatch=$bad"
    }
    'build' {
        $vi = Read-Vi; $fb = 0; $used = 0
        New-Item -ItemType Directory -Force "$d\output" | Out-Null
        $args2 = @()
        foreach ($p in $files.GetEnumerator()) {
            $raw = [IO.File]::ReadAllText("$d\extracted\Full\$($p.Value)", $utf8)
            $script:i = 0; $script:pk = $p.Key
            $new = $rxT.Replace($raw, {
                    param($m)
                    $script:i++; $k = '{0}{1:D5}' -f $script:pk, $script:i
                    if ($vi.ContainsKey($k)) {
                        $en = Esc (Unx $m.Groups[2].Value)
                        if ((PhSig $en) -eq (PhSig $vi[$k])) { $script:used++; return '<T id="' + $m.Groups[1].Value + '">' + (Enx (UnEsc $vi[$k])) + '</T>' }
                        $script:fb++
                    }
                    return $m.Value
                })
            [IO.File]::WriteAllText("$d\output\$($p.Value).xml", $new, $utf8)
            [xml]$null = $new  # phải là XML hợp lệ
            $args2 += "$($p.Value)=$d\output\$($p.Value).xml"
        }
        "applied=$script:used fallback_placeholder=$script:fb"
        # font tiếng Việt: fonts\fonts.txt, mỗi dòng "pathId=file.ttf|cỡ"
        $fc = "$d\fonts\fonts.txt"
        if (Test-Path $fc) {
            foreach ($l in Get-Content $fc -Encoding UTF8) {
                if ($l -match '^\s*(-?\d+)\s*=\s*(.+?)\s*\|\s*([\d.]+)') { $args2 += "font:$($Matches[1])=$([Environment]::ExpandEnvironmentVariables($Matches[2]))|$($Matches[3])" }
            }
        }
        $b = Get-Bundle
        foreach ($q in 'Full', 'Half') {
            New-Item -ItemType Directory -Force "$d\output\$q" | Out-Null
            & "$d\bin\UnityBundle.exe" replace "$d\backup\$q\$b" "$d\output\$q\$b" @args2
            if ($LASTEXITCODE -ne 0) { throw "UnityBundle failed" }
        }
    }
    'install' {
        if (Get-Process | Where-Object Name -like 'BloonsTD6*') { throw 'Hay tat game truoc' }
        $b = Get-Bundle
        foreach ($q in 'Full', 'Half') { Copy-Item "$d\output\$q\$b" "$aa\$q\$b" -Force }
        & "$d\bin\UnityBundle.exe" nocrc "$aa\..\catalog.bin" $b (Get-Item "$d\backup\Full\$b").Length; if ($LASTEXITCODE -ne 0) { throw "nocrc failed" }
        "Installed $b"
    }
    'restore' {
        $b = Get-Bundle
        foreach ($q in 'Full', 'Half') { Copy-Item "$d\backup\$q\$b" "$aa\$q\$b" -Force }
        Copy-Item "$d\backup\catalog.bin" "$aa\..\catalog.bin" -Force
        "Restored $b"
    }
}
