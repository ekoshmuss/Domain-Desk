$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$root=New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) ('DDC-test-'+[Guid]::NewGuid().ToString('N')))
try {
 $csc="$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
 $src=(Get-Content Activation.cs -Raw).Replace('"https://github.com/"+BuildInfo.Repository+".git"','"../remote"')
 if($src.Contains('https://github.com/') -or !$src.Contains('remote="../remote"')){throw 'Test repository must be local'}
 $src | Set-Content "$root\Activation.cs" -Encoding utf8
 $main=(Get-Content Desk.cs -Raw).Replace('Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),BuildInfo.DirectoryName)','AppDomain.CurrentDomain.BaseDirectory')
 if(!$main.Contains('folder=AppDomain.CurrentDomain.BaseDirectory')){throw 'Profile isolation'}
 $main|Set-Content "$root\Desk.cs" -Encoding utf8
 @'
using System;
using System.Linq;
using System.IO;
using System.Windows.Forms;
partial class Desk {
 public static void Exercise(){
  if(Path.GetFullPath(folder)!=AppDomain.CurrentDomain.BaseDirectory||!folder.Contains("DDC-test-"))throw new Exception("Profile");
  sessionKey=RandomBytes(32);
  var op=NewOperator("reader","test-password",Grant.CustomTabs|Grant.Home|Grant.About);
  var server=new Server{Title="Test",Domain="example.test",Address="dc.example.test",Login="never",Password="never"};
  var code=NewToken(op.Name);
  var packet=EncryptBundle(code,op.Salt,IssuanceKey(op,"test-password"),ClientPayload(op,new[]{server},0,"reader@example.test","fictional",RandomBytes(32)));
  PublishBundle(code,packet);
  string name=PublicName(code);
  var repo=Path.Combine(folder,"remote");
  if(RunGit(repo,"ls-tree --name-only client-config")!=name)throw new Exception("Unexpected files");
  RunGit(repo,"checkout -q client-config");
  var downloaded=File.ReadAllBytes(Path.Combine(repo,name));
  RunGit(repo,"checkout -q --detach");
  if(!SameBytes(downloaded,packet))throw new Exception("Packet mismatch");
  CacheBundle(code,downloaded);
  if(!SameBytes(code,CachedKey()))throw new Exception("DPAPI");
  OpenProfile(CachedKey(),downloaded,"reader","test-password");
  if(current.Admin||servers[0].Name!="Test"||Can(Grant.Settings)||secret!="fictional")throw new Exception("Session");
  using(var f=new Desk(true)){
   if(f.tabs.TabCount!=2||f.homeTable==null||f.serverPage!=null)throw new Exception("Permissions");
  }
  PublishBundle(code,null);
  if(RunGit(repo,"ls-tree --name-only client-config")!="")throw new Exception("Revocation");
  Console.WriteLine("Local Git publication, protected config, sign-in, assigned server, navigation and revocation OK");
 }
}
class Simulate { [STAThread]public static void Main(){Desk.Exercise();} }
'@ | Set-Content "$root\Entry.cs" -Encoding utf8
 $sources=((Get-Content build.ps1|Where-Object { $_.Contains('/out:DomainDesk.exe ') }) -split ' ')|Where-Object {$_ -like '*.cs' -and $_ -notin 'Desk.cs','Activation.cs'}
 & $csc /nologo /main:Simulate /out:"$root\Simulate.exe" /r:System.Runtime.Serialization.dll /r:System.Management.dll /r:System.Security.dll /r:System.DirectoryServices.dll "$root\Desk.cs" "$root\Activation.cs" "$root\Entry.cs" $sources
 if($LASTEXITCODE){throw 'Activation test compile'}
 git init -q -b client-config "$root\remote"
 git -C "$root\remote" -c user.name=Local -c user.email=local@example.test commit --allow-empty -q -m initial
 git -C "$root\remote" checkout -q --detach
 & "$root\Simulate.exe"
 if($LASTEXITCODE){throw 'Activation test failed'}
}finally{
 if($root.Parent.FullName -eq [IO.Path]::GetTempPath().TrimEnd('\') -and $root.Name -match '^DDC-test-[a-f0-9]{32}$'){Remove-Item -LiteralPath $root.FullName -Recurse -Force}
}
