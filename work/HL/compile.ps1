$ErrorActionPreference="Stop"
$pkg=Join-Path $PSScriptRoot '..\pkg'
$dest=Join-Path $PSScriptRoot '..\..\outputs\HL'
New-Item -ItemType Directory -Force "$dest\Licenses" | Out-Null
$local=Join-Path $PSScriptRoot '..\runtime\HL-6.0'
if(Test-Path "$local\HL.exe"){
 Copy-Item "$local\*.dll" $dest -Force
 Copy-Item "$local\Licenses\*" "$dest\Licenses" -Force
}else{
foreach($item in 'lib\runtimes\win-x64\lib\net472','disk\lib\net472','ram\lib\net472','black\lib\net472','buffers\lib\net462','mem\lib\net462','unsafe\lib\net462','vec\lib\net462','acl\lib\net461','sec\lib\net461','hid\lib\net35','thread\lib\net462','pdfium\runtimes\win-x64\native','web\runtimes\win-x64\native'){
 Copy-Item "$pkg\$item\*.dll" $dest -Force
}
foreach($part in 'WinForms','Core'){Copy-Item "$pkg\web\lib\net462\Microsoft.Web.WebView2.$part.dll" $dest -Force}
foreach($dir in Get-ChildItem $pkg -Directory){
 foreach($file in Get-ChildItem $dir.FullName -File | Where-Object Name -match '^(LICENSE|NOTICE|COPYING)|\.nuspec$'){
 Copy-Item $file.FullName "$dest\Licenses\$($dir.Name)-$($file.Name)" -Force
 }}
}
$refs=@('Microsoft.VisualBasic','System.Management','System.Web.Extensions','System.Drawing','System.Windows.Forms','System.IO.Compression','System.IO.Compression.FileSystem','System.Xml.Linq','System.Numerics','System.Xml','System.Core')|ForEach-Object {"/r:$_.dll"}
$refs+=@("LibreHardwareMonitorLib","Microsoft.Web.WebView2.Core","Microsoft.Web.WebView2.WinForms","RAMSPDToolkit-NDD")|ForEach-Object {"/r:$dest\$_.dll"}
$cc="$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$opt=@('/nologo','/optimize+','/platform:x64','/codepage:65001','/unsafe','/main:Desk')
$fx=Split-Path $cc
$refs+=@('UIAutomationClient','UIAutomationTypes','WindowsBase','PresentationCore','PresentationFramework') | ForEach-Object { "/r:$fx\WPF\$_.dll" }
$refs+="/r:$fx\System.Runtime.WindowsRuntime.dll"
$refs+=(Get-ChildItem "$env:WINDIR\Microsoft.NET\assembly\GAC_MSIL\System.Runtime" -Recurse -Filter System.Runtime.dll).FullName |ForEach-Object {"/r:$_"}
$refs+=@('Foundation','Data','Media','Graphics','Storage','Globalization') | ForEach-Object { "/r:$env:WINDIR\System32\WinMetadata\Windows.$_.winmd" }
$refs+='/r:System.Xaml.dll'
$opt+="/resource:$PSScriptRoot\Taiji96.png,HL.Taiji.png"
$opt+="/resource:$PSScriptRoot\MonitorHL\AMDFamily17.bin,AMDFamily17.bin"
$js=(@('ui','labs','trends','mini','media','transfer','design','palette','edit','desktop','checks','workspace','connectivity','layout','languages','storage','widgets','background','dashboard','utilities','chrome','windowUI','internet','extra')|ForEach-Object {Get-Content -Raw -Encoding UTF8 "$PSScriptRoot\$_.js"}) -join [Environment]::NewLine
$js=$js.Replace('/*TRANSLATIONS*/',(Get-Content -Encoding UTF8 -Raw "$PSScriptRoot\locale.txt").Trim())
$ui=(Get-Content -Raw -Encoding UTF8 "$PSScriptRoot\ui.html").Replace('/*CSS*/',((Get-Content -Raw -Encoding UTF8 "$PSScriptRoot\style.css")+(Get-Content -Raw -Encoding UTF8 "$PSScriptRoot\frame.css"))).Replace('/*JS*/',$js)
[IO.File]::WriteAllText("$PSScriptRoot\page.html",$ui,[Text.Encoding]::UTF8)
$compressed=[IO.File]::Create("$PSScriptRoot\ui.gz")
try{
 $gzip=[IO.Compression.GZipStream]::new($compressed,[IO.Compression.CompressionMode]::Compress)
 try{$bytes=[Text.Encoding]::UTF8.GetBytes($ui);$gzip.Write($bytes,0,$bytes.Length)}finally{$gzip.Dispose()}
}finally{$compressed.Dispose()}
$cs=Get-ChildItem "$PSScriptRoot\*.cs","$PSScriptRoot\MonitorHL\*.cs","$PSScriptRoot\ScreenshotHL\*.cs" | Where-Object Name -notin 'Probe.cs','Test.cs','Regression.cs','ShapeCheck.cs' | Select-Object -ExpandProperty FullName
& $cc @opt @refs /target:winexe "/out:$dest\HL.exe" "/resource:$PSScriptRoot\ui.gz,page" "/win32icon:$PSScriptRoot\HL.ico" "/win32manifest:$PSScriptRoot\hl.manifest" @cs
if($LASTEXITCODE -ne 0){throw "Compile failed"}
if(!(Test-Path "$local\HL.exe")){Copy-Item "$pkg\Apache.txt","$pkg\MPL.txt","$PSScriptRoot\ThirdParty\COPYING.txt" "$dest\Licenses" -Force}

Copy-Item "$PSScriptRoot\ThirdParty\pdfium*" "$dest\Licenses" -Force

