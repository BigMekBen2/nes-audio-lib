namespace NesAudioLib.Export;

/// <summary>
/// Shared NSF export infrastructure. Projects supply pre-built frame data (7 bytes/frame).
/// Layout:
///   File $0000-$007F : NSF header (128 bytes)
///   File $0080-$00FF : 6502 player code (128 bytes, NES $8000)
///   File $0100-$015F : APU timer lo table, 96 entries (NES $8100)
///   File $0160-$01BF : APU timer hi table, 96 entries (NES $8160)
///   File $01C0-$027F : padding to NES $8200 = file $0280
///   File $0280+      : frame data, 7 bytes/frame, terminated by 7x$FF
/// </summary>
public static class NsfExporter
{
    private const int LoadAddr     = 0x8000;
    public  const int SongDataAddr = 0x8200;

    // INIT=$8000 (27 bytes): enables APU, inits data ptr=$8200, prev-note vars=$FF
    // PLAY=$801B (188 bytes): drives Sq1, Sq2, Tri, Noise from 7-byte frame records
    // Zero page: $00/$01=data ptr, $02=prev sq1, $03=prev sq2, $04=prev tri
    // Hi-byte registers written only on note change to prevent phase-reset buzz.
    private static readonly byte[] PlayerCode = new byte[]
    {
        // ── INIT ($8000) ──────────────────────────────────────────────────
        0xA9, 0x0F, 0x8D, 0x15, 0x40,
        0xA9, 0x40, 0x8D, 0x17, 0x40,
        0xA9, 0x00, 0x85, 0x00,
        0xA9, 0x82, 0x85, 0x01,
        0xA9, 0xFF, 0x85, 0x02,
        0x85, 0x03,
        0x85, 0x04,
        0x60,

        // ── PLAY ($801B) ──────────────────────────────────────────────────
        // Square 1 (bytes 0=note, 1=vol)
        0xA0, 0x00, 0xB1, 0x00, 0xC9, 0xFF, 0xF0, 0x21,
        0xAA, 0xBD, 0x00, 0x81, 0x8D, 0x02, 0x40,
        0x8A, 0xC5, 0x02, 0xF0, 0x0A,
        0x86, 0x02, 0xBD, 0x60, 0x81, 0x29, 0x07, 0x8D, 0x03, 0x40,
        0xC8, 0xB1, 0x00, 0x09, 0x30, 0x8D, 0x00, 0x40,
        0x4C, 0x4D, 0x80,
        0xA9, 0xFF, 0x85, 0x02, 0xA9, 0x00, 0x8D, 0x00, 0x40,

        // Square 2 (bytes 2=note, 3=vol)
        0xA0, 0x02, 0xB1, 0x00, 0xC9, 0xFF, 0xF0, 0x21,
        0xAA, 0xBD, 0x00, 0x81, 0x8D, 0x06, 0x40,
        0x8A, 0xC5, 0x03, 0xF0, 0x0A,
        0x86, 0x03, 0xBD, 0x60, 0x81, 0x29, 0x07, 0x8D, 0x07, 0x40,
        0xC8, 0xB1, 0x00, 0x09, 0x30, 0x8D, 0x04, 0x40,
        0x4C, 0x7F, 0x80,
        0xA9, 0xFF, 0x85, 0x03, 0xA9, 0x00, 0x8D, 0x04, 0x40,

        // Triangle (byte 4=note, no volume)
        0xA0, 0x04, 0xB1, 0x00, 0xC9, 0xFF, 0xF0, 0x1E,
        0xAA, 0xBD, 0x00, 0x81, 0x8D, 0x0A, 0x40,
        0x8A, 0xC5, 0x04, 0xF0, 0x1B,
        0x86, 0x04, 0xBD, 0x60, 0x81, 0x29, 0x07, 0x8D, 0x0B, 0x40,
        0xA9, 0x80, 0x8D, 0x08, 0x40,
        0x4C, 0xAE, 0x80,
        0xA9, 0xFF, 0x85, 0x04, 0xA9, 0x00, 0x8D, 0x08, 0x40,

        // Noise (bytes 5=period-idx, 6=vol)
        0xA0, 0x05, 0xB1, 0x00, 0xC9, 0xFF, 0xF0, 0x10,
        0x29, 0x0F, 0x8D, 0x0E, 0x40,
        0xC8, 0xB1, 0x00, 0x09, 0x30, 0x8D, 0x0C, 0x40,
        0x4C, 0xCB, 0x80,
        0xA9, 0x00, 0x8D, 0x0C, 0x40,

        // Advance pointer by 7
        0x18, 0xA5, 0x00, 0x69, 0x07, 0x85, 0x00,
        0x90, 0x02, 0xE6, 0x01,
        0x60,
    };

    public static void Export(string name, IList<byte[]> frames, Stream output)
    {
        using var bw = new BinaryWriter(output, System.Text.Encoding.ASCII, leaveOpen: true);

        WriteHeader(bw, name);

        var code = new byte[256];
        Array.Copy(PlayerCode, code, Math.Min(PlayerCode.Length, 256));
        bw.Write(code);

        for (int n = 0; n < 96; n++) { var (lo, _) = NoteToApuTimer(n); bw.Write(lo); }
        for (int n = 0; n < 96; n++) { var (_, hi) = NoteToApuTimer(n); bw.Write(hi); }

        int padBytes = 0x0280 - (int)output.Position;
        if (padBytes > 0) bw.Write(new byte[padBytes]);

        foreach (var rec in frames)
            bw.Write(rec);

        bw.Write(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF });
    }

    public static void Export(string name, IList<byte[]> frames, string outputPath)
    {
        using var fs = new FileStream(outputPath, FileMode.Create, FileAccess.Write);
        Export(name, frames, fs);
    }

    public static (byte lo, byte hi) NoteToApuTimer(int noteIndex)
    {
        double freq = 440.0 * Math.Pow(2.0, (noteIndex - 69) / 12.0);
        int period = (int)Math.Round(1789773.0 / (16.0 * freq) - 1);
        period = Math.Clamp(period, 0, 0x7FF);
        return ((byte)(period & 0xFF), (byte)((period >> 8) & 0x07));
    }

    private static void WriteHeader(BinaryWriter bw, string name)
    {
        bw.Write(new byte[] { 0x4E, 0x45, 0x53, 0x4D, 0x1A }); // "NESM\x1A"
        bw.Write((byte)0x01);
        bw.Write((byte)0x01);
        bw.Write((byte)0x01);
        bw.Write((ushort)LoadAddr);
        bw.Write((ushort)LoadAddr);
        bw.Write((ushort)0x801B);
        WriteFixedString(bw, name, 32);
        WriteFixedString(bw, "", 32);
        WriteFixedString(bw, "", 32);
        bw.Write((ushort)16666);
        bw.Write(new byte[8]);
        bw.Write((ushort)0);
        bw.Write((byte)0x00);
        bw.Write((byte)0x00);
        bw.Write(new byte[4]);
    }

    private static void WriteFixedString(BinaryWriter bw, string s, int len)
    {
        var buf = new byte[len];
        var bytes = System.Text.Encoding.ASCII.GetBytes(s);
        Array.Copy(bytes, buf, Math.Min(bytes.Length, len));
        bw.Write(buf);
    }
}
