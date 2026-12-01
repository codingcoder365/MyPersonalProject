using System;

namespace LiarsDen.Presentation
{
    /// <summary>Bounded mono jitter buffer. Writer: main thread. Reader: Unity's audio thread.</summary>
    public sealed class VoicePcmBuffer
    {
        readonly object gate = new object();
        readonly float[] samples;
        readonly int prebuffer;
        int read, count;
        bool primed;

        public VoicePcmBuffer(int capacitySamples, int prebufferSamples)
        {
            if (capacitySamples < 1) throw new ArgumentOutOfRangeException(nameof(capacitySamples));
            if (prebufferSamples < 0 || prebufferSamples > capacitySamples) throw new ArgumentOutOfRangeException(nameof(prebufferSamples));
            samples = new float[capacitySamples];
            prebuffer = prebufferSamples;
        }

        public int Capacity => samples.Length;
        public int BufferedSamples { get { lock (gate) return count; } }

        /// <summary>Accept little-endian signed16 PCM; drop old audio on overflow instead of growing latency.</summary>
        public float WritePcm16(byte[] pcm, int offset, int byteCount)
        {
            if (pcm == null) throw new ArgumentNullException(nameof(pcm));
            if (offset < 0 || byteCount < 0 || offset > pcm.Length - byteCount || (byteCount & 1) != 0)
                throw new ArgumentOutOfRangeException(nameof(byteCount));
            int incoming = byteCount / 2;
            if (incoming > samples.Length)
            {
                offset += (incoming - samples.Length) * 2;
                incoming = samples.Length;
            }
            float peak = 0;
            lock (gate)
            {
                int discard = Math.Max(0, count + incoming - samples.Length);
                read = (read + discard) % samples.Length;
                count -= discard;
                int write = (read + count) % samples.Length;
                for (int i = 0; i < incoming; i++)
                {
                    int p = offset + i * 2;
                    float value = unchecked((short)(pcm[p] | pcm[p + 1] << 8)) / 32768f;
                    samples[write] = value;
                    peak = Math.Max(peak, Math.Abs(value));
                    write = (write + 1) % samples.Length;
                }
                count += incoming;
            }
            return peak;
        }

        /// <summary>Unity PCM callback: no allocations, API calls or decoding. Underruns become silence.</summary>
        public void Read(float[] destination)
        {
            if (destination == null) return;
            Array.Clear(destination, 0, destination.Length);
            lock (gate)
            {
                if (!primed)
                {
                    if (count < prebuffer || count == 0) return;
                    primed = true;
                }
                int available = Math.Min(count, destination.Length);
                for (int i = 0; i < available; i++)
                {
                    destination[i] = samples[read];
                    samples[read] = 0;
                    read = (read + 1) % samples.Length;
                }
                count -= available;
                if (count == 0) primed = false;
            }
        }

        public void Clear()
        {
            lock (gate)
            {
                Array.Clear(samples, 0, samples.Length);
                read = count = 0;
                primed = false;
            }
        }
    }
}
