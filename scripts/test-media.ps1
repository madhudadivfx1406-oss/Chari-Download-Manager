$ErrorActionPreference='Stop'
$repo=Split-Path -Parent $PSScriptRoot
$run=Join-Path $repo ('.test\media test '+[Guid]::NewGuid().ToString('N'))
$tools=Join-Path $run MediaTools
New-Item -ItemType Directory -Path $tools -Force|Out-Null
$exe=Join-Path $run 'ChariDownloadManager.exe'
Copy-Item -LiteralPath (Join-Path $repo 'build\ChariDownloadManager.exe') -Destination $exe
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$fake=Join-Path $tools 'yt-dlp.exe'
& $csc /nologo /target:exe ("/out:"+$fake) (Join-Path $repo 'tests\MediaFixture.cs')
if($LASTEXITCODE){throw "Fixture build failed"}
foreach($file in 'ffmpeg.exe','ffprobe.exe','deno.exe'){Copy-Item -LiteralPath $fake -Destination (Join-Path $tools $file)}
$guard=[Threading.Mutex]::new($false,"Local\ChariDownloadManager_v222")
try{node (Join-Path $repo 'tests\media-integration.js') $run}finally{$guard.Dispose()}
if($LASTEXITCODE){throw 'Native messaging fixture failed'}
$test=Join-Path $run 'MediaTest.exe'
& $csc /nologo /target:exe ("/out:"+$test) ("/r:"+$exe) (Join-Path $repo 'tests\MediaTest.cs')
if($LASTEXITCODE){throw 'Media test build failed'}
& $test
if($LASTEXITCODE){throw 'Media test failed'}
