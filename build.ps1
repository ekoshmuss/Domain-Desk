param([switch]$AgreementOnly)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
& .\Build-Icon.ps1
$csc="$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /target:winexe /platform:x64 /win32icon:DomainDesk.ico /win32manifest:DomainDesk.manifest /out:DomainDesk.exe /r:System.Runtime.Serialization.dll /r:System.Management.dll /r:System.Security.dll /r:System.DirectoryServices.dll Desk.cs Profile.cs DirectoryUsers.cs Login.cs Main.cs Resolver.cs Controllers.cs Accounts.cs Status.cs Theme.cs Table.cs SettingsTheme.cs Monitoring.cs Dashboard.cs ServerTile.cs Commands.cs MacCache.cs Servers.cs Routing.cs TemporaryIp.cs Updates.cs Agreement.cs Locations.cs Version.cs
if($LASTEXITCODE){throw "Build failed"}
& $csc /nologo /target:winexe /platform:x64 /win32icon:DomainDesk.ico /out:DomainDesk-Setup.exe /resource:DomainDesk.exe,DomainDesk.exe /r:Microsoft.CSharp.dll Setup.cs Wizard.cs Upgrade.cs Agreement.cs Locations.cs Version.cs
if($LASTEXITCODE){throw "Setup build failed"}
$check=Start-Process -FilePath "$PSScriptRoot\DomainDesk-Setup.exe" -ArgumentList '--verify' -WindowStyle Hidden -Wait -PassThru
if($check.ExitCode){throw "Package verification failed"}
& $csc /nologo /main:Tests /out:Tests.exe /r:System.Runtime.Serialization.dll /r:System.Management.dll /r:System.Security.dll /r:System.DirectoryServices.dll Desk.cs Profile.cs DirectoryUsers.cs Login.cs Main.cs Resolver.cs Controllers.cs Accounts.cs Status.cs Theme.cs Table.cs SettingsTheme.cs Monitoring.cs Dashboard.cs ServerTile.cs Commands.cs MacCache.cs Servers.cs Routing.cs TemporaryIp.cs Updates.cs Agreement.cs Locations.cs Version.cs Tests.cs
if($LASTEXITCODE){throw "Test build failed"}
if($AgreementOnly){.\Tests.exe --agreement}else{.\Tests.exe}
if($LASTEXITCODE){throw "Tests failed"}
