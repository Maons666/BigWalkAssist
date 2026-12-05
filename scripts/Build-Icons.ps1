[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path $PSScriptRoot -Parent
$outputRoot = Join-Path $projectRoot '.local\icon-assets'
New-Item -ItemType Directory -Path $outputRoot -Force | Out-Null
Add-Type -AssemblyName System.Drawing
if (-not ('BigWalkIconRaster' -as [type])) {
    Add-Type -ReferencedAssemblies System.Drawing,System.Xml -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Xml;

public static class BigWalkIconRaster
{
    // Deliberately small SVG subset used by our own drawings; unsupported shapes fail the build.
    static float F(string value) { return float.Parse(value, CultureInfo.InvariantCulture); }
    static GraphicsPath Path(string data)
    {
        var tokens = Regex.Matches(data, @"[MLCZ]|-?(?:\d+\.?\d*|\.\d+)");
        if (Regex.Replace(data, @"[MLCZ]|-?(?:\d+\.?\d*|\.\d+)|[\s,]", "").Length != 0)
            throw new InvalidDataException("Unsupported SVG path command.");
        var path = new GraphicsPath(); PointF current = new PointF(); int i = 0;
        while (i < tokens.Count)
        {
            string command = tokens[i++].Value;
            if (command == "Z") { path.CloseFigure(); continue; }
            if (command == "M" || command == "L")
            {
                var next = new PointF(F(tokens[i++].Value), F(tokens[i++].Value));
                if (command == "M") path.StartFigure(); else path.AddLine(current, next);
                current = next;
            }
            else if (command == "C")
            {
                var a = new PointF(F(tokens[i++].Value), F(tokens[i++].Value));
                var b = new PointF(F(tokens[i++].Value), F(tokens[i++].Value));
                var end = new PointF(F(tokens[i++].Value), F(tokens[i++].Value));
                path.AddBezier(current, a, b, end); current = end;
            }
            else throw new InvalidDataException("Unsupported SVG path command: " + command);
        }
        return path;
    }
    static GraphicsPath Shape(XmlElement element)
    {
        if (element.LocalName == "path") return Path(element.GetAttribute("d"));
        if (element.LocalName == "circle")
        {
            float x = F(element.GetAttribute("cx")), y = F(element.GetAttribute("cy")), r = F(element.GetAttribute("r"));
            var path = new GraphicsPath(); path.AddEllipse(x-r,y-r,2*r,2*r); return path;
        }
        throw new InvalidDataException("Unsupported SVG shape: " + element.LocalName);
    }
    public static void Render(XmlElement symbol, string directory)
    {
        const int size = 96, supersample = 3;
        string name = symbol.GetAttribute("id");
        using (var large = new Bitmap(size*supersample,size*supersample,PixelFormat.Format32bppArgb))
        using (var graphics = Graphics.FromImage(large))
        {
            graphics.Clear(Color.Transparent); graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.ScaleTransform(size*supersample/24f,size*supersample/24f);
            for (int pass = 0; pass < 2; pass++)
            using (var pen = new Pen(pass == 0 ? Color.FromArgb(235,0,0,0) : Color.White, pass == 0 ? 3.6f : 1.8f))
            {
                pen.StartCap = pen.EndCap = LineCap.Round; pen.LineJoin = LineJoin.Round;
                foreach (XmlNode node in symbol.ChildNodes)
                {
                    var element = node as XmlElement; if (element == null) continue;
                    using (var path = Shape(element)) graphics.DrawPath(pen,path);
                }
            }
            using (var small = new Bitmap(size,size,PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(small))
                {
                    g.CompositingMode = CompositingMode.SourceCopy;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.DrawImage(large,new Rectangle(0,0,size,size),0,0,large.Width,large.Height,GraphicsUnit.Pixel);
                }
                small.Save(System.IO.Path.Combine(directory,name+".png"),ImageFormat.Png);
                var bytes = new byte[size*size*4];
                for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
                {
                    Color c = small.GetPixel(x,y); int at = ((size-1-y)*size+x)*4;
                    // Unity raw textures start at the bottom row and use straight RGBA.
                    bytes[at]=c.R; bytes[at+1]=c.G; bytes[at+2]=c.B; bytes[at+3]=c.A;
                }
                File.WriteAllBytes(System.IO.Path.Combine(directory,name+".rgba"),bytes);
            }
        }
    }
}
'@
}
[xml]$art = [IO.File]::ReadAllText((Join-Path $projectRoot 'assets\map-icons.svg'))
$expectedNames = @('reward','progress','collection','key-station','key-socket','key','teammate','pin','selection')
$symbols = @($art.GetElementsByTagName('symbol'))
if ($symbols.Count -ne $expectedNames.Count) { throw 'Unexpected map icon count.' }
foreach ($name in $expectedNames) {
    $symbol = @($symbols | Where-Object { $_.GetAttribute('id') -eq $name })
    if ($symbol.Count -ne 1) { throw "Missing or duplicate icon: $name" }
    [BigWalkIconRaster]::Render($symbol[0], $outputRoot)
}
Write-Host 'Rendered 8 original map icons and the selection ring (96 px, transparent RGBA).'
