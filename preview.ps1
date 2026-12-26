$ErrorActionPreference='Stop'
$csc="$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /define:PREVIEW /win32manifest:DomainDesk.manifest /win32icon:DomainDesk.ico /main:PreviewApp /out:Preview.exe /r:System.Runtime.Serialization.dll /r:System.Management.dll /r:System.Security.dll /r:System.DirectoryServices.dll Desk.cs Profile.cs DirectoryUsers.cs Login.cs Main.cs Resolver.cs Controllers.cs Accounts.cs Status.cs Theme.cs Table.cs SettingsTheme.cs Monitoring.cs Dashboard.cs ServerTile.cs Commands.cs MacCache.cs Servers.cs Routing.cs TemporaryIp.cs Updates.cs Agreement.cs Locations.cs Version.cs Preview.cs
if($LASTEXITCODE){throw 'Build preview'}
.\Preview.exe
& $csc /nologo /define:WIZARD_TEST /main:PreviewWizard /out:WizardPreview.exe /r:Microsoft.CSharp.dll Setup.cs Wizard.cs Upgrade.cs Agreement.cs Locations.cs Version.cs WizardPreview.cs
if($LASTEXITCODE){throw 'Build wizard preview'}
.\WizardPreview.exe
