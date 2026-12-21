$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$csc="$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$test=New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) ("DomainDeskTest-"+[guid]::NewGuid().ToString('N')))
Copy-Item Upgrade.cs,Agreement.cs,Locations.cs,DomainDesk.exe -Destination $test
. .\SetupFixture.ps1
$key="Software\$($test.Name)"
New-SetupFixture $test.FullName $key
Push-Location $test
try{
@"
using System;
using System.IO;
using System.Reflection;
[assembly:AssemblyVersion("99.0.0")]
[assembly:AssemblyFileVersion("99.0.0")]
class BuildInfo{ public const string Version="99.0.0"; }
class Brand{ public static System.Drawing.Bitmap Image(int size){return System.Drawing.SystemIcons.Application.ToBitmap();} }
class NewClient{static void Main(){File.WriteAllText("result","new");}}
"@|Set-Content Fixture.cs
@"
using System;
using System.IO;
using System.Reflection;
[assembly:AssemblyVersion("1.0.0")]
[assembly:AssemblyFileVersion("1.0.0")]
class OldClient{
 static void Main(string[] args){
  if(args.Length==0){File.WriteAllText("result","old");return;}
  var t=Assembly.LoadFile(Path.GetFullPath("Client.dll")).GetType("Desk");
  var flags=BindingFlags.NonPublic|BindingFlags.Static;
  t.GetField("updateDir",flags).SetValue(null,Environment.CurrentDirectory);
  var data=System.Text.Encoding.UTF8.GetBytes("{\"tag_name\":\"v99.0.0\"}");
  var r=t.GetMethod("ParseRelease",flags).Invoke(null,new object[]{data});
  t.GetMethod("BeginUpgrade",flags).Invoke(null,new object[]{r,File.ReadAllBytes("FixtureSetup.exe")});
  System.Threading.Thread.Sleep(500);
 }
}
"@|Set-Content Old.cs
Rename-Item DomainDesk.exe Client.dll
& $csc /nologo /target:winexe /out:New.exe Fixture.cs
if($LASTEXITCODE){throw 'new fixture'}
& $csc /nologo /target:winexe /out:Old.exe Old.cs
if($LASTEXITCODE){throw 'old fixture'}
& $csc /nologo /target:winexe /main:Setup /out:FixtureSetup.exe /resource:New.exe,DomainDesk.exe /r:Microsoft.CSharp.dll Setup.cs Wizard.cs Upgrade.cs Agreement.cs Locations.cs Fixture.cs
if($LASTEXITCODE){throw 'fixture setup'}
foreach($mode in 'old','new','migration','custom'){
 $expected=if($mode -eq 'old'){'old'}else{'new'}
 Copy-Item Old.exe DomainDesk.exe -Force
 Copy-Item Old.exe Uninstall.exe -Force
 Set-Content result 'waiting'
 Set-Content account.bin 'synthetic profile'
 $hash=(Get-FileHash account.bin).Hash
 $lock=$null
 $target=$test.FullName
 if($mode -eq 'custom'){
  $target=(New-Item -ItemType Directory -Path "$test\Тест выбора пути").FullName
  $reg=[Microsoft.Win32.Registry]::CurrentUser.CreateSubKey($key)
  try{$reg.SetValue('InstallLocation',$target)}finally{$reg.Dispose()}
  Move-Item -LiteralPath "$test\DomainDesk.exe","$test\Uninstall.exe" -Destination $target
  $runner="$target\DomainDesk.exe"
 }elseif($mode -eq 'migration'){
  $legacy=New-Item -ItemType Directory -Path "$test\legacy"
  Move-Item -LiteralPath "$test\DomainDesk.exe","$test\Uninstall.exe" -Destination $legacy
  $runner="$legacy\DomainDesk.exe"
 }else{$runner="$test\DomainDesk.exe"}
 if($expected -eq 'old'){$lock=[IO.File]::OpenRead("$test\Uninstall.exe")}
 try{
  $p=Start-Process -FilePath $runner -WorkingDirectory $test.FullName -ArgumentList 'update' -WindowStyle Hidden -Wait -PassThru
  if($p.ExitCode){throw "Client exit $($p.ExitCode)"}
  if((Get-Content "$target\result") -ne $expected){if(Test-Path "$target\error.txt"){Get-Content "$target\error.txt"};throw "Restart failed $expected"}
  if($expected -eq 'old' -and !(Test-Path error.txt)){throw 'Expected failure'}
  if($expected -eq 'new' -and (Get-FileHash "$target\Uninstall.exe").Hash -ne (Get-FileHash FixtureSetup.exe).Hash){throw 'Uninstaller mismatch'}
  if((Get-FileHash account.bin).Hash -ne $hash){throw 'Profile changed'}
  "Restart $mode and profile preservation OK"
 }finally{if($lock){$lock.Dispose()}}
}
}finally{
 Pop-Location
 [Microsoft.Win32.Registry]::CurrentUser.DeleteSubKey($key,$false)
 if($test.Parent.FullName -eq [IO.Path]::GetTempPath().TrimEnd('\') -and $test.Name -match '^DomainDeskTest-[a-f0-9]{32}$'){Remove-Item -LiteralPath $test.FullName -Recurse -Force}
}
