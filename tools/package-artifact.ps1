param(
    [Parameter(Mandatory = $true)]
    [string]$Directory,
    [string]$ExecutableName = "SharpGTA.Headless.exe"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
if (-not (Test-Path $Directory)) { throw "Package directory does not exist: $Directory" }
$target = (Resolve-Path $Directory).Path
$executable = Join-Path $target $ExecutableName
if (-not (Test-Path $executable)) { throw "Missing packaged executable: $executable" }
$files = @(Get-ChildItem $target -Recurse -File)

# Игровые ассеты, сторонние runtime DLL и build-time reference assemblies в поставку не входят.
$bad = $files | Where-Object {
    $_.Extension -in @(".img", ".dir", ".dff", ".txd", ".col", ".gxt", ".scm", ".sav", ".asi") -or
    $_.Name -in @("gta3.exe", "gta-vc.exe", "Mss32.dll") -or
    $_.Name -in @("Microsoft.NETFramework.ReferenceAssemblies.dll", "Microsoft.NETFramework.ReferenceAssemblies.net40.dll")
}
if ($bad) { throw "Game assets or unexpected libraries are present in package: $($bad.FullName -join ', ')" }

# Символы отладки, вложенные архивы, тестовый мусор и служебные каталоги не публикуются.
$junk = $files | Where-Object {
    $_.Extension -in @(".pdb", ".zip", ".7z", ".rar", ".tar", ".gz", ".log", ".bmp", ".dmp", ".err", ".out")
}
if ($junk) {
    throw "Release package must not contain symbols, nested archives, logs or screenshots: $($junk.FullName -join ', ')"
}
$serviceDirectories = @(Get-ChildItem $target -Recurse -Directory | Where-Object {
    $_.Name -in @("refs", "obj", "bin", "artifacts", ".git", ".vs", ".idea")
})
if ($serviceDirectories) {
    throw "Release package must not contain service directories: $($serviceDirectories.FullName -join ', ')"
}
if (-not (Test-Path (Join-Path $target "SharpGTA.Core.dll"))) { throw "Missing SharpGTA.Core.dll in package." }
if (-not (Test-Path (Join-Path $target "SharpGTA.Games.III.dll"))) { throw "Missing III profile in package." }
if (-not (Test-Path (Join-Path $target "SharpGTA.Games.VC.dll"))) { throw "Missing VC profile in package." }
if (-not (Test-Path (Join-Path $target "SharpGTA.Presentation.dll"))) { throw "Missing Presentation assembly in package." }
$d3d9Executable = Join-Path $target "SharpGTA.D3D9.exe"
if (-not (Test-Path $d3d9Executable)) { throw "Missing D3D9 executable in package." }
if (-not (Test-Path (Join-Path $target "SharpGTA.D3D9.exe.config"))) { throw "Missing D3D9 executable config in package." }
$launcherExecutable = Join-Path $target "SharpGTA.Launcher.exe"
if (-not (Test-Path $launcherExecutable)) { throw "Missing Launcher executable in package." }
if (-not (Test-Path (Join-Path $target "SharpGTA.Launcher.exe.config"))) { throw "Missing Launcher executable config in package." }

# Явный allowlist состава: exe/dll/config в корне, README/NOTICE в корне, docs/*.md.
foreach ($file in $files) {
    $relative = $file.FullName.Substring($target.Length + 1)
    $segments = $relative.Split([IO.Path]::DirectorySeparatorChar)
    $isRootBinary = ($segments.Count -eq 1 -and
        ($file.Extension -in @(".exe", ".dll") -or $file.Name -match '\.exe\.config$'))
    $isRootDocument = ($segments.Count -eq 1 -and $file.Name -in @("README.md", "NOTICE.md"))
    $isPackagedDoc = ($segments.Count -eq 2 -and $segments[0] -eq "docs" -and $file.Extension -eq ".md")
    if (-not ($isRootBinary -or $isRootDocument -or $isPackagedDoc)) {
        throw "Unexpected file in release package: $relative. Only executables, assemblies, configs, README.md, NOTICE.md and docs/*.md are allowed."
    }
}

$version = & $executable --version
if ($LASTEXITCODE -ne 0) { throw "Packaged executable failed to start: $LASTEXITCODE" }
Write-Host $version
$d3d9Version = & $d3d9Executable --version
if ($LASTEXITCODE -ne 0) { throw "Packaged D3D9 executable failed to start: $LASTEXITCODE" }
Write-Host $d3d9Version
$launcherVersion = & $launcherExecutable --check
if ($LASTEXITCODE -ne 0) { throw "Packaged Launcher executable failed to start: $LASTEXITCODE" }
Write-Host $launcherVersion
Write-Host "Package check passed: $target"
