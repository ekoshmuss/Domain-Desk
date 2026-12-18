$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$iconFile=[IO.BinaryWriter]::new([IO.File]::Create((Join-Path $PSScriptRoot 'DomainDesk.ico')))
try {
 $sizes=16,24,32,48,64,128,256
 $iconFile.Write([UInt16]0);$iconFile.Write([UInt16]1);$iconFile.Write([UInt16]$sizes.Count)
 $offset=6+16*$sizes.Count
 $streams=@()
 foreach($size in $sizes){
  $image=[Drawing.Bitmap]::new($size,$size)
  $g=[Drawing.Graphics]::FromImage($image)
  $g.SmoothingMode='AntiAlias';$g.ScaleTransform($size/64,$size/64)
  $base=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(107,88,187))
  $accent=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(24,201,185))
  $g.FillRectangle($base,13,0,38,64);$g.FillRectangle($base,0,13,64,38)
  foreach($x in 0,38){foreach($y in 0,38){$g.FillEllipse($base,$x,$y,26,26)}}
  $g.FillRectangle([Drawing.Brushes]::White,10,13,44,32)
  $g.FillRectangle($base,14,17,36,23)
  $g.FillRectangle([Drawing.Brushes]::White,29,43,6,7)
  $g.FillRectangle([Drawing.Brushes]::White,21,49,22,4)
  $g.FillEllipse($base,38,30,22,22);$g.FillEllipse($accent,41,33,16,16)
  $stream=[IO.MemoryStream]::new();$image.Save($stream,[Drawing.Imaging.ImageFormat]::Png)
  $streams+=$stream
  $g.Dispose();$image.Dispose();$base.Dispose();$accent.Dispose()
  $iconFile.Write([byte]($size%256));$iconFile.Write([byte]($size%256));$iconFile.Write([uint16]0)
  $iconFile.Write([uint16]1);$iconFile.Write([uint16]32)
  $iconFile.Write([uint32]$stream.Length);$iconFile.Write([uint32]$offset);$offset+=$stream.Length
 }
 foreach($s in $streams){$iconFile.Write($s.ToArray());$s.Dispose()}
}finally{$iconFile.Dispose()}
