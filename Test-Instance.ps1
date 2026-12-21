$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$root=New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) ('DomainDeskInstance-'+[guid]::NewGuid().ToString('N')))
try{
 $code=Get-Content Desk.cs -Raw
 $i=$code.IndexOf(' static void RunDesk(){')
 $j=$code.IndexOf(' static string Read(SearchResult',$i)
 if($i -lt 0 -or $j -le $i){throw 'Entry point not found'}
 $fixture=@"
 static void RunDesk(){
  if(Environment.GetCommandLineArgs().Length>1){Environment.ExitCode=3;return;}
  using(var window=new Form{WindowState=FormWindowState.Minimized,Text="DomainDesk test"}){
   var timer=new Timer{Interval=120};
   int ticks=0;
   Process child=null;
   timer.Tick+=delegate{
    if(++ticks==1){
     if(window.WindowState!=FormWindowState.Minimized){Environment.ExitCode=4;window.Close();return;}
     child=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"second"){UseShellExecute=false});
    }
    if(child!=null && child.HasExited && window.WindowState!=FormWindowState.Minimized){
     Environment.ExitCode=child.ExitCode;window.Close();
    }else if(ticks>65){Environment.ExitCode=5;window.Close();}
   };
   window.Shown+=delegate{timer.Start();};Application.Run(window);
   timer.Dispose();if(child!=null)child.Dispose();
  }
 }
"@
 $code=$code.Remove($i,$j-$i).Insert($i,$fixture).Replace("Local\DomainDesk.","Local\DomainDesk.Test."+$root.Name+".")
 Set-Content "$root\Desk.cs" $code -Encoding utf8
 $csc="$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
 & $csc /nologo /target:winexe /platform:x64 /out:"$root\DomainDeskTest.exe" /r:System.Runtime.Serialization.dll /r:System.Management.dll /r:System.Security.dll /r:System.DirectoryServices.dll "$root\Desk.cs" Profile.cs DirectoryUsers.cs Login.cs Main.cs Resolver.cs Controllers.cs Accounts.cs Status.cs Theme.cs Table.cs SettingsTheme.cs Monitoring.cs ServerTile.cs Dashboard.cs Commands.cs MacCache.cs Servers.cs Routing.cs TemporaryIp.cs Updates.cs Agreement.cs Locations.cs Version.cs
 if($LASTEXITCODE){throw 'Test build failed'}
 $p=Start-Process -FilePath "$root\DomainDeskTest.exe" -PassThru -Wait -WindowStyle Hidden
 if($p.ExitCode){throw "Instance test failed $($p.ExitCode)"}
 'Second launch restored the first minimized test window OK'
}finally{
 if($root.Parent.FullName -eq [IO.Path]::GetTempPath().TrimEnd('\') -and $root.Name -match '^DomainDeskInstance-[a-f0-9]{32}$'){Remove-Item -LiteralPath $root.FullName -Recurse -Force}
}
