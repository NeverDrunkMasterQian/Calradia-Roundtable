# =====================================================================
#  RTS Camera / RTS Command  ——  v1.5.3 断链全量扫描（只读，不改文件）
#
#  背景（2026-10-01 晚间）：crash 报告显示
#      NullReferenceException @ TaleWorlds.MountAndBlade.DeploymentMissionController.SetupTeams()
#  场景=野战·布阵阶段；模块表含 RTS Camera 与 RTSCamera.CommandSystem；
#  而 09-29 那次离线兼容补丁（_rts_compat_patch.ps1）仍完好（未被 Steam 覆盖）
#  ⇒ 需要重新扫一遍：这两支为 v1.4.5~1.4.8 编译的 DLL 在 v1.5.3 上还有哪些
#     「引用了已不存在 / 已改形成员」的断链点。
#
#  判据（与 _rts_compat_patch.ps1 同一套）：
#    ① 指令操作数是 TaleWorlds.* 的 Method/Field 引用，但 Resolve() 取不到；
#    ② 方法的 override 列表中，被覆盖的基方法 Resolve() 取不到；
#    ③ 类型的基类型 Resolve() 取不到。
#  输出：逐条列出「所在方法 → 缺失成员」，供人工判定补法。
# =====================================================================
param(
    [string]$Cecil = 'D:\工作文件\05_游戏\国家战略评议会MOD\StrategicCouncil\bin\Win64_Shipping_Client\Mono.Cecil.dll',
    [string]$GameRoot = 'D:\Steam\steamapps\common\Mount & Blade II Bannerlord',
    [string]$Workshop = 'D:\Steam\steamapps\workshop\content\261550'
)

$ErrorActionPreference = 'Stop'
Add-Type -Path $Cecil | Out-Null

$targets = @(
    "$Workshop\3747725551\bin\Win64_Shipping_Client\RTSCamera.dll",
    "$Workshop\3747771970\bin\Win64_Shipping_Client\RTSCamera.CommandSystem.dll"
)

$dirs = @(
    "$GameRoot\bin\Win64_Shipping_Client",
    "$GameRoot\Modules\Native\bin\Win64_Shipping_Client",
    "$GameRoot\Modules\SandBoxCore\bin\Win64_Shipping_Client",
    "$GameRoot\Modules\SandBox\bin\Win64_Shipping_Client",
    "$GameRoot\Modules\StoryMode\bin\Win64_Shipping_Client",
    "$Workshop\3747725551\bin\Win64_Shipping_Client",
    "$Workshop\3747771970\bin\Win64_Shipping_Client"
)

function Get-AllTypes($types) {
    $acc = New-Object System.Collections.Generic.List[object]
    foreach ($t in $types) {
        $acc.Add($t)
        if ($t.HasNestedTypes) {
            foreach ($n in (Get-AllTypes $t.NestedTypes)) { $acc.Add($n) }
        }
    }
    return $acc
}

foreach ($f in $targets) {
    Write-Output ''
    Write-Output ('═══════ ' + (Split-Path $f -Leaf) + ' ═══════')
    if (-not (Test-Path -LiteralPath $f)) { Write-Output '  ✗ 文件不存在'; continue }

    $resolver = New-Object Mono.Cecil.DefaultAssemblyResolver
    foreach ($d in $dirs) { if (Test-Path -LiteralPath $d) { $null = $resolver.AddSearchDirectory($d) } }
    $rp = New-Object Mono.Cecil.ReaderParameters
    $rp.AssemblyResolver = $resolver
    $asm = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($f, $rp)

    $types = Get-AllTypes $asm.MainModule.Types
    $hits = New-Object System.Collections.Generic.List[string]

    foreach ($t in $types) {
        # ③ 基类型
        if ($t.BaseType -ne $null -and $t.BaseType.FullName -like 'TaleWorlds*') {
            $ok = $true
            try { if ($null -eq $t.BaseType.Resolve()) { $ok = $false } } catch { $ok = $false }
            if (-not $ok) { $hits.Add('[基类型缺失] ' + $t.FullName + '  extends  ' + $t.BaseType.FullName) }
        }

        foreach ($m in $t.Methods) {
            # ② override 链
            if ($m.HasOverrides) {
                foreach ($ov in $m.Overrides) {
                    $ok = $true
                    try { if ($null -eq $ov.Resolve()) { $ok = $false } } catch { $ok = $false }
                    if (-not $ok) {
                        $hits.Add('[override 基方法缺失] ' + $t.FullName + '::' + $m.Name + '  overrides  ' + $ov.DeclaringType.FullName + '::' + $ov.Name)
                    }
                }
                # ②b：方法名以 override 形态存在、但基类型上已无同名方法（v1.5.3 删虚拟成员的典型指纹）
                $baseOk = $false
                try { $baseOk = ($null -ne $t.BaseType -and $null -ne $t.BaseType.Resolve()) } catch { }
                if ($baseOk -and $t.BaseType.FullName -like 'TaleWorlds*') {
                    # 仅提示：是否仍有 `override` 语义由 IL 标志决定，这里用 fullName 兜底判断
                }
            }

            if (-not $m.HasBody) { continue }
            foreach ($ins in $m.Body.Instructions) {
                $op = $ins.Operand
                if (($op -is [Mono.Cecil.MethodReference]) -or ($op -is [Mono.Cecil.FieldReference])) {
                    $dt = $op.DeclaringType
                    if ($dt -ne $null -and $dt.FullName -like 'TaleWorlds*') {
                        $ok = $true
                        try { if ($null -eq $op.Resolve()) { $ok = $false } } catch { $ok = $false }
                        if (-not $ok) {
                            $hits.Add('[成员缺失] ' + $t.FullName + '::' + $m.Name + '  →  ' + $op.DeclaringType.Name + '.' + $op.Name)
                        }
                    }
                }
            }
        }
    }

    Write-Output ('  断链合计: ' + $hits.Count + ' 条')
    $hits | Sort-Object -Unique | ForEach-Object { Write-Output ('    ' + $_) }
    $asm.Dispose()
}
