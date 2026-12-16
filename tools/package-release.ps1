param(
    [string]$OutputDirectory = "artifacts"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    $output = if ([IO.Path]::IsPathRooted($OutputDirectory)) { $OutputDirectory } else { Join-Path $root $OutputDirectory }
    # ZIP хранит единый корень SharpGTA/, поэтому staging-родитель содержит ровно один каталог.
    $stagingParent = Join-Path $output "release"
    $staging = Join-Path $stagingParent "SharpGTA"
    $archive = Join-Path $output "SharpGTA-net40-Windows.zip"

    $sources = @(
        "src/SharpGTA.Headless/bin/Release/net40",
        "src/SharpGTA.D3D9/bin/Release/net40",
        "src/SharpGTA.Launcher/bin/Release/net40"
    )
    foreach ($source in $sources) {
        if (-not (Test-Path (Join-Path $source "SharpGTA.*.exe"))) {
            throw "Missing net40 build output: $source. Run dotnet build SharpGTA.sln -c Release."
        }
    }

    if (Test-Path $stagingParent) { Remove-Item $stagingParent -Recurse -Force }
    New-Item -ItemType Directory -Force (Join-Path $staging "docs") | Out-Null

    # Поставка: только то, что нужно для запуска на .NET Framework 4.0.
    # .pdb сюда не входят: релизный архив не публикует символы (см. docs/CI.md).
    $copied = @{}
    foreach ($source in $sources) {
        foreach ($file in Get-ChildItem $source -File) {
            if ($file.Name -match '\.pdb$') { continue }
            if ($file.Extension -in @(".exe", ".dll") -or $file.Name -match '\.exe\.config$') {
                Copy-Item $file.FullName (Join-Path $staging $file.Name) -Force
                $copied[$file.Name] = $true
                continue
            }
            throw "Unexpected file in net40 build output: $($file.FullName). Only exe/dll/exe.config are packaged."
        }
    }

    Copy-Item README.md, NOTICE.md $staging -Force
    foreach ($doc in Get-ChildItem docs -File -Filter *.md) {
        Copy-Item $doc.FullName (Join-Path $staging "docs") -Force
    }
    $ignoredDocs = @(Get-ChildItem docs -File | Where-Object { $_.Extension -ne ".md" })
    if ($ignoredDocs) {
        Write-Host "Docs without .md extension are not packaged: $($ignoredDocs.Name -join ', ')"
    }

    & (Join-Path $PSScriptRoot "package-artifact.ps1") -Directory $staging -ExecutableName "SharpGTA.Headless.exe"

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    Add-Type -AssemblyName System.IO.Compression
    if (Test-Path $archive) { Remove-Item $archive -Force }
    # Вручную, а не Compress-Archive/ZipFile.CreateFromDirectory: на .NET Framework они пишут
    # разделители "\" и ломают zip для сторонних распаковщиков. Имена всегда "SharpGTA/...".
    $archiveStream = [IO.File]::Open($archive, [IO.FileMode]::Create, [IO.FileAccess]::Write)
    try {
        $writer = New-Object IO.Compression.ZipArchive($archiveStream, [IO.Compression.ZipArchiveMode]::Create)
        try {
            foreach ($file in Get-ChildItem $staging -Recurse -File) {
                $entryName = "SharpGTA/" + $file.FullName.Substring($staging.Length + 1).Replace("\", "/")
                $entry = $writer.CreateEntry($entryName, [IO.Compression.CompressionLevel]::Optimal)
                $entryStream = $entry.Open()
                try {
                    $source = [IO.File]::OpenRead($file.FullName)
                    try { $source.CopyTo($entryStream) } finally { $source.Dispose() }
                }
                finally { $entryStream.Dispose() }
            }
        }
        finally { $writer.Dispose() }
    }
    finally { $archiveStream.Dispose() }

    $zip = [IO.Compression.ZipFile]::OpenRead($archive)
    try {
        $files = @($zip.Entries | Where-Object { $_.Name -ne "" })
        if ($files.Count -eq 0) { throw "Release archive is empty: $archive" }

        $forbiddenExtension = @(".pdb", ".zip", ".7z", ".rar", ".tar", ".gz", ".log", ".bmp", ".dmp", ".err", ".out")
        $forbiddenName = @("gta3.exe", "gta-vc.exe", "Mss32.dll",
            "Microsoft.NETFramework.ReferenceAssemblies.dll",
            "Microsoft.NETFramework.ReferenceAssemblies.net40.dll")
        $forbiddenSegment = @("refs", "obj", "bin", "artifacts", ".git", ".vs")

        $roots = @{}
        $seen = @{}
        $totalBytes = 0
        foreach ($entry in $files) {
            $name = $entry.FullName
            if ($name.Contains("\")) { throw "Archive entry uses a backslash separator: $name" }
            if ($name.Contains("..")) { throw "Archive entry escapes the archive root: $name" }
            if (-not $name.StartsWith("SharpGTA/")) { throw "Archive entry is outside the single SharpGTA/ root: $name" }
            $roots[$name.Split("/")[0]] = $true

            $key = $name.ToLowerInvariant()
            if ($seen.ContainsKey($key)) { throw "Duplicate archive entry: $name" }
            $seen[$key] = $true

            $leaf = $name.Substring($name.LastIndexOf("/") + 1)
            if ([IO.Path]::GetExtension($leaf) -in $forbiddenExtension) {
                throw "Forbidden file in release archive: $name"
            }
            if ($forbiddenName -contains $leaf) { throw "Forbidden file in release archive: $name" }
            foreach ($segment in $name.Split("/")) {
                if ($forbiddenSegment -contains $segment.ToLowerInvariant()) {
                    throw "Forbidden path segment in release archive: $name"
                }
            }
            $totalBytes += $entry.Length
        }
        if ($roots.Count -ne 1) { throw "Release archive must have exactly one root: $($roots.Keys -join ', ')" }

        $required = @("SharpGTA/SharpGTA.Headless.exe", "SharpGTA/SharpGTA.D3D9.exe", "SharpGTA/SharpGTA.Launcher.exe",
            "SharpGTA/SharpGTA.Core.dll", "SharpGTA/SharpGTA.Games.III.dll", "SharpGTA/SharpGTA.Games.VC.dll",
            "SharpGTA/SharpGTA.Presentation.dll", "SharpGTA/SharpGTA.Headless.exe.config",
            "SharpGTA/SharpGTA.D3D9.exe.config", "SharpGTA/SharpGTA.Launcher.exe.config",
            "SharpGTA/README.md", "SharpGTA/NOTICE.md", "SharpGTA/docs/CI.md")
        foreach ($name in $required) {
            if (-not $seen.ContainsKey($name.ToLowerInvariant())) { throw "Missing file in release archive: $name" }
        }

        Write-Host "Release archive tree:"
        foreach ($name in ($files | ForEach-Object { $_.FullName } | Sort-Object)) { Write-Host "  $name" }
        $archiveSize = (Get-Item $archive).Length
        Write-Host ("Release archive: {0} files, {1} bytes unpacked, {2} bytes zipped" -f $files.Count, $totalBytes, $archiveSize)
    }
    finally {
        $zip.Dispose()
    }

    Write-Host "Package ready: $archive (staging: $staging)"
}
finally {
    Pop-Location
}