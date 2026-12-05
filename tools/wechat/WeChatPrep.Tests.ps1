$measurePath = Join-Path $PSScriptRoot 'Measure-WebGLPackage.ps1'
$riskPath = Join-Path $PSScriptRoot 'Find-WebGLPlatformRisks.ps1'
. $measurePath
. $riskPath

function New-TestPng {
    param([string]$Path)
    $bytes = [byte[]]@(
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
        0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
        0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01,
        0x08, 0x02, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00
    )
    [System.IO.File]::WriteAllBytes($Path, $bytes)
}

function New-TestWav {
    param([string]$Path, [int]$SampleCount)
    $stream = [System.IO.File]::Open($Path, [System.IO.FileMode]::Create)
    $writer = New-Object System.IO.BinaryWriter($stream)
    try {
        $dataBytes = $SampleCount
        $riffSize = 36 + $dataBytes
        $writer.Write([System.Text.Encoding]::ASCII.GetBytes('RIFF'))
        $writer.Write([int]$riffSize)
        $writer.Write([System.Text.Encoding]::ASCII.GetBytes('WAVE'))
        $writer.Write([System.Text.Encoding]::ASCII.GetBytes('fmt '))
        $writer.Write([int]16)
        $writer.Write([int16]1)
        $writer.Write([int16]1)
        $writer.Write([int]8000)
        $writer.Write([int]8000)
        $writer.Write([int16]1)
        $writer.Write([int16]8)
        $writer.Write([System.Text.Encoding]::ASCII.GetBytes('data'))
        $writer.Write([int]$dataBytes)
        $writer.Write((New-Object byte[] $dataBytes))
    }
    finally {
        $writer.Dispose()
        $stream.Dispose()
    }
}

Describe 'WebGL package estimate' {
    It 'counts Resources and referenced scene assets but ignores unreferenced source art' {
        $projectRoot = Join-Path $TestDrive 'Project'
        New-Item -ItemType Directory -Force -Path `
            (Join-Path $projectRoot 'Assets/Resources/Sprites'), `
            (Join-Path $projectRoot 'Assets/Resources/Sounds'), `
            (Join-Path $projectRoot 'Assets/Resources/Fonts'), `
            (Join-Path $projectRoot 'Assets/Art'), `
            (Join-Path $projectRoot 'Assets/SourceArt'), `
            (Join-Path $projectRoot 'Assets/Scenes'), `
            (Join-Path $projectRoot 'ProjectSettings') | Out-Null

        New-TestPng -Path (Join-Path $projectRoot 'Assets/Resources/Sprites/dot.png')
        Set-Content -Encoding ASCII -Path (Join-Path $projectRoot 'Assets/Resources/Sprites/dot.png.meta') -Value "guid: 11111111111111111111111111111111`nenableMipMap: 0"
        New-TestWav -Path (Join-Path $projectRoot 'Assets/Resources/Sounds/hit.wav') -SampleCount 8000
        Set-Content -Encoding ASCII -Path (Join-Path $projectRoot 'Assets/Resources/Fonts/subset.otf') -Value 'font-bytes'
        New-TestPng -Path (Join-Path $projectRoot 'Assets/Art/menu.png')
        Set-Content -Encoding ASCII -Path (Join-Path $projectRoot 'Assets/Art/menu.png.meta') -Value "guid: 22222222222222222222222222222222`nenableMipMap: 1"
        New-TestPng -Path (Join-Path $projectRoot 'Assets/SourceArt/unused.png')
        Set-Content -Encoding ASCII -Path (Join-Path $projectRoot 'Assets/SourceArt/unused.png.meta') -Value 'guid: 33333333333333333333333333333333'
        Set-Content -Encoding ASCII -Path (Join-Path $projectRoot 'Assets/Scenes/MenuScene.unity') -Value 'guid: 22222222222222222222222222222222'
        Set-Content -Encoding ASCII -Path (Join-Path $projectRoot 'Assets/Scenes/MenuScene.unity.meta') -Value 'guid: 44444444444444444444444444444444'
        Set-Content -Encoding ASCII -Path (Join-Path $projectRoot 'ProjectSettings/EditorBuildSettings.asset') -Value @"
  - enabled: 1
    path: Assets/Scenes/MenuScene.unity
  - enabled: 0
    path: Assets/Scenes/Disabled.unity
"@

        $estimate = Get-WebGLPackageEstimate -ProjectRoot $projectRoot
        $names = @($estimate.Files | ForEach-Object { [System.IO.Path]::GetFileName($_.Path) } | Sort-Object)

        $names | Should Be @('dot.png', 'hit.wav', 'menu.png', 'MenuScene.unity', 'subset.otf')
        @($estimate.Categories | Where-Object Category -eq 'Texture').Count | Should Be 1
        $texture = @($estimate.Categories | Where-Object Category -eq 'Texture')[0]
        $texture.EstimatedBytes | Should Be 38
        $audio = @($estimate.Files | Where-Object { $_.Path -like '*hit.wav' })[0]
        $audio.EstimatedBytes | Should Be 8000
    }
}

Describe 'WebGL platform risk scan' {
    It 'reports runtime risks and skips Editor and Tests' {
        $projectRoot = Join-Path $TestDrive 'RiskProject'
        New-Item -ItemType Directory -Force -Path `
            (Join-Path $projectRoot 'Assets/Scripts/Gameplay'), `
            (Join-Path $projectRoot 'Assets/Scripts/Editor'), `
            (Join-Path $projectRoot 'Assets/Tests/EditMode'), `
            (Join-Path $projectRoot 'Assets/Plugins') | Out-Null
        Set-Content -Encoding ASCII -Path (Join-Path $projectRoot 'Assets/Scripts/Gameplay/Danger.cs') -Value @"
public class Danger {
    public void Run() {
        System.Threading.Thread.Sleep(1);
        PlayerPrefs.SetString("ach_data", "{}");
        // Thread.Sleep(5);
    }
}
"@
        Set-Content -Encoding ASCII -Path (Join-Path $projectRoot 'Assets/Scripts/Editor/Tool.cs') -Value 'class Tool { void Run() { System.Threading.Thread.Sleep(2); } }'
        Set-Content -Encoding ASCII -Path (Join-Path $projectRoot 'Assets/Tests/EditMode/Hidden.cs') -Value 'class Hidden { void Run() { PlayerPrefs.GetInt("x"); } }'
        Set-Content -Encoding ASCII -Path (Join-Path $projectRoot 'Assets/Plugins/websocket-sharp.dll.meta') -Value @"
  - first:
      WebGL: WebGL
    second:
      enabled: 0
"@

        $findings = @(Find-WebGLPlatformRisks -ProjectRoot $projectRoot)
        $kinds = @($findings | ForEach-Object { $_.Kind } | Sort-Object)

        @($findings).Count | Should Be 2
        $kinds | Should Be @('PlayerPrefs', 'Thread.Sleep')
        @($findings | Where-Object { $_.Path -match 'Editor|Tests' }).Count | Should Be 0
    }
}
