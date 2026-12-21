using namespace System.Windows
using namespace System.Windows.Media
using namespace System.Windows.Media.Imaging
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationCore,WindowsBase,PresentationFramework
function BrushColor($hex){[SolidColorBrush]::new([ColorConverter]::ConvertFromString($hex))}
function GradientFill($a,$b){[LinearGradientBrush]::new((BrushColor $a).Color,(BrushColor $b).Color,62)}
function RectFill($x,$y,$w,$h,$r,$color){$dc.DrawRoundedRectangle($color,$null,[Rect]::new($x,$y,$w,$h),$r,$r)}
function ShapeFill($s,$color){$dc.DrawGeometry($color,$null,[Geometry]::Parse($s))}
$white=BrushColor '#ffffff'
$mint=GradientFill '#83fff0' '#00d6bf'
$night=GradientFill '#504194' '#1c154f'
function WritePng($v,$width,$height,$file){
 $bmp=[RenderTargetBitmap]::new($width,$height,96,96,[PixelFormats]::Pbgra32);$bmp.Render($v)
 $enc=[PngBitmapEncoder]::new();$enc.Frames.Add([BitmapFrame]::Create($bmp))
 $stream=[IO.MemoryStream]::new();$enc.Save($stream);$bytes=$stream.ToArray();$stream.Dispose()
 if($file){[IO.File]::WriteAllBytes("$PSScriptRoot\$file",$bytes)}
 return ,$bytes
}
$sizes=16,20,24,32,40,48,64,96,128,256
 $writer=[IO.BinaryWriter]::new([IO.File]::Create("$PSScriptRoot\DomainDesk.ico"))
 $writer.Write([uint16]0);$writer.Write([uint16]1);$writer.Write([uint16]$sizes.Count)
 $offset=6+16*$sizes.Count;$images=@()
 foreach($size in $sizes){
  $v=[DrawingVisual]::new();$dc=$v.RenderOpen();$dc.PushTransform([ScaleTransform]::new(($size/100),($size/100)))
 RectFill 1 1 98 98 24 $night
 ShapeFill 'M35 17H54C98 17 98 78 54 78H35V17ZM46 28V67H54C83 67 83 28 54 28Z' $mint
 ShapeFill 'M17 30H38C81 30 81 85 38 85H17V30ZM28 41V74H38C65 74 65 41 38 41Z' $white
 ShapeFill 'M35 41H46V68H35Z' (GradientFill '#22babf' '#64ffeb')
  $dc.Pop();$dc.Close()
  $data=WritePng $v $size $size $null
  $images+=,$data
  $writer.Write([byte]($size%256));$writer.Write([byte]($size%256));$writer.Write([uint16]0);$writer.Write([uint16]1);$writer.Write([uint16]32);$writer.Write([uint32]$data.Length);$writer.Write([uint32]$offset);$offset+=$data.Length
 }
 foreach($data in $images){$writer.Write($data)};$writer.Dispose()
