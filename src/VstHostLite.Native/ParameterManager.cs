using System;
using System.Collections.Generic;

namespace VstHostLite.Native
{
    /// <summary>
    /// Manages a collection of named parameters with normalization, automation support, and preset functionality.
    /// Parameters are normalized to the range [0, 1] internally and can be mapped to different ranges for display or automation.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Each parameter is stored as a single normalized <see cref="float"/> in [0, 1]. Callers can read and write that
    /// value directly (<see cref="GetNormalizedValue(string)"/>, <see cref="SetNormalizedValue(string, float)"/>) or
    /// convert it to and from a caller-supplied range (<see cref="GetValue(string, float, float)"/>,
    /// <see cref="SetValue(string, float, float, float)"/>). Parameter names are case-sensitive.
    /// </para>
    /// <para>
    /// <b>Thread safety:</b> the instance is safe for concurrent use. Mutating and reading methods take a single
    /// internal lock. The exception is <see cref="Count"/>, which reads the underlying dictionary without taking the
    /// lock, so it may observe a value that is briefly out of date while another thread is adding or removing a
    /// parameter. <see cref="ParameterPreset"/> is not thread-safe and must not be shared across threads while it is
    /// being modified.
    /// </para>
    /// </remarks>
    public sealed class ParameterManager
    {
        private readonly Dictionary<string, Parameter> _parameters = new Dictionary<string, Parameter>();
        private readonly object _syncLock = new object();

        /// <summary>
        /// Creates a new <see cref="ParameterManager"/> with no parameters.
        /// </summary>
        /// <remarks>
        /// <b>Thread safety:</b> the constructor is not affected by other threads, since the instance is not yet
        /// published to them.
        /// </remarks>
        public ParameterManager()
        {
        }

        /// <summary>
        /// Gets the number of parameters managed by this instance.
        /// </summary>
        /// <value>The number of parameters currently added and not removed. Zero for a new instance.</value>
        /// <remarks>
        /// <b>Thread safety:</b> this property does not take the internal lock. It reads the dictionary count directly,
        /// so the value can be stale if another thread is concurrently calling <see cref="AddParameter(string, float)"/>
        /// or <see cref="RemoveParameter(string)"/>. Use <see cref="GetParameterNames"/> for a consistent snapshot.
        /// </remarks>
        public int Count => _parameters.Count;

        /// <summary>
        /// Gets a value indicating whether this instance is thread-safe for concurrent access.
        /// </summary>
        /// <value>Always <see langword="true"/>.</value>
        /// <remarks>
        /// Every method except the <see cref="Count"/> property is protected by an internal lock. See the class
        /// remarks for the <see cref="Count"/> caveat.
        /// </remarks>
        public bool IsThreadSafe => true;

        /// <summary>
        /// Adds a new parameter with the specified name and default value.
        /// </summary>
        /// <param name="name">
        /// The unique name of the parameter. Names are case-sensitive and compared ordinally. The empty string is accepted.
        /// </param>
        /// <param name="defaultValue">The default normalized value (0.0 to 1.0). The default is 0.5.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="name"/> is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="defaultValue"/> is less than 0 or greater than 1.</exception>
        /// <exception cref="ArgumentException">Thrown when a parameter with <paramref name="name"/> already exists.</exception>
        /// <remarks>
        /// The new parameter starts at <paramref name="defaultValue"/>. It does not change any other parameter.
        /// <b>Thread safety:</b> the check for an existing name and the insertion happen under one lock, so two
        /// threads adding the same name cannot both succeed.
        /// </remarks>
        public void AddParameter(string name, float defaultValue = 0.5f)
        {
            if (name == null) throw new ArgumentNullException(nameof(name));
            if (defaultValue < 0f || defaultValue > 1f)
                throw new ArgumentOutOfRangeException(nameof(defaultValue), "Default value must be between 0 and 1");

            lock (_syncLock)
            {
                if (_parameters.ContainsKey(name))
                    throw new ArgumentException($"A parameter with name '{name}' already exists.", nameof(name));

                _parameters[name] = new Parameter(name, defaultValue);
            }
        }

        /// <summary>
        /// Removes the parameter with the specified name.
        /// </summary>
        /// <param name="name">The name of the parameter to remove.</param>
        /// <returns>
        /// <see langword="true"/> if the parameter was found and removed; otherwise, <see langword="false"/>.
        /// </returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="name"/> is <see langword="null"/>.</exception>
        /// <remarks>
        /// Removing an unknown name is not an error; the method returns <see langword="false"/>.
        /// Presets that refer to the removed name ignore it when applied (see <see cref="ApplyPreset(ParameterPreset)"/>).
        /// <b>Thread safety:</b> takes the internal lock.
        /// </remarks>
        public bool RemoveParameter(string name)
        {
            if (name == null) throw new ArgumentNullException(nameof(name));

            lock (_syncLock)
            {
                return _parameters.Remove(name);
            }
        }

        /// <summary>
        /// Gets the normalized value (0.0 to 1.0) of the parameter with the specified name.
        /// </summary>
        /// <param name="name">The name of the parameter.</param>
        /// <returns>The normalized value of the parameter, in the range [0, 1].</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="name"/> is <see langword="null"/>.</exception>
        /// <exception cref="KeyNotFoundException">Thrown when no parameter with <paramref name="name"/> exists.</exception>
        /// <remarks>
        /// <b>Thread safety:</b> takes the internal lock. The returned value is a snapshot; another thread may change
        /// the parameter immediately afterwards.
        /// </remarks>
        public float GetNormalizedValue(string name)
        {
            if (name == null) throw new ArgumentNullException(nameof(name));

            lock (_syncLock)
            {
                if (!_parameters.TryGetValue(name, out var parameter))
                    throw new KeyNotFoundException($"No parameter found with name '{name}'.");

                return parameter.NormalizedValue;
            }
        }

        /// <summary>
        /// Sets the normalized value (0.0 to 1.0) of the parameter with the specified name.
        /// </summary>
        /// <param name="name">The name of the parameter.</param>
        /// <param name="value">The normalized value to set (0.0 to 1.0).</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="name"/> is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="value"/> is less than 0 or greater than 1.</exception>
        /// <exception cref="KeyNotFoundException">Thrown when no parameter with <paramref name="name"/> exists.</exception>
        /// <remarks>
        /// The value is checked against [0, 1] before the name is looked up, so an unknown name combined with an
        /// out-of-range value throws <see cref="ArgumentOutOfRangeException"/>, not <see cref="KeyNotFoundException"/>.
        /// <b>Thread safety:</b> takes the internal lock.
        /// </remarks>
        public void SetNormalizedValue(string name, float value)
        {
            if (name == null) throw new ArgumentNullException(nameof(name));
            if (value < 0f || value > 1f)
                throw new ArgumentOutOfRangeException(nameof(value), "Value must be between 0 and 1");

            lock (_syncLock)
            {
                if (!_parameters.TryGetValue(name, out var parameter))
                    throw new KeyNotFoundException($"No parameter found with name '{name}'.");

                parameter.NormalizedValue = value;
            }
        }

        /// <summary>
        /// Gets the value of the parameter with the specified name, converted to the specified range.
        /// </summary>
        /// <param name="name">The name of the parameter.</param>
        /// <param name="min">The minimum value of the target range.</param>
        /// <param name="max">The maximum value of the target range.</param>
        /// <returns>The parameter value mapped to the range [<paramref name="min"/>, <paramref name="max"/>].</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="name"/> is <see langword="null"/>.</exception>
        /// <exception cref="KeyNotFoundException">Thrown when no parameter with <paramref name="name"/> exists.</exception>
        /// <remarks>
        /// The result is <c>min + normalized * (max - min)</c>. <paramref name="min"/> and <paramref name="max"/> are
        /// not validated. If <paramref name="min"/> is greater than <paramref name="max"/>, the mapping is reversed
        /// and no exception is thrown.
        /// <b>Thread safety:</b> takes the internal lock.
        /// </remarks>
        public float GetValue(string name, float min, float max)
        {
            if (name == null) throw new ArgumentNullException(nameof(name));

            lock (_syncLock)
            {
                if (!_parameters.TryGetValue(name, out var parameter))
                    throw new KeyNotFoundException($"No parameter found with name '{name}'.");

                return parameter.GetValue(min, max);
            }
        }

        /// <summary>
        /// Sets the value of the parameter with the specified name, converting from the specified range to normalized form.
        /// </summary>
        /// <param name="name">The name of the parameter.</param>
        /// <param name="value">The value to set, expressed in the range [<paramref name="min"/>, <paramref name="max"/>].</param>
        /// <param name="min">The minimum value of the source range.</param>
        /// <param name="max">The maximum value of the source range. Must be greater than <paramref name="min"/>.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="name"/> is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// Thrown when <paramref name="min"/> is greater than or equal to <paramref name="max"/>, or when
        /// <paramref name="value"/> is outside [<paramref name="min"/>, <paramref name="max"/>].
        /// </exception>
        /// <exception cref="KeyNotFoundException">Thrown when no parameter with <paramref name="name"/> exists.</exception>
        /// <remarks>
        /// The stored value is <c>(value - min) / (max - min)</c>, which is always in [0, 1] once the checks pass.
        /// The range and value checks run before the name lookup, so they take precedence over
        /// <see cref="KeyNotFoundException"/>.
        /// <b>Thread safety:</b> takes the internal lock.
        /// </remarks>
        public void SetValue(string name, float value, float min, float max)
        {
            if (name == null) throw new ArgumentNullException(nameof(name));
            if (min >= max)
                throw new ArgumentOutOfRangeException(nameof(min), "Min must be less than max");
            if (value < min || value > max)
                throw new ArgumentOutOfRangeException(nameof(value), $"Value must be between {min} and {max}");

            lock (_syncLock)
            {
                if (!_parameters.TryGetValue(name, out var parameter))
                    throw new KeyNotFoundException($"No parameter found with name '{name}'.");

                parameter.SetValue(value, min, max);
            }
        }

        /// <summary>
        /// Gets all parameter names managed by this instance.
        /// </summary>
        /// <returns>
        /// A new array containing the names of all parameters. The array is a snapshot and is never <see langword="null"/>;
        /// it is empty when there are no parameters. The order is unspecified.
        /// </returns>
        /// <remarks>
        /// <b>Thread safety:</b> takes the internal lock, so the array reflects one consistent state of the manager.
        /// </remarks>
        public string[] GetParameterNames()
        {
            lock (_syncLock)
            {
                return new List<string>(_parameters.Keys).ToArray();
            }
        }

        /// <summary>
        /// Creates a preset containing the current normalized values of all parameters.
        /// </summary>
        /// <param name="presetName">The name to assign to the preset.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="presetName"/> is <see langword="null"/>.</exception>
        /// <remarks>
        /// <para>
        /// The values are captured under the internal lock, so the preset is a consistent snapshot.
        /// </para>
        /// <para>
        /// <b>Limitation:</b> the preset is built and then discarded. This method does not store it or return it, and
        /// no other API can retrieve it. Apart from validating <paramref name="presetName"/>, the call has no
        /// observable effect. To keep a preset, build a <see cref="ParameterPreset"/> yourself, for example from
        /// <see cref="GetNormalizedValue(string)"/> results, and pass it to <see cref="ApplyPreset(ParameterPreset)"/>
        /// later.
        /// </para>
        /// <para>
        /// <b>Thread safety:</b> takes the internal lock.
        /// </para>
        /// </remarks>
        public void CreatePreset(string presetName)
        {
            if (presetName == null) throw new ArgumentNullException(nameof(presetName));

            lock (_syncLock)
            {
                var preset = new ParameterPreset(presetName);
                foreach (var kvp in _parameters)
                {
                    preset.AddParameterValue(kvp.Key, kvp.Value.NormalizedValue);
                }
                // In a full implementation, presets would be stored in a collection
                // For this minimal implementation, we just create the preset object
                // A real implementation would store presets for later recall
            }
        }

        /// <summary>
        /// Applies a preset, setting every parameter it names to the stored normalized value.
        /// </summary>
        /// <param name="preset">The preset to apply.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="preset"/> is <see langword="null"/>.</exception>
        /// <remarks>
        /// <para>
        /// Entries in <paramref name="preset"/> whose names are not present in this manager are ignored without an
        /// error. Parameters that the preset does not mention keep their current values.
        /// </para>
        /// <para>
        /// Each stored value was already checked to be in [0, 1] when it was added to the preset, so this method does not
        /// fail partway through. The whole application runs under the internal lock, so other threads see either the
        /// state before the preset or the state after it, not a mixture.
        /// </para>
        /// </remarks>
        public void ApplyPreset(ParameterPreset preset)
        {
            if (preset == null) throw new ArgumentNullException(nameof(preset));

            lock (_syncLock)
            {
                foreach (var kvp in preset.GetParameterValues())
                {
                    if (_parameters.TryGetValue(kvp.Key, out var parameter))
                    {
                        parameter.NormalizedValue = kvp.Value;
                    }
                    // Parameters not found in this manager are ignored
                }
            }
        }

        /// <summary>
        /// Represents a single parameter with normalization and range conversion capabilities.
        /// </summary>
        private class Parameter
        {
            private readonly string _name;
            private float _normalizedValue;

            /// <summary>
            /// Creates a new <see cref="Parameter"/> instance.
            /// </summary>
            /// <param name="name">The name of the parameter.</param>
            /// <param name="normalizedValue">The initial normalized value (0.0 to 1.0).</param>
            public Parameter(string name, float normalizedValue)
            {
                _name = name ?? throw new ArgumentNullException(nameof(name));
                NormalizedValue = normalizedValue;
            }

            /// <summary>
            /// Gets the name of this parameter.
            /// </summary>
            public string Name => _name;

            /// <summary>
            /// Gets or sets the normalized value (0.0 to 1.0) of this parameter.
            /// </summary>
            /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is not between 0 and 1.</exception>
            public float NormalizedValue
            {
                get => _normalizedValue;
                set
                {
                    if (value < 0f || value > 1f)
                        throw new ArgumentOutOfRangeException(nameof(value), "Normalized value must be between 0 and 1");
                    _normalizedValue = value;
                }
            }

            /// <summary>
            /// Gets the value of this parameter converted to the specified range.
            /// </summary>
            /// <param name="min">The minimum value of the target range.</param>
            /// <param name="max">The maximum value of the target range.</param>
            /// <returns>The parameter value mapped to the range [<paramref name="min"/>, <paramref name="max"/>].</returns>
            public float GetValue(float min, float max)
            {
                return min + (_normalizedValue * (max - min));
            }

            /// <summary>
            /// Sets the normalized value based on a value in the specified range.
            /// </summary>
            /// <param name="value">The value to convert from the source range.</param>
            /// <param name="min">The minimum value of the source range.</param>
            /// <param name="max">The maximum value of the source range.</param>
            /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="value"/> is not between <paramref name="min"/> and <paramref name="max"/>.</exception>
            public void SetValue(float value, float min, float max)
            {
                if (min >= max)
                    throw new ArgumentOutOfRangeException(nameof(min), "Min must be less than max");
                if (value < min || value > max)
                    throw new ArgumentOutOfRangeException(nameof(value), $"Value must be between {min} and {max}");

                _normalizedValue = (value - min) / (max - min);
            }
        }

        /// <summary>
        /// Represents a collection of parameter values that can be saved and recalled as a preset.
        /// </summary>
        /// <remarks>
        /// <para>
        /// A preset is an in-memory map from parameter name to normalized value. It has no serialization format and
        /// no persistence. Its <see cref="Name"/> is a label only and is not used when the preset is applied.
        /// </para>
        /// <para>
        /// <b>Thread safety:</b> this class is not thread-safe. Do not add values to a preset from one thread while
        /// another thread is reading or applying it. A preset that is no longer being modified can be read from several threads.
        /// </para>
        /// </remarks>
        public class ParameterPreset
        {
            private readonly string _name;
            private readonly Dictionary<string, float> _parameterValues = new Dictionary<string, float>();

            /// <summary>
            /// Creates a new <see cref="ParameterPreset"/> instance with no parameter values.
            /// </summary>
            /// <param name="name">The name of the preset.</param>
            /// <exception cref="ArgumentNullException">Thrown when <paramref name="name"/> is <see langword="null"/>.</exception>
            public ParameterPreset(string name)
            {
                _name = name ?? throw new ArgumentNullException(nameof(name));
            }

            /// <summary>
            /// Gets the name of this preset.
            /// </summary>
            /// <value>The name passed to the constructor. It is never <see langword="null"/>.</value>
            public string Name => _name;

            /// <summary>
            /// Adds a parameter value to this preset.
            /// </summary>
            /// <param name="parameterName">The name of the parameter.</param>
            /// <param name="normalizedValue">The normalized value (0.0 to 1.0) to store.</param>
            /// <exception cref="ArgumentNullException">Thrown when <paramref name="parameterName"/> is <see langword="null"/>.</exception>
            /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="normalizedValue"/> is not between 0 and 1.</exception>
            /// <remarks>
            /// If the preset already contains <paramref name="parameterName"/>, the stored value is replaced.
            /// The preset does not check that the parameter exists in any <see cref="ParameterManager"/>; that check
            /// happens when the preset is applied.
            /// <b>Thread safety:</b> not thread-safe. See the class remarks.
            /// </remarks>
            public void AddParameterValue(string parameterName, float normalizedValue)
            {
                if (parameterName == null) throw new ArgumentNullException(nameof(parameterName));
                if (normalizedValue < 0f || normalizedValue > 1f)
                    throw new ArgumentOutOfRangeException(nameof(normalizedValue), "Normalized value must be between 0 and 1");

                _parameterValues[parameterName] = normalizedValue;
            }

            /// <summary>
            /// Gets all parameter names and their normalized values in this preset.
            /// </summary>
            /// <returns>
            /// A new snapshot dictionary of parameter names and normalized values. It is never <see langword="null"/>.
            /// Changing it does not change this preset. It is empty when the preset has no values.
            /// </returns>
            /// <remarks>
            /// <b>Thread safety:</b> not thread-safe. Reading while another thread adds values is a data race. See the class remarks.
            /// </remarks>
            public IReadOnlyDictionary<string, float> GetParameterValues()
            {
                return new Dictionary<string, float>(_parameterValues);
            }
        }
    }
}
