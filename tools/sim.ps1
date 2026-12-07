# 离线战斗仿真（参数化版）：不启动 Unity，只看数值是否成立
# 模型假设（写文档时必须声明，不能当成实机结论）：
#   1. 小怪瞬发命中，射程 4 米，0.8 秒间隔出手（会打空/溢出伤害，这点是保守的）
#   2. 勇者按折线匀速前进，受陷阱减速影响
#   3. 玩家策略由 -Policy 决定：
#        clump = 全部堆在巢穴前 4 米（最优解候选）
#        even  = 沿路 12 个槽位轮流铺（普通玩家会这么干）
param(
    [string]$Policy = 'clump',
    [double]$HpMult = 1.0,
    [double]$StartMana = 100.0,
    [double]$Regen = 2.0,
    [double]$KillReward = 5.0,
    [double]$MinionDmg = 7.5,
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

$MINION_CD = 0.8; $MINION_RANGE = 4.0; $MINION_COST = 15.0
$TRAP_SLOW = 0.45; $TRAP_DUR = 2.0; $TRAP_LIFE = 30.0; $TRAP_COST = 10.0
$NEST_HP0 = 100.0; $LEAK_DMG = 10.0; $MAX_MANA = 400.0

$mana = $StartMana; $nest = $NEST_HP0
$minions = New-Object System.Collections.ArrayList
$enemies = New-Object System.Collections.ArrayList
$kills = 0; $leaks = 0; $t = 0.0
$waveIdx = -1; $spawnLeft = 0; $spawnTimer = 0.0; $waveActive = $false; $gap = 3.0
$slot = 0; $result = 'timeout'
$perWaveNest = @()

while ($true) {
    $t += $dt
    if ($t -gt 900) { $result = 'timeout'; break }

    if (-not $waveActive) {
        if ($waveIdx -ge 4) { $result = 'win'; break }
        $gap -= $dt
        if ($gap -le 0) {
            $waveIdx++; $waveActive = $true; $spawnLeft = $waveCount[$waveIdx]; $spawnTimer = 0.0
            if (-not $Quiet) { Write-Output ("第 {0} 波 t={1:F0}s 巢穴 {2:F0} 小怪 {3} 魔力 {4:F0}" -f ($waveIdx+1), $t, $nest, $minions.Count, $mana) }
        }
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
            $perWaveNest += [math]::Round([math]::Max(0, $nest))
            if (-not $Quiet) { Write-Output ("   清空：巢穴 {0:F0} 击杀 {1} 漏怪 {2}" -f $nest, $kills, $leaks) }
        }
    }

    $mana = [math]::Min($MAX_MANA, $mana + $Regen * $dt)

    if ($mana -ge $MINION_COST) {
        $mana -= $MINION_COST
        if ($Policy -eq 'clump') { $s = 48.0 }
        else { $s = 4.0 + (44.0 / 12.0) * ($slot % 12); $slot++ }
        [void]$minions.Add(@{ s = $s; ready = $t })
    }

    for ($i = $enemies.Count - 1; $i -ge 0; $i--) {
        $e = $enemies[$i]
        $mul = if ($e.slow -gt 0) { $TRAP_SLOW } else { 1.0 }
        $e.s += $e.spd * $mul * $dt
        if ($e.s -ge $totalLen) { $nest -= $LEAK_DMG; $leaks++; $enemies.RemoveAt($i) }
    }

    foreach ($m in $minions) {
        if ($m.ready -gt $t) { continue }
        $best = $null; $bestD = 999.0
        foreach ($e in $enemies) {
            $d = PathDist $m.s $e.s
            if ($d -le $MINION_RANGE -and $d -lt $bestD) { $bestD = $d; $best = $e }
        }
        if ($null -ne $best) { $best.hp -= $MinionDmg; $m.ready = $t + $MINION_CD }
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
if ($Quiet) {
    Write-Output ("{0,-6} HPx{1,-4} mana[{2}/{3}/{4}]  =>  {5,-8} 巢穴 {6,3:F0}  击杀 {7,2}  漏怪 {8,2}  用时 {9,5:F0}s  小怪 {10}" -f `
        $Policy, $HpMult, $StartMana, $Regen, $KillReward, $result, $nestLeft, $kills, $leaks, $t, $minions.Count)
}
else {
    Write-Output ""
    Write-Output ("策略={0}  HP×{1}  初始魔力={2}  回复={3}/s  击杀返还={4}" -f $Policy, $HpMult, $StartMana, $Regen, $KillReward)
    Write-Output ("每波结束时巢穴：{0}" -f ($perWaveNest -join ' / '))
    Write-Output ("结果 = {0}   巢穴剩余 = {1:F0}   击杀 = {2}   漏怪 = {3}   用时 = {4:F1}s   最终小怪 = {5}" -f $result, $nestLeft, $kills, $leaks, $t, $minions.Count)
}
