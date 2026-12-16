param(
    [switch]$Full,
    [switch]$Format
)

# What the build job on GitHub does, here, before a push: a push to main is a release, and a red
# build after one is a release nobody checked. The steps are .github/workflows/build.yml's, in its
# order, and the first that fails stops the rest - a build that does not compile has no tests worth
# running.
#
#   pwsh tools/ci.ps1           # restore, build -warnaserror, the format check, every suite
#   pwsh tools/ci.ps1 -Format   # format first, so the check after it is a check of nothing
#   pwsh tools/ci.ps1 -Full     # and the template, the wire, the records, the package, a browser
#
# Run it before every push to main. The format check is the one that has gone red after the rest
# passed: a test file written by hand and never put through fantomas.

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root

$steps = [System.Collections.Generic.List[object]]::new()
$steps.Add(@("Restore tools", { dotnet tool restore }))
$steps.Add(@("Restore", { dotnet restore PrototypingGameEngine.slnx }))
$steps.Add(@("Build", { dotnet build PrototypingGameEngine.slnx --no-restore -warnaserror }))

if ($Format) {
    $steps.Add(@("Format", { dotnet fantomas src tests tools templates }))
}

$steps.Add(@("Check formatting", { dotnet fantomas --check src tests tools templates }))
$steps.Add(@("Checks", { pwsh (Join-Path $root "tools/tests.ps1") }))

if ($Full) {
    $steps.Add(@("A game out of the template", { pwsh (Join-Path $root "tools/template.ps1") }))

    # As the workflow has it: the default game, then three by name.
    $steps.Add(@("A table over the wire", { pwsh (Join-Path $root "tools/wire.ps1") }))

    foreach ($game in "tictactoe", "compile", "warband") {
        $steps.Add(@("A table over the wire: $game", [scriptblock]::Create("pwsh '$(Join-Path $root 'tools/wire.ps1')' -Game $game")))
    }

    $steps.Add(@("Replay every committed record", { pwsh (Join-Path $root "tools/records.ps1") }))
    $steps.Add(@("The engine as a package", { pwsh (Join-Path $root "tools/package.ps1") }))
    $steps.Add(@("A game played in a browser", { pwsh (Join-Path $root "tools/smoke.ps1") }))
}

try {
    foreach ($step in $steps) {
        $name, $run = $step
        Write-Host "--- $name"
        & $run

        if ($LASTEXITCODE -ne 0) {
            Write-Host "FAILED: $name (exit $LASTEXITCODE). Do not push."
            exit 1
        }
    }

    Write-Host "--- CI's steps all pass. Safe to push."
}
finally {
    Pop-Location
}
