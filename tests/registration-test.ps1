# Exercise registration scripts without changing the user's actual registry.
$ErrorActionPreference='Stop'
$repo=Split-Path -Parent $PSScriptRoot
$testRoot=Join-Path $repo ('.test\registration test '+[Guid]::NewGuid().ToString('N'))
New-Item -Path $testRoot -ItemType Directory|Out-Null
$exe=Join-Path $testRoot 'ChariDownloadManager.exe'
Copy-Item -LiteralPath (Join-Path $repo 'build\ChariDownloadManager.exe') -Destination $exe
$record=@{}
function New-Item([string]$Path,[switch]$Force){
 if(!$Path.StartsWith('HKCU:\Software\')){throw "Unexpected key $Path"}
}
function Set-Item([string]$LiteralPath,[string]$Value){
 $record[$LiteralPath]=$Value
}
function New-ItemProperty([string]$LiteralPath,[string]$Name,[string]$Value,[string]$PropertyType,[switch]$Force){
 $record["$LiteralPath|$Name"]=$Value
}
& (Join-Path $repo 'scripts\register-torrents.ps1') -Executable $exe
& (Join-Path $repo 'scripts\register-browser.ps1') -Executable $exe
foreach($type in 'Magnet','Torrent'){
 $v=$record["HKCU:\Software\Classes\Chari.$type\shell\open\command"]
 $verb='--open-'+$type.ToLowerInvariant()
 if($v -cne ('"'+$exe+'" '+$verb+' "%1"')){throw "Wrong command for $type"}
}
$caps=$record['HKCU:\Software\RegisteredApplications|Chari Download Manager']
if($record["HKCU:\$caps\UrlAssociations|magnet"] -ne 'Chari.Magnet' -or $record["HKCU:\$caps\FileAssociations|.torrent"] -ne 'Chari.Torrent'){throw 'Missing associations'}
if($record.Keys -match 'UserChoice'){throw 'Unexpected default override'}
$manifest=Join-Path $testRoot 'NativeHost.json'
foreach($browser in 'Microsoft\Edge','Google\Chrome'){
 if($record["HKCU:\Software\$browser\NativeMessagingHosts\com.chari.download_manager"] -ne $manifest){throw "Missing $browser host"}
}
$hostData=Get-Content -Raw -LiteralPath $manifest|ConvertFrom-Json
if($hostData.path -ne $exe -or $hostData.allowed_origins[0] -ne 'chrome-extension://accddcmpihfonooamjhobolpncikkbmj/'){throw 'Incorrect native manifest'}
'PASS simulated registry, both associations, quoted commands, native manifest, Chrome and Edge paths'
