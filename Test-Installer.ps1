param([switch]$FilesOnly)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$test=New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) ("DeskWizard-"+[guid]::NewGuid().ToString('N')))
$key="Software\$($test.Name)"
try{
 . .\SetupFixture.ps1
 New-SetupFixture $test.FullName $key
 @"
using System;
using System.IO;
using System.Windows.Forms;
partial class Setup{
 [STAThread] static void TestMain(){
  if(Path.GetDirectoryName(link)!=home.TrimEnd('\\')||Path.GetDirectoryName(desktopLink)!=home.TrimEnd('\\')||!key.EndsWith("$($test.Name)"))throw new Exception("Isolation");
  Application.EnableVisualStyles();
  if(!Boolean.Parse("$FilesOnly")){
  using(var form=new Wizard(true)){
   form.Opacity=0;form.ShowInTaskbar=false;form.StartPosition=FormStartPosition.Manual;form.Location=new System.Drawing.Point(-6000,-6000);
   form.Show();
   var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
   Func<string,Control> element=n=>(Control)typeof(Wizard).GetField(n,flags).GetValue(form);
   var next=(Button)element("next");
   next.PerformClick();
   var agree=(CheckBox)element("agree");
   if(next.Enabled||!agree.Visible||element("agreement").Bottom>agree.Top||agree.Bottom>element("hint").Top||element("hint").Bottom>element("navigation").Top)throw new Exception("Agreement overlap");
   var reader=(RichTextBox)element("terms");
   if(!reader.ReadOnly||reader.Text!=Agreement.Text||reader.ShortcutsEnabled==false)throw new Exception("Installer text");
   reader.Select(reader.TextLength,0);reader.ScrollToCaret();
   Application.DoEvents();
   if(reader.GetPositionFromCharIndex(reader.TextLength-1).Y>=reader.ClientSize.Height)throw new Exception("Last paragraph hidden");
   agree.Checked=true;
   if(!next.Visible||!next.Enabled||!next.Parent.ClientRectangle.Contains(next.Bounds))throw new Exception("Agreement next");
   next.PerformClick();
   if(next.Enabled||!element("pathBox").Visible||!element("fresh").Visible)throw new Exception("Profile choice");
   ((RadioButton)element("keep")).Checked=true;
   if(!next.Enabled)throw new Exception("Profile option");
   next.PerformClick();
   if(!element("desktop").Visible)throw new Exception("Shortcut page");
   foreach(int step in new[]{0,1,2,3,4}){
    typeof(Wizard).GetMethod("ShowStep",flags).Invoke(form,new object[]{step});
    foreach(Control a in form.Controls)if(a.Visible){
     if(!form.ClientRectangle.Contains(a.Bounds))throw new Exception("Clipped control "+step);
     foreach(Control b in form.Controls)if(b.Visible&&a!=b&&a.Bounds.IntersectsWith(b.Bounds))throw new Exception("Overlap "+step+" "+a.Text);
    }
   }
   form.Close();
  }
  Console.WriteLine("Agreement, navigation and acceptance OK");
  }
  if(machine!=Microsoft.Win32.Registry.CurrentUser||legacyHome!=Path.Combine(home,"legacy"))throw new Exception("Registry isolation");
  CheckBox purge;
  using(var dialog=Wizard.CreatePrompt(true,"Удаление DomainDesk",out purge)){
   if(purge.Checked||dialog.CancelButton.DialogResult!=DialogResult.Cancel)throw new Exception("Unsafe defaults");
   purge.Checked=true;
   bool warning=false;
   foreach(Control c in dialog.Controls){
    if(c.Text.Contains("без возможности восстановления"))warning=true;
    if(!dialog.ClientRectangle.Contains(c.Bounds)||c!=purge&&purge.Bounds.IntersectsWith(c.Bounds))throw new Exception("Removal layout");
   }
   if(!warning)throw new Exception("Missing warning");
  }
  string data=Path.Combine(home,"Data"),prefs=key+@"\Preferences";
  Directory.CreateDirectory(data);
  string other=Path.Combine(data,"unrelated.txt");
  File.WriteAllText(other,"keep");
  using(var sub=machine.CreateSubKey(prefs+@"\Profiles\test\Wake"))sub.SetValue("cache",1);
  for(int i=0;i<3;i++){
   if(i!=0)Locations.StartNew(data);
   string path=Locations.Current(data);
   foreach(string name in new[]{"account.bin","profile.bin","account.bin.signin","account.bin.recovery-CAFE","events.tsv","favorites.txt"})File.WriteAllText(Path.Combine(path,name),"fixture");
   Directory.CreateDirectory(Path.Combine(path,"Updates"));
   File.WriteAllText(Path.Combine(path,"Updates","DomainDesk-update-"+Guid.NewGuid().ToString("N")+".exe"),"fixture");
  }
  try{
   try{Uninstall(true,delegate{throw new OperationCanceledException();},data,prefs);}catch(OperationCanceledException){}
   Uninstall(false,delegate{},data,prefs);
   using(var saved=machine.OpenSubKey(prefs))
    if(saved==null||!Locations.HasData(data)||Directory.GetFiles(data,"*",SearchOption.AllDirectories).Length!=23)throw new Exception("Profile preservation");
   Uninstall(true,delegate{},data,prefs);
   if(machine.OpenSubKey(prefs)!=null||Locations.HasData(data)||Directory.GetFileSystemEntries(data).Length!=1||File.ReadAllText(other)!="keep")throw new Exception("Profile cleanup");
   File.Delete(other);
   Uninstall(true,delegate{},data,prefs);
   Uninstall(true,delegate{},data,prefs);
   if(Directory.Exists(data))throw new Exception("Root cleanup");
  }finally{machine.DeleteSubKeyTree(prefs,false);}
  Console.WriteLine("Uninstall default, cancellation, preservation, all profiles and registry cleanup OK");
  Directory.CreateDirectory(legacyHome);
  File.WriteAllText(LegacyExe,"old");
  File.WriteAllText(Path.Combine(legacyHome,"Uninstall.exe"),"old");
  using(var reg=machine.CreateSubKey(key))reg.SetValue("DisplayIcon",LegacyExe);
  dynamic ws=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
  dynamic shortcut=ws.CreateShortcut(legacyLink);shortcut.TargetPath=LegacyExe;shortcut.Save();
  if(!LegacyShortcut(legacyLink))throw new Exception("Legacy link");
  // Test registry uses the same hive for both registrations.
  RemoveLegacy();
  if(File.Exists(LegacyExe)||File.Exists(legacyLink))throw new Exception("Legacy cleanup");
  foreach(bool a in new[]{true,false})foreach(bool b in new[]{true,false}){
   InstallForComputer(a,b);
   using(var reg=machine.OpenSubKey(key))if((string)reg.GetValue("InstallLocation")!=home)throw new Exception("Registration");
   if(File.Exists(link)!=a||File.Exists(desktopLink)!=b)throw new Exception("Choice");
   dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
   foreach(string path in new[]{link,desktopLink})if(File.Exists(path)){
    dynamic sc=shell.CreateShortcut(path);
    if(!String.Equals(sc.TargetPath,exe,StringComparison.OrdinalIgnoreCase)||!File.Exists(sc.TargetPath))throw new Exception("Target");
   }
  }
  Console.WriteLine("Installer and all shortcut choices OK");
  string original=home;
  home=Destination(Path.Combine(original,"Программы для теста","Мой DomainDesk"));
  InstallForComputer(true,true);
  if(!File.Exists(exe)||!File.Exists(remove)||Locations.Installed(machine,key,original)!=home)throw new Exception("Custom path");
  if(!String.Equals((string)ws.CreateShortcut(link).TargetPath,exe,StringComparison.OrdinalIgnoreCase))throw new Exception("Custom link");
  foreach(string bad in new[]{"relative","C:\\","..\\program"})try{Destination(bad);throw new Exception("Invalid path accepted");}catch(IOException){}
  Console.WriteLine("Custom path, spaces, Cyrillic, registration, shortcuts and invalid paths OK");
 }
 class Entry{[STAThread]public static void Main(){try{TestMain();}catch(Exception ex){Console.Error.WriteLine(ex);Environment.ExitCode=1;}}}
}
"@ | Set-Content "$test\Entry.cs"
 $csc="$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
 $src=(Get-Content "$test\Setup.cs" -Raw).Replace('static int Main(string[] args)','static int Unused(string[] args)')
 Set-Content "$test\Setup.cs" $src
 & $csc /nologo /define:WIZARD_TEST /out:"$test\Test.exe" /resource:DomainDesk.exe,DomainDesk.exe /r:Microsoft.CSharp.dll "$test\Setup.cs" "$test\Wizard.cs" "$test\Entry.cs" Upgrade.cs Agreement.cs Locations.cs Version.cs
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
