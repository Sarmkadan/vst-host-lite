using System;
using Xunit;

namespace VstHostLite.Native.Tests;

/// <summary>
/// Unit tests for <see cref="SampleRateConverter"/> covering rate validation, equal-rate copying,
/// linear-interpolation upsampling and output length rounding.
/// </summary>
public class SampleRateConverterTests
{
    [Theory]
    [InlineData(0, 44100)]
    [InlineData(-44100, 44100)]
    [InlineData(44100, 0)]
    [InlineData(44100, -48000)]
    public void Convert_WithZeroOrNegativeRate_ThrowsArgumentOutOfRangeException(int inputRate, int outputRate)
    {
        // Arrange
        float[] input = { 0f, 0.5f, 1f };

        // Act & Assert
        Assert.Throws<ArgumentOutOfRangeException>(() => SampleRateConverter.Convert(input, inputRate, outputRate));
    }

    [Fact]
    public void Convert_WithEqualRates_ReturnsDistinctArrayWithSameSamples()
    {
        // Arrange
        float[] input = { 0.25f, -0.5f, 0.75f };

        // Act
        float[] result = SampleRateConverter.Convert(input, 44100, 44100);

        // Assert
        Assert.NotSame(input, result);
        Assert.Equal(input, result);
    }

    [Fact]
    public void Convert_WithEqualRates_MutatingResultDoesNotChangeInput()
    {
        // Arrange
        float[] input = { 0.25f, -0.5f, 0.75f };

        // Act
        float[] result = SampleRateConverter.Convert(input, 44100, 44100);
        result[0] = 1f;

        // Assert
        Assert.Equal(0.25f, input[0]);
    }

    [Fact]
    public void Convert_UpsamplingRampByTwo_ProducesLinearlyInterpolatedValues()
    {
        // Arrange
        float[] input = { 0f, 1f, 2f, 3f };

        // Act
        float[] result = SampleRateConverter.Convert(input, 22050, 44100);

        // Assert
        float[] expected = { 0f, 0.5f, 1f, 1.5f, 2f, 2.5f, 3f, 3f };
        Assert.Equal(expected, result);
    }

    [Fact]
    public void Convert_DownsamplingWithFractionalLength_RoundsToNearestSample()
    {
        // Arrange: 10 * 44100 / 48000 = 9.1875 -> 9
        float[] input = new float[10];

        // Act
        float[] result = SampleRateConverter.Convert(input, 48000, 44100);

        // Assert
        Assert.Equal(9, result.Length);
    }

    [Fact]
    public void Convert_DownsamplingWithLengthAboveHalfway_RoundsUp()
    {
        // Arrange: 10 * 16000 / 48000 = 3.33 -> 3 (rounds down), while 10 * 48000 / 44100 = 10.88 -> 11 (rounds up)
        float[] input = new float[10];

        // Act
        float[] down = SampleRateConverter.Convert(input, 48000, 16000);
        float[] up = SampleRateConverter.Convert(input, 44100, 48000);

        // Assert
        Assert.Equal(3, down.Length);
        Assert.Equal(11, up.Length);
    }

    [Fact]
    public void Convert_WhenResultLengthExceedsArrayLimit_ThrowsOverflowException()
    {
        // Arrange: 3 * int.MaxValue / 1 is far beyond the maximum array length; nothing is allocated.
        float[] input = new float[3];

        // Act & Assert
        Assert.Throws<OverflowException>(() => SampleRateConverter.Convert(input, 1, int.MaxValue));
    }
}
