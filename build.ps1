param(
    [ValidatePattern('^[A-Za-z0-9_-]+\.exe$')]
    [string]$OutputName = 'ChristmasTree.exe'
)

$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
if (-not (Test-Path -LiteralPath $compiler)) {
    throw 'Compilador do .NET Framework 4.x indisponivel neste Windows.'
}

Push-Location -LiteralPath $PSScriptRoot
try {
    New-Item -ItemType Directory -Path dist -Force | Out-Null
    $resources = Get-ChildItem -LiteralPath assets -File |
        Where-Object Name -ne 'recurso-png.png' |
        ForEach-Object { "/resource:assets\$($_.Name),$($_.Name)" }
    $output = Join-Path dist $OutputName
    $options = '/nologo', '/target:winexe', '/optimize+', '/codepage:65001', '/win32icon:assets\app.ico', '/win32manifest:app.manifest', "/out:$output"
    & $compiler @options @resources Program.cs TreeArtwork.cs LayeredWindow.cs GrinchScene.cs GrinchSprites.cs TreePresents.cs SceneFrameClock.cs ChristmasLights.cs LightsScene.cs DesktopOverlay.cs DesktopSettingsForm.cs DesktopSnow.cs SnowmanScene.cs DisplayTools.cs CursorChase.cs FestiveCursor.cs
    if ($LASTEXITCODE -ne 0) {
        throw "A compilacao falhou com o codigo $LASTEXITCODE."
    }
    Get-Item -LiteralPath $output | Select-Object -ExpandProperty FullName
}
finally {
    Pop-Location
}
