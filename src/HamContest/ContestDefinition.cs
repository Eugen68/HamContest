using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HamContest;

/// <summary>An exchange field of a QSO (maps to the properties of <see cref="Exchange"/>).</summary>
public enum ContestField { Report, Serial, Exchange, Name, Misc, Section, Grid, Comment }

/// <summary>How a received field is checked.</summary>
public enum FieldFormat { Text, Number, Grid, Time }

/// <summary>What a multiplier counts. Only <see cref="Exchange"/> needs the received exchange.</summary>
public enum MultiplierKind { Dxcc, Wpx, CqZone, Exchange }

/// <summary>A received field: which one, how it is checked and its label in the entry form.</summary>
public sealed record ReceivedField(ContestField Field, FieldFormat Format = FieldFormat.Text, string Label = "");

/// <summary>
/// The fields received from a group of stations. <see cref="Stations"/>: comma-separated country prefixes
/// (as in cty.dat: K, VE, OK...) or continents (EU, NA...); a leading '!' excludes. Empty = everyone.
/// The first matching variant applies.
/// </summary>
public sealed record ReceivedVariant
{
    public string Stations { get; init; } = "";
    public ImmutableArray<ReceivedField> Fields { get; init; } = [];
}

/// <summary>A multiplier, counted once per <see cref="Scope"/>, only for the stations in <see cref="Stations"/>.</summary>
public sealed record ContestMultiplier(MultiplierKind Kind, MultiplierScope Scope = MultiplierScope.Band, string Stations = "");

/// <summary>
/// A simple contest definition: what is sent and received, dupes, multipliers (no points) and the Cabrillo
/// QSO line. Built-in ones come from <see cref="ContestCatalog"/>; others are small JSON files.
/// </summary>
public sealed record ContestDefinition
{
    /// <summary>Stable identifier, also the file name of the user's definitions (letters, digits, '-', '_').</summary>
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string CabrilloName { get; init; } = "";
    /// <summary>Short reminder of the rules (date, exchange), shown when the contest is chosen.</summary>
    public string Description { get; init; } = "";
    public bool SendsSerial { get; init; }
    /// <summary>The fixed part of the sent exchange, with station tokens: {CQZ} {ITUZ} {NAME} {QTH} {GRID} {JUD}.</summary>
    public string SentExchange { get; init; } = "";
    /// <summary>What the fixed part is (e.g. "zona CQ"); empty = nothing fixed is sent.</summary>
    public string SentExchangeLabel { get; init; } = "";
    /// <summary>The UTC time (HHMM) is sent after the serial, as in BARTG HF RTTY.</summary>
    public bool SendsTime { get; init; }
    public ImmutableArray<ReceivedVariant> Received { get; init; } = [];
    public DupeScope Dupe { get; init; } = DupeScope.Band;
    public ImmutableArray<ContestMultiplier> Multipliers { get; init; } = [];
    /// <summary>Allowed bands ("80m", "40m"...); empty = the six HF contest bands.</summary>
    public ImmutableArray<string> Bands { get; init; } = [];
    /// <summary>
    /// Sent columns of the Cabrillo QSO line: rst, nr, txt (fixed part), time; "=X" is the literal X.
    /// </summary>
    public string CabrilloSent { get; init; } = "rst nr";
    /// <summary>
    /// Received columns: rst, nr, exch, name, misc, sect, grid. "a|b" = first non-empty; "a:X" = X when empty.
    /// </summary>
    public string CabrilloReceived { get; init; } = "rst nr";

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter() }
    };

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    public static ContestDefinition FromJson(string json)
    {
        var definition = JsonSerializer.Deserialize<ContestDefinition>(json, Options) ?? throw new InvalidDataException("Empty contest definition.");
        return definition.Checked();
    }

    /// <summary>Changes whenever anything in the definition changes (sessions are bound to it).</summary>
    public string Fingerprint() => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(ToJson())))[..16];

    /// <summary>Throws <see cref="InvalidDataException"/> for an unusable definition; returns it otherwise.</summary>
    public ContestDefinition Checked()
    {
        void Need(bool ok, string message) { if (!ok) throw new InvalidDataException(message); }
        Need(Id.Length is >= 1 and <= 40 && Id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'), "Id: 1..40 ASCII letters, digits, '-' or '_'.");
        Need(Name.Trim().Length != 0, "Name is required.");
        Need(CabrilloName.Length is >= 1 and <= 40 && CabrilloName.All(c => c is >= '!' and <= '~'), "CabrilloName: 1..40 printable ASCII characters without spaces.");
        Need(!Received.IsDefaultOrEmpty, "At least one received variant is required.");
        Need(Received.All(v => !v.Fields.IsDefault && v.Fields.Select(f => f.Field).Distinct().Count() == v.Fields.Length), "Received fields must not repeat.");
        Need(Received[^1].Stations.Trim().Length == 0, "The last received variant must apply to everyone (empty Stations).");
        Need(Enum.IsDefined(Dupe), "Unknown dupe scope.");
        Need(!Multipliers.IsDefault && Multipliers.All(m => Enum.IsDefined(m.Kind) && Enum.IsDefined(m.Scope)), "Unknown multiplier.");
        Need(!Bands.IsDefault && Bands.All(HamContest.Bands.IsHfContestBand), "Bands: only 160m, 80m, 40m, 20m, 15m, 10m.");
        Need(!SendsTime || SendsSerial, "The time is sent after the serial.");
        foreach (var field in Received.SelectMany(v => v.Fields))
            Need(Enum.IsDefined(field.Field) && Enum.IsDefined(field.Format), "Unknown received field.");
        foreach (string token in Tokens(CabrilloSent))
            Need(token.StartsWith('=') && token.Length > 1 || token is "rst" or "nr" or "txt" or "time", $"Unknown sent Cabrillo column '{token}'.");
        foreach (string token in Tokens(CabrilloReceived))
            foreach (string part in token.Split(':')[0].Split('|'))
                Need(ReceivedColumn(part) != null, $"Unknown received Cabrillo column '{part}'.");
        return this;
    }

    internal static string[] Tokens(string template) => template.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    internal static ContestField? ReceivedColumn(string token) => token switch
    {
        "rst" => ContestField.Report, "nr" => ContestField.Serial, "exch" => ContestField.Exchange, "name" => ContestField.Name,
        "misc" => ContestField.Misc, "sect" => ContestField.Section, "grid" => ContestField.Grid, _ => null
    };
}
