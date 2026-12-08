param([Parameter(Mandatory)][string]$Exe)
$ErrorActionPreference='Stop'
$exePath=(Resolve-Path -LiteralPath $Exe).Path
$enginePath=Join-Path (Split-Path $exePath) 'engine/EnvManagerV3.exe'
$fixture=New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) ('envmanager-desktop-smoke-'+[guid]::NewGuid().ToString('n')))
$state=Join-Path $fixture.FullName 'environment.json'
@{format=1;values=@{User=@(@{name='ENV_MANAGER_SMOKE';raw='fixture-value';type='REG_SZ'});System=@()}} |
    ConvertTo-Json -Depth 5 -Compress | Set-Content -LiteralPath $state -Encoding utf8NoBOM
$before=(Get-FileHash $state).Hash
$prior=@((Get-Process -Name EnvManagerV3 -ErrorAction SilentlyContinue | Where-Object Path -eq $enginePath).Id)
function Get-TestEngine {
    Get-Process -Name EnvManagerV3 -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $enginePath -and $_.Id -notin $prior }
}
$tcp=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0)
try { $tcp.Start(); $port=$tcp.LocalEndpoint.Port } finally { $tcp.Stop() }
$browserArgs=$env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS
$desktop=$null
$socket=[Net.WebSockets.ClientWebSocket]::new()
$deadline=[Threading.CancellationTokenSource]::new([TimeSpan]::FromSeconds(75))
try {
    # Only this test invocation uses a loopback debugger and scratch profile.
    $env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS="--remote-debugging-address=127.0.0.1 --remote-debugging-port=$port"
    $desktop=Start-Process -FilePath $exePath -ArgumentList ('--isolated "'+$fixture.FullName+'"') -PassThru
    $page=$null
    while (!$deadline.IsCancellationRequested) {
        if ($desktop.HasExited) { throw 'Desktop smoke exited before loading the isolated app' }
        try {
            $targets=Invoke-RestMethod "http://127.0.0.1:$port/json/list" -ConnectionTimeoutSeconds 1 -OperationTimeoutSeconds 2
            $page=$targets | Where-Object { $_.type -eq 'page' -and $_.url -match '^http://127\.0\.0\.1:\d+/' } | Select-Object -First 1
        } catch { $page=$null }
        if ($page) { break }
        Start-Sleep -Milliseconds 350
    }
    if (!$page) { throw 'Desktop smoke did not reach a loopback WebView2 page' }
    $target=[Uri]$page.webSocketDebuggerUrl
    if ($target.Scheme -ne 'ws' -or $target.Host -ne '127.0.0.1' -or $target.Port -ne $port) { throw 'Unexpected debugger address' }
    [void]$socket.ConnectAsync($target,$deadline.Token).GetAwaiter().GetResult()
    $script:messageId=0
    function Invoke-Page([string]$Code) {
        $id=++$script:messageId
        $body=@{id=$id;method='Runtime.evaluate';params=@{expression=$Code;awaitPromise=$true;returnByValue=$true}} | ConvertTo-Json -Depth 5 -Compress
        $bytes=[Text.Encoding]::UTF8.GetBytes($body)
        [void]$socket.SendAsync([ArraySegment[byte]]::new($bytes),[Net.WebSockets.WebSocketMessageType]::Text,$true,$deadline.Token).GetAwaiter().GetResult()
        do {
            $buffer=[byte[]]::new(8192)
            $content=[IO.MemoryStream]::new()
            try {
                do {
                    $packet=$socket.ReceiveAsync([ArraySegment[byte]]::new($buffer),$deadline.Token).GetAwaiter().GetResult()
                    if ($packet.MessageType -eq [Net.WebSockets.WebSocketMessageType]::Close) { throw 'WebView2 debugger closed unexpectedly' }
                    $content.Write($buffer,0,$packet.Count)
                } while (!$packet.EndOfMessage)
                $response=[Text.Encoding]::UTF8.GetString($content.ToArray()) | ConvertFrom-Json
            } finally { $content.Dispose() }
        } while ($response.id -ne $id)
        if ($response.error -or $response.result.exceptionDetails) { throw 'Desktop smoke JavaScript handshake failed' }
        $response.result.result.value
    }

    $ready='(async()=>{ if (!window.productReady || !window.ProductRuntime) return false; await window.productReady; const r=await ProductRuntime.request("/bootstrap"); return r.mode==="isolated" && r.snapshots.some(row=>row.name==="ENV_MANAGER_SMOKE" && row.raw==="fixture-value") && document.querySelectorAll("#windowCommands button").length===3; })()'
    while (!$deadline.IsCancellationRequested) {
        if (Invoke-Page $ready) { break }
        Start-Sleep -Milliseconds 200
    }
    if ($deadline.IsCancellationRequested) { throw 'Isolated desktop fixture did not render' }
    $desktop.Refresh()
    if (!$desktop.MainWindowHandle) { throw 'No native desktop window for the verified page' }

    # Schedule authenticated clean quit after CDP can reply; the host closes
    # the embedded browser as soon as its service exits.
    if (!(Invoke-Page "setTimeout(()=>ProductRuntime.request('/app/quit',{method:'POST',body:{}}),500); true")) { throw 'Could not request a clean exit' }
    if (!$desktop.WaitForExit(15000) -or $desktop.ExitCode -ne 0) { throw 'Desktop smoke failed to exit cleanly' }
    for ($i=0;$i -lt 20 -and (Get-TestEngine);$i++) { Start-Sleep -Milliseconds 250 }
    if (Get-TestEngine) { throw 'Desktop smoke left its bundled service running' }
    if ((Get-FileHash $state).Hash -ne $before) { throw 'Desktop smoke modified the isolated environment fixture' }
    'PASS packaged desktop opened a native window, rendered isolated fixture and shut down cleanly'
} finally {
    $env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS=$browserArgs
    $deadline.Dispose()
    $socket.Dispose()
    if ($desktop -and !$desktop.HasExited) { Stop-Process -Id $desktop.Id -Force -ErrorAction SilentlyContinue }
}
