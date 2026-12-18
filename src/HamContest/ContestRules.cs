using System.Collections.Immutable;
using System.Globalization;

namespace HamContest;

/// <summary>
/// Rules of a <see cref="ContestDefinition"/>: field checks, dupes and multipliers. There is no scoring:
/// <see cref="Score"/> gives one point per valid non-dupe QSO and the multipliers credited by each QSO.
/// </summary>
public sealed class ContestRules : IContestRules
{
    public ContestDefinition Definition { get; }
    public string Name => Definition.Name;
    public string CabrilloName => Definition.CabrilloName;
    public string DefinitionId { get; }
    public bool UsesSerialNumbers => Definition.SendsSerial;
    public DupeScope DupeScope => Definition.Dupe;

    public ContestRules(ContestDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        Definition = definition.Checked();
        DefinitionId = definition.Fingerprint();
    }

    /// <summary>The received fields for this station (first matching variant).</summary>
    public ReceivedVariant VariantFor(StationInfo station) =>
        Definition.Received.First(v => Matches(v.Stations, station));

    /// <summary>Every field received from any station, in order (the form before the callsign is known).</summary>
    public ImmutableArray<ReceivedField> AllFields =>
        Definition.Received.SelectMany(v => v.Fields).GroupBy(f => f.Field).Select(g => g.First()).ToImmutableArray();

    /// <summary>A station filter ("K,VE" / "NA" / "!K,!VE"): empty = everyone.</summary>
    public static bool Matches(string stations, StationInfo station)
    {
        var tokens = stations.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(Values.Key).ToArray();
        if (tokens.Length == 0) return true;
        string country = Values.Key(station.CountryPrefix), continent = Values.Key(station.Continent);
        bool Is(string token) => token == country || token == continent;
        var include = tokens.Where(t => !t.StartsWith('!')).ToArray();
        var exclude = tokens.Where(t => t.StartsWith('!')).Select(t => t[1..]).ToArray();
        return (include.Length == 0 || include.Any(Is)) && !exclude.Any(Is);
    }

    public ImmutableArray<ValidationIssue> Validate(Qso qso, StationInfo ownStation)
    {
        ArgumentNullException.ThrowIfNull(qso); ArgumentNullException.ThrowIfNull(ownStation);
        var issues = ImmutableArray.CreateBuilder<ValidationIssue>();
        void Need(bool valid, string field, string message) { if (!valid) issues.Add(new(field, message)); }
        Need(qso.Id != Guid.Empty, "Id", "QSO identity cannot be empty.");
        Need(qso.Time != default, "Time", "QSO needs an explicit timestamp.");
        Need(Values.IsCallsign(ownStation.Callsign), "OwnCallsign", "Invalid own callsign.");
        Need(Values.IsCallsign(qso.Station.Callsign), "Callsign", "Invalid correspondent callsign.");
        ImmutableArray<string>? bands = Definition.Bands.IsEmpty ? null : Definition.Bands;
        Need(bands?.Contains(qso.Band) ?? Bands.IsHfContestBand(qso.Band), "FrequencyHz",
            bands == null ? "Only the six HF contest bands are supported." : "This contest uses only " + string.Join(", ", bands.Value) + ".");
        Need(qso.Mode == ContactMode.RTTY, "Mode", "The contest mode is RTTY.");
        Need(qso.Sent.Serial is null or > 0 && qso.Received.Serial is null or > 0, "Serial", "Serial numbers must be positive.");
        Need(!UsesSerialNumbers || qso.Sent.Serial != null, "Sent.Serial", "A reserved serial number is required.");
        foreach (var exchange in new[] { qso.Sent, qso.Received })
            foreach (string value in new[] { exchange.Report, exchange.Value, exchange.Misc, exchange.Comment, exchange.Section, exchange.Grid, exchange.Name })
                Need(!value.Any(char.IsControl), "Exchange", "Control characters are not permitted in exchange fields.");
        foreach (var field in VariantFor(qso.Station).Fields)
        {
            string value = Value(qso.Received, field.Field).Trim();
            string label = field.Label.Length != 0 ? field.Label : field.Field.ToString();
            if (value.Length == 0) { Need(field.Field == ContestField.Comment, "Received." + field.Field, $"{label} is required."); continue; }
            Need(value.Length <= (field.Field == ContestField.Comment ? 60 : 20), "Received." + field.Field, $"{label} is too long.");
            Need(field.Format switch
            {
                FieldFormat.Number => value.All(char.IsAsciiDigit),
                FieldFormat.Grid => Values.IsGrid(value),
                FieldFormat.Time => value.Length == 4 && value.All(char.IsAsciiDigit)
                    && int.Parse(value[..2], CultureInfo.InvariantCulture) < 24 && int.Parse(value[2..], CultureInfo.InvariantCulture) < 60,
                _ => true
            }, "Received." + field.Field, $"Invalid {label.ToLowerInvariant()} '{value}'.");
        }
        return issues.ToImmutable();
    }

    internal static string Value(Exchange exchange, ContestField field) => field switch
    {
        ContestField.Report => exchange.Report, ContestField.Serial => exchange.Serial?.ToString(CultureInfo.InvariantCulture) ?? "",
        ContestField.Exchange => exchange.Value, ContestField.Name => exchange.Name, ContestField.Misc => exchange.Misc,
        ContestField.Section => exchange.Section, ContestField.Grid => exchange.Grid, _ => exchange.Comment
    };

    private string DupeKey(string call, string band, ContactMode mode) => Values.Key(call)
        + (DupeScope == DupeScope.Contest ? "" : "|" + band) + (DupeScope == DupeScope.BandAndMode ? "|" + mode : "");

    private static string ScopeKey(MultiplierScope scope, string band, ContactMode mode) => scope switch
    {
        MultiplierScope.Band => band, MultiplierScope.Mode => mode.ToString(),
        MultiplierScope.BandAndMode => band + "/" + mode, _ => ""
    };

    /// <summary>The multiplier value of a QSO; empty when it gives none. Without an exchange only station-derived kinds.</summary>
    private static string MultiplierValue(ContestMultiplier rule, StationInfo station, Exchange? received)
    {
        if (!Matches(rule.Stations, station)) return "";
        switch (rule.Kind)
        {
            case MultiplierKind.Dxcc: return Values.Key(station.CountryPrefix);
            case MultiplierKind.Wpx: return Values.Key(station.WpxPrefix);
            case MultiplierKind.CqZone:
                string text = received?.Value.Trim() ?? "";
                int? zone = int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int parsed) ? parsed : text.Length == 0 ? station.CqZone : null;
                return zone is >= 1 and <= 40 ? zone.Value.ToString(CultureInfo.InvariantCulture) : "";
            default:
                if (received == null) return "";
                return Values.Key(received.Value.Length != 0 ? received.Value : received.Section);
        }
    }

    public ContestScore Score(IEnumerable<Qso> contacts, StationInfo ownStation)
    {
        ArgumentNullException.ThrowIfNull(contacts);
        var rows = ImmutableArray.CreateBuilder<QsoEvaluation>();
        var dupes = new HashSet<string>(StringComparer.Ordinal);
        var mults = new HashSet<string>(StringComparer.Ordinal);
        var ids = new HashSet<Guid>();
        long points = 0;
        // Equal timestamps keep insertion order; recomputing after edits/removals promotes the next valid QSO.
        foreach (var qso in contacts.OrderBy(q => q.Time))
        {
            if (!ids.Add(qso.Id)) throw new ArgumentException("Duplicate QSO identity.", nameof(contacts));
            var issues = Validate(qso, ownStation);
            if (issues.Length != 0) throw new ArgumentException(string.Join("; ", issues.Select(i => i.Field + ": " + i.Message)), nameof(contacts));
            bool duplicate = DupeScope != DupeScope.None && !dupes.Add(DupeKey(qso.Station.Callsign, qso.Band, qso.Mode));
            var credits = ImmutableArray.CreateBuilder<MultiplierCredit>();
            if (!duplicate)
            {
                points++;
                for (int i = 0; i < Definition.Multipliers.Length; i++)
                {
                    var rule = Definition.Multipliers[i];
                    string value = MultiplierValue(rule, qso.Station, qso.Received);
                    if (value.Length != 0 && mults.Add(i + "|" + ScopeKey(rule.Scope, qso.Band, qso.Mode) + "|" + value))
                        credits.Add(new(i + 1, value));
                }
            }
            rows.Add(new(qso, duplicate, duplicate ? 0 : 1, credits.ToImmutable()));
        }
        return new(points, mults.Count, points, rows.ToImmutable()) { ScoringMultipliers = mults.Count };
    }

    /// <summary>
    /// Scores the log once and returns a context that previews any number of heard stations cheaply.
    /// Create a new context whenever the log changes.
    /// </summary>
    public StationPreviewContext CreatePreview(IEnumerable<Qso> contacts, StationInfo ownStation)
    {
        ArgumentNullException.ThrowIfNull(contacts); ArgumentNullException.ThrowIfNull(ownStation);
        var logged = contacts.ToList();
        var worked = logged.Select(q => DupeKey(q.Station.Callsign, q.Band, q.Mode)).ToImmutableHashSet(StringComparer.Ordinal);
        var credited = ImmutableHashSet.CreateBuilder<string>(StringComparer.Ordinal);
        foreach (var row in Score(logged, ownStation).Contacts)
            foreach (var credit in row.NewMultipliers)
                credited.Add(credit.Group - 1 + "|" + ScopeKey(Definition.Multipliers[credit.Group - 1].Scope, row.Qso.Band, row.Qso.Mode) + "|" + credit.Key);
        return new StationPreviewContext(this, ownStation, worked, credited.ToImmutable());
    }

    /// <summary>A heard station before its exchange is known; see <see cref="CreatePreview"/> for many stations.</summary>
    public StationPreview Preview(IEnumerable<Qso> contacts, StationInfo ownStation, StationInfo station, long frequencyHz, ContactMode mode)
        => CreatePreview(contacts, ownStation).Evaluate(station, frequencyHz, mode);

    internal StationPreview Evaluate(StationPreviewContext context, StationInfo station, long frequencyHz, ContactMode mode)
    {
        ArgumentNullException.ThrowIfNull(station);
        string band = Bands.FromFrequency(frequencyHz) ?? "";
        bool worked = DupeScope != DupeScope.None && context.Worked.Contains(DupeKey(station.Callsign, band, mode));
        var news = ImmutableArray.CreateBuilder<MultiplierCredit>();
        if (!worked)
            for (int i = 0; i < Definition.Multipliers.Length; i++)
            {
                var rule = Definition.Multipliers[i];
                string value = MultiplierValue(rule, station, null);
                if (value.Length != 0 && !context.Credited.Contains(i + "|" + ScopeKey(rule.Scope, band, mode) + "|" + value))
                    news.Add(new(i + 1, value));
            }
        return new StationPreview(worked, false, true, news.ToImmutable());
    }
}
