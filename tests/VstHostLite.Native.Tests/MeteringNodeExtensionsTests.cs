using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Xunit;
using VstHostLite.Native;

namespace VstHostLite.Native.Tests;

public class MeteringNodeExtensionsTests
{
    // Builds a MeteringNode whose current metering reports exactly the given per-channel peaks
    // and RMS values. Peak and RMS are not independently settable through the public API, so the
    // node's private state is set directly. With one sample per channel the RMS equals sqrt(r * r),
    // which round-trips to r exactly.
    private static MeteringNode CreateNode(float[] peak, float[] rms)
    {
        var node = new MeteringNode(1);
        SetField(node, "_channelCount", rms.Length);
        SetField(node, "_peak", (float[])peak.Clone());
        SetField(node, "_sumSquares", rms.Select(r => (double)r * r).ToArray());
        SetField(node, "_sampleCount", rms.Length == 0 ? 0L : 1L);
        return node;
    }

    private static void SetField(MeteringNode node, string name, object value)
    {
        var field = typeof(MeteringNode).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException($"Field '{name}' not found on MeteringNode.");
        field.SetValue(node, value);
    }

    [Fact]
    public void GetPeakLevel_HappyPath_ReturnsMaximumPeak()
    {
        var node = CreateNode(new[] { 0.2f, 0.9f, 0.5f }, new[] { 0.1f, 0.2f, 0.3f });
        var result = node.GetPeakLevel();
        Assert.Equal(0.9f, result);
    }

    [Fact]
    public void GetPeakLevel_EmptyPeak_ReturnsZero()
    {
        var node = CreateNode(Array.Empty<float>(), new[] { 0.1f });
        var result = node.GetPeakLevel();
        Assert.Equal(0.0f, result);
    }

    [Fact]
    public void GetRmsLevel_HappyPath_ReturnsMaximumRms()
    {
        var node = CreateNode(new[] { 0.2f, 0.9f }, new[] { 0.1f, 0.4f });
        var result = node.GetRmsLevel();
        Assert.Equal(0.4f, result);
    }

    [Fact]
    public void GetRmsLevel_EmptyRms_ReturnsZero()
    {
        var node = CreateNode(new[] { 0.2f }, Array.Empty<float>());
        var result = node.GetRmsLevel();
        Assert.Equal(0.0f, result);
    }

    [Fact]
    public void GetChannelMetering_HappyPath_ReturnsAllChannels()
    {
        var node = CreateNode(new[] { 0.2f, 0.9f }, new[] { 0.1f, 0.3f });
        var result = node.GetChannelMetering().ToList();

        Assert.Equal(2, result.Count);
        Assert.Equal((0, 0.2f, 0.1f), result[0]);
        Assert.Equal((1, 0.9f, 0.3f), result[1]);
    }

    [Fact]
    public void GetChannelMetering_MismatchedLengths_UsesMinimumLength()
    {
        var node = CreateNode(new[] { 0.5f, 0.6f, 0.7f }, new[] { 0.1f, 0.2f });
        var result = node.GetChannelMetering().ToList();

        // Only two channels because RMS array is shorter.
        Assert.Equal(2, result.Count);
        Assert.Equal((0, 0.5f, 0.1f), result[0]);
        Assert.Equal((1, 0.6f, 0.2f), result[1]);
    }

    [Fact]
    public void GetPeakChannel_HappyPath_ReturnsHighestPeak()
    {
        var node = CreateNode(new[] { 0.2f, 0.9f, 0.5f }, new[] { 0.1f, 0.2f, 0.3f });
        var (index, peak) = node.GetPeakChannel();

        Assert.Equal(1, index);
        Assert.Equal(0.9f, peak);
    }

    [Fact]
    public void GetPeakChannel_NoChannels_ReturnsMinusOneZero()
    {
        var node = CreateNode(Array.Empty<float>(), Array.Empty<float>());
        var (index, peak) = node.GetPeakChannel();

        Assert.Equal(-1, index);
        Assert.Equal(0.0f, peak);
    }

    [Fact]
    public void GetPeakLevel_NullNode_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => ((MeteringNode)null!).GetPeakLevel());
    }

    [Fact]
    public void GetRmsLevel_NullNode_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => ((MeteringNode)null!).GetRmsLevel());
    }

    [Fact]
    public void GetChannelMetering_NullNode_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => ((MeteringNode)null!).GetChannelMetering());
    }

    [Fact]
    public void GetPeakChannel_NullNode_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => ((MeteringNode)null!).GetPeakChannel());
    }
}
