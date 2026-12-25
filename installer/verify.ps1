$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
[Windows.Forms.Application]::EnableVisualStyles()
$path=Join-Path $PSScriptRoot 'Chari-Setup-2.2.2-Ext1.7.3.exe'
$asm=[Reflection.Assembly]::LoadFile($path)
$root=Join-Path $PSScriptRoot ('Chari Install Test '+[Guid]::NewGuid().ToString('N'))
$pkg=$asm.GetType('Package').GetConstructors()[0].Invoke([object[]]@([string]$root))
$signal=[Threading.EventWaitHandle]::new($false,[Threading.EventResetMode]::ManualReset,'Local\Chari_222_BrowserConnected')
$form=$asm.GetType('Wizard').GetConstructors()[0].Invoke([object[]]@($pkg,$signal))
$pkg.Extract()
if((Get-FileHash $pkg.Exe).Hash -ne (Get-FileHash '..\build\ChariDownloadManager.exe').Hash){throw 'Chari changed'}
if((Get-FileHash $pkg.Setup).Hash -ne (Get-FileHash $path).Hash){throw 'Setup copy changed'}
$queue=Join-Path $root 'Data'
New-Item -Path $queue -ItemType Directory|Out-Null
'fixture'|Set-Content -LiteralPath (Join-Path $queue 'queue.xml')
$pkg.Extract()
if((Get-Content (Join-Path $queue 'queue.xml')) -ne 'fixture'){throw 'Queue changed'}
'PASS installer payload, repeated extract, queues retained, torrent engine verified'
$reg=$pkg.Registration()
foreach($b in 'Google\Chrome','Microsoft\Edge'){
 if($reg["Software\$b\NativeMessagingHosts\com.chari.download_manager|"] -ne $pkg.Native){throw 'Host registration mismatch'}
}
foreach($t in 'Magnet','Torrent'){
 if($reg["Software\Classes\Chari.$t\shell\open\command|"] -ne ('"'+$pkg.Exe+'" --open-'+$t.ToLowerInvariant()+' "%1"')){throw 'Wrong handler'}
}
$native=Get-Content -LiteralPath $pkg.Native -Raw|ConvertFrom-Json
if($native.path -ne $pkg.Exe -or $native.allowed_origins[0] -ne 'chrome-extension://accddcmpihfonooamjhobolpncikkbmj/'){throw 'Unexpected host'}
'PASS Chrome and Edge registration plan, torrent and magnet commands, native host binding'
$form.Finish('Cannot reach the release server. Open Chari Setup to retry.')

$si=[Diagnostics.ProcessStartInfo]::new($pkg.Exe,$native.allowed_origins[0])
$si.UseShellExecute=$false;$si.RedirectStandardInput=$true;$si.RedirectStandardOutput=$true;$si.CreateNoWindow=$true
# Keep binary native-messaging stdin free of a UTF-8 BOM on CI runners.
[Console]::InputEncoding=[Text.UTF8Encoding]::new($false)
$p=[Diagnostics.Process]::Start($si)
$body=[Text.Encoding]::UTF8.GetBytes('{"action":"ping"}')
$p.StandardInput.BaseStream.Write([BitConverter]::GetBytes([int]$body.Length),0,4)
$p.StandardInput.BaseStream.Write($body,0,$body.Length)
$p.StandardInput.Close()
if(!$p.WaitForExit(10000)){throw 'No response'}
$reader=New-Object IO.BinaryReader($p.StandardOutput.BaseStream)
$answer=[Text.Encoding]::UTF8.GetString($reader.ReadBytes($reader.ReadInt32()))|ConvertFrom-Json
if(!$answer.ok -or $answer.version -ne '2.2.2' -or !$answer.torrentGrabber -or !$signal.WaitOne(2000)){throw ('Browser connection signal failed: '+($answer|ConvertTo-Json -Compress))}
'PASS native browser message and live installer connection signal'
$form.Dispose();$signal.Dispose()
node (Join-Path $PSScriptRoot '..\tests\browser-warning-test.js')
if($LASTEXITCODE){throw 'Browser regression'}
Write-Host "Validated $root"

