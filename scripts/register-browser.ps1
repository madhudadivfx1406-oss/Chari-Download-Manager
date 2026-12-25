param([Parameter(Mandatory=$true)][string]$Executable)
$ErrorActionPreference='Stop'
$exe=(Resolve-Path -LiteralPath $Executable).Path
if([IO.Path]::GetFileName($exe) -ne 'ChariDownloadManager.exe'){throw 'Choose ChariDownloadManager.exe'}
$root=Split-Path -Parent $exe
$manifest=Join-Path $root 'NativeHost.json'
$obj=@{name='com.chari.download_manager';description='Chari Download Manager native messaging host';path=$exe;type='stdio';allowed_origins=@('chrome-extension://accddcmpihfonooamjhobolpncikkbmj/')}
[IO.File]::WriteAllText($manifest,($obj|ConvertTo-Json -Depth 5),(New-Object Text.UTF8Encoding($false)))
foreach($browser in @('Microsoft\Edge','Google\Chrome')){
 $key="HKCU:\Software\$browser\NativeMessagingHosts\com.chari.download_manager"
 New-Item -Path $key -Force|Out-Null
 Set-Item -LiteralPath $key -Value $manifest
}
Write-Output 'Registered native host for current user. Load the repository extension as unpacked from the browser extension page.'
