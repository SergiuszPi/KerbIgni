using System.IO.Compression;

// Запись PNG без сторонних пакетов: 8 бит, цветовой тип 6 (RGBA) или 0 (серый).
static class Png
{
    public static void WriteRgba(string path, int w, int h, byte[] rgba) => Write(path, w, h, rgba, 6, 4);

    public static void WriteGray(string path, int w, int h, byte[] gray) => Write(path, w, h, gray, 0, 1);

    static void Write(string path, int w, int h, byte[] data, byte colorType, int bpp)
    {
        using var raw = new MemoryStream();
        using (var z = new ZLibStream(raw, CompressionLevel.Optimal, true))
        {
            var row = new byte[w * bpp + 1];
            for (int y = 0; y < h; y++)
            {
                row[0] = 0; // фильтра нет
                Buffer.BlockCopy(data, y * w * bpp, row, 1, w * bpp);
                z.Write(row, 0, row.Length);
            }
        }

        using var fs = File.Create(path);
        fs.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        var ihdr = new byte[13];
        BE(ihdr, 0, w); BE(ihdr, 4, h);
        ihdr[8] = 8; ihdr[9] = colorType;
        Chunk(fs, "IHDR", ihdr);
        Chunk(fs, "IDAT", raw.ToArray());
        Chunk(fs, "IEND", Array.Empty<byte>());
    }

    static void BE(byte[] b, int o, int v)
    {
        b[o] = (byte)(v >> 24); b[o + 1] = (byte)(v >> 16); b[o + 2] = (byte)(v >> 8); b[o + 3] = (byte)v;
    }

    static void Chunk(Stream s, string type, byte[] body)
    {
        var len = new byte[4]; BE(len, 0, body.Length);
        s.Write(len);
        var t = System.Text.Encoding.ASCII.GetBytes(type);
        s.Write(t); s.Write(body);
        uint crc = Crc(t, 0xFFFFFFFF);
        crc = Crc(body, crc) ^ 0xFFFFFFFF;
        var c = new byte[4]; BE(c, 0, (int)crc);
        s.Write(c);
    }

    static readonly uint[] Table = MakeTable();

    static uint[] MakeTable()
    {
        var t = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            uint c = n;
            for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
            t[n] = c;
        }
        return t;
    }

    static uint Crc(byte[] b, uint crc)
    {
        foreach (var x in b) crc = Table[(crc ^ x) & 0xFF] ^ (crc >> 8);
        return crc;
    }
}
