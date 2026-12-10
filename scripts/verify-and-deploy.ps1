param(
    [string]$GameRoot = "D:\SteamLibrary\steamapps\common\worldbox",
    [switch]$VerifyOnly
)

$ErrorActionPreference = "Stop"
$RepoRoot = Split-Path -Parent $PSScriptRoot
$ModSourceDir = Join-Path $RepoRoot "Mod"
$TargetModDir = Join-Path $GameRoot "Mods\CommunityBugfixPatch"

$ManagedDir = Join-Path $GameRoot "worldbox_Data\Managed"
$NmlRoot = Join-Path $GameRoot "worldbox_Data\StreamingAssets\mods"
$NmlAssemblies = Join-Path $NmlRoot "NML\Assemblies"
$PublicizedDll = Join-Path $NmlRoot "NML\Assembly-CSharp-Publicized.dll"

Write-Host "=== [1/2] Offline Roslyn Compile Verification (matching NeoModLoader runtime) ===" -ForegroundColor Cyan

foreach ($req in @(
    "$NmlAssemblies\System.Collections.Immutable.dll",
    "$NmlAssemblies\System.Reflection.Metadata.dll",
    "$NmlAssemblies\Microsoft.CodeAnalysis.dll",
    "$NmlAssemblies\Microsoft.CodeAnalysis.CSharp.dll"
)) {
    [System.Reflection.Assembly]::LoadFrom($req) | Out-Null
}

$parseOpts = [Microsoft.CodeAnalysis.CSharp.CSharpParseOptions]::new(
    [Microsoft.CodeAnalysis.CSharp.LanguageVersion]::Latest,
    [Microsoft.CodeAnalysis.DocumentationMode]::Parse,
    [Microsoft.CodeAnalysis.SourceCodeKind]::Regular,
    [string[]]@("NML_WINDOWS", "NML_GAME_VERSION_0_51_2", "NML_GAME_VERSION_0_51")
)

$csFiles = Get-ChildItem -Path $ModSourceDir -Filter "*.cs" -Recurse
$trees = New-Object System.Collections.Generic.List[Microsoft.CodeAnalysis.SyntaxTree]
foreach ($file in $csFiles) {
    $src = [System.IO.File]::ReadAllText($file.FullName)
    $tree = [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($src, $parseOpts, $file.FullName)
    $trees.Add($tree)
}

$refs = New-Object System.Collections.Generic.List[Microsoft.CodeAnalysis.MetadataReference]
foreach ($dll in (Get-ChildItem -Path $ManagedDir -Filter "*.dll")) {
    if ($dll.Name -eq "Assembly-CSharp.dll") { continue }
    $refs.Add([Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($dll.FullName))
}
$refs.Add([Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($PublicizedDll))
$refs.Add([Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile((Join-Path $NmlRoot "NeoModLoader.dll")))
$refs.Add([Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile((Join-Path $NmlAssemblies "0Harmony.dll")))

$compOpts = [Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new(
    [Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary
)

$compilation = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create(
    "SEAKABYT_COMMUNITY_BUGFIX_PATCH",
    $trees,
    $refs,
    $compOpts
)

$ms = New-Object System.IO.MemoryStream
$emitResult = $compilation.Emit($ms)
$ms.Dispose()

$errors = @($emitResult.Diagnostics | Where-Object { $_.Severity -eq [Microsoft.CodeAnalysis.DiagnosticSeverity]::Error })
$warnings = @($emitResult.Diagnostics | Where-Object { $_.Severity -eq [Microsoft.CodeAnalysis.DiagnosticSeverity]::Warning })

if (-not $emitResult.Success -or $errors.Count -gt 0) {
    Write-Host "Compile FAILED with $($errors.Count) error(s):" -ForegroundColor Red
    foreach ($diag in $errors) {
        Write-Host "  $($diag.ToString())" -ForegroundColor Red
    }
    exit 1
}

Write-Host "Roslyn compile check PASSED! ($($csFiles.Count) C# files, 0 errors, $($warnings.Count) warnings)" -ForegroundColor Green
foreach ($w in $warnings) {
    Write-Host "  WARN: $($w.ToString())" -ForegroundColor Yellow
}

if ($VerifyOnly) {
    exit 0
}

Write-Host "=== [2/2] Deploying Clean NML Mod Folder to WorldBox ===" -ForegroundColor Cyan
if (Test-Path $TargetModDir) {
    Remove-Item -Path $TargetModDir -Recurse -Force
}
New-Item -ItemType Directory -Path $TargetModDir -Force | Out-Null
Copy-Item -Path (Join-Path $ModSourceDir "*") -Destination $TargetModDir -Recurse -Force

Write-Host "Deployed cleanly to: $TargetModDir" -ForegroundColor Green
