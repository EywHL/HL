$ErrorActionPreference='Stop'
$root=Join-Path $PSScriptRoot '..\pkg'
New-Item -ItemType Directory -Force $root | Out-Null
$packages=@{
 'pdfium'='bblanchon.pdfium.win32/162.0.8230'
 'black'='blacksharp.core/1.0.7'
 'acl'='system.security.accesscontrol/6.0.0'
 'sec'='system.security.principal.windows/5.0.0'
 'web'='microsoft.web.webview2/1.0.3537.50'
 'lib'='librehardwaremonitorlib/0.9.6'
 'disk'='diskinfotoolkit/1.1.2'
 'hid'='hidsharp/2.6.4'
 'ram'='ramspdtoolkit-ndd/1.4.2'
 'mem'='system.memory/4.6.3'
 'thread'='system.threading.accesscontrol/10.0.3'
 'unsafe'='system.runtime.compilerservices.unsafe/6.1.2'
 'buffers'='system.buffers/4.6.1'
 'vec'='system.numerics.vectors/4.6.1'
 'mgmt'='system.management/10.0.2'
}
foreach ($key in $packages.Keys) {
 $id,$ver=$packages[$key].Split('/')
 $folder=Join-Path $root $key
 if(!(Test-Path $folder)){
   Invoke-WebRequest "https://api.nuget.org/v3-flatcontainer/$id/$ver/$id.$ver.nupkg" -OutFile "$folder.zip" -TimeoutSec 65
   if($key -eq "pdfium" -and (Get-FileHash "$folder.zip").Hash -ne "2830B386DA622DF8CBE96AF09AD9B9C30EDC6B4E4F58E1D6436FE8F4F8E97694"){throw "PDFium hash mismatch"}
   Expand-Archive -LiteralPath "$folder.zip" -DestinationPath $folder
 }
 Write-Output $id
 [xml]$manifest=Get-Content -Raw "$folder\*.nuspec"
 $manifest.package.metadata.dependencies.group | Where-Object targetFramework -like '.NETFramework*' | ForEach-Object {$_.targetFramework+' '+(($_.dependency|ForEach-Object {$_.id+' '+$_.version}) -join ',')}
}
