param([switch]$Online)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$t=[Reflection.Assembly]::LoadFile((Resolve-Path .\DomainDesk.exe).Path).GetType('Desk')
$bf=[Reflection.BindingFlags]'NonPublic,Static'
$version=$t.Assembly.GetName().Version.ToString(3)
$file=(Resolve-Path .\DomainDesk-Setup.exe).Path
$bytes=[IO.File]::ReadAllBytes($file)
$package=[Reflection.Assembly]::Load($bytes)
if(($package.GetManifestResourceNames() -join ',') -ne 'DomainDesk.exe'){throw 'Unexpected installer payload'}
$stream=$package.GetManifestResourceStream('DomainDesk.exe')
try{
 $hash=[BitConverter]::ToString([Security.Cryptography.SHA256]::Create().ComputeHash($stream)).Replace('-','')
 if($hash -ne (Get-FileHash .\DomainDesk.exe).Hash){throw 'Unexpected embedded executable'}
}finally{$stream.Dispose()}
if($t.Assembly.GetManifestResourceNames().Length -gt 0 -or $t.Assembly.GetType('Tests') -or $t.Assembly.GetType('PreviewApp')){throw 'Unexpected application payload'}
'Payload contains production DomainDesk.exe only'
$sig=[IO.File]::ReadAllBytes("$file.sig")
$json=[Text.Encoding]::UTF8.GetBytes(('{"tag_name":"v'+$version+'"}'))
$r=$t.GetMethod('ParseRelease',$bf).Invoke($null,(,$json))
$verify=$t.GetMethod('VerifyPackage',$bf)
if(!$verify.Invoke($null,@($r,$bytes,$sig))){throw 'Bad signature'}
$bytes[0]=$bytes[0] -bxor 1
if($verify.Invoke($null,@($r,$bytes,$sig))){throw 'Accepted altered file'}
'Local signature and tamper rejection OK'
if($Online){
 # Exercise the same legacy protocol defaults that broke standalone 1.1.0.
 $before=[Net.ServicePointManager]::SecurityProtocol
 try{
  [Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls
  $release=$t.GetMethod('Latest',$bf).Invoke($null,@())
 if($release.Tag -ne "v$version"){throw "Unexpected tag $($release.Tag)"}
 $remote=$t.GetMethod('GetUpdate',$bf).Invoke($null,@($release))
 $hash=[BitConverter]::ToString([Security.Cryptography.SHA256]::Create().ComputeHash($remote)).Replace('-','')
 if($hash -ne (Get-FileHash $file).Hash){throw 'Download mismatch'}
 "Anonymous download, signature and SHA256 OK $hash"
 }finally{[Net.ServicePointManager]::SecurityProtocol=$before}
}
