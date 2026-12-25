$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
Add-Type -AssemblyName System.IO.Compression.FileSystem
$stage=Join-Path $PSScriptRoot ('stage-'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $stage |Out-Null
foreach($item in 'extension','notices','THIRD_PARTY.txt','build\ChariDownloadManager.exe'){
 Copy-Item -LiteralPath (Join-Path (Split-Path -Parent $PSScriptRoot) $item) -Destination $stage -Recurse
}
$zip=$stage+'.zip'
[IO.Compression.ZipFile]::CreateFromDirectory($stage,$zip,[IO.Compression.CompressionLevel]::Optimal,$false)
$sha=(Get-FileHash -LiteralPath $zip).Hash
Set-Content -LiteralPath BuildInfo.cs -Value ('internal static class BuildInfo{public const string Sha="'+$sha+'";}') -Encoding ascii
$exe=Join-Path $PSScriptRoot 'Chari-Setup-2.2.2-Ext1.7.3.exe'
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $csc /nologo /platform:x64 /target:winexe /optimize+ /win32icon:Chari.ico ("/out:"+$exe) /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:Microsoft.CSharp.dll ("/resource:"+$zip+",Chari.Package.zip") BuildInfo.cs Media.cs Package.cs Setup.cs
if($LASTEXITCODE){throw 'Installer build failed'}
Get-FileHash $exe | Format-List
