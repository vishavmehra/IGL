using IGL.Game.Speech.Engine;

namespace IGL.Voice.Tests;

public class ReplayAudioBufferTests
{
    private const double TenSamples = 10.0 / 16000;

    private static short[] Fill(int count, short value)
    {
        var pcm = new short[count];
        Array.Fill(pcm, value);
        return pcm;
    }

    private static void Record(ReplayAudioBuffer buffer, int utterance, short[] pcm)
    {
        buffer.Open(utterance);
        buffer.Append(pcm);
        buffer.Close();
    }

    [Fact]
    public void Copy_returns_each_utterance_by_number_as_a_copy()
    {
        var buffer = new ReplayAudioBuffer(TenSamples);
        buffer.Open(7);
        buffer.Append(Fill(2, 1));
        buffer.Append(Fill(1, 2));
        buffer.Close();
        Record(buffer, 9, Fill(2, 3));

        buffer.Copy(7)![0] = 99;

        Assert.Equal(new short[] { 1, 1, 2 }, buffer.Copy(7));
        Assert.Equal(new short[] { 3, 3 }, buffer.Copy(9));
        Assert.Null(buffer.Copy(8));
    }

    [Fact]
    public void Append_without_open_is_ignored()
    {
        var buffer = new ReplayAudioBuffer(TenSamples);
        buffer.Append(Fill(3, 5));
        Record(buffer, 1, Fill(2, 1));
        buffer.Append(Fill(3, 5));

        Assert.Equal(new short[] { 1, 1 }, buffer.Copy(1));
        Assert.Equal(2, buffer.Storage.ToArray().Count(s => s != 0));
    }

    [Fact]
    public void Full_buffer_drops_oldest_whole_utterances_and_leaves_no_remains()
    {
        var buffer = new ReplayAudioBuffer(TenSamples);
        Record(buffer, 1, Fill(4, 1));
        Record(buffer, 2, Fill(4, 2));
        Record(buffer, 3, Fill(3, 3));

        Assert.Null(buffer.Copy(1));
        Assert.Equal(Fill(4, 2), buffer.Copy(2));
        Assert.Equal(Fill(3, 3), buffer.Copy(3));
        Assert.Equal(new short[] { 2, 2, 2, 2, 3, 3, 3, 0, 0, 0 }, buffer.Storage.ToArray());
    }

    [Fact]
    public void Too_long_utterance_keeps_its_start()
    {
        var buffer = new ReplayAudioBuffer(TenSamples);
        Record(buffer, 1, Fill(4, 9));
        buffer.Open(2);
        buffer.Append(Enumerable.Range(1, 8).Select(i => (short)i).ToArray());
        buffer.Append(Enumerable.Range(9, 8).Select(i => (short)i).ToArray());

        Assert.Null(buffer.Copy(1));
        Assert.Equal(Enumerable.Range(1, 10).Select(i => (short)i), buffer.Copy(2)!);
    }

    [Fact]
    public void Clear_zeroes_the_backing_array_and_forgets_the_numbers()
    {
        var buffer = new ReplayAudioBuffer(TenSamples);
        buffer.Open(1);
        buffer.Append(Fill(10, 1234));

        buffer.Clear();
        buffer.Append(Fill(3, 5)); // the open utterance is gone with the rest

        Assert.Equal(new short[10], buffer.Storage.ToArray());
        Assert.Null(buffer.Copy(1));
    }
}
