using System.Drawing;
using System.Drawing.Imaging;
using System.Text;

// Erzeugt src/Pomodoro.App/Assets/app.ico (PNG-in-ICO, Größen 16–256).
// Glyph: Timer-Ring (AU-Türkis) + Zeiger auf 12 Uhr (AU-Dunkelblau) –
// identisch zur Laufzeit-Tray-Darstellung, eigenständiges Funktions-Icon (kein Logo).

var outPath = args.Length > 0 ? args[0] : "app.ico";

int[] sizes = [16, 24, 32, 48, 64, 256];

var entries = new List<(int Size, byte[] Png)>();
foreach (var size in sizes)
{
    using var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
    using (var g = Graphics.FromImage(bmp))
    {
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);

        var ring = Color.FromArgb(0, 155, 184);      // AU-Türkis
        var fill = Color.FromArgb(0, 50, 67);        // AU-Dunkelblau

        float stroke = size * 0.115f;
        float inset = stroke / 2 + size * 0.02f;
        float s = size - inset * 2;
        float cx = size / 2f;
        float cy = size / 2f;

        using (var pen = new Pen(ring, stroke))
            g.DrawEllipse(pen, inset, inset, s, s);

        float handW = Math.Max(1.5f, size * 0.09f);
        using (var hand = new Pen(fill, handW)
        {
            StartCap = System.Drawing.Drawing2D.LineCap.Round,
            EndCap = System.Drawing.Drawing2D.LineCap.Round,
        })
        {
            float inner = s / 2f * 0.55f;
            g.DrawLine(hand, cx, cy - inner, cx, cy - inner * 0.05f);
        }

        float dot = Math.Max(2f, size * 0.13f);
        using var brush = new SolidBrush(fill);
        g.FillEllipse(brush, cx - dot / 2, cy - dot / 2, dot, dot);
    }

    using var ms = new MemoryStream();
    bmp.Save(ms, ImageFormat.Png);
    entries.Add((size, ms.ToArray()));
}

// ICO-Container (PNG-komprimierte Einträge, Windows 10/11-kompatibel)
var headerSize = 6 + entries.Count * 16;
var offsets = new int[entries.Count];
int offset = headerSize;
for (int i = 0; i < entries.Count; i++)
{
    offsets[i] = offset;
    offset += entries[i].Png.Length;
}

using var file = new MemoryStream();
using var writer = new BinaryWriter(file);
writer.Write((short)0);   // reserved
writer.Write((short)1);   // Typ: Icon
writer.Write((short)entries.Count);

for (int i = 0; i < entries.Count; i++)
{
    var (size, png) = entries[i];
    writer.Write((byte)(size >= 256 ? 0 : size)); // 0 = 256 px
    writer.Write((byte)(size >= 256 ? 0 : size));
    writer.Write((byte)0);   // Farbpalette
    writer.Write((byte)0);   // reserved
    writer.Write((short)1);  // Farbpläne
    writer.Write((short)32); // Bit-Tiefe
    writer.Write(png.Length);
    writer.Write(offsets[i]);
}

foreach (var (_, png) in entries)
    writer.Write(png);

Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
File.WriteAllBytes(outPath, file.ToArray());
Console.WriteLine($"Icon geschrieben: {outPath} ({new FileInfo(outPath).Length:N0} Byte)");
