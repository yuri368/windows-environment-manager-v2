[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string]$EngineBuild,
    [Parameter(Mandatory)] [string]$Destination,
    [Parameter(Mandatory)] [string]$Revision,
    [string]$Sdk = "$HOME\.nuget\packages\microsoft.web.webview2\1.0.4258.31"
)
$ErrorActionPreference='Stop'
if ($Revision -notmatch '^[0-9a-f]{7,40}$') { throw 'Supply the source Git revision.' }
$build=(Resolve-Path -LiteralPath $EngineBuild).Path
$verified=Get-Content -Raw -LiteralPath "$build/bundle-verification.json" | ConvertFrom-Json
if ($verified.status -ne 'passed' -or !$verified.currentSourceMatchesStaged) {throw 'A verified matching V3 engine build is required.'}
$src=Join-Path $build 'dist/EnvManagerV3'
$sha=Get-Content -Raw -LiteralPath "$build/bundle-files.sha256.json" | ConvertFrom-Json
foreach($p in $sha.psobject.Properties){if((Get-FileHash -LiteralPath (Join-Path $src $p.Name)).Hash -ne $p.Value){throw "Changed engine file: $($p.Name)"}}
if((Get-FileHash -LiteralPath "$Sdk/microsoft.web.webview2.1.0.4258.31.nupkg").Hash -ne '56F7F4B8BF9AEE4B8EFEFBBDD4F67D5F74EBD1B100ED0806DA71BF76AF481AA9'){throw 'Unexpected WebView2 SDK package'}
if(Test-Path -LiteralPath $Destination){throw 'Choose a new output directory; existing versions are never replaced.'}
$dest=(New-Item -ItemType Directory -Path $Destination).FullName
Copy-Item -LiteralPath $src -Destination "$dest/engine" -Recurse
$files=@('lib/net462/Microsoft.Web.WebView2.Core.dll','lib/net462/Microsoft.Web.WebView2.WinForms.dll','runtimes/win-x64/native/WebView2Loader.dll')
# Read the redistributables from the checked package, not adjacent loose DLLs.
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip=[IO.Compression.ZipFile]::OpenRead((Resolve-Path "$Sdk/microsoft.web.webview2.1.0.4258.31.nupkg"))
try{
 foreach($f in $files+@('LICENSE.txt','NOTICE.txt')){
   $name=Split-Path -Leaf $f;if($f -notin $files){$name='WebView2-'+$name}
   $entry=$zip.GetEntry($f);if(!$entry){throw "Missing SDK file: $f"}
   [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,(Join-Path $dest $name))
 }
}finally{$zip.Dispose()}
$csc="$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe"
$out="$dest\EnvManagerDesktop.exe"
$stamp=Join-Path $build 'DesktopVersion.cs'
"[assembly: System.Reflection.AssemblyInformationalVersion(""3.1.1+$Revision"")]"|Set-Content -Encoding ascii -LiteralPath $stamp
& $csc /utf8output /nologo /target:winexe /platform:x64 /optimize+ "/out:$out" "/resource:$PSScriptRoot\desktop-chrome.js,EnvManager.DesktopChrome.js" "/win32icon:$PSScriptRoot\desktop.ico" "/win32manifest:$PSScriptRoot\EnvManagerDesktop.manifest" /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll "/r:$dest\Microsoft.Web.WebView2.Core.dll" "/r:$dest\Microsoft.Web.WebView2.WinForms.dll" "$PSScriptRoot\DesktopWindow.cs" "$PSScriptRoot\WindowLayout.cs" $stamp
if($LASTEXITCODE){throw 'Desktop window compilation failed'}
Copy-Item -LiteralPath "$PSScriptRoot/../../LICENSE" -Destination "$dest/LICENSE"
Copy-Item -LiteralPath "$PSScriptRoot/THIRD_PARTY_NOTICES.md" -Destination "$dest/THIRD_PARTY_NOTICES.md"
Copy-Item -LiteralPath "$PSScriptRoot/README.md" -Destination "$dest/使用说明.md"
[ordered]@{
 product='EnvManager V3 Desktop';build="3.1.1+$Revision";architecture='Windows x64'
 sourceRevision=$Revision;engineVersion='3.0.0';desktopRuntime='Microsoft Edge WebView2 Evergreen'
 executableSha256=(Get-FileHash -LiteralPath $out).Hash;engineSha256=(Get-FileHash -LiteralPath "$dest/engine/EnvManagerV3.exe").Hash
 uiSha256=(Get-FileHash -LiteralPath "$dest/engine/_internal/ui-v3/product-app.js").Hash
} | ConvertTo-Json | Set-Content -LiteralPath "$dest/desktop-build.json" -Encoding utf8
Write-Output $out
