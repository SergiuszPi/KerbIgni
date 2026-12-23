using System.IO.Compression;

// Чтение карт PNG: 8 бит, серый или RGBA. Других генератор карт не пишет.
sealed class PngMap
{
    public int Width, Height, Channels;
    public byte[] Data;

    public static PngMap Read(string path)
    {
        byte[] f = File.ReadAllBytes(path);
        int BE(int o) => f[o] << 24 | f[o + 1] << 16 | f[o + 2] << 8 | f[o + 3];
        if (f.Length < 33 || f[0] != 137 || f[1] != 80) throw new Exception(Path.GetFileName(path) + ": это не PNG");
        var map = new PngMap { Width = BE(16), Height = BE(20), Channels = f[25] == 6 ? 4 : f[25] == 2 ? 3 : 1 };
        if (f[24] != 8 || f[28] != 0 || f[25] != 0 && f[25] != 2 && f[25] != 6)
            throw new Exception(Path.GetFileName(path) + ": нужен PNG 8 бит, серый, RGB или RGBA, без чересстрочности");
        using var packed = new MemoryStream();
        for (int o = 8; o + 12 <= f.Length; o += 12 + BE(o))
            if (f[o + 4] == 'I' && f[o + 5] == 'D') packed.Write(f, o + 8, BE(o));
        packed.Position = 0;

        int c = map.Channels, stride = map.Width * c;
        map.Data = new byte[stride * map.Height];
        var row = new byte[stride + 1];
        using var z = new ZLibStream(packed, CompressionMode.Decompress);
        for (int y = 0; y < map.Height; y++)
        {
            z.ReadExactly(row);
            int at = y * stride;
            for (int i = 0; i < stride; i++)
            {
                int a = i >= c ? map.Data[at + i - c] : 0, b = y > 0 ? map.Data[at + i - stride] : 0;
                int d = i >= c && y > 0 ? map.Data[at + i - stride - c] : 0;
                int add = row[0] switch { 0 => 0, 1 => a, 2 => b, 3 => (a + b) / 2, _ => Paeth(a, b, d) };
                map.Data[at + i] = (byte)(row[i + 1] + add);
            }
        }
        return map;
    }

    static int Paeth(int a, int b, int c)
    {
        int pa = Math.Abs(b - c), pb = Math.Abs(a - c), pc = Math.Abs(a + b - 2 * c);
        return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
    }

    public int Rgb(int x, int y)
    {
        int i = (y * Width + x) * Channels;
        return Channels == 1 ? Data[i] * 0x10101 : Data[i] << 16 | Data[i + 1] << 8 | Data[i + 2];
    }
}
