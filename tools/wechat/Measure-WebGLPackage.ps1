$script:TextureExtensions = @('.png', '.jpg', '.jpeg', '.tga', '.psd', '.tif', '.tiff', '.exr', '.bmp', '.gif', '.webp')
$script:AudioExtensions = @('.wav', '.mp3', '.ogg', '.aiff', '.aif', '.aac')
$script:FontExtensions = @('.ttf', '.otf', '.ttc', '.fon', '.fnt')
$script:TextExtensions = @(
    '.unity', '.prefab', '.mat', '.asset', '.controller', '.overrideController', '.anim', '.mask',
    '.playable', '.spriteatlas', '.mixer', '.signal', '.fontsettings', '.guiskin', '.preset',
    '.shader', '.cginc', '.hlsl', '.compute', '.json', '.xml', '.txt', '.uss', '.uxml'
)

function Get-WebGLAssetCategory {
    param([string]$Extension)
    $normalized = $Extension.ToLowerInvariant()
    if ($script:TextureExtensions -contains $normalized) { return 'Texture' }
    if ($script:AudioExtensions -contains $normalized) { return 'Audio' }
    if ($script:FontExtensions -contains $normalized) { return 'Font' }
    return 'Other'
}

function Read-UInt32BigEndian {
    param([byte[]]$Bytes, [int]$Offset)
    return ([uint32]$Bytes[$Offset] -shl 24) -bor
        ([uint32]$Bytes[$Offset + 1] -shl 16) -bor
        ([uint32]$Bytes[$Offset + 2] -shl 8) -bor
        [uint32]$Bytes[$Offset + 3]
}

function Get-PngDimensions {
    param([string]$Path)
    $bytes = [System.IO.File]::ReadAllBytes($Path)
    if ($bytes.Length -lt 24 -or $bytes[0] -ne 0x89 -or $bytes[1] -ne 0x50 -or $bytes[2] -ne 0x4E -or $bytes[3] -ne 0x47) {
        return $null
    }

    $chunk = [System.Text.Encoding]::ASCII.GetString($bytes, 12, 4)
    if ($chunk -ne 'IHDR') {
        return $null
    }

    return [pscustomobject]@{
        Width = [int](Read-UInt32BigEndian -Bytes $bytes -Offset 16)
        Height = [int](Read-UInt32BigEndian -Bytes $bytes -Offset 20)
    }
}

function Test-TextureMipmapEnabled {
    param([string]$AssetPath)
    $metaPath = "$AssetPath.meta"
    if (-not (Test-Path -LiteralPath $metaPath)) {
        return $false
    }

    $match = Select-String -LiteralPath $metaPath -Pattern '^\s*enableMipMap:\s*([01])' | Select-Object -First 1
    return $null -ne $match -and $match.Matches[0].Groups[1].Value -eq '1'
}

function Get-Astc6x6Bytes {
    param([int]$Width, [int]$Height, [bool]$Mipmaps)
    $blocksWide = [Math]::Ceiling($Width / 6.0)
    $blocksHigh = [Math]::Ceiling($Height / 6.0)
    $base = [int64]$blocksWide * [int64]$blocksHigh * 16
    if ($Mipmaps) {
        return [int64][Math]::Ceiling($base * 4 / 3.0)
    }

    return $base
}

function Get-WavDurationSeconds {
    param([string]$Path)
    $bytes = [System.IO.File]::ReadAllBytes($Path)
    if ($bytes.Length -lt 12) {
        return $null
    }

    $ascii = [System.Text.Encoding]::ASCII
    if ($ascii.GetString($bytes, 0, 4) -ne 'RIFF' -or $ascii.GetString($bytes, 8, 4) -ne 'WAVE') {
        return $null
    }

    $offset = 12
    $channels = 0
    $sampleRate = 0
    $bits = 0
    $dataBytes = 0
    while ($offset + 8 -le $bytes.Length) {
        $chunkId = $ascii.GetString($bytes, $offset, 4)
        $chunkSize = [System.BitConverter]::ToInt32($bytes, $offset + 4)
        $offset += 8
        if ($chunkSize -lt 0 -or $offset + $chunkSize -gt $bytes.Length) {
            return $null
        }

        if ($chunkId -eq 'fmt ' -and $chunkSize -ge 16) {
            $channels = [System.BitConverter]::ToInt16($bytes, $offset + 2)
            $sampleRate = [System.BitConverter]::ToInt32($bytes, $offset + 4)
            $bits = [System.BitConverter]::ToInt16($bytes, $offset + 14)
        }
        elseif ($chunkId -eq 'data') {
            $dataBytes = $chunkSize
            break
        }

        $offset += $chunkSize
        if (($chunkSize % 2) -eq 1) {
            $offset += 1
        }
    }

    if ($channels -le 0 -or $sampleRate -le 0 -or $bits -le 0 -or $dataBytes -le 0) {
        return $null
    }

    return $dataBytes / ($sampleRate * $channels * ($bits / 8.0))
}

function Get-VorbisBitrate {
    param([string]$Name, [double]$DurationSeconds)
    if ($Name -match '(?i)bgm|ambient|music') {
        return 96000
    }

    if ($DurationSeconds -ge 5) {
        return 96000
    }

    return 64000
}

function Get-EnabledScenePaths {
    param([string]$ProjectRoot)
    $settingsPath = Join-Path $ProjectRoot 'ProjectSettings/EditorBuildSettings.asset'
    if (-not (Test-Path -LiteralPath $settingsPath)) {
        return @()
    }

    $scenes = New-Object System.Collections.Generic.List[string]
    $enabled = $false
    foreach ($line in [System.IO.File]::ReadLines($settingsPath)) {
        if ($line -match 'enabled:\s*([01])') {
            $enabled = $Matches[1] -eq '1'
            continue
        }

        if ($enabled -and $line -match 'path:\s*(.+)$') {
            $scenes.Add($Matches[1].Trim())
            $enabled = $false
        }
    }

    return @($scenes)
}

function Get-AssetGuidIndex {
    param([string]$AssetsRoot)
    $index = @{}
    Get-ChildItem -LiteralPath $AssetsRoot -Recurse -File -Filter '*.meta' | ForEach-Object {
        $guidLine = Select-String -LiteralPath $_.FullName -Pattern '^guid:\s*([0-9a-fA-F]{32})\s*$' | Select-Object -First 1
        if ($null -eq $guidLine) {
            return
        }

        $assetPath = $_.FullName.Substring(0, $_.FullName.Length - 5)
        $index[$guidLine.Matches[0].Groups[1].Value.ToLowerInvariant()] = $assetPath
    }

    return $index
}

function Get-ReferencedAssetPaths {
    param([string[]]$Roots, [hashtable]$GuidIndex)
    $included = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
    $pending = New-Object System.Collections.Generic.Queue[string]
    foreach ($root in $Roots) {
        if ([string]::IsNullOrWhiteSpace($root) -or -not (Test-Path -LiteralPath $root -PathType Leaf)) {
            continue
        }

        if ($included.Add($root)) {
            $pending.Enqueue($root)
        }
    }

    while ($pending.Count -gt 0) {
        $current = $pending.Dequeue()
        $extension = [System.IO.Path]::GetExtension($current).ToLowerInvariant()
        if ($script:TextExtensions -notcontains $extension) {
            continue
        }

        $text = [System.IO.File]::ReadAllText($current)
        foreach ($match in [regex]::Matches($text, 'guid:\s*([0-9a-fA-F]{32})')) {
            $target = $GuidIndex[$match.Groups[1].Value.ToLowerInvariant()]
            if ([string]::IsNullOrWhiteSpace($target) -or -not (Test-Path -LiteralPath $target -PathType Leaf)) {
                continue
            }

            $targetExtension = [System.IO.Path]::GetExtension($target).ToLowerInvariant()
            if ($targetExtension -in @('.cs', '.js', '.dll', '.asmdef', '.asmref')) {
                continue
            }

            if ($included.Add($target)) {
                $pending.Enqueue($target)
            }
        }
    }

    return @($included)
}

function Get-ResourceFilePaths {
    param([string]$ResourcesRoot)
    if (-not (Test-Path -LiteralPath $ResourcesRoot)) {
        return @()
    }

    return @(Get-ChildItem -LiteralPath $ResourcesRoot -Recurse -File | Where-Object {
        $extension = $_.Extension.ToLowerInvariant()
        $extension -ne '.meta' -and $extension -notin @('.cs', '.js', '.dll', '.asmdef', '.asmref')
    } | ForEach-Object { $_.FullName })
}

function Get-WebGLFileEstimate {
    param([string]$Path)
    $extension = [System.IO.Path]::GetExtension($Path).ToLowerInvariant()
    $category = Get-WebGLAssetCategory -Extension $extension
    $sourceBytes = [int64](Get-Item -LiteralPath $Path).Length
    $estimatedBytes = $sourceBytes
    $note = 'source bytes'

    if ($category -eq 'Texture' -and $extension -eq '.png') {
        $dimensions = Get-PngDimensions -Path $Path
        if ($null -ne $dimensions -and $dimensions.Width -gt 0 -and $dimensions.Height -gt 0) {
            $mipmaps = Test-TextureMipmapEnabled -AssetPath $Path
            $estimatedBytes = Get-Astc6x6Bytes -Width $dimensions.Width -Height $dimensions.Height -Mipmaps $mipmaps
            $note = "ASTC 6x6 $($dimensions.Width)x$($dimensions.Height) mipmaps=$mipmaps"
        }
        else {
            $note = 'PNG dimensions unavailable; source bytes kept'
        }
    }
    elseif ($category -eq 'Texture') {
        $note = 'non-PNG texture; source bytes kept'
    }
    elseif ($category -eq 'Audio' -and $extension -eq '.wav') {
        $duration = Get-WavDurationSeconds -Path $Path
        if ($null -ne $duration -and $duration -gt 0) {
            $bitrate = Get-VorbisBitrate -Name ([System.IO.Path]::GetFileName($Path)) -DurationSeconds $duration
            $estimatedBytes = [int64][Math]::Ceiling($duration * $bitrate / 8.0)
            $note = "Vorbis $bitrate bps for $([Math]::Round($duration, 3)) s"
        }
        else {
            $note = 'WAV duration unavailable; source bytes kept'
        }
    }
    elseif ($category -eq 'Audio') {
        $note = 'already compressed audio; source bytes kept'
    }
    elseif ($category -eq 'Font') {
        $note = 'font bytes; prefer system font plus CDN fallback'
    }

    return [pscustomobject]@{
        Path = $Path
        Category = $category
        SourceBytes = $sourceBytes
        EstimatedBytes = $estimatedBytes
        Note = $note
    }
}

function Get-WebGLPackageEstimate {
    param([Parameter(Mandatory = $true)][string]$ProjectRoot)

    $projectRoot = (Resolve-Path -LiteralPath $ProjectRoot).Path
    $assetsRoot = Join-Path $projectRoot 'Assets'
    $resourcesRoot = Join-Path $assetsRoot 'Resources'
    $guidIndex = Get-AssetGuidIndex -AssetsRoot $assetsRoot
    $resourceFiles = @(Get-ResourceFilePaths -ResourcesRoot $resourcesRoot)
    $scenePaths = @(Get-EnabledScenePaths -ProjectRoot $projectRoot | ForEach-Object {
        Join-Path $projectRoot ($_.Replace('/', [System.IO.Path]::DirectorySeparatorChar))
    })
    $roots = @($resourceFiles + $scenePaths)
    $included = @(Get-ReferencedAssetPaths -Roots $roots -GuidIndex $guidIndex)
    $files = @($included | ForEach-Object { Get-WebGLFileEstimate -Path $_ } | Sort-Object Category, Path)

    $categories = @($files | Group-Object Category | ForEach-Object {
        [pscustomobject]@{
            Category = $_.Name
            Count = @($_.Group).Count
            SourceBytes = [int64](($_.Group | Measure-Object SourceBytes -Sum).Sum)
            EstimatedBytes = [int64](($_.Group | Measure-Object EstimatedBytes -Sum).Sum)
        }
    } | Sort-Object Category)

    return [pscustomobject]@{
        ProjectRoot = $projectRoot
        FileCount = @($files).Count
        SourceBytes = [int64](($files | Measure-Object SourceBytes -Sum).Sum)
        EstimatedBytes = [int64](($files | Measure-Object EstimatedBytes -Sum).Sum)
        Categories = @($categories)
        Files = @($files)
        WasmMeasured = $false
    }
}

function Format-ByteSize {
    param([int64]$Bytes)
    if ($Bytes -ge 1MB) {
        return '{0:N2} MB' -f ($Bytes / 1MB)
    }

    if ($Bytes -ge 1KB) {
        return '{0:N1} KB' -f ($Bytes / 1KB)
    }

    return "$Bytes B"
}

function Format-WebGLPackageMarkdown {
    param($Estimate)
    $lines = New-Object System.Collections.Generic.List[string]
    $lines.Add('| 类别 | 文件数 | 源体积 | WebGL 估算 |')
    $lines.Add('| --- | ---: | ---: | ---: |')
    foreach ($category in @($Estimate.Categories)) {
        $lines.Add("| $($category.Category) | $($category.Count) | $(Format-ByteSize $category.SourceBytes) | $(Format-ByteSize $category.EstimatedBytes) |")
    }

    $lines.Add("| 合计 | $($Estimate.FileCount) | $(Format-ByteSize $Estimate.SourceBytes) | $(Format-ByteSize $Estimate.EstimatedBytes) |")
    $lines.Add('')
    $lines.Add('估算规则：PNG 按 ASTC 6x6（有 mipmap 时乘 4/3）；WAV 按 Vorbis，文件名含 bgm/ambient/music 或时长达到 5 秒时用 96 kbps，其余短音效用 64 kbps。非 PNG 贴图、已压缩音频、字体和其他资源保持源体积。wasm 代码体积未测量。')
    return ($lines -join "`n")
}

if ($MyInvocation.InvocationName -ne '.') {
    $root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
    $estimate = Get-WebGLPackageEstimate -ProjectRoot $root
    Write-Output (Format-WebGLPackageMarkdown -Estimate $estimate)
    Write-Output ''
    Write-Output 'Largest estimated files:'
    $estimate.Files |
        Sort-Object EstimatedBytes -Descending |
        Select-Object -First 20 |
        ForEach-Object {
            $relative = $_.Path.Substring($estimate.ProjectRoot.Length).TrimStart('\', '/')
            Write-Output ("{0}`t{1}`t{2}`t{3}" -f $_.Category, (Format-ByteSize $_.EstimatedBytes), $relative, $_.Note)
        }
}
