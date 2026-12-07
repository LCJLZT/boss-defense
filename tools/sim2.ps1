# 离线战斗仿真（聚合模型，快速扫描版）
# 与离散版的区别：同一位置的小怪合并成"火力点"，按 (数量 × DPS × dt) 连续结算伤害。
# 与逐发结算相比会略微乐观（忽略最后一发的溢出伤害），用于判断趋势与找断崖位置足够。
param(
    [string]$Policy = 'clump',
    [double]$HpMult = 1.0,
    [double]$StartMana = 100.0,
    [double]$Regen = 2.0,
    [double]$KillReward = 5.0,
    [double]$MinionDps = 9.375,
    [double]$NestHp = 100.0,
    [switch]$Quiet
)

$dt = 0.05
$pathPts = @(
    @{x=-18.0; z=-10.0}, @{x= -8.0; z=-10.0}, @{x= -8.0; z= 2.0},
    @{x=  2.0; z=  2.0}, @{x=  2.0; z= 10.0}, @{x= 14.0; z= 10.0}
)
$segs = @(); $cum = 0.0
for ($i = 0; $i -lt $pathPts.Count - 1; $i++) {
    $a = $pathPts[$i]; $b = $pathPts[$i + 1]
    $len = [math]::Sqrt([math]::Pow($b.x - $a.x, 2) + [math]::Pow($b.z - $a.z, 2))
    $segs += @{ a = $a; b = $b; start = $cum; len = $len }
    $cum += $len
}
$totalLen = $cum

function S2X([double]$s) {
    if ($s -le 0) { return $segs[0].a }
    foreach ($sg in $segs) {
        if ($s -le $sg.start + $sg.len + 0.000001) {
            $t = ($s - $sg.start) / $sg.len
            if ($t -lt 0) { $t = 0 }; if ($t -gt 1) { $t = 1 }
            return @{ x = $sg.a.x + ($sg.b.x - $sg.a.x) * $t; z = $sg.a.z + ($sg.b.z - $sg.a.z) * $t }
        }
    }
    return $segs[$segs.Count - 1].b
}
function PathDist([double]$s1, [double]$s2) {
    $p = S2X $s1; $q = S2X $s2
    return [math]::Sqrt([math]::Pow($p.x - $q.x, 2) + [math]::Pow($p.z - $q.z, 2))
}

$waveCount = @(6, 8, 10, 12, 15)
$waveHp    = @(20.0, 30.0, 45.0, 65.0, 90.0)
$waveSpeed = @(2.0, 2.1, 2.2, 2.3, 2.5)
$waveSi    = @(1.2, 1.1, 1.0, 0.9, 0.8)
$hpScale = 0.10; $speedScale = 0.02

$MINION_COST = 15.0; $MINION_RANGE = 4.0
$LEAK_DMG = 10.0; $MAX_MANA = 400.0

# 火力点：s = 位置，n = 数量
$posts = @{}
$mana = $StartMana; $nest = $NestHp
$enemies = New-Object System.Collections.ArrayList
$kills = 0; $leaks = 0; $t = 0.0
$waveIdx = -1; $spawnLeft = 0; $spawnTimer = 0.0; $waveActive = $false; $gap = 3.0
$slot = 0; $result = 'timeout'; $perWave = @()

while ($true) {
    $t += $dt
    if ($t -gt 900) { $result = 'timeout'; break }

    if (-not $waveActive) {
        if ($waveIdx -ge 4) { $result = 'win'; break }
        $gap -= $dt
        if ($gap -le 0) { $waveIdx++; $waveActive = $true; $spawnLeft = $waveCount[$waveIdx]; $spawnTimer = 0.0 }
    }
    else {
        if ($spawnLeft -gt 0) {
            $spawnTimer -= $dt
            if ($spawnTimer -le 0) {
                [void]$enemies.Add(@{ s = 0.0; hp = $waveHp[$waveIdx] * (1 + $hpScale * $waveIdx) * $HpMult
                                      spd = $waveSpeed[$waveIdx] * (1 + $speedScale * $waveIdx); slow = 0.0 })
                $spawnLeft--; $spawnTimer = $waveSi[$waveIdx]
            }
        }
        elseif ($enemies.Count -eq 0) {
            $waveActive = $false; $gap = 6.0
            $perWave += [math]::Round([math]::Max(0, $nest))
        }
    }

    $mana = [math]::Min($MAX_MANA, $mana + $Regen * $dt)
    if ($mana -ge $MINION_COST) {
        $mana -= $MINION_COST
        if ($Policy -eq 'clump') { $key = 48.0 }
        else { $key = [math]::Round(4.0 + (44.0 / 12.0) * ($slot % 12), 1); $slot++ }
        if ($posts.ContainsKey($key)) { $posts[$key]++ } else { $posts[$key] = 1 }
    }

    for ($i = $enemies.Count - 1; $i -ge 0; $i--) {
        $e = $enemies[$i]
        $mul = if ($e.slow -gt 0) { 1.0 } else { 1.0 }   # 本模型不含陷阱
        $e.s += $e.spd * $mul * $dt
        if ($e.s -ge $totalLen) { $nest -= $LEAK_DMG; $leaks++; $enemies.RemoveAt($i) }
    }

    # 火力结算：每个火力点打它射程内最靠前（s 最大）的敌人
    foreach ($k in @($posts.Keys)) {
        $n = $posts[$k]
        $target = $null; $bestS = -1.0
        foreach ($e in $enemies) {
            if ($e.s -lt $bestS) { continue }
            if ((PathDist $k $e.s) -le $MINION_RANGE) { $bestS = $e.s; $target = $e }
        }
        if ($null -ne $target) { $target.hp -= $n * $MinionDps * $dt }
    }

    for ($i = $enemies.Count - 1; $i -ge 0; $i--) {
        if ($enemies[$i].hp -le 0) {
            $enemies.RemoveAt($i); $kills++
            $mana = [math]::Min($MAX_MANA, $mana + $KillReward)
        }
    }

    if ($nest -le 0) { $result = 'lose'; break }
}

$nestLeft = [math]::Max(0, $nest)
$postsTotal = 0
foreach ($k in $posts.Keys) { $postsTotal += $posts[$k] }
if ($Quiet) {
    Write-Output ("{0,-6} HPx{1,-3} nest{2,-4} mana[{3}/{4}/{5}] => {6,-6} 巢穴 {7,3:F0} 击杀 {8,2} 漏怪 {9,2} 用时 {10,4:F0}s 小怪 {11}" -f `
        $Policy, $HpMult, $NestHp, $StartMana, $Regen, $KillReward, $result, $nestLeft, $kills, $leaks, $t, $postsTotal)
}
else {
    Write-Output ("策略={0}  HP×{1}  初始={2} 回复={3} 返还={4}  小怪DPS={5}" -f $Policy, $HpMult, $StartMana, $Regen, $KillReward, $MinionDps)
    Write-Output ("每波结束巢穴：{0}" -f ($perWave -join ' / '))
    Write-Output ("结果={0} 巢穴={1:F0} 击杀={2} 漏怪={3} 用时={4:F0}s 小怪={5}" -f $result, $nestLeft, $kills, $leaks, $t, $postsTotal)
}
