# Parameter Management in VstHostLite

## Overview

The `ParameterManager` class (namespace `VstHostLite.Native`) keeps a set of named parameters. Each parameter is stored as a single normalized `float` in the range [0, 1]. Callers read and write that value directly, or convert it to and from a range they supply. The class also provides an in-memory `ParameterPreset` type for capturing and applying sets of values.

Scope of the current implementation:

- Parameters are held in memory. Nothing is persisted and no file or JSON format exists.
- There is no automation engine. "Automation" means the normalized get/set API, which a host can drive.
- `CreatePreset` builds a preset and discards it. Keep your own `ParameterPreset` instances if you need to recall them (see [Presets](#preset-format)).

## Parameter Normalization

Parameters are always stored internally as normalized values in [0.0, 1.0]. This gives:

- Consistent automation values regardless of each parameter's natural range
- One representation for different parameter kinds (frequency, gain, time, and so on)
- Simple interpolation between values
- A single representation for preset storage and recall

### Conversion Formulas

To convert from a parameter's natural range to normalized form:
```
normalized = (actualValue - min) / (max - min)
```

To convert from normalized form to the natural range:
```
actualValue = min + (normalized * (max - min))
```

Where:
- `min` = minimum value of the parameter's natural range
- `max` = maximum value of the parameter's natural range
- `normalized` = value in [0, 1]
- `actualValue` = value in the parameter's natural range

### Validation Rules

| Operation | Checked | Exception when violated |
|---|---|---|
| `AddParameter(name, defaultValue)` | `defaultValue` in [0, 1] | `ArgumentOutOfRangeException` |
| `SetNormalizedValue(name, value)` | `value` in [0, 1] | `ArgumentOutOfRangeException` |
| `SetValue(name, value, min, max)` | `min < max`, and `value` in [min, max] | `ArgumentOutOfRangeException` |
| `GetValue(name, min, max)` | None. `min` and `max` are not validated. | - |
| `ParameterPreset.AddParameterValue(name, value)` | `value` in [0, 1] | `ArgumentOutOfRangeException` |

Parameter names are case-sensitive. A `null` name throws `ArgumentNullException`. An unknown name throws `KeyNotFoundException` for the get and set methods, but not for `RemoveParameter` (it returns `false`).

## Automation Support

Automation hosts should work with normalized values through these methods:

1. Read the current value with `GetNormalizedValue()`.
2. Write a new value with `SetNormalizedValue()`.
3. When a value is in a known range, use `GetValue(name, min, max)` and `SetValue(name, value, min, max)`.

Use normalized values (0 to 1) for automation data and storage. Convert to a natural range only when you show a value to a user or when a plugin format requires one.

`GetValue` does not check its arguments. If `min` is greater than `max`, the mapping is reversed and no exception is thrown.

## Preset Format

A `ParameterPreset` is an in-memory map from parameter name to normalized value. It has these members:

- `Name` - a label set in the constructor. It is never `null` and is not used when the preset is applied.
- `AddParameterValue(name, normalizedValue)` - adds or replaces one entry. The value must be in [0, 1].
- `GetParameterValues()` - returns a new `IReadOnlyDictionary<string, float>` copy. Changing the copy does not change the preset.

The format has no serialization. Presets are not written to disk and no JSON representation is defined. If you need to store a preset, define your own format and convert to and from `ParameterPreset`.

### Preset Creation

Build a preset from explicit values:
```csharp
var preset = new ParameterPreset("My Preset");
preset.AddParameterValue("CutoffFrequency", 0.75f); // 75% of range
preset.AddParameterValue("Resonance", 0.3f);        // 30% of range
```

To capture the current state of a manager, read each value yourself:
```csharp
var snapshot = new ParameterPreset("Current State");
foreach (var name in paramManager.GetParameterNames())
{
    snapshot.AddParameterValue(name, paramManager.GetNormalizedValue(name));
}
```

### Preset Application

```csharp
paramManager.ApplyPreset(preset);
```

`ApplyPreset` sets each parameter named in the preset to its stored normalized value. Values are not converted to any natural range. Parameters that the preset does not mention keep their current values. Entries whose names are not in the manager are ignored without an error.

Every stored value was already checked when it was added to the preset, so `ApplyPreset` does not fail partway through. The whole application runs under one lock, so other threads see the state either before or after the preset, never a mixture.

### CreatePreset

`CreatePreset(presetName)` takes a snapshot of the current values under the lock and then discards it. Nothing is stored or returned. Apart from validating the name, the call has no observable effect. Use the snapshot pattern above when you need to keep a preset.

## Thread Safety

- `ParameterManager` is safe to use from several threads. Every method except the `Count` property takes one internal lock.
- `Count` reads the underlying dictionary without the lock. It can briefly return a stale value while another thread adds or removes a parameter. Use `GetParameterNames().Length` when you need a consistent count.
- `IsThreadSafe` always returns `true`. It describes the manager, not `ParameterPreset`.
- `ParameterPreset` is not thread-safe. Do not modify a preset on one thread while another thread reads or applies it. A preset that is no longer being modified can be read from several threads.

## Usage Examples

### Adding Parameters
```csharp
var paramManager = new ParameterManager();
paramManager.AddParameter("CutoffFrequency", 0.5f); // Default to middle of range
paramManager.AddParameter("Resonance", 0.2f);       // Default to 20%
```

### Getting and Setting Values
```csharp
// Get normalized value (0-1)
float normalized = paramManager.GetNormalizedValue("CutoffFrequency");

// Get actual value in Hz (assuming 20Hz-20kHz range)
float cutoffHz = paramManager.GetValue("CutoffFrequency", 20f, 20000f);

// Set value using actual range
paramManager.SetValue("CutoffFrequency", 1000f, 20f, 20000f);

// Set normalized value directly
paramManager.SetNormalizedValue("CutoffFrequency", 0.75f);
```

### Working with Presets
```csharp
// Build and keep a preset
var defaults = new ParameterPreset("Default Settings");
defaults.AddParameterValue("CutoffFrequency", 0.5f);
defaults.AddParameterValue("Resonance", 0.2f);

// Later, apply it
paramManager.ApplyPreset(defaults);
```

## Best Practices

1. Use normalized values (0-1) for automation and for stored data.
2. Pass the natural min and max to `GetValue` and `SetValue` for each parameter. Do not reuse one range for different parameters.
3. Choose defaults and ranges when you add the parameter. `AddParameter` throws if the name already exists.
4. Use parameter names that describe their function.
5. Consider the perceptual characteristics of a parameter when you choose its range (for example, logarithmic or linear).
6. Give presets names that describe their intended use. The name is a label only and does not affect how the preset is applied.
