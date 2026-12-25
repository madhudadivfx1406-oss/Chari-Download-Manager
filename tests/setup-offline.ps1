# Verify the installer offline in an isolated folder. No registry writes.
$ErrorActionPreference='Stop'
$repo=Split-Path $PSScriptRoot -Parent
$testRoot=Join-Path $repo ('.test\installer test '+[Guid]::NewGuid().ToString('N'))
$build=Join-Path $testRoot 'build'
$src=Join-Path $testRoot 'scripts'
$archive=Join-Path $testRoot 'archive'
New-Item -ItemType Directory -Path $build,$src,$archive -Force|Out-Null
Copy-Item -LiteralPath (Join-Path $repo 'scripts\setup.ps1') -Destination $src
Copy-Item -LiteralPath (Join-Path $repo 'build\ChariDownloadManager.exe') -Destination $build
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$demo=Join-Path $testRoot 'version.cs'
Set-Content -LiteralPath $demo -Value 'class Demo{static void Main(){System.Console.WriteLine("fixture 1.0");}}'
$mock=Join-Path $testRoot 'yt-dlp.exe'
& $csc /nologo /target:exe ("/out:"+$mock) $demo
if($LASTEXITCODE){throw 'Fixture build failed'}
foreach($name in 'ffmpeg.exe','ffprobe.exe','deno.exe'){Copy-Item -LiteralPath $mock -Destination (Join-Path $archive $name)}
Compress-Archive -LiteralPath (Join-Path $archive 'deno.exe') -DestinationPath (Join-Path $testRoot 'deno-x86_64-pc-windows-msvc.zip')
Compress-Archive -Path (Join-Path $archive 'ff*.exe') -DestinationPath (Join-Path $testRoot 'ffmpeg-release-essentials.zip')
function Invoke-RestMethod($Uri,$Headers,$TimeoutSec) {
 $project=$Uri.Split('/')[4]+'/'+$Uri.Split('/')[5]
 $asset=if($project -eq 'yt-dlp/yt-dlp'){'yt-dlp.exe'}else{'deno-x86_64-pc-windows-msvc.zip'}
 $hash=(Get-FileHash -LiteralPath (Join-Path $testRoot $asset)).Hash
 if($badHash){$hash='0'*64}
 return @{tag_name='test';assets=@(@{name=$asset;digest="sha256:$hash";browser_download_url="https://github.com/$project/releases/download/test/$asset"})}
}
function Invoke-WebRequest([switch]$UseBasicParsing,$Uri,$OutFile,$TimeoutSec) {
 $asset=Join-Path $testRoot ($Uri.Split('/')[-1])
 if($Uri.EndsWith('.sha256')){return @{Content=(Get-FileHash -LiteralPath ($asset -replace '\.sha256$','')).Hash}}
 Copy-Item -LiteralPath $asset -Destination $OutFile
}
$installer=Join-Path $src 'setup.ps1'
$badHash=$true
try{& $installer -SkipRegistration;throw 'Should have refused checksum mismatch'}catch{if($_.Exception.Message -notlike 'SHA-256 mismatch*'){throw}}
$badHash=$false
& $installer -SkipRegistration
& $installer -CheckOnly
'PASS isolated setup with simulated network, failed digest, verified ZIP extraction and tool checks'
