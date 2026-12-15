param(
    # Pass this flag in a post-install CI job. Splat_TEMP.prefab is a generated
    # Unity asset, so a clean source checkout can be healthy before the scene
    # installer has been run.
    [switch]$RequireGeneratedSceneArtifacts
)

$required = @(
    'ProjectSettings/ProjectVersion.txt',
    'Packages/manifest.json',
    'Assets/SpaceAndCrafts/Scripts/Player/SplatMotor.cs',
    'Assets/SpaceAndCrafts/Input/SplatInputActions.inputactions',
    'Assets/Settings/RainbowURP.asset',
    'Assets/SpaceAndCrafts/Scenes/Development/PlayerPlayground.unity'
)

$missing = @()
foreach ($path in $required) {
    if (-not (Test-Path $path)) {
        $missing += $path
    }
}

if ($missing.Count -gt 0) {
    Write-Error ("Missing Unity project paths:`n - " + ($missing -join "`n - "))
    exit 1
}

$manifest = Get-Content -Raw 'Packages/manifest.json'
if ($manifest -notmatch 'com\.unity\.render-pipelines\.universal') {
    Write-Error 'URP package missing from Packages/manifest.json'
    exit 1
}

if ($manifest -notmatch 'com\.unity\.inputsystem') {
    Write-Error 'Input System package missing from Packages/manifest.json'
    exit 1
}

$generatedSplatPrefab = 'Assets/SpaceAndCrafts/Prefabs/Characters/Splat_TEMP.prefab'
if (-not (Test-Path $generatedSplatPrefab)) {
    if ($RequireGeneratedSceneArtifacts) {
        Write-Error "Generated scene artifact missing: $generatedSplatPrefab. Run InstallSplatHeroOdyssey in Unity first."
        exit 1
    }

    $installer = 'Assets/SpaceAndCrafts/Scripts/Editor/InstallSplatHeroOdyssey.cs'
    $heroModel = 'Assets/SpaceAndCrafts/Art/Commissioned/Hero/Splat_Hero.fbx'
    if (-not (Test-Path $installer) -or -not (Test-Path $heroModel)) {
        Write-Error 'Splat installer source or its commissioned hero model is missing.'
        exit 1
    }

    Write-Warning "Splat prefab has not been generated yet; installer source and hero model exist. Runtime scene validation is still required."
}

Write-Host 'Unity project verification passed.'
exit 0
