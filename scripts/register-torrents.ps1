param([Parameter(Mandatory=$true)][string]$Executable)
$ErrorActionPreference='Stop'
$exe=(Resolve-Path -LiteralPath $Executable).Path
if([IO.Path]::GetFileName($exe) -ne 'ChariDownloadManager.exe'){throw 'Choose ChariDownloadManager.exe'}
# Offer Chari in Default Apps. Leave existing handlers and UserChoice alone.
function Set-ChariRegistration([string]$key,[string]$name,[string]$value){
 $path="HKCU:\$key"
 if(!(Test-Path -LiteralPath $path)){New-Item -Path $path -Force|Out-Null}
 if($name -eq ''){Set-Item -LiteralPath $path -Value $value}
 else{New-ItemProperty -LiteralPath $path -Name $name -Value $value -PropertyType String -Force|Out-Null}
}
$caps='Software\Chari\DownloadManager\Capabilities'
Set-ChariRegistration $caps ApplicationName 'Chari Download Manager'
Set-ChariRegistration $caps ApplicationDescription 'Open BitTorrent magnets and .torrent files with Chari.'
Set-ChariRegistration $caps ApplicationIcon ('"'+$exe+'",0')
foreach($type in 'Magnet','Torrent'){
 $id="Chari.$type"
 $class="Software\Classes\$id"
 $verb=if($type -eq 'Magnet'){'--open-magnet'}else{'--open-torrent'}
 Set-ChariRegistration $class '' "Chari $type"
 Set-ChariRegistration "$class\DefaultIcon" '' ('"'+$exe+'",0')
 Set-ChariRegistration "$class\shell\open\command" '' ('"'+$exe+'" '+$verb+' "%1"')
 if($type -eq 'Magnet'){
  Set-ChariRegistration $class 'URL Protocol' ''
  Set-ChariRegistration "$caps\UrlAssociations" 'magnet' $id
 }else{
  Set-ChariRegistration "$caps\FileAssociations" '.torrent' $id
 }
}
Set-ChariRegistration 'Software\RegisteredApplications' 'Chari Download Manager' $caps
Write-Host 'Chari is available for MAGNET and .torrent in Windows Default apps. Existing defaults are unchanged.'
