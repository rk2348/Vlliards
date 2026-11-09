$ErrorActionPreference = 'Stop'
$repo = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$output = Join-Path $repo 'Builds/WebLatest'
$entry = Join-Path $output 'index.html'
if (!(Test-Path -LiteralPath $entry)) { throw 'Finish WebExport.Build first.' }
Add-Type -AssemblyName System.Drawing
$source = [Drawing.Image]::FromFile((Join-Path $repo 'Icon.png'))
try {
    foreach ($size in @(32,180,192,512)) {
        $bitmap = New-Object Drawing.Bitmap($size,$size)
        $graphics = [Drawing.Graphics]::FromImage($bitmap)
        try {
            $graphics.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
            $graphics.DrawImage($source,0,0,$size,$size)
            $bitmap.Save((Join-Path $output "icon-$size.png"),[Drawing.Imaging.ImageFormat]::Png)
        } finally { $graphics.Dispose(); $bitmap.Dispose() }
    }
} finally { $source.Dispose() }
$manifest = '{"name":"VLLIARDS","short_name":"VLLIARDS","start_url":"./","scope":"./","display":"standalone","orientation":"landscape","background_color":"#061522","theme_color":"#061522","icons":[{"src":"icon-192.png","sizes":"192x192","type":"image/png","purpose":"any"},{"src":"icon-512.png","sizes":"512x512","type":"image/png","purpose":"any"}]}'
[IO.File]::WriteAllText((Join-Path $output 'manifest.webmanifest'), $manifest)
$html = [IO.File]::ReadAllText($entry)
$html = [regex]::Replace($html,'<link rel="shortcut icon"[^>]+>','<link rel="icon" type="image/png" href="icon-32.png">')
$html = [regex]::Replace($html,'<meta name="viewport"[^>]+>','')
$head = @'
<meta name="viewport" content="width=device-width,initial-scale=1,viewport-fit=cover,user-scalable=no">
<meta name="theme-color" content="#061522">
<meta name="apple-mobile-web-app-capable" content="yes">
<meta name="apple-mobile-web-app-title" content="VLLIARDS">
<link rel="apple-touch-icon" sizes="180x180" href="icon-180.png">
<link rel="manifest" href="manifest.webmanifest">
<style>
html,body{margin:0;width:100%;height:100%;overflow:hidden;background:#061522}
#unity-container{position:fixed!important;inset:0!important;width:100%!important;height:100%!important;transform:none!important}
#unity-canvas{width:100%!important;height:100%!important;display:block;touch-action:none}
#unity-footer{display:none!important}
#rotate-hint{display:none;position:fixed;inset:0;z-index:10000;background:#061522;color:#fff;align-items:center;justify-content:center;text-align:center;font:22px system-ui}
@media (orientation:portrait) and (pointer:coarse){#rotate-hint{display:flex}}
</style>
'@
$html = $html.Replace('</head>', $head + '</head>')
$html = $html.Replace('</body>', '<div id="rotate-hint">Rotate your iPhone to landscape<br>iPhoneを横向きにしてください</div></body>')
[IO.File]::WriteAllText($entry,$html)
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'serve-web.mjs') -Destination (Join-Path $output 'serve.mjs') -Force
@'
VLLIARDS Web export

PC: In this folder, run `node serve.mjs` and open http://localhost:8788
iPhone: Use the PC's LAN address with port 8788 on the same Wi-Fi, or upload this folder to an HTTPS static host.
Safari: Open index.html via HTTP(S), rotate to landscape, then optionally Share > Add to Home Screen.
Controls: left pad to move, drag the empty screen to aim, hold SHOT and release to strike. SPIN changes the cue contact point. II pauses.
Desktop: WASD, mouse aim, hold/release left click, arrows for spin, Esc to pause.

Do not open index.html directly as a file. Keep Build and TemplateData alongside it.
This is a development export; no files have been published to a hosting service.
'@ | Set-Content (Join-Path $output 'README.txt') -Encoding UTF8
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = Join-Path $repo ('Builds/VLLIARDS-Web-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.zip')
[IO.Compression.ZipFile]::CreateFromDirectory($output,$archive,[IO.Compression.CompressionLevel]::Optimal,$false)
Write-Output "Web folder: $output"
Write-Output "Archive: $archive"
