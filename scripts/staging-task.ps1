param([ValidateSet('Install','Status','Remove')][string]$Action='Status',[switch]$Monitor)
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Split-Path $PSScriptRoot -Parent)).Path
$user=[Security.Principal.WindowsIdentity]::GetCurrent().Name
$name='Merchora - Staging recovery'
$exe=(Get-Command node.exe).Source
$arguments='scripts/staging/verify-retained.mjs'
if ($Monitor) {
    $name='Merchora - Staging monitor'
    $arguments='scripts/staging/watch.mjs'
}
$task=Get-ScheduledTask -TaskPath '\' -TaskName $name -ErrorAction SilentlyContinue
if ($task -and ($task.Actions.Count -ne 1 -or $task.Actions[0].Execute -ne $exe -or
    $task.Actions[0].WorkingDirectory -ne $root -or $task.Actions[0].Arguments -ne $arguments -or
    $task.Author -ne $user)) { throw 'Existing task does not match this installation' }
if ($Action -eq 'Remove') {
    if ($task -and $Monitor) { Stop-ScheduledTask -InputObject $task }
    if ($task) { Unregister-ScheduledTask -InputObject $task -Confirm:$false }
    return
}
if ($Action -eq 'Install' -and !$task) {
    $trigger=New-ScheduledTaskTrigger -Daily -At '09:00'
    $principal=New-ScheduledTaskPrincipal -UserId $user -LogonType Interactive -RunLevel Limited
    $settings=New-ScheduledTaskSettingsSet -StartWhenAvailable -MultipleInstances IgnoreNew -ExecutionTimeLimit (New-TimeSpan -Minutes 20) -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries
    if ($Monitor) {
        $trigger=New-ScheduledTaskTrigger -AtLogOn -User $user
        $settings=New-ScheduledTaskSettingsSet -MultipleInstances IgnoreNew -ExecutionTimeLimit ([TimeSpan]::Zero) -RestartCount 5 -RestartInterval (New-TimeSpan -Minutes 1) -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries
    }
    $command=New-ScheduledTaskAction -Execute $exe -Argument $arguments -WorkingDirectory $root
    $definition=New-ScheduledTask -Action $command -Principal $principal -Trigger $trigger -Settings $settings
    $definition.Author=$user
    Register-ScheduledTask -TaskName $name -InputObject $definition | Out-Null
}
if ($Monitor -and $Action -eq 'Install') { Start-ScheduledTask -TaskName $name }
Get-ScheduledTaskInfo -TaskName $name | Select-Object TaskName,NextRunTime,LastRunTime,LastTaskResult
