$script:WebGLRiskRules = @(
    @{ Kind = 'Thread.Sleep'; Severity = 'Blocker'; Pattern = 'Thread\.Sleep\s*\('; Alternative = 'WebGL 只有主线程。把等待改成协程、计时器或现有的帧调度，不要阻塞。' },
    @{ Kind = 'Thread'; Severity = 'Blocker'; Pattern = 'new\s+Thread\b'; Alternative = '不要创建线程。跨回调回到主线程时继续用 MainThreadDispatcher。' },
    @{ Kind = 'ThreadPool'; Severity = 'Blocker'; Pattern = 'ThreadPool\.|Task\.Run\s*\('; Alternative = 'WebGL 没有可用的线程池。把工作留在主线程，并按帧拆开。' },
    @{ Kind = 'System.IO'; Severity = 'Blocker'; Pattern = 'System\.IO\b|FileStream|StreamReader|StreamWriter|\bFile\.(Read|Write|Open|Exists|Delete|Copy|Move|Append)|\bDirectory\.(Exists|Create|Get|Delete|Enumerate)'; Alternative = '小游戏没有通用文件系统。运行时读写改用微信文件管理器；只读内容放 Resources 或 CDN。' },
    @{ Kind = 'HttpClient'; Severity = 'Blocker'; Pattern = '\bHttpClient\b|WebRequest\.Create|HttpWebRequest'; Alternative = '同步或 .NET HttpClient 在 WebGL 不可用。改用 UnityWebRequest，正式环境只用已备案的 HTTPS 域名。' },
    @{ Kind = 'Socket'; Severity = 'Blocker'; Pattern = 'new\s+Socket\s*\(|\bTcpClient\b|\bUdpClient\b'; Alternative = '不能使用 System.Net.Sockets。网络仍走 IWebSocketTransport，小游戏实现调用 wx.connectSocket。' },
    @{ Kind = 'WebSocketSharp'; Severity = 'Blocker'; Pattern = 'WebSocketSharp'; Alternative = 'WebSocketSharp 依赖线程和 TCP。WebGL 插件已禁用；WEIXINMINIGAME 下工厂改为 WeChatMiniGameWebSocketTransport。' },
    @{ Kind = 'PlayerPrefs'; Severity = 'Risk'; Pattern = 'PlayerPrefs\.'; Alternative = '微信存储单个 key 约 1MB，总容量约 10MB，并且会映射 Unity 的 PlayerPrefs。大 JSON 不要整包写入，进度放到服务端存档。' },
    @{ Kind = 'lock'; Severity = 'Risk'; Pattern = '\block\s*\('; Alternative = 'WebGL 没有并发工作线程，锁不能提供原来的线程安全。小游戏 JS 回调在主线程；不要把正确性建立在后台线程上。' },
    @{ Kind = 'Dns'; Severity = 'Blocker'; Pattern = '\bDns\.(GetHost|Resolve)'; Alternative = '没有同步 DNS API。地址使用配置好的 wss 域名。' },
    @{ Kind = 'Process'; Severity = 'Blocker'; Pattern = 'Process\.Start\s*\('; Alternative = '小游戏不能启动外部进程。' },
    @{ Kind = 'UnityWebRequest'; Severity = 'Info'; Pattern = 'UnityWebRequest'; Alternative = 'WebGL 可以使用 UnityWebRequest。正式小游戏仍然要求 HTTPS，并且域名要配进小游戏后台。' }
)

function Test-WebGLRiskExcludedPath {
    param([string]$RelativePath)
    return $RelativePath -match '(^|[\\/])(Editor|Tests)([\\/]|$)'
}

function Find-WebGLPlatformRisks {
    param([Parameter(Mandatory = $true)][string]$ProjectRoot)

    $projectRoot = (Resolve-Path -LiteralPath $ProjectRoot).Path
    $scriptsRoot = Join-Path $projectRoot 'Assets/Scripts'
    $findings = New-Object System.Collections.Generic.List[object]
    if (Test-Path -LiteralPath $scriptsRoot) {
        Get-ChildItem -LiteralPath $scriptsRoot -Recurse -File -Filter '*.cs' | ForEach-Object {
            $relative = $_.FullName.Substring($projectRoot.Length).TrimStart('\', '/')
            if (Test-WebGLRiskExcludedPath -RelativePath $relative) {
                return
            }

            $lineNumber = 0
            foreach ($line in [System.IO.File]::ReadLines($_.FullName)) {
                $lineNumber++
                $trimmed = $line.Trim()
                if ($trimmed.StartsWith('//') -or $trimmed.StartsWith('*') -or $trimmed.StartsWith('/*')) {
                    continue
                }

                foreach ($rule in $script:WebGLRiskRules) {
                    if ($line -match $rule.Pattern) {
                        $findings.Add([pscustomobject]@{
                            Path = $relative
                            Line = $lineNumber
                            Kind = $rule.Kind
                            Severity = $rule.Severity
                            Alternative = $rule.Alternative
                        })
                    }
                }
            }
        }
    }

    $pluginMeta = Join-Path $projectRoot 'Assets/Plugins/websocket-sharp.dll.meta'
    if (Test-Path -LiteralPath $pluginMeta) {
        $meta = [System.IO.File]::ReadAllText($pluginMeta)
        $webglDisabled = $meta -match 'WebGL:\s*WebGL[\s\S]*?enabled:\s*0'
        if (-not $webglDisabled) {
            $findings.Add([pscustomobject]@{
                Path = 'Assets/Plugins/websocket-sharp.dll.meta'
                Line = 1
                Kind = 'WebSocketSharp'
                Severity = 'Blocker'
                Alternative = '把 websocket-sharp.dll 的 WebGL 平台设为 enabled: 0，避免 WebGL 播放器加载该插件。'
            })
        }
    }

    return @($findings | Sort-Object Severity, Path, Line, Kind)
}

function Format-WebGLRiskMarkdown {
    param($Findings)
    $lines = New-Object System.Collections.Generic.List[string]
    $lines.Add('| 严重性 | 类型 | 位置 | 替代方案 |')
    $lines.Add('| --- | --- | --- | --- |')
    foreach ($finding in @($Findings)) {
        $lines.Add("| $($finding.Severity) | $($finding.Kind) | ``$($finding.Path):$($finding.Line)`` | $($finding.Alternative) |")
    }

    if (@($Findings).Count -eq 0) {
        $lines.Add('| Info | None |  | Assets/Scripts 运行时代码没有命中当前规则。 |')
    }

    return ($lines -join "`n")
}

if ($MyInvocation.InvocationName -ne '.') {
    $root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
    $findings = @(Find-WebGLPlatformRisks -ProjectRoot $root)
    Write-Output (Format-WebGLRiskMarkdown -Findings $findings)
    Write-Output ''
    Write-Output ("Findings: {0}" -f $findings.Count)
}
