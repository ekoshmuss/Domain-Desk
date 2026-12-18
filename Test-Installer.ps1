$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$test=New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) ("DeskWizard-"+[guid]::NewGuid().ToString('N')))
$key="Software\$($test.Name)"
try{
 $source=(Get-Content Setup.cs -Raw).Replace('Software\Microsoft\Windows\CurrentVersion\Uninstall\DomainDesk',$key)
 if(!$source.Contains($key)){throw 'Test key missing'}
 $source.Replace('Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","DomainDesk")','AppDomain.CurrentDomain.BaseDirectory').Replace('Environment.GetFolderPath(Environment.SpecialFolder.Programs)','home').Replace('"DomainDesk.lnk"','"Start.lnk"')|Set-Content "$test\Setup.cs"
 (Get-Content Wizard.cs -Raw).Replace('Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)','home').Replace('"DomainDesk.lnk"','"Desktop.lnk"')|Set-Content "$test\Wizard.cs"
 @"
using System;
using System.IO;
using System.Windows.Forms;
partial class Setup{
 [STAThread] static void TestMain(){
  if(Path.GetDirectoryName(link)!=home.TrimEnd('\\')||Path.GetDirectoryName(desktopLink)!=home.TrimEnd('\\')||!key.EndsWith("$($test.Name)"))throw new Exception("Isolation");
  foreach(bool a in new[]{true,false})foreach(bool b in new[]{true,false}){
   Install(a,b);
   if(File.Exists(link)!=a||File.Exists(desktopLink)!=b)throw new Exception("Choice");
   dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
   foreach(string path in new[]{link,desktopLink})if(File.Exists(path)){
    dynamic sc=shell.CreateShortcut(path);
    if(!String.Equals(sc.TargetPath,exe,StringComparison.OrdinalIgnoreCase)||!File.Exists(sc.TargetPath))throw new Exception("Target");
   }
  }
  Console.WriteLine("Installer and all shortcut choices OK");
 }
 class Entry{[STAThread]public static void Main(){TestMain();}}
}
"@ | Set-Content "$test\Entry.cs"
 $csc="$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
 $src=(Get-Content "$test\Setup.cs" -Raw).Replace('static int Main(string[] args)','static int Unused(string[] args)')
 Set-Content "$test\Setup.cs" $src
 & $csc /nologo /out:"$test\Test.exe" /resource:DomainDesk.exe,DomainDesk.exe /r:Microsoft.CSharp.dll "$test\Setup.cs" "$test\Wizard.cs" "$test\Entry.cs" Upgrade.cs Version.cs
 if($LASTEXITCODE){throw 'Compile'}
 & "$test\Test.exe"
 if($LASTEXITCODE){throw 'Test'}
 if((Get-FileHash "$test\DomainDesk.exe").Hash -ne (Get-FileHash DomainDesk.exe).Hash){throw 'Extraction'}
}finally{
 if($test.Parent.FullName -eq [IO.Path]::GetTempPath().TrimEnd('\') -and $test.Name -match '^DeskWizard-[a-f0-9]{32}$'){
  [Microsoft.Win32.Registry]::CurrentUser.DeleteSubKey($key,$false)
  Remove-Item -LiteralPath $test.FullName -Recurse -Force
 }
}
