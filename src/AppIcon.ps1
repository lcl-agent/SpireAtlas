# Render the application's vector mark at common Windows icon sizes.
param([string]$Destination)
Add-Type -AssemblyName PresentationCore,WindowsBase
$frames=@()
foreach ($size in 16,24,32,48,64,128,256) {
    $visual=[Windows.Media.DrawingVisual]::new()
    $ctx=$visual.RenderOpen()
    $ctx.PushTransform([Windows.Media.ScaleTransform]::new($size/64.0,$size/64.0))
    $ink=[Windows.Media.SolidColorBrush]::new([Windows.Media.Color]::FromRgb(30,34,46))
    $gold=[Windows.Media.SolidColorBrush]::new([Windows.Media.Color]::FromRgb(249,205,138))
    $amber=[Windows.Media.SolidColorBrush]::new([Windows.Media.Color]::FromRgb(194,124,84))
    $ctx.DrawRoundedRectangle($ink,$null,[Windows.Rect]::new(1,1,62,62),13,13)
    $ctx.DrawEllipse($gold,$null,[Windows.Point]::new(32,31),23,23)
    $ctx.DrawGeometry($amber,$null,[Windows.Media.Geometry]::Parse('M6 32 L20 43 31 36 47 43 58 31 55 44 45 54 20 54 10 44Z'))
    $ctx.DrawGeometry($ink,$null,[Windows.Media.Geometry]::Parse('M5 36 L16 44 21 28 23 37 27 19 29 25 34 5 35 26 40 20 38 37 45 28 47 45 58 37 55 53 32 60 10 53Z'))
    $ctx.DrawGeometry($gold,$null,[Windows.Media.Geometry]::Parse('M29 39 L34 28 33 38 36 36 30 49 31 39Z'))
    $ctx.Pop()
    $ctx.Close()
    $bmp=[Windows.Media.Imaging.RenderTargetBitmap]::new($size,$size,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bmp.Render($visual)
    $enc=[Windows.Media.Imaging.PngBitmapEncoder]::new()
    $enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp))
    $buffer=[IO.MemoryStream]::new()
    $enc.Save($buffer)
    $frames+=@([pscustomobject]@{Width=($size%256);Data=$buffer.ToArray()})
    $buffer.Dispose()
}
$writer=[IO.BinaryWriter]::new([IO.File]::Create($Destination))
try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$frames.Count)
    $offset=6+16*$frames.Count
    foreach($item in $frames){
        $writer.Write([byte]$item.Width)
        $writer.Write([byte]$item.Width)
        $writer.Write([uint16]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([int]$item.Data.Length)
        $writer.Write([int]$offset)
        $offset+=$item.Data.Length
    }
    foreach($item in $frames){$writer.Write([byte[]]$item.Data)}
} finally {$writer.Dispose()}
