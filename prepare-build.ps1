$ErrorActionPreference = 'Stop'
$taskTools = Join-Path $PSScriptRoot 'tools'
$taskRefs = Join-Path $taskTools 'net40'
New-Item -ItemType Directory -Path $taskRefs -Force | Out-Null
$package = Join-Path $taskTools 'Microsoft.NETFramework.ReferenceAssemblies.net40.1.0.3.nupkg'
$source = 'https://api.nuget.org/v3-flatcontainer/microsoft.netframework.referenceassemblies.net40/1.0.3/microsoft.netframework.referenceassemblies.net40.1.0.3.nupkg'
Invoke-WebRequest -UseBasicParsing -Uri $source -OutFile $package
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [System.IO.Compression.ZipFile]::OpenRead($package)
try {
    foreach ($name in @('mscorlib.dll','System.dll','System.Core.dll','System.Drawing.dll','System.Windows.Forms.dll')) {
        $entry = $archive.GetEntry("build/.NETFramework/v4.0/$name")
        if ($null -eq $entry) { throw "Reference assembly missing: $name" }
        [System.IO.Compression.ZipFileExtensions]::ExtractToFile($entry, (Join-Path $taskRefs $name), $true)
    }
} finally { $archive.Dispose() }
