using System.Text;

namespace IGL.SpeechEval;

/// <summary>Reads exactly the format the game feeds the recogniser; anything else is refused, not converted.</summary>
public static class WavFile
{
    public static short[] Read(string path)
    {
        using var reader = new BinaryReader(File.OpenRead(path));
        if (Tag(reader) != "RIFF") throw Bad("not a RIFF file");
        reader.ReadUInt32();
        if (Tag(reader) != "WAVE") throw Bad("not a WAVE file");

        var formatSeen = false;
        while (reader.BaseStream.Position + 8 <= reader.BaseStream.Length)
        {
            var id = Tag(reader);
            var size = reader.ReadUInt32();
            var next = reader.BaseStream.Position + size + (size & 1);
            if (id == "fmt ")
            {
                var format = reader.ReadUInt16();
                var channels = reader.ReadUInt16();
                var rate = reader.ReadUInt32();
                reader.ReadBytes(6);
                var bits = reader.ReadUInt16();
                // 0xFFFE is the "extensible" wrapper some editors put around plain PCM.
                if ((format != 1 && format != 0xFFFE) || channels != 1 || rate != 16000 || bits != 16)
                {
                    throw Bad($"need 16 kHz mono 16-bit PCM, got format {format}, {rate} Hz, {channels} ch, {bits} bit");
                }
                formatSeen = true;
            }
            else if (id == "data")
            {
                if (!formatSeen) throw Bad("data chunk before fmt chunk");
                var bytes = reader.ReadBytes((int)size);
                var pcm = new short[bytes.Length / 2];
                Buffer.BlockCopy(bytes, 0, pcm, 0, pcm.Length * 2);
                return pcm;
            }

            reader.BaseStream.Position = next;
        }

        throw Bad("no data chunk");
    }

    private static string Tag(BinaryReader reader) => Encoding.ASCII.GetString(reader.ReadBytes(4));

    private static InvalidDataException Bad(string why) => new(why);
}
