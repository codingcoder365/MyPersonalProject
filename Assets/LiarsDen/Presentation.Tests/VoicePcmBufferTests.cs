using System;
using System.Threading.Tasks;
using NUnit.Framework;

namespace LiarsDen.Presentation.Tests
{
    public sealed class VoicePcmBufferTests
    {
        static byte[] Pcm(params short[] values)
        {
            var bytes = new byte[values.Length * 2];
            for (int i = 0; i < values.Length; i++) { bytes[i * 2] = (byte)values[i]; bytes[i * 2 + 1] = (byte)(values[i] >> 8); }
            return bytes;
        }

        [Test]
        public void SignedLittleEndianPcm_IsNormalizedAndOrderPreserved()
        {
            var buffer = new VoicePcmBuffer(8, 0);
            buffer.WritePcm16(Pcm(short.MinValue, 0, short.MaxValue), 0, 6);
            var result = new float[4]; buffer.Read(result);
            Assert.That(result, Is.EqualTo(new[] { -1f, 0, 32767 / 32768f, 0 }));
            Assert.That(buffer.BufferedSamples, Is.Zero);
        }

        [Test]
        public void StartupWaitsForJitterPrebuffer_WithoutConsumingSamples()
        {
            var buffer = new VoicePcmBuffer(8, 4);
            buffer.WritePcm16(Pcm(1, 2), 0, 4);
            var output = new float[2]; buffer.Read(output);
            Assert.That(output, Is.All.Zero); Assert.That(buffer.BufferedSamples, Is.EqualTo(2));
            buffer.WritePcm16(Pcm(3, 4), 0, 4); buffer.Read(output);
            Assert.That(output, Is.EqualTo(new[] { 1 / 32768f, 2 / 32768f }));
        }

        [Test]
        public void OverflowDropsOldestAudio_AndNeverGrowsLatency()
        {
            var buffer = new VoicePcmBuffer(4, 0);
            buffer.WritePcm16(Pcm(1, 2, 3), 0, 6);
            buffer.WritePcm16(Pcm(4, 5, 6), 0, 6);
            var output = new float[4]; buffer.Read(output);
            Assert.That(output, Is.EqualTo(new[] { 3 / 32768f, 4 / 32768f, 5 / 32768f, 6 / 32768f }));
            Assert.That(buffer.Capacity, Is.EqualTo(4));
        }

        [Test]
        public void OversizedPcmKeepsNewestCapacity_WithoutArrayExpansion()
        {
            var buffer = new VoicePcmBuffer(3, 0);
            buffer.WritePcm16(Pcm(1, 2, 3, 4, 5), 0, 10);
            var output = new float[3]; buffer.Read(output);
            Assert.That(output, Is.EqualTo(new[] { 3 / 32768f, 4 / 32768f, 5 / 32768f }));
        }

        [Test]
        public void UnderrunReturnsSilenceAndRebuffersBeforeNextBurst()
        {
            var buffer = new VoicePcmBuffer(8, 3);
            buffer.WritePcm16(Pcm(4, 5, 6), 0, 6);
            var output = new float[6]; buffer.Read(output);
            Assert.That(output[3], Is.Zero); Assert.That(output[5], Is.Zero);
            buffer.WritePcm16(Pcm(7), 0, 2); buffer.Read(output);
            Assert.That(output, Is.All.Zero); Assert.That(buffer.BufferedSamples, Is.EqualTo(1));
        }

        [Test]
        public void DisconnectClearRemovesAllQueuedSpeechAndPrebufferState()
        {
            var buffer = new VoicePcmBuffer(8, 3);
            buffer.WritePcm16(Pcm(100, 200, 300), 0, 6);
            buffer.Clear(); var output = new float[8]; buffer.Read(output);
            Assert.That(output, Is.All.Zero); Assert.That(buffer.BufferedSamples, Is.Zero);
            buffer.WritePcm16(Pcm(999), 0, 2); buffer.Read(output);
            Assert.That(output, Is.All.Zero);
        }

        [Test]
        public void InvalidPcmBoundsAreRejectedBeforeStateChanges()
        {
            var buffer = new VoicePcmBuffer(4, 0);
            Assert.Throws<ArgumentOutOfRangeException>(() => buffer.WritePcm16(new byte[4], 0, 3));
            Assert.Throws<ArgumentOutOfRangeException>(() => buffer.WritePcm16(new byte[4], 3, 2));
            Assert.Throws<ArgumentOutOfRangeException>(() => buffer.WritePcm16(new byte[4], -1, 2));
            Assert.That(buffer.BufferedSamples, Is.Zero);
        }

        [Test]
        public void ZeroLengthPacketDoesNotDiscardQueuedAudio()
        {
            var buffer = new VoicePcmBuffer(2, 0);
            buffer.WritePcm16(Pcm(12), 0, 2); buffer.WritePcm16(new byte[0], 0, 0);
            Assert.That(buffer.BufferedSamples, Is.EqualTo(1));
        }

        [Test]
        public void ConcurrentAudioReadAndPacketWriteStayBounded()
        {
            var buffer = new VoicePcmBuffer(256, 32); var pcm = Pcm(short.MinValue, 0, short.MaxValue);
            var writer = Task.Run(() => { for (int i = 0; i < 10000; i++) buffer.WritePcm16(pcm, 0, pcm.Length); });
            var output = new float[128];
            for (int i = 0; i < 1000; i++)
            {
                buffer.Read(output);
                foreach (float value in output) Assert.That(value, Is.InRange(-1f, 1f));
            }
            Assert.That(writer.Wait(2000), Is.True);
            Assert.That(buffer.BufferedSamples, Is.InRange(0, buffer.Capacity));
        }

        [Test]
        public void AudioCallbackAllocatesNothingAfterWarmup()
        {
            var buffer = new VoicePcmBuffer(512, 32); var output = new float[128];
            for (int i = 0; i < 10; i++) buffer.Read(output);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++) buffer.Read(output);
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        }
    }
}
