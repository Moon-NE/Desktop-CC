# Rasterize the small wardrobe illustrations from a 36 x 30 design grid.
# The runtime uses the transparent PNGs.
param([switch]$ColumbinaOnly)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationCore,WindowsBase
$dest=Join-Path (Split-Path -Parent $PSScriptRoot) 'Assets/Resources/Wardrobe'
New-Item -ItemType Directory -Path $dest -Force | Out-Null
function Brush([string]$color) {
    if(!$color){return $null}
    [Windows.Media.SolidColorBrush]::new([Windows.Media.ColorConverter]::ConvertFromString($color))
}
function Shape([string]$geometry,[string]$color,[string]$stroke='',[double]$width=1) {
    $pen=$null
    if($stroke){
        $pen=[Windows.Media.Pen]::new((Brush $stroke),$width)
        $pen.LineJoin='Round';$pen.StartLineCap='Round';$pen.EndLineCap='Round'
    }
    $ctx.DrawGeometry((Brush $color),$pen,[Windows.Media.Geometry]::Parse($geometry))
}
function Sticker($geometry,$color) {
    Shape $geometry $color '#FFF0E8' 2.6
    Shape $geometry $color '#463340' 1.15
}
function Icon($name,[scriptblock]$draw) {
    if($ColumbinaOnly -and $name -notin @('mask','cape','shawl')){return}
    $v=[Windows.Media.DrawingVisual]::new();$ctx=$v.RenderOpen()
    $ctx.PushTransform([Windows.Media.ScaleTransform]::new(4,4)); & $draw; $ctx.Pop();$ctx.Close()
    $bmp=[Windows.Media.Imaging.RenderTargetBitmap]::new(144,120,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bmp.Render($v)
    $encoder=[Windows.Media.Imaging.PngBitmapEncoder]::new();$encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp))
    $file=[IO.File]::Create((Join-Path $dest ($name+'.png')))
    try{$encoder.Save($file)}finally{$file.Dispose()}
}
Icon 'coat' {
    Sticker 'M 12,4 Q 15,2.7 18,4.3 Q 21,2.7 24,4 L 27,6.3 Q 30,7 31.3,11 L 33,17.5 Q 33.5,19.3 31.5,20.5 L 28,22 Q 26.6,22.2 25.8,20.5 L 24.7,18.5 L 25.5,25 Q 22.7,27 18,26.6 Q 13.4,27.2 10.5,25 L 11.2,18.5 L 10.2,20.5 Q 9.2,22.3 8,22 L 4.5,20.5 Q 2.5,19.3 3,17.5 L 4.8,11 Q 6,7.2 9,6.3 Z' '#E58E9C'
    Shape 'M 12,4.3 L 17.8,6.1 Q 16.6,11.8 13.9,10.5 Q 11.5,9.4 11.1,6 Z M 24,4.3 L 18.2,6.1 Q 19.4,11.8 22.1,10.5 Q 24.5,9.4 24.9,6 Z' '#FFF1DD' '#694653' .85
    Shape 'M 18,9 L 18,25.5 M 5.4,16.2 L 10.2,18.8 M 30.6,16.2 L 25.8,18.8' '' '#965F71' 1.1
    Shape 'M 20.8,15.3 Q 19.8,12.4 22.4,13.1 Q 25.1,12.4 24,15.3 L 22.4,17 Z' '#FFF0DD'
}
Icon 'skirt' {
    Sticker 'M 9.3,5.3 Q 18,3.8 26.7,5.3 L 27.2,9.2 Q 28.3,13.4 32.4,20.8 Q 33.6,23.1 31.3,24.2 Q 28.6,26.7 25.6,24.6 Q 22.1,27.6 18,25.1 Q 14.1,27.6 10.4,24.6 Q 7.4,26.7 4.7,24.2 Q 2.4,23.1 3.6,20.8 Q 7.7,13.4 8.8,9.2 Z' '#B7A5CC'
    Shape 'M 9.2,5.5 Q 18,4.3 26.8,5.5 L 27,9.1 Q 18,10.6 9,9.1 Z' '#F3C6D0' '#735875' .95
    Shape 'M 12.9,11 L 9.6,21.5 M 18,11.8 L 18,22.7 M 23.1,11 L 26.4,21.5' '' '#796383' 1.2
    Shape 'M 4.8,21.4 Q 7,24.4 10.5,22.5 Q 14.2,25.2 18,23.2 Q 21.8,25.2 25.5,22.5 Q 29,24.4 31.2,21.4' '' '#F8EAF4' 1.15
    Shape 'M 19.4,6.8 Q 22.5,4.6 23.9,7.2 Q 25.7,4.8 28,6.5 L 27.5,10 Q 25.1,10.8 23.9,8.4 Q 21.8,10.8 19.4,9.5 Z' '#FFF0DD' '#785775' .8
}
Icon 'shoe' {
    Sticker 'M 8.3,6.9 Q 13,4.8 19.3,6.1 L 20.8,10.9 Q 21.7,14.1 24.6,15 L 28.8,16.5 Q 33,18.3 32.2,22.8 Q 31.8,25.2 28.4,25.8 Q 18.2,27.4 7,25.6 Q 4.5,25.2 4.6,22.8 L 5.2,17.7 Q 5.6,14.8 7.4,13.1 Z' '#766D85'
    Shape 'M 8.4,7.1 Q 12.7,5.3 18.8,6.3 L 19.9,10.4 Q 14.9,12.4 8.1,11.9 Z' '#F5C7D2' '#654956' 1
    Shape 'M 5.2,21.1 Q 16.6,24.2 31.9,21.3 L 31.5,23.8 Q 29.3,26.5 7.4,25 Q 5.4,24.8 5,23.7 Z' '#FFF1E2' '#594653' .85
    Shape 'M 13.4,14.7 Q 11.4,11.4 14.5,11.8 Q 16,11.8 16.7,13.2 Q 18.7,11.2 20,13 Q 21.1,14.8 18.5,16.8 L 16.3,18.1 Z' '#F6B9C9' '#5C414F' .8
    Shape 'M 23.8,17.3 Q 27,17.4 28.3,19.2' '' '#D7CFDB' 1.2
}
Icon 'mask' {
    Sticker 'M 3.4,10.6 Q 10.1,6.8 18,12 Q 25.9,6.8 32.6,10.6 L 30.3,17 Q 26,23.8 21.3,19.9 L 18,17.8 L 14.7,19.9 Q 10,23.8 5.7,17 Z' '#C6B1D8'
    Shape 'M 6.2,12.2 Q 10.1,11.4 14.7,14.5 Q 11.9,18.1 8.2,15.7 Z M 29.8,12.2 Q 25.9,11.4 21.3,14.5 Q 24.1,18.1 27.8,15.7 Z' '#FFF8F2' '#765C8C' 1.05
    Shape 'M 18,11.2 L 20.1,13.7 L 18,16.2 L 15.9,13.7 Z' '#A66C92' '#765C8C' .65
}
Icon 'cape' {
    Sticker 'M 12.1,5 Q 18,8.7 23.9,5 L 25.9,7.8 Q 27,15.2 32.5,23.6 Q 26.3,27.3 19.9,24.2 L 18,13.8 L 16.1,24.2 Q 9.7,27.3 3.5,23.6 Q 9,15.2 10.1,7.8 Z' '#A1ABD6'
    Shape 'M 12.1,5 Q 18,8.7 23.9,5 L 25.6,7.6 Q 22.5,11 18,11.1 Q 13.5,11 10.4,7.6 Z' '#FBF3FA' '#67618C' .9
    Shape 'M 14,11.4 Q 12.8,17.1 9.2,22.6 M 22,11.4 Q 23.2,17.1 26.8,22.6' '' '#EAEAF9' 1.3
    Shape 'M 18,9.6 L 20.1,12 L 18,14.4 L 15.9,12 Z' '#C98BAE' '#765C8C' .7
}
Icon 'shawl' {
    Sticker 'M 12.5,7.1 Q 18,11.1 23.5,7.1 Q 29.8,9.4 33,17 Q 27,21.9 21,21.5 L 18,15.7 L 15,21.5 Q 9,21.9 3,17 Q 6.2,9.4 12.5,7.1 Z' '#D7C4E5'
    Shape 'M 12.5,7.1 Q 18,11.1 23.5,7.1 M 5.4,15.7 Q 10.4,19.4 15.6,19 M 30.6,15.7 Q 25.6,19.4 20.4,19' '' '#FCF1F5' 1.3
    Shape 'M 18,11.1 L 20.1,13.5 L 18,15.9 L 15.9,13.5 Z' '#AC719C' '#765C8C' .7
}

