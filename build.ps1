param([ValidateSet('x64','x86')][string]$Platform = 'x64')
$ErrorActionPreference = 'Stop'
$taskRoot = $PSScriptRoot
& python -X utf8 (Join-Path $taskRoot 'tools/byte_profile.py')
if ($LASTEXITCODE -ne 0) { throw 'Byte profile validation/generation failed.' }
$outDir = Join-Path $taskRoot "dist-$Platform"
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
$refs = Join-Path $taskRoot 'tools/net40'
if (!(Test-Path -LiteralPath (Join-Path $refs 'mscorlib.dll'))) { throw 'Microsoft.NETFramework.ReferenceAssemblies.net40 1.0.3 is required in tools/net40.' }
$common = @('/nologo', '/noconfig', "/platform:$Platform", '/optimize+', '/checked+', '/nostdlib+', "/r:$refs/mscorlib.dll", "/r:$refs/System.dll", "/r:$refs/System.Core.dll")
if ($Platform -eq 'x64') { $common += '/define:FENIX_X64' }
$common += "/resource:$taskRoot/profiles/B5252S-92.json,Fenix52.ByteProfile"
$extraSources = @((Join-Path $taskRoot 'src/Dtm4Check.cs'),(Join-Path $taskRoot 'src/Dtm4Test.cs'),(Join-Path $taskRoot 'src/LiveByteProfile.Generated.cs'),(Join-Path $taskRoot 'src/BackgroundLog.cs'),(Join-Path $taskRoot 'src/LiveConnection.cs'),(Join-Path $taskRoot 'src/DeviceReport.cs'),(Join-Path $taskRoot 'src/FaultCatalog.cs'),(Join-Path $taskRoot 'src/D3Offline.cs'),(Join-Path $taskRoot 'src/WorkflowReport.cs'),(Join-Path $taskRoot 'src/LiveStream.cs'),(Join-Path $taskRoot 'src/LiveProfile407.cs'),(Join-Path $taskRoot 'src/FtdiUart.cs'),(Join-Path $taskRoot 'src/LiveReplay.cs'),(Join-Path $taskRoot 'src/EvidenceSession.cs'),(Join-Path $taskRoot 'src/D3Session.cs'))
& $compiler @common '/target:winexe' "/resource:$taskRoot/resources/FTDI-notice.txt,Fenix52.FtdiNotice" "/win32manifest:$taskRoot/Fenix52.manifest" "/r:$refs/System.Drawing.dll" "/r:$refs/System.Windows.Forms.dll" "/out:$outDir/Fenix52.exe" (Join-Path $taskRoot 'src/Protocol.cs') (Join-Path $taskRoot 'src/Ftdi.cs') (Join-Path $taskRoot 'src/Session.cs') (Join-Path $taskRoot 'src/App.cs') (Join-Path $taskRoot 'src/Theme.cs') (Join-Path $taskRoot 'src/SlimScroll.cs') (Join-Path $taskRoot 'src/SafeClose.cs') (Join-Path $taskRoot 'src/LiveWindow.cs') (Join-Path $taskRoot 'src/EngineDashboard.cs') (Join-Path $taskRoot 'src/EvidenceUi.cs') (Join-Path $taskRoot 'src/D3Window.cs') (Join-Path $taskRoot 'src/ChecksWindow.cs') (Join-Path $taskRoot 'src/FaultCatalogWindow.cs') @extraSources
if ($LASTEXITCODE -ne 0) { throw 'Application build failed.' }
& $compiler @common '/target:exe' "/out:$outDir/Fenix52.Tests.exe" (Join-Path $taskRoot 'src/Protocol.cs') (Join-Path $taskRoot 'src/Ftdi.cs') (Join-Path $taskRoot 'src/Session.cs') (Join-Path $taskRoot 'tests/Tests.cs') (Join-Path $taskRoot 'tests/Dtm4Tests.cs') (Join-Path $taskRoot 'tests/LiveTests.cs') (Join-Path $taskRoot 'tests/LiveProfileTests.cs') (Join-Path $taskRoot 'tests/EvidenceTests.cs') (Join-Path $taskRoot 'tests/BackgroundLogTests.cs') (Join-Path $taskRoot 'tests/D3Tests.cs') (Join-Path $taskRoot 'tests/LiveConnectionTests.cs') @extraSources
if ($LASTEXITCODE -ne 0) { throw 'Test build failed.' }
Copy-Item -LiteralPath (Join-Path $taskRoot 'Fenix52.config') -Destination $outDir
$legacyConfig = Join-Path $outDir 'Fenix52.exe.config'
if (Test-Path -LiteralPath $legacyConfig) { Remove-Item -LiteralPath $legacyConfig }
Copy-Item -LiteralPath (Join-Path $taskRoot 'README.txt') -Destination $outDir
$driverRoot = Join-Path $taskRoot 'tools/ftdi/CDM-v2.12.36.20-WHQL-Certified'
if (!(Test-Path -LiteralPath $driverRoot)) {
    $bundledDriver = Join-Path $taskRoot 'drivers/CDM-v2.12.36.20-WHQL-Certified.zip'
    if (Test-Path -LiteralPath $bundledDriver) {
        if ((Get-FileHash -LiteralPath $bundledDriver -Algorithm SHA256).Hash -ne 'E8EBF401D06994183694D78E5855ED5AB026BDFA8C3D4E4CCDE09EC238A0EAF1') { throw 'Driver archive checksum mismatch.' }
        Expand-Archive -LiteralPath $bundledDriver -DestinationPath $driverRoot
    }
}
if ($Platform -eq 'x64') { $driverDll = Join-Path $driverRoot 'amd64/FTD2XX64.dll' }
else { $driverDll = Join-Path $driverRoot 'i386/ftd2xx.dll' }
if (!(Test-Path -LiteralPath $driverDll)) { throw 'Verified FTDI CDM 2.12.36.20 package is required in tools/ftdi.' }
if ((Get-AuthenticodeSignature -LiteralPath $driverDll).Status -ne 'Valid') { throw 'FTDI DLL signature verification failed.' }
Copy-Item -LiteralPath $driverDll -Destination (Join-Path $outDir 'ftd2xx.dll')
& (Join-Path $outDir 'Fenix52.Tests.exe')
if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
