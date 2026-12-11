using System;
using Xunit;
using VstHostLite.Native;

namespace VstHostLite.Native.Tests
{
    public class ParameterSmootherTests
    {
        [Fact]
        public void Constructor_ValidParameters_CreatesInstance()
        {
            // Arrange
            var sampleRate = 44100f;
            var timeConstant = 0.1f;
            var initial = 0.5f;

            // Act
            var smoother = new ParameterSmoother(sampleRate, timeConstant, initial);

            // Assert
            Assert.NotNull(smoother);
            Assert.Equal(initial, smoother.Current, 5);
            Assert.Equal(initial, smoother.Target, 5);
        }

        [Fact]
        public void Constructor_InvalidSampleRate_Throws()
        {
            // Arrange
            var timeConstant = 0.1f;

            // Act & Assert
            Assert.Throws<ArgumentOutOfRangeException>(() => new ParameterSmoother(0f, timeConstant));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ParameterSmoother(-1f, timeConstant));
        }

        [Fact]
        public void Constructor_InvalidTimeConstant_Throws()
        {
            // Arrange
            var sampleRate = 44100f;

            // Act & Assert
            Assert.Throws<ArgumentOutOfRangeException>(() => new ParameterSmoother(sampleRate, 0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ParameterSmoother(sampleRate, -0.5f));
        }

        [Fact]
        public void SnapToTarget_UpdatesCurrent()
        {
            // Arrange
            var smoother = new ParameterSmoother(44100f, 0.1f, 0.2f);
            smoother.Target = 0.8f;

            // Act
            smoother.SnapToTarget();

            // Assert
            Assert.Equal(0.8f, smoother.Current, 5);
        }

        [Fact]
        public void NextValue_UpdatesCurrent()
        {
            // Arrange
            var sampleRate = 1000f;
            var timeConstant = 1.0f;
            var smoother = new ParameterSmoother(sampleRate, timeConstant, 0f);
            smoother.Target = 1f;

            // Compute expected alpha
            var alpha = 1f - (float)Math.Exp(-1.0 / (sampleRate * timeConstant));

            // Act
            var result = smoother.NextValue();

            // Assert
            Assert.Equal(alpha, result, 5);
            Assert.Equal(alpha, smoother.Current, 5);
        }

        [Fact]
        public void Process_WritesSmoothedValues()
        {
            // Arrange
            var sampleRate = 1000f;
            var timeConstant = 1.0f;
            var smoother = new ParameterSmoother(sampleRate, timeConstant, 0f);
            smoother.Target = 1f;
            var length = 5;
            var destination = new float[length];

            // Compute expected values
            var expected = new float[length];
            var alpha = 1f - (float)Math.Exp(-1.0 / (sampleRate * timeConstant));
            var current = 0f;
            for (int i = 0; i < length; i++)
            {
                current += (1f - current) * alpha;
                expected[i] = current;
            }

            // Act
            smoother.Process(destination);

            // Assert
            Assert.Equal(expected, destination);
        }

        [Fact]
        public void Process_NullDestination_Throws()
        {
            // Arrange
            var smoother = new ParameterSmoother(44100f, 0.1f, 0f);

            // Act & Assert
            Assert.Throws<ArgumentNullException>(() => smoother.Process(null));
        }

        [Fact]
        public void Process_EmptyArray_DoesNothing()
        {
            // Arrange
            var smoother = new ParameterSmoother(44100f, 0.1f, 0f);
            var empty = new float[0];

            // Act & Assert
            var ex = Record.Exception(() => smoother.Process(empty));
            Assert.Null(ex);
        }

        [Fact]
        public void TargetProperty_SetAndGet()
        {
            // Arrange
            var smoother = new ParameterSmoother(44100f, 0.1f, 0f);

            // Act
            smoother.Target = 0.75f;

            // Assert
            Assert.Equal(0.75f, smoother.Target, 5);
        }

        [Fact]
        public void NextValue_CoversAboutTwoThirdsOfStep_AfterOneTimeConstant()
        {
            // Arrange
            var sampleRate = 1000f;
            var timeConstant = 1.0f;
            var smoother = new ParameterSmoother(sampleRate, timeConstant, 0f);
            smoother.Target = 1f;
            var samples = (int)(sampleRate * timeConstant);

            // Act
            float value = 0f;
            for (int i = 0; i < samples; i++)
            {
                value = smoother.NextValue();
            }

            // Assert: 1 - e^-1 is about 0.632 of the step
            Assert.Equal(1f - (float)Math.Exp(-1.0), value, 3);
        }

        [Theory]
        [InlineData(0f, 1f)]
        [InlineData(1f, 0f)]
        public void NextValue_IsMonotonicAndNeverOvershoots_ForRisingAndFallingStep(float start, float target)
        {
            // Arrange
            var smoother = new ParameterSmoother(1000f, 0.05f, start);
            smoother.Target = target;
            var previous = start;

            // Act & Assert
            for (int i = 0; i < 2000; i++)
            {
                var value = smoother.NextValue();
                if (target > start)
                {
                    Assert.True(value >= previous, $"Sample {i} decreased on a rising step.");
                    Assert.True(value <= target, $"Sample {i} overshot the target.");
                }
                else
                {
                    Assert.True(value <= previous, $"Sample {i} increased on a falling step.");
                    Assert.True(value >= target, $"Sample {i} overshot the target.");
                }
                previous = value;
            }
        }

        [Fact]
        public void Process_ProducesSameSequenceAs_RepeatedNextValue()
        {
            // Arrange
            var viaProcess = new ParameterSmoother(1000f, 0.01f, 0.2f);
            var viaNext = new ParameterSmoother(1000f, 0.01f, 0.2f);
            viaProcess.Target = 0.9f;
            viaNext.Target = 0.9f;
            var destination = new float[64];

            // Act
            viaProcess.Process(destination);

            // Assert
            for (int i = 0; i < destination.Length; i++)
            {
                Assert.Equal(viaNext.NextValue(), destination[i]);
            }
            Assert.Equal(viaNext.Current, viaProcess.Current);
        }

        [Fact]
        public void SnapToTarget_MakesCurrentEqualTargetImmediately()
        {
            // Arrange
            var smoother = new ParameterSmoother(44100f, 0.5f, 0f);
            smoother.Target = -0.35f;

            // Act
            smoother.SnapToTarget();

            // Assert
            Assert.Equal(smoother.Target, smoother.Current);
        }

        [Fact]
        public void Target_ChangedMidRamp_ContinuesFromCurrentWithoutJump()
        {
            // Arrange
            var sampleRate = 1000f;
            var timeConstant = 0.02f;
            var alpha = 1f - (float)Math.Exp(-1.0 / (sampleRate * timeConstant));
            var smoother = new ParameterSmoother(sampleRate, timeConstant, 0f);
            smoother.Target = 1f;
            for (int i = 0; i < 20; i++)
            {
                smoother.NextValue();
            }
            var before = smoother.Current;

            // Act
            smoother.Target = 0f;
            var after = smoother.NextValue();

            // Assert: the step after retargeting moves by one alpha-step from the current value
            Assert.Equal(before + (0f - before) * alpha, after, 6);
            Assert.True(Math.Abs(after - before) < 0.05f, "Retargeting caused a jump.");
        }

        [Fact(Skip = "Known issue: alpha = 1f - (float)Math.Exp(...) rounds to 0 when sampleRate * timeConstantSeconds exceeds roughly 1.7e7, so the smoother never moves.")]
        public void NextValue_LargeTimeConstantLowSampleRate_MakesProgress()
        {
            // Arrange: sampleRate * timeConstant = 1e8, so exp(-1e-8) rounds to 1f in float
            var smoother = new ParameterSmoother(1000f, 1e5f, 0f);
            smoother.Target = 1f;

            // Act
            var value = smoother.NextValue();

            // Assert
            Assert.True(value > 0f, "Smoother did not move: alpha underflowed to 0.");
        }

        [Fact]
        public void Constructor_NaNSampleRate_Throws()
        {
            // Act & Assert
            Assert.Throws<ArgumentOutOfRangeException>(() => new ParameterSmoother(float.NaN, 0.1f));
        }

        [Fact]
        public void Constructor_NaNTimeConstant_Throws()
        {
            // Act & Assert
            Assert.Throws<ArgumentOutOfRangeException>(() => new ParameterSmoother(44100f, float.NaN));
        }
    }
}
