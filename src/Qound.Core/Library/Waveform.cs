using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Qound.Core.Library;

/// <summary>
/// The peak values drawn on a clip tile, 0 to 255 each. Two waveforms are equal when their values are equal, so a
/// <see cref="Clip"/> record compares by value even though the peaks live in an array. Saved as a short base64 string.
/// </summary>
[JsonConverter(typeof(WaveformJsonConverter))]
public sealed class Waveform : IEquatable<Waveform>
{
    public Waveform(ImmutableArray<byte> peaks) => Peaks = peaks.IsDefault ? [] : peaks;

    /// <summary>No peaks yet: the clip has not been probed.</summary>
    public static Waveform Empty { get; } = new([]);

    public ImmutableArray<byte> Peaks { get; }

    public bool IsEmpty => Peaks.IsEmpty;

    /// <summary>A waveform holding a copy of <paramref name="peaks"/>.</summary>
    public static Waveform From(ReadOnlySpan<byte> peaks) => peaks.IsEmpty ? Empty : new(ImmutableArray.Create(peaks));

    public static bool operator ==(Waveform? left, Waveform? right) => Equals(left, right);

    public static bool operator !=(Waveform? left, Waveform? right) => !Equals(left, right);

    public bool Equals(Waveform? other) =>
        other is not null && Peaks.AsSpan().SequenceEqual(other.Peaks.AsSpan());

    public override bool Equals(object? obj) => Equals(obj as Waveform);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.AddBytes(Peaks.AsSpan());
        return hash.ToHashCode();
    }

    public override string ToString() => $"Waveform({Peaks.Length} peaks)";
}

/// <summary>Writes a <see cref="Waveform"/> as base64 text; null or missing reads as <see cref="Waveform.Empty"/>.</summary>
public sealed class WaveformJsonConverter : JsonConverter<Waveform>
{
    public override bool HandleNull => true;

    public override Waveform Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return Waveform.Empty;
        }

        if (reader.TokenType != JsonTokenType.String || !reader.TryGetBytesFromBase64(out var bytes))
        {
            throw new JsonException("A waveform must be base64 text.");
        }

        return Waveform.From(bytes);
    }

    public override void Write(Utf8JsonWriter writer, Waveform value, JsonSerializerOptions options) =>
        writer.WriteBase64StringValue((value ?? Waveform.Empty).Peaks.AsSpan());
}
