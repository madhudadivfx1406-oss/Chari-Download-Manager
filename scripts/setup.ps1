param([switch]$Refresh,[switch]$CheckOnly,[switch]$SkipRegistration,[switch]$Offline)
$ErrorActionPreference='Stop'
$ProgressPreference='SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12
$repo=Split-Path -Parent $PSScriptRoot
$bin=Join-Path $repo 'build'
$exe=Join-Path $bin 'ChariDownloadManager.exe'
$dest=Join-Path $bin 'MediaTools'
$names='yt-dlp.exe','ffmpeg.exe','ffprobe.exe','deno.exe'
function Test-ChariTools([string]$folder) {
 foreach($name in $names){
  $path=Join-Path $folder $name
  if(!(Test-Path -LiteralPath $path -PathType Leaf)){throw "Missing $name. Run scripts/setup.ps1 while connected to the Internet."}
  $arg=if($name -like 'ff*'){'-version'}else{'--version'}
  $lines=& $path $arg
  if($LASTEXITCODE -ne 0 -or !$lines){throw "$name failed to start"}
  Write-Host "$name  $(@($lines)[0])"
 }
}
function Get-ChariAsset([string]$project,[string]$asset,[string]$output){
 $meta=Invoke-RestMethod -Uri "https://api.github.com/repos/$project/releases/latest" -Headers @{'User-Agent'='Chari-Setup/2.2'} -TimeoutSec 45
 $item=@($meta.assets|Where-Object {$_.name -ceq $asset})
 if($item.Count -ne 1 -or $item[0].digest -notmatch '^sha256:([a-f0-9]{64})$'){throw "Missing SHA-256 digest for $asset"}
 $expected=$Matches[1]
 $url=$item[0].browser_download_url
 if(!$url.StartsWith("https://github.com/$project/releases/download/") -or !$url.EndsWith("/$asset")){throw 'Unexpected release source'}
 Write-Host "Fetching $asset from $project $($meta.tag_name)"
 Get-ChariVerifiedFile $url $output $expected
}
function Get-ChariVerifiedFile([string]$url,[string]$output,[string]$expected){
 Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $output -TimeoutSec 900
 if((Get-FileHash -LiteralPath $output -Algorithm SHA256).Hash -ne $expected){throw "SHA-256 mismatch for $output"}
}
function Expand-ChariTool([string]$archive,[string]$filename,[string]$folder){
 $zip=[IO.Compression.ZipFile]::OpenRead($archive)
 try{
  $entry=@($zip.Entries|Where-Object {$_.Name -ceq $filename})
  if($entry.Count -ne 1){throw "Missing or ambiguous $filename in release"}
  [IO.Compression.ZipFileExtensions]::ExtractToFile($entry[0],(Join-Path $folder $filename))
 }finally{$zip.Dispose()}
}
if($CheckOnly){
 if(!(Test-Path -LiteralPath $exe)){throw 'Chari has not been built.'}
 Test-ChariTools $dest
 return
}
if(!$SkipRegistration -and (Get-Process -Name ChariDownloadManager -ErrorAction SilentlyContinue)){throw "Close Chari before running setup."}
if(!(Test-Path -LiteralPath $exe)){& (Join-Path $PSScriptRoot 'build.ps1') -Offline:$Offline}
$check=Start-Process -FilePath $exe -ArgumentList '--check-torrent-engine' -WindowStyle Hidden -Wait -PassThru
if($check.ExitCode -ne 0){throw 'Bundled torrent engine failed verification. Extract a clean Chari package.'}
Write-Host 'Torrent & Magnet Grabber - bundled aria2 verified.' -ForegroundColor Green
if(!$SkipRegistration){
 & (Join-Path $PSScriptRoot 'register-browser.ps1') -Executable $exe
 & (Join-Path $PSScriptRoot 'register-torrents.ps1') -Executable $exe
 Write-Host 'Open edge://extensions or chrome://extensions. Load unpacked and choose:'
 Write-Host (Join-Path $repo 'extension') -ForegroundColor Green
 Write-Host 'Replace the old extension entry if present. Reload your tabs.'
}
if($Offline){Write-Host 'Offline setup complete. Existing media tools were left in place.';return}
try{
$missing=@($names|Where-Object {!(Test-Path -LiteralPath (Join-Path $dest $_) -PathType Leaf)})
if($Refresh -or $missing.Count){
 Add-Type -AssemblyName System.IO.Compression.FileSystem
 $temp=Join-Path $repo ('.deps\setup-'+[guid]::NewGuid().ToString('N'))
 $staged=Join-Path $temp MediaTools
 New-Item -ItemType Directory -Path $staged -Force|Out-Null
 Get-ChariAsset 'yt-dlp/yt-dlp' 'yt-dlp.exe' (Join-Path $staged 'yt-dlp.exe')
 $deno=Join-Path $temp 'deno.zip'
 Get-ChariAsset 'denoland/deno' 'deno-x86_64-pc-windows-msvc.zip' $deno
 Expand-ChariTool $deno 'deno.exe' $staged
 Write-Host "Fetching FFmpeg and FFprobe from Gyan's Windows builds"
 $ff=Join-Path $temp 'ffmpeg.zip'
 $url='https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip'
 $digest=(Invoke-WebRequest -UseBasicParsing -Uri ($url+'.sha256') -TimeoutSec 45).Content
 if($digest -is [byte[]]){$digest=[Text.Encoding]::UTF8.GetString($digest)}
 if($digest -notmatch '(?i)\b([a-f0-9]{64})\b'){throw 'Missing FFmpeg SHA-256 digest'}
 Get-ChariVerifiedFile $url $ff $Matches[1]
 foreach($name in 'ffmpeg.exe','ffprobe.exe'){Expand-ChariTool $ff $name $staged}
 Test-ChariTools $staged
 New-Item -ItemType Directory -Path $dest -Force|Out-Null
 foreach($name in $names){Copy-Item -LiteralPath (Join-Path $staged $name) -Destination $dest -Force}
 Remove-Item -LiteralPath $ff,$deno
 foreach($name in $names){Remove-Item -LiteralPath (Join-Path $staged $name)}
 Remove-Item -LiteralPath $staged
 Remove-Item -LiteralPath $temp
}else{Test-ChariTools $dest}
}catch{
 if(!$SkipRegistration){Write-Warning 'Torrent, magnet and browser registration completed. Only media setup failed. Rerun option 1 to retry.'}
 throw
}
Write-Host 'Full setup complete. Keep this folder in place.'
