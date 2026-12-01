param([Parameter(Mandatory=$true)][string]$Work)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$edge='C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe'
$names=Get-Content -LiteralPath (Join-Path $Work 'mapping.json') -Raw | ConvertFrom-Json
foreach($theme in @('Moonshine','Gilded')) {
    $atlasPath=Join-Path $Work ($theme+'.png')
    $html=(New-Object System.Uri((Join-Path $Work ($theme+'.html')))).AbsoluteUri
    $argsList=@('--headless','--disable-gpu','--hide-scrollbars','--no-first-run','--default-background-color=00000000',('--user-data-dir='+ (Join-Path $Work ('edge-'+$theme))),('--screenshot='+$atlasPath),'--window-size=4096,4984','--virtual-time-budget=1800',$html)
    if(-not (Test-Path -LiteralPath $atlasPath)) {
        $process=Start-Process -FilePath $edge -WindowStyle Hidden -ArgumentList $argsList -PassThru
        if(-not $process.WaitForExit(45000)){throw ('Edge did not finish '+$theme)}
    }
    # Edge's launcher can return before the renderer finishes writing its screenshot.
    $deadline=(Get-Date).AddSeconds(45)
    while(-not (Test-Path -LiteralPath $atlasPath) -and (Get-Date) -lt $deadline){Start-Sleep -Milliseconds 150}
    Start-Sleep -Milliseconds 500
    $out=Join-Path $Work $theme
    New-Item -ItemType Directory -Force -Path $out | Out-Null
    $atlas=[System.Drawing.Bitmap]::FromFile($atlasPath)
    if($atlas.Width -ne 4096 -or $atlas.Height -ne 4984){throw 'Unexpected atlas dimensions'}
    for($i=0;$i -lt $names.Count;$i++) {
        $rect=[System.Drawing.Rectangle]::new(($i%8)*512,[Math]::Floor($i/8)*712,512,712)
        $card=$atlas.Clone($rect,[System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $card.Save((Join-Path $out ($names[$i]+'.png')),[System.Drawing.Imaging.ImageFormat]::Png)
        $card.Dispose()
    }
    $atlas.Dispose()
    Write-Output ($theme+': '+$names.Count+' PNGs')
}
$preview=[System.Drawing.Bitmap]::new(1560,824)
$graphics=[System.Drawing.Graphics]::FromImage($preview)
$graphics.Clear([System.Drawing.ColorTranslator]::FromHtml('#262627'))
$graphics.InterpolationMode=[System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
$font=[System.Drawing.Font]::new('Georgia',18)
$brush=[System.Drawing.SolidBrush]::new([System.Drawing.ColorTranslator]::FromHtml('#e3d9c7'))
$row=0
foreach($theme in @('Moonshine','Gilded')) {
    $graphics.DrawString($theme.ToUpperInvariant(),$font,$brush,12,($row*412+7))
    $column=0
    foreach($name in @('Back','KS','QH','AS','7D','Joker')) {
        $img=[System.Drawing.Image]::FromFile((Join-Path (Join-Path $Work $theme) ($name+'.png')))
        $graphics.DrawImage($img,[System.Drawing.Rectangle]::new((12+$column*258),(46+$row*412),240,334))
        $img.Dispose(); $column++
    }
    $row++
}
$preview.Save((Join-Path $Work 'theme-preview.png'),[System.Drawing.Imaging.ImageFormat]::Png)
$graphics.Dispose();$preview.Dispose();$font.Dispose();$brush.Dispose()
