using UnityEngine;

/// <summary>
/// Mirrors float_to_pcm16() from stt_client.py.
/// Converts Unity float samples (range -1..1) to signed 16-bit PCM bytes (little-endian).
/// </summary>
public static class PcmEncoder
{
    /// <summary>
    /// Convert a float[] from AudioClip.GetData() into raw PCM16 bytes.
    /// </summary>
    public static byte[] Encode(float[] samples)
    {
        byte[] pcm = new byte[samples.Length * 2];
        for (int i = 0; i < samples.Length; i++)
        {
            float clamped = Mathf.Clamp(samples[i], -1f, 1f);
            short s = (short)(clamped * 32767f);
            pcm[i * 2]     = (byte)(s & 0xFF);
            pcm[i * 2 + 1] = (byte)((s >> 8) & 0xFF);
        }
        return pcm;
    }
}
