$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$crypto=[Security.Cryptography.CspParameters]::new(24)
$crypto.KeyContainerName='DomainDesk.Release.ekoshmuss.v1'
$crypto.Flags=[Security.Cryptography.CspProviderFlags]::UseExistingKey
$key=[Security.Cryptography.RSACryptoServiceProvider]::new($crypto)
try {
 $src=Get-Content Version.cs -Raw
 if(!$src.Contains($key.ToXmlString($false))){throw 'Unexpected release key'}
 $version=[regex]::Match($src,'const string Version="(\d+\.\d+\.\d+)"').Groups[1].Value
 foreach($edition in 'DomainDesk','DomainDeskClient'){
 $file=(Resolve-Path ".\$edition-Setup.exe").Path
 $prefix=if($edition -eq 'DomainDeskClient'){"DomainDeskClient`n"}else{""}
 if(!$version -or ([version][Diagnostics.FileVersionInfo]::GetVersionInfo($file).FileVersion).ToString(3) -ne $version){throw 'Unexpected installer version'}
 $bytes=[IO.File]::ReadAllBytes($file)
 [byte[]]$payload=[Text.Encoding]::ASCII.GetBytes("$($prefix)v$version`n")+$bytes
 $hash=[Security.Cryptography.HashAlgorithmName]::SHA256
 $pad=[Security.Cryptography.RSASignaturePadding]::Pkcs1
 $sig=$key.SignData($payload,$hash,$pad)
 if(!$key.VerifyData($payload,$sig,$hash,$pad)){throw 'Signature mismatch'}
 [IO.File]::WriteAllBytes("$file.sig",$sig)
 Get-FileHash $file
 }
}finally{$key.Dispose()}
