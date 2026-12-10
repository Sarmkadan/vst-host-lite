using System;
using System.Collections.Generic;

namespace VstHostLite.Native
{
    /// <summary>
    /// Provides extension methods for <see cref="AudioBuffer"/> operations.
    /// </summary>
    public static class AudioBufferExtensions
    {
        /// <summary>
        /// Creates a new audio buffer with the same dimensions and copies the data from this buffer.
        /// </summary>
        /// <param name="buffer">The source audio buffer.</param>
        /// <returns>A new audio buffer with identical data.</returns>
        /// <exception cref="ArgumentNullException">Thrown when buffer is null.</exception>
        public static AudioBuffer Clone(this AudioBuffer buffer)
        {
            ArgumentNullException.ThrowIfNull(buffer);

            var clone = AudioBuffer.Create(buffer.Channels, buffer.Frames);
            clone.CopyFrom(buffer);
            return clone;
        }

        /// <summary>
        /// Copies data from a source buffer to a specific channel and frame offset in this buffer.
        /// </summary>
        /// <param name="source">The source audio buffer to copy from.</param>
        /// <param name="targetChannel">The target channel index in this buffer.</param>
        /// <param name="targetFrameOffset">The starting frame offset in this buffer.</param>
        /// <exception cref="ArgumentNullException">Thrown when source is null.</exception>
        /// <exception cref="ArgumentException">Thrown when source has different number of channels or when target parameters are out of range.</exception>
        public static void CopyToChannel(this AudioBuffer buffer, AudioBuffer source, int targetChannel, int targetFrameOffset = 0)
        {
            ArgumentNullException.ThrowIfNull(buffer);
            ArgumentNullException.ThrowIfNull(source);

            if (targetChannel < 0 || targetChannel >= buffer.Channels)
                throw new ArgumentException($"Target channel {targetChannel} is out of range [0, {buffer.Channels - 1}]", nameof(targetChannel));

            if (targetFrameOffset < 0 || targetFrameOffset >= buffer.Frames)
                throw new ArgumentException($"Target frame offset {targetFrameOffset} is out of range [0, {buffer.Frames - 1}]", nameof(targetFrameOffset));

            if (source.Channels != 1)
                throw new ArgumentException("Source buffer must have exactly one channel", nameof(source));

            int availableFrames = buffer.Frames - targetFrameOffset;
            int framesToCopy = Math.Min(source.Frames, availableFrames);

            Span<float> bufferSpan = buffer.AsSpan();
            ReadOnlySpan<float> sourceSpan = source.AsSpan();
            int channels = buffer.Channels;

            for (int i = 0; i < framesToCopy; i++)
            {
                bufferSpan[(targetFrameOffset + i) * channels + targetChannel] = sourceSpan[i];
            }
        }

        public static void CopyToChannel(this Span<float> buffer, int channels, ReadOnlySpan<float> source, int targetChannel, int targetFrameOffset = 0)
        {
            int frames = buffer.Length / channels;
            int availableFrames = frames - targetFrameOffset;
            int framesToCopy = Math.Min(source.Length, availableFrames);

            for (int i = 0; i < framesToCopy; i++)
            {
                buffer[(targetFrameOffset + i) * channels + targetChannel] = source[i];
            }
        }

        public static void MixWith(this Span<float> buffer, ReadOnlySpan<float> other, float mixFactor = 1.0f)
        {
            for (int i = 0; i < buffer.Length; i++)
            {
                buffer[i] += other[i] * mixFactor;
            }
        }

        /// <summary>
        /// Gets an enumerator to iterate through each channel's data as a separate buffer.
        /// </summary>
        /// <param name="buffer">The audio buffer to iterate over.</param>
        /// <returns>An enumerable of single-channel audio buffers.</returns>
        /// <exception cref="ArgumentNullException">Thrown when buffer is null.</exception>
        public static IEnumerable<AudioBuffer> GetChannelBuffers(this AudioBuffer buffer)
        {
            ArgumentNullException.ThrowIfNull(buffer);

            for (int channel = 0; channel < buffer.Channels; channel++)
            {
                var channelBuffer = AudioBuffer.Create(1, buffer.Frames);
                for (int frame = 0; frame < buffer.Frames; frame++)
                {
                    channelBuffer[0, frame] = buffer[channel, frame];
                }
                yield return channelBuffer;
            }
        }

        /// <summary>
        /// Mixes this audio buffer with another buffer by adding their samples.
        /// </summary>
        /// <param name="buffer">The target audio buffer.</param>
        /// <param name="other">The audio buffer to mix with.</param>
        /// <param name="mixFactor">The factor to multiply the other buffer's samples by before adding (0.0 to 1.0).</param>
        /// <exception cref="ArgumentNullException">Thrown when buffer or other is null.</exception>
        /// <exception cref="ArgumentException">Thrown when buffers have different dimensions.</exception>
        public static void MixWith(this AudioBuffer buffer, AudioBuffer other, float mixFactor = 1.0f)
        {
            ArgumentNullException.ThrowIfNull(buffer);
            ArgumentNullException.ThrowIfNull(other);

            if (buffer.Channels != other.Channels || buffer.Frames != other.Frames)
                throw new ArgumentException("AudioBuffer dimensions must match for mixing", nameof(other));

            if (mixFactor < 0.0f || mixFactor > 1.0f)
                throw new ArgumentException("Mix factor must be between 0.0 and 1.0", nameof(mixFactor));

            Span<float> thisSpan = buffer.AsSpan();
            ReadOnlySpan<float> otherSpan = other.AsSpan();

            for (int i = 0; i < thisSpan.Length; i++)
            {
                thisSpan[i] += otherSpan[i] * mixFactor;
            }
        }

        /// <summary>
        /// Converts a multi-channel audio buffer to a mono buffer by averaging the channels.
        /// </summary>
        /// <param name="buffer">The source audio buffer.</param>
        /// <returns>A new mono audio buffer with averaged channel data.</returns>
        /// <exception cref="ArgumentNullException">Thrown when buffer is null.</exception>
        public static AudioBuffer ToMono(this AudioBuffer buffer)
        {
            ArgumentNullException.ThrowIfNull(buffer);

            var monoBuffer = AudioBuffer.Create(1, buffer.Frames);
            Span<float> monoSpan = monoBuffer.AsSpan();
            ReadOnlySpan<float> bufferSpan = buffer.AsSpan();

            for (int frame = 0; frame < buffer.Frames; frame++)
            {
                float sum = 0.0f;
                for (int channel = 0; channel < buffer.Channels; channel++)
                {
                    sum += bufferSpan[frame * buffer.Channels + channel];
                }
                monoSpan[frame] = sum / buffer.Channels;
            }

            return monoBuffer;
        }

        /// <summary>
        /// Copies a specific channel from the audio buffer to a target span.
        /// </summary>
        /// <param name="buffer">The source audio buffer.</param>
        /// <param name="channel">The channel index to copy from.</param>
        /// <param name="target">The target span to copy the channel data to.</param>
        /// <exception cref="ArgumentNullException">Thrown when buffer is null.</exception>
        /// <exception cref="ArgumentException">Thrown when channel is out of range or target span is too small.</exception>
        public static void CopyChannel(this AudioBuffer buffer, int channel, Span<float> target)
        {
            ArgumentNullException.ThrowIfNull(buffer);

            if (channel < 0 || channel >= buffer.Channels)
                throw new ArgumentException($"Channel {channel} is out of range [0, {buffer.Channels - 1}]", nameof(channel));

            if (target.Length < buffer.Frames)
                throw new ArgumentException("Target span is too small to hold the channel data", nameof(target));

            ReadOnlySpan<float> bufferSpan = buffer.AsSpan();
            for (int frame = 0; frame < buffer.Frames; frame++)
            {
                target[frame] = bufferSpan[frame * buffer.Channels + channel];
            }
        }

        /// <summary>
        /// Applies a gain factor to all samples in the audio buffer.
        /// </summary>
        /// <param name="buffer">The audio buffer to apply gain to.</param>
        /// <param name="gain">The gain factor to apply (0.0 to 1.0).</param>
        /// <exception cref="ArgumentNullException">Thrown when buffer is null.</exception>
        /// <exception cref="ArgumentException">Thrown when gain is outside the valid range.</exception>
        public static void ApplyGain(this AudioBuffer buffer, float gain)
        {
            ArgumentNullException.ThrowIfNull(buffer);

            if (gain < 0.0f || gain > 1.0f)
                throw new ArgumentException("Gain factor must be between 0.0 and 1.0", nameof(gain));

            Span<float> bufferSpan = buffer.AsSpan();
            for (int i = 0; i < bufferSpan.Length; i++)
            {
                bufferSpan[i] *= gain;
            }
        }

        /// <summary>
        /// Calculates the duration of the audio buffer in seconds.
        /// </summary>
        /// <param name="buffer">The audio buffer to calculate duration for.</param>
        /// <param name="sampleRate">The sample rate in Hz.</param>
        /// <returns>The duration in seconds.</returns>
        /// <exception cref="ArgumentNullException">Thrown when buffer is null.</exception>
        /// <exception cref="ArgumentException">Thrown when sampleRate is not positive.</exception>
        public static double Duration(this AudioBuffer buffer, int sampleRate)
        {
            ArgumentNullException.ThrowIfNull(buffer);

            if (sampleRate <= 0)
                throw new ArgumentException("Sample rate must be positive", nameof(sampleRate));

            return (double)buffer.Frames / sampleRate;
        }
    }
}
