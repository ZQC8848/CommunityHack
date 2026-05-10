using System.IO;
using UnityEngine;

/// <summary>
/// Builds a valid PCM WAV file from a Unity AudioClip.
/// Uses PcmEncoder to convert float samples to 16-bit PCM, then wraps them
/// in the standard RIFF/WAV header that any audio server will accept.
/// </summary>
public static class WavEncoder
{
    /// <summary>
    /// 从已提取的 float[] 编码 WAV，可在后台线程安全调用（不依赖 AudioClip）。
    /// </summary>
    public static byte[] EncodeFromSamples(float[] raw, int channels, int frequency, int sampleCount)
    {
        float[] mono = raw;
        if (channels > 1)
        {
            mono = new float[sampleCount];
            for (int i = 0; i < sampleCount; i++)
            {
                float sum = 0f;
                for (int c = 0; c < channels; c++)
                    sum += raw[i * channels + c];
                mono[i] = sum / channels;
            }
        }

        return BuildWav(mono, frequency);
    }

    /// <summary>
    /// Encode an AudioClip into a WAV byte array ready for HTTP upload.
    /// Must be called on the main thread (uses clip.GetData).
    /// </summary>
    public static byte[] Encode(AudioClip clip, int sampleCount = 0)
    {
        if (sampleCount <= 0 || sampleCount > clip.samples)
            sampleCount = clip.samples;

        float[] raw = new float[sampleCount * clip.channels];
        clip.GetData(raw, 0);

        return EncodeFromSamples(raw, clip.channels, clip.frequency, sampleCount);
    }

    static byte[] BuildWav(float[] mono, int sampleRate)
    {
        byte[] pcmBytes   = PcmEncoder.Encode(mono);

        using var stream  = new MemoryStream();
        using var writer  = new BinaryWriter(stream);

        int bitsPerSample = 16;
        int byteRate      = sampleRate * bitsPerSample / 8;
        int blockAlign    = bitsPerSample / 8;
        int dataSize      = pcmBytes.Length;
        int riffSize      = 36 + dataSize;

        // RIFF chunk
        writer.Write(new[] { 'R', 'I', 'F', 'F' });
        writer.Write(riffSize);
        writer.Write(new[] { 'W', 'A', 'V', 'E' });

        // fmt sub-chunk
        writer.Write(new[] { 'f', 'm', 't', ' ' });
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(sampleRate);
        writer.Write(byteRate);
        writer.Write((short)blockAlign);
        writer.Write((short)bitsPerSample);

        // data sub-chunk
        writer.Write(new[] { 'd', 'a', 't', 'a' });
        writer.Write(dataSize);
        writer.Write(pcmBytes);

        return stream.ToArray();
    }
}
