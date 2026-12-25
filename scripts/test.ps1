param([switch]$Benchmark)
$ErrorActionPreference='Stop'
$repo=Split-Path -Parent $PSScriptRoot
$exe=Join-Path $repo 'build\ChariDownloadManager.exe'
if(!(Test-Path -LiteralPath $exe)){throw 'Build the project first'}
$run=Join-Path $repo ('.test\'+[Guid]::NewGuid().ToString('N'));New-Item -ItemType Directory -Path $run -Force|Out-Null
Copy-Item -LiteralPath $exe -Destination $run
$local=Join-Path $run 'ChariDownloadManager.exe'
$httpReport=Join-Path $run 'http-report.txt'
$proc=Start-Process -FilePath $local -ArgumentList @('--self-test',('"'+$httpReport+'"')) -PassThru -WindowStyle Hidden
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$tests=@('TorrentTest','MagnetPeerTest','HttpReliabilityBench','UniversalCaptureTest','DynamicRangeBench')
foreach($name in $tests){
 $bin=Join-Path $run ($name+'.exe')
 & $csc /nologo /target:exe /r:System.Drawing.dll /r:System.Xml.dll /r:System.Windows.Forms.dll ("/out:"+$bin) ("/r:"+$local) (Join-Path $repo ('tests\'+$name+'.cs'))
 if($LASTEXITCODE){throw "Build test $name failed"}
 if($name -eq 'TorrentTest'){$report=Join-Path $run 'torrent-report.txt';& $bin $report;$rc=$LASTEXITCODE;Get-Content -LiteralPath $report}
 else{if($name -eq 'DynamicRangeBench'){& $bin --resume | Tee-Object -FilePath (Join-Path $run ($name+'.txt'))}elseif($name -eq 'HttpReliabilityBench' -and !$Benchmark){& $bin --quick | Tee-Object -FilePath (Join-Path $run ($name+'.txt'))}else{& $bin | Tee-Object -FilePath (Join-Path $run ($name+'.txt'))};$rc=$LASTEXITCODE}
 if($rc){throw "Test $name failed"}
}
$proc.WaitForExit();Get-Content -LiteralPath $httpReport;if($proc.ExitCode){throw 'HTTP regression failed'}
$replyPath=Join-Path $run 'native-bridge-report.txt'
# Native messaging uses binary length-prefixed UTF-8, never a stream BOM.
[Console]::InputEncoding=[Text.UTF8Encoding]::new($false)
$si=[Diagnostics.ProcessStartInfo]::new($local,'chrome-extension://accddcmpihfonooamjhobolpncikkbmj/')
$si.UseShellExecute=$false;$si.RedirectStandardInput=$true;$si.RedirectStandardOutput=$true;$si.CreateNoWindow=$true
$p=[Diagnostics.Process]::Start($si);$msg=[Text.Encoding]::UTF8.GetBytes('{"action":"ping"}');$len=[BitConverter]::GetBytes([int]$msg.Length)
$p.StandardInput.BaseStream.Write($len,0,4);$p.StandardInput.BaseStream.Write($msg,0,$msg.Length);$p.StandardInput.BaseStream.Flush();$p.StandardInput.Close()
if(!$p.WaitForExit(10000)){throw 'Browser native host did not exit'}
$hdr=[byte[]]::new(4);if($p.StandardOutput.BaseStream.Read($hdr,0,4)-ne 4){throw 'Native response missing'};$n=[BitConverter]::ToInt32($hdr,0);if($n -le 0 -or $n -gt 8192){throw 'Invalid native response'}
$body=[byte[]]::new($n);$o=0;while($o -lt $n){$k=$p.StandardOutput.BaseStream.Read($body,$o,$n-$o);if(!$k){throw 'Native response truncated'};$o+=$k}
$obj=[Text.Encoding]::UTF8.GetString($body)|ConvertFrom-Json;if(!$obj.ok){throw ('Native ping failed: '+$obj.error)}
"PASS native messaging version $($obj.version)" | Tee-Object -FilePath $replyPath
"All tests passed. Results: $run"
