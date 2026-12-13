# Pack the CLI as a dotnet tool and (re)install it globally as `commitai`.
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    dotnet pack src/CommitAi.Cli -c Release
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }

    if (dotnet tool list --global | Select-String 'commitai.tool') { dotnet tool uninstall --global CommitAi.Tool }
    dotnet tool install --global CommitAi.Tool --add-source ./nupkg --no-cache
    if ($LASTEXITCODE -ne 0) { throw 'Installation failed.' }

    Write-Host "`nInstalled. Run: commitai --help"
    Write-Host "If 'commitai' is not found, add %USERPROFILE%\.dotnet\tools to your PATH."
}
finally { Pop-Location }
