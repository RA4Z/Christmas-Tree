param(
    [ValidateSet('1080p', '4K')][string]$Resolution = '1080p',
    [switch]$Economy,
    [ValidateRange(2, 60)][int]$Seconds = 8,
    [string]$Executable = (Join-Path $PSScriptRoot 'dist\ChristmasTree.exe')
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
$app = [Reflection.Assembly]::LoadFile((Resolve-Path -LiteralPath $Executable).Path)
$flags = [Reflection.BindingFlags]'Instance, Public, NonPublic'
$monitor = if ($Resolution -eq '4K') { [Drawing.Rectangle]::new(0, 0, 3840, 2160) } else { [Drawing.Rectangle]::new(0, 0, 1920, 1080) }
$settings = [Activator]::CreateInstance($app.GetType('TreeSettings'))
$settings.SnowEconomy = $Economy.IsPresent
$settings.SnowBank = $true
$cadence = if ($Economy) { 66 } else { 33 }
$snowType = $app.GetType('DesktopSnow+SnowField')
$overlayType = $app.GetType('DesktopOverlay')
$sceneType = $app.GetType('GrinchScene')
$proc = [Diagnostics.Process]::GetCurrentProcess()
$proc.Refresh()
$privateBefore = $proc.PrivateMemorySize64
$workingBefore = $proc.WorkingSet64

$snow = [Activator]::CreateInstance($snowType, [object[]]@($monitor, [Random]::new(0)))
$art = [Activator]::CreateInstance($app.GetType('TreeArtwork'))
$scene = [Activator]::CreateInstance($sceneType)
$actor = [Activator]::CreateInstance($overlayType, [object[]]@(,$scene.Size))
try {
    $drawSnow = $snowType.GetMethod('Draw', $flags)
    $drawScene = $sceneType.GetMethod('DrawAt', $flags)
    $tree = $art.Surface.Bitmap
    $art.Draw($settings)
    $position = [Drawing.Point]::new(40, 60)
    $scene.Start([Drawing.Rectangle]::new($position, $tree.Size), $monitor, 100)
    $drawSnow.Invoke($snow, [object[]]@($settings, [float]0))
    $null = $drawScene.Invoke($scene, [object[]]@($tree, 7000))
    $scene.Surface.Present($actor.Handle, $position, 255)
    $actor.Show()

    $proc.Refresh()
    $cpuBefore = $proc.TotalProcessorTime
    $clock = [Diagnostics.Stopwatch]::StartNew()
    $nextSnow = 0
    $nextScene = 0
    $snowFrames = 0
    $sceneFrames = 0
    $previousSnowTime = 0
    $snowDrawMilliseconds = 0.0
    while ($clock.Elapsed.TotalSeconds -lt $Seconds) {
        [Windows.Forms.Application]::DoEvents()
        $now = $clock.ElapsedMilliseconds
        if ($now -ge $nextSnow) {
            $drawStart = $clock.Elapsed.TotalMilliseconds
            $drawSnow.Invoke($snow, [object[]]@($settings, [float]([Math]::Min(0.1, ($now - $previousSnowTime) / 1000.0))))
            $snowDrawMilliseconds += $clock.Elapsed.TotalMilliseconds - $drawStart
            $previousSnowTime = $now
            $nextSnow = ([Math]::Floor($now / $cadence) + 1) * $cadence
            $snowFrames++
        }
        if ($now -ge $nextScene) {
            $null = $drawScene.Invoke($scene, [object[]]@($tree, [int](6500 + ($now % 2200))))
            $scene.Surface.Present($actor.Handle, $position, 255)
            $nextScene = ([Math]::Floor($now / 16) + 1) * 16
            $sceneFrames++
        }
        Start-Sleep -Milliseconds 2
    }
    $clock.Stop()
    $proc.Refresh()
    [pscustomobject]@{
        Resolution = $Resolution
        Economy = $Economy.IsPresent
        CpuPercentOfOneCore = [Math]::Round(100 * ($proc.TotalProcessorTime - $cpuBefore).TotalSeconds / $clock.Elapsed.TotalSeconds, 1)
        PrivateMemoryDeltaMiB = [Math]::Round(($proc.PrivateMemorySize64 - $privateBefore) / 1MB, 1)
        WorkingSetDeltaMiB = [Math]::Round(($proc.WorkingSet64 - $workingBefore) / 1MB, 1)
        SnowFramesPerSecond = [Math]::Round($snowFrames / $clock.Elapsed.TotalSeconds, 1)
        SnowRenderTimePerSecondMs = [Math]::Round($snowDrawMilliseconds / $clock.Elapsed.TotalSeconds, 1)
        SceneFramesPerSecond = [Math]::Round($sceneFrames / $clock.Elapsed.TotalSeconds, 1)
    }
} finally {
    $actor.Dispose()
    $scene.Dispose()
    $art.Dispose()
    $snow.Dispose()
    $proc.Dispose()
}
