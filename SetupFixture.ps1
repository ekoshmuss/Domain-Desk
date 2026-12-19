# Compile test installers with fixed temporary paths and no elevation.
function New-SetupFixture([string]$test,[string]$key){
 $source=(Get-Content Setup.cs -Raw).Replace('Software\Microsoft\Windows\CurrentVersion\Uninstall\DomainDesk',$key)
 $source=$source.Replace('Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"DomainDesk")','AppDomain.CurrentDomain.BaseDirectory')
 $source=$source.Replace('Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","DomainDesk")','Path.Combine(home,"legacy")')
 $source=$source.Replace('Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms)','home').Replace('Environment.GetFolderPath(Environment.SpecialFolder.Programs)','legacyHome').Replace('Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)','legacyHome')
 $source=$source.Replace('"DomainDesk.lnk"','"Start.lnk"').Replace('legacyDesktop=Path.Combine(legacyHome,"Start.lnk")','legacyDesktop=Path.Combine(legacyHome,"Desktop.lnk")')
 $source=$source.Replace('Registry.LocalMachine','Registry.CurrentUser').Replace('Global\DomainDesk.Install','Local\'+(Split-Path $test -Leaf))
 $source=$source.Replace('Wizard.Prompt(false,e.Message);','File.WriteAllText(Path.Combine(home,"error.txt"),e.ToString());')
 $source=$source -replace '(?s)static bool IsAdmin\(\)\{.*?\n \}', 'static bool IsAdmin(){return true;}'
 $source=$source -replace '(?s)static void Elevate\(string operation\)\{.*?\n \}', 'static void Elevate(string operation){MachineOperation(operation);}'
 $source=$source.Replace('Environment.GetFolderPath(Environment.SpecialFolder.Windows),"Temp"','Path.GetDirectoryName(home.TrimEnd((char)92))')
 $wizard=(Get-Content Wizard.cs -Raw).Replace('Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)','home').Replace('"DomainDesk.lnk"','"Desktop.lnk"')
 if(!$source.Contains($key) -or $source -match 'SpecialFolder|LocalMachine|runas|WindowsIdentity' -or $wizard -match 'SpecialFolder'){throw 'Unisolated setup fixture'}
 $source|Set-Content "$test\Setup.cs"
 $wizard|Set-Content "$test\Wizard.cs"
}
