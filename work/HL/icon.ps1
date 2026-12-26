Add-Type -AssemblyName System.Drawing
$fs=[IO.File]::Create("$PSScriptRoot\HL.ico")
$w=[IO.BinaryWriter]::new($fs)
$sizes=16,24,32,48,64,128,256
$w.Write([uint16]0);$w.Write([uint16]1);$w.Write([uint16]$sizes.Count)
$offset=6+16*$sizes.Count
$parts=@()
foreach($s in $sizes){
 $im=[Drawing.Bitmap]::new($s,$s)
 $g=[Drawing.Graphics]::FromImage($im);$g.SmoothingMode='AntiAlias';$g.ScaleTransform($s/256.0,$s/256.0)
 $dark=[Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#000000'));$pale=[Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#ffffff'))
 $g.FillEllipse($dark,1,1,254,254);$g.FillPie($pale,10,10,236,236,90,180);$g.FillEllipse($pale,69,10,118,118);$g.FillEllipse($dark,69,128,118,118)
 $g.FillEllipse($dark,109,50,38,38);$g.FillEllipse($pale,109,168,38,38)
 if($s -eq 128){$im.Save("$PSScriptRoot\Taiji96.png",[Drawing.Imaging.ImageFormat]::Png)}
 $ms=[IO.MemoryStream]::new();$im.Save($ms,[Drawing.Imaging.ImageFormat]::Png);$arr=$ms.ToArray();$parts+=,$arr
 $w.Write([byte]($s%256));$w.Write([byte]($s%256));$w.Write([uint16]0);$w.Write([uint16]1);$w.Write([uint16]32);$w.Write([int]$arr.Length);$w.Write([int]$offset);$offset+=$arr.Length
 $ms.Dispose();$g.Dispose();$im.Dispose()
}
foreach($a in $parts){$w.Write([byte[]]$a)};$w.Dispose();$fs.Dispose()
