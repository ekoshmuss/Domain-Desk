$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$csc="$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$test=New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) ("DomainDeskTest-"+[guid]::NewGuid().ToString('N')))
Copy-Item Upgrade.cs,Wizard.cs,Agreement.cs,DomainDesk.exe -Destination $test
(Get-Content Setup.cs -Raw).Replace('@"Software\Microsoft\Windows\CurrentVersion\Uninstall\DomainDesk"','@"Software\DomainDeskTestNeverCreated"').Replace('Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","DomainDesk")','AppDomain.CurrentDomain.BaseDirectory').Replace('Wizard.Prompt(false,e.Message);','File.WriteAllText(Path.Combine(home,"error.txt"),e.ToString());')|Set-Content "$test\Setup.cs"
Push-Location $test
try{
@"
using System;
using System.IO;
using System.Reflection;
[assembly:AssemblyVersion("99.0.0")]
[assembly:AssemblyFileVersion("99.0.0")]
class BuildInfo{ public const string Version="99.0.0"; }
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
  t.GetField("installDir",flags).SetValue(null,Environment.CurrentDirectory);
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
& $csc /nologo /target:winexe /main:Setup /out:FixtureSetup.exe /resource:New.exe,DomainDesk.exe /r:Microsoft.CSharp.dll Setup.cs Wizard.cs Upgrade.cs Agreement.cs Fixture.cs
if($LASTEXITCODE){throw 'fixture setup'}
foreach($expected in 'old','new'){
 Copy-Item Old.exe DomainDesk.exe -Force
 Copy-Item Old.exe Uninstall.exe -Force
 Set-Content result 'waiting'
 Set-Content account.bin 'synthetic profile'
 $hash=(Get-FileHash account.bin).Hash
 $lock=$null
 if($expected -eq 'old'){$lock=[IO.File]::OpenRead("$test\Uninstall.exe")}
 try{
  $p=Start-Process -FilePath "$test\DomainDesk.exe" -WorkingDirectory $test.FullName -ArgumentList 'update' -WindowStyle Hidden -Wait -PassThru
  if($p.ExitCode){throw "Client exit $($p.ExitCode)"}
  if((Get-Content result) -ne $expected){if(Test-Path error.txt){Get-Content error.txt};throw "Restart failed $expected"}
  if($expected -eq 'old' -and !(Test-Path error.txt)){throw 'Expected failure'}
  if($expected -eq 'new' -and (Get-FileHash Uninstall.exe).Hash -ne (Get-FileHash FixtureSetup.exe).Hash){throw 'Uninstaller mismatch'}
  if((Get-FileHash account.bin).Hash -ne $hash){throw 'Profile changed'}
  "Restart $expected and profile preservation OK"
 }finally{if($lock){$lock.Dispose()}}
}
}finally{
 Pop-Location
 if($test.Parent.FullName -eq [IO.Path]::GetTempPath().TrimEnd('\') -and $test.Name -match '^DomainDeskTest-[a-f0-9]{32}$'){Remove-Item -LiteralPath $test.FullName -Recurse -Force}
}
