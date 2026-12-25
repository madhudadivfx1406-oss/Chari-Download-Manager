param([switch]$Offline)
$ErrorActionPreference='Stop'
$repo=Split-Path -Parent $PSScriptRoot
$deps=Join-Path $repo '.deps'
$dist=Join-Path $repo 'build'
New-Item -ItemType Directory -Path $deps,$dist -Force | Out-Null
$zip=Join-Path $deps 'aria2-1.37.0-win-64bit-build1.zip'
$expected='67D015301EEF0B612191212D564C5BB0A14B5B9C4796B76454276A4D28D9B288'
if(!(Test-Path -LiteralPath $zip)){if($Offline){throw 'Dependency ZIP is missing'}; Invoke-WebRequest -Uri 'https://github.com/aria2/aria2/releases/download/release-1.37.0/aria2-1.37.0-win-64bit-build1.zip' -OutFile $zip}
if((Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash -ne $expected){throw 'aria2 ZIP checksum mismatch'}
$aria=Join-Path $deps 'aria2-1.37.0-win-64bit-build1'
if(!(Test-Path -LiteralPath (Join-Path $aria 'aria2c.exe'))){Expand-Archive -LiteralPath $zip -DestinationPath $deps -Force}
if((Get-FileHash -LiteralPath (Join-Path $aria 'aria2c.exe') -Algorithm SHA256).Hash -ne 'BE2099C214F63A3CB4954B09A0BECD6E2E34660B886D4C898D260FEBFE9D70C2'){throw 'aria2 executable checksum mismatch'}
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if(!(Test-Path -LiteralPath $csc)){throw 'Windows .NET Framework 4.x compiler is required'}
$src=Join-Path $repo 'src';$exe=Join-Path $dist 'ChariDownloadManager.exe'
& $csc /nologo /target:winexe /optimize+ ("/out:"+$exe) /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /r:System.Xml.dll ("/resource:"+$aria+"\aria2c.exe,Chari.aria2.exe") ("/resource:"+$aria+"\COPYING,Chari.aria2.COPYING") ("/resource:"+$aria+"\LICENSE.OpenSSL,Chari.aria2.LICENSE.OpenSSL") ("/resource:"+$aria+"\AUTHORS,Chari.aria2.AUTHORS") ("/resource:"+$repo+"\THIRD_PARTY.txt,Chari.aria2.SOURCE") (Join-Path $src 'ChariDownloadManager.cs') (Join-Path $src 'TorrentSupport.cs') (Join-Path $src 'TorrentGrabber.cs') (Join-Path $src 'NativeHost.cs') (Join-Path $src 'YouTube.cs') (Join-Path $src 'MediaPicker.cs') (Join-Path $src 'BundledEngine.cs') (Join-Path $src 'AttachmentProtection.cs')
if($LASTEXITCODE){throw 'Build failed'}
Get-FileHash -LiteralPath $exe -Algorithm SHA256 | Format-List Path,Hash
