using System;

namespace VstHostLite.Native;

public static class SampleRateConverter
{
    /// <summary>
    /// Resamples audio from <paramref name="inputRate"/> to <paramref name="outputRate"/> using
    /// linear interpolation. Always returns a new array, including when the rates are equal.
    /// </summary>
    /// <param name="input">Samples to resample; not modified.</param>
    /// <param name="inputRate">Sample rate of <paramref name="input"/> in Hz; must be positive.</param>
    /// <param name="outputRate">Target sample rate in Hz; must be positive.</param>
    /// <returns>The resampled samples; empty when <paramref name="input"/> is empty.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="input"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="inputRate"/> or <paramref name="outputRate"/> is zero or negative.</exception>
    /// <exception cref="OverflowException">The resampled length exceeds the maximum array length.</exception>
    public static float[] Convert(float[] input, int inputRate, int outputRate)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(inputRate);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(outputRate);

        if (input.Length == 0)
        {
            return new float[0];
        }

        if (inputRate == outputRate)
        {
            return input.ToArray();
        }

        // Product of two ints is computed in long so it cannot overflow; the final length is range-checked.
        long scaledLength = checked((long)input.Length * outputRate);
        double roundedLength = Math.Round((double)scaledLength / inputRate);
        if (roundedLength > int.MaxValue)
        {
            throw new OverflowException(
                $"Resampling {input.Length} samples from {inputRate} Hz to {outputRate} Hz " +
                $"produces more than {int.MaxValue} samples.");
        }

        int outputLength = (int)roundedLength;
        float[] output = new float[outputLength];

        for (int i = 0; i < outputLength; i++)
        {
            double position = (double)i * inputRate / outputRate;
            int index = (int)position;
            double fraction = position - index;

            if (index >= input.Length - 1)
            {
                output[i] = input[input.Length - 1];
            }
            else
            {
                output[i] = input[index] + (float)fraction * (input[index + 1] - input[index]);
            }
        }

        return output;
    }
}
