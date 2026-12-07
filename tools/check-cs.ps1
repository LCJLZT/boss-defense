# 轻量 C# 语法体检：括号/字符串/注释配平 + 主类型名与文件名一致
# 不依赖 Unity，用来在没有编译器的机器上先排掉最致命的笔误。
param([string]$Root)

$files = Get-ChildItem -LiteralPath $Root -Recurse -Filter *.cs
$problems = 0

foreach ($f in $files) {
    $src = [System.IO.File]::ReadAllText($f.FullName)
    $len = $src.Length
    $i = 0
    $depthBrace = 0
    $depthParen = 0
    $depthBracket = 0
    $line = 1
    $minBrace = 0
    $err = @()

    while ($i -lt $len) {
        $c = $src[$i]
        $n = if ($i + 1 -lt $len) { $src[$i + 1] } else { [char]0 }

        if ($c -eq "`n") { $line++ }

        # 行注释
        if ($c -eq '/' -and $n -eq '/') {
            while ($i -lt $len -and $src[$i] -ne "`n") { $i++ }
            continue
        }
        # 块注释
        if ($c -eq '/' -and $n -eq '*') {
            $i += 2
            while ($i -lt $len) {
                if ($src[$i] -eq "`n") { $line++ }
                if ($src[$i] -eq '*' -and $i + 1 -lt $len -and $src[$i + 1] -eq '/') { $i += 2; break }
                $i++
            }
            continue
        }
        # 逐字字符串 @"..."
        if ($c -eq '@' -and $n -eq '"') {
            $i += 2
            while ($i -lt $len) {
                if ($src[$i] -eq "`n") { $line++ }
                if ($src[$i] -eq '"') {
                    if ($i + 1 -lt $len -and $src[$i + 1] -eq '"') { $i += 2; continue }
                    $i++
                    break
                }
                $i++
            }
            continue
        }
        # 普通字符串
        if ($c -eq '"') {
            $i++
            $closed = $false
            while ($i -lt $len) {
                $d = $src[$i]
                if ($d -eq '`') { $i += 2; continue }
                if ($d -eq "`n") { break }
                if ($d -eq '"') { $i++; $closed = $true; break }
                $i++
            }
            if (-not $closed) { $err += "第 $line 行：字符串没有闭合" }
            continue
        }
        # 字符字面量
        if ($c -eq "'") {
            $i++
            while ($i -lt $len) {
                $d = $src[$i]
                if ($d -eq '`') { $i += 2; continue }
                if ($d -eq "'") { $i++; break }
                if ($d -eq "`n") { break }
                $i++
            }
            continue
        }

        switch ($c) {
            '{' { $depthBrace++ }
            '}' { $depthBrace--; if ($depthBrace -lt $minBrace) { $minBrace = $depthBrace } }
            '(' { $depthParen++ }
            ')' { $depthParen-- }
            '[' { $depthBracket++ }
            ']' { $depthBracket-- }
        }
        $i++
    }

    if ($depthBrace -ne 0) { $err += "花括号不平衡：末尾深度 $depthBrace（多出 $([math]::Abs($depthBrace)) 个）" }
    if ($minBrace -lt 0) { $err += "出现过多余的右花括号（最小深度 $minBrace）" }
    if ($depthParen -ne 0) { $err += "圆括号不平衡：末尾深度 $depthParen" }
    if ($depthBracket -ne 0) { $err += "方括号不平衡：末尾深度 $depthBracket" }

    # 主类型名 == 文件名
    $base = [System.IO.Path]::GetFileNameWithoutExtension($f.Name)
    $typeNames = @()
    foreach ($m in [regex]::Matches($src, '(?m)^\s*(?:public|internal)?\s*(?:static\s+|abstract\s+|sealed\s+|partial\s+)*(?:class|struct|interface|enum)\s+([A-Za-z_][A-Za-z0-9_]*)')) {
        $typeNames += $m.Groups[1].Value
    }
    if ($typeNames.Count -eq 0) { $err += "没有解析到任何类型定义" }
    elseif ($typeNames -notcontains $base) { $err += "文件名 '$base' 与主类型名（$($typeNames -join ', ')）不一致 —— MonoEntity 脚本会挂不上" }

    if ($err.Count -gt 0) {
        $problems++
        Write-Output ("[!] " + $f.Name)
        foreach ($e in $err) { Write-Output ("      " + $e) }
    }
    else {
        Write-Output ("[OK] " + $f.Name + "  (类型: " + ($typeNames -join ', ') + ", 行数 " + ($src -split "`n").Count + ")")
    }
}

Write-Output ""
Write-Output ("共检查 " + $files.Count + " 个文件，问题文件 " + $problems + " 个")
