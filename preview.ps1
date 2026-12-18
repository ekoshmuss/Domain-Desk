$ErrorActionPreference='Stop'
$csc="$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /define:PREVIEW /win32manifest:DomainDesk.manifest /main:PreviewApp /out:Preview.exe /r:System.Runtime.Serialization.dll /r:System.Management.dll /r:System.Security.dll /r:System.DirectoryServices.dll Desk.cs Profile.cs Activation.cs ClientAccess.cs DirectoryUsers.cs Login.cs Main.cs Resolver.cs Controllers.cs Accounts.cs Status.cs Theme.cs Table.cs SettingsTheme.cs Monitoring.cs Dashboard.cs ServerTile.cs Commands.cs MacCache.cs Servers.cs Updates.cs Version.cs Preview.cs
if($LASTEXITCODE){throw 'Build preview'}
.\Preview.exe
& $csc /nologo /main:PreviewWizard /out:WizardPreview.exe /r:Microsoft.CSharp.dll Setup.cs Wizard.cs Upgrade.cs Version.cs WizardPreview.cs
if($LASTEXITCODE){throw 'Build wizard preview'}
.\WizardPreview.exe
