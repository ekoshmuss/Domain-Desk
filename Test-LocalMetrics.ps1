$asm=[Reflection.Assembly]::LoadFile((Resolve-Path .\DomainDesk.exe).Path)
$type=$asm.GetType('Desk')
$reading=$type.GetMethod('Resources',[Reflection.BindingFlags]'NonPublic,Static').Invoke($null,@($null,'.'))
$reading | Select-Object Cpu,Memory,Total,Warning | Format-List
$reading.Disks | Select-Object Name,Busy,Used | Format-Table
