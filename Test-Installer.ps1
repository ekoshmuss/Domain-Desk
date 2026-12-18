param([switch]$Client)
$edition=if($Client){"DomainDeskClient"}else{"DomainDesk"}
$symbol=if($Client){"/define:CLIENT"}else{"/define:ADMIN"}
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$test=New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) ("DeskWizard-"+[guid]::NewGuid().ToString('N')))
$key="Software\$($test.Name)"
try{
 $source=(Get-Content Setup.cs -Raw).Replace("Software\Microsoft\Windows\CurrentVersion\Uninstall\$edition",$key)
 if(!$source.Contains($key)){throw 'Test key missing'}
 $source.Replace('Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","'+$edition+'")','AppDomain.CurrentDomain.BaseDirectory').Replace('Environment.GetFolderPath(Environment.SpecialFolder.Programs)','home').Replace('"Domain Desktop Client.lnk"','"DomainDesk.lnk"').Replace('"DomainDesk.lnk"','"Start.lnk"')|Set-Content "$test\Setup.cs"
 (Get-Content Wizard.cs -Raw).Replace('Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)','home').Replace('"Domain Desktop Client.lnk"','"DomainDesk.lnk"').Replace('"DomainDesk.lnk"','"Desktop.lnk"')|Set-Content "$test\Wizard.cs"
 @"
using System;
using System.IO;
using System.Windows.Forms;
partial class Setup{
 [STAThread] static void TestMain(){
  if(Path.GetDirectoryName(link)!=home.TrimEnd('\\')||Path.GetDirectoryName(desktopLink)!=home.TrimEnd('\\')||!key.EndsWith("$($test.Name)"))throw new Exception("Isolation");
  Application.EnableVisualStyles();
  using(var form=new Wizard()){
   form.Opacity=0;form.ShowInTaskbar=false;form.StartPosition=FormStartPosition.Manual;form.Location=new System.Drawing.Point(-6000,-6000);
   form.Show();
   var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
   Func<string,Control> element=n=>(Control)typeof(Wizard).GetField(n,flags).GetValue(form);
   var next=(Button)element("next");
   next.PerformClick();
   var agree=(CheckBox)element("agree");
   if(next.Enabled||!agree.Visible||element("agreement").Bottom>agree.Top||agree.Bottom>element("hint").Top||element("hint").Bottom>element("navigation").Top)throw new Exception("Agreement overlap");
   element("terms").Text+=new string('x',2500);
   Application.DoEvents();
   agree.Checked=true;
   if(!next.Visible||!next.Enabled||!next.Parent.ClientRectangle.Contains(next.Bounds))throw new Exception("Agreement next");
   next.PerformClick();
   if(!element("desktop").Visible)throw new Exception("Shortcut page");
   form.Close();
  }
  Console.WriteLine("Agreement, navigation and acceptance OK");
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
 & $csc $symbol /nologo /out:"$test\Test.exe" "/resource:$edition.exe,DomainDesk.exe" /r:Microsoft.CSharp.dll "$test\Setup.cs" "$test\Wizard.cs" "$test\Entry.cs" Upgrade.cs Version.cs
 if($LASTEXITCODE){throw 'Compile'}
 & "$test\Test.exe"
 if($LASTEXITCODE){throw 'Test'}
 if((Get-FileHash "$test\$edition.exe").Hash -ne (Get-FileHash "$edition.exe").Hash){throw 'Extraction'}
}finally{
 if($test.Parent.FullName -eq [IO.Path]::GetTempPath().TrimEnd('\') -and $test.Name -match '^DeskWizard-[a-f0-9]{32}$'){
  [Microsoft.Win32.Registry]::CurrentUser.DeleteSubKey($key,$false)
  Remove-Item -LiteralPath $test.FullName -Recurse -Force
 }
}
