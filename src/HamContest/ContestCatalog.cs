using System.Collections.Immutable;

namespace HamContest;

/// <summary>
/// Built-in RTTY contests. Only what the log needs: exchange, dupes, multipliers for coloring heard stations
/// and the Cabrillo QSO line. No points: the organizer computes the score. Check the current rules before a
/// contest; a contest missing here can be described as a user <see cref="ContestDefinition"/>.
/// </summary>
public static class ContestCatalog
{
    private static ReceivedField Rst => new(ContestField.Report, FieldFormat.Text, "RST");
    private static ReceivedField Nr => new(ContestField.Serial, FieldFormat.Number, "Nr.");
    private static ReceivedVariant Variant(string stations, params ReceivedField[] fields) => new() { Stations = stations, Fields = [.. fields] };
    private const string WVe = "K,VE,KH6,KL7";

    public static ImmutableArray<ContestDefinition> All { get; } =
    [
        new()
        {
            Id = "OK-DX-RTTY", Name = "OK DX RTTY Contest", CabrilloName = "OK-DX-RTTY",
            Description = "Decembrie (a 3-a sâmbătă/duminică). Schimb: RST + zona CQ; stațiile OK/OM dau districtul (3 litere). Duble pe bandă; multiplicatori DXCC și districte OK/OM pe bandă.",
            SentExchange = "{CQZ}", SentExchangeLabel = "zona CQ",
            Received = [Variant("OK,OM", Rst, new(ContestField.Exchange, FieldFormat.Text, "District")),
                        Variant("", Rst, new(ContestField.Exchange, FieldFormat.Number, "Zona CQ"))],
            Multipliers = [new(MultiplierKind.Dxcc), new(MultiplierKind.Exchange, MultiplierScope.Band, "OK,OM")],
            CabrilloSent = "rst txt", CabrilloReceived = "rst exch",
        },
        new()
        {
            Id = "SARTG-NY-RTTY", Name = "SARTG New Year RTTY Contest", CabrilloName = "SARTG-NY-RTTY",
            Description = "1 ianuarie, 80 m și 40 m. Schimb: RST + număr + nume + HNY. Duble pe bandă; multiplicatori DXCC pe bandă.",
            SendsSerial = true, SentExchange = "{NAME} HNY", SentExchangeLabel = "nume + HNY",
            Received = [Variant("", Rst, Nr, new(ContestField.Name, FieldFormat.Text, "Nume"), new(ContestField.Misc, FieldFormat.Text, "HNY"))],
            Multipliers = [new(MultiplierKind.Dxcc)], Bands = ["80m", "40m"],
            CabrilloSent = "rst nr txt", CabrilloReceived = "rst nr name misc",
        },
        new()
        {
            Id = "ARRL-RTTY", Name = "ARRL RTTY Roundup", CabrilloName = "ARRL-RTTY",
            Description = "Primul weekend din ianuarie. DX trimite RST + număr; W/VE dau RST + stat/provincie. Duble pe bandă; multiplicatori state, provincii și DXCC o dată în concurs.",
            SendsSerial = true,
            Received = [Variant(WVe, Rst, new(ContestField.Exchange, FieldFormat.Text, "Stat/prov.")), Variant("", Rst, Nr)],
            Multipliers = [new(MultiplierKind.Exchange, MultiplierScope.Contest, WVe), new(MultiplierKind.Dxcc, MultiplierScope.Contest, "!K,!VE")],
            CabrilloSent = "rst nr", CabrilloReceived = "rst exch|nr",
        },
        new()
        {
            Id = "BARTG-SPRINT", Name = "BARTG RTTY Sprint", CabrilloName = "BARTG-SPRINT",
            Description = "Ianuarie. Schimb: doar numărul. Duble pe bandă; multiplicatori DXCC pe bandă.",
            SendsSerial = true,
            Received = [Variant("", Nr)],
            Multipliers = [new(MultiplierKind.Dxcc)],
            CabrilloSent = "nr", CabrilloReceived = "nr",
        },
        new()
        {
            Id = "XE-RTTY", Name = "XE RTTY International (FMRE)", CabrilloName = "XE-RTTY",
            Description = "Februarie. DX trimite RST + număr; stațiile XE dau RST + statul mexican. Duble pe bandă; multiplicatori state XE și DXCC pe bandă.",
            SendsSerial = true,
            Received = [Variant("XE", Rst, new(ContestField.Exchange, FieldFormat.Text, "Stat XE")), Variant("", Rst, Nr)],
            Multipliers = [new(MultiplierKind.Exchange, MultiplierScope.Band, "XE"), new(MultiplierKind.Dxcc)],
            CabrilloSent = "rst nr", CabrilloReceived = "rst exch|nr",
        },
        new()
        {
            Id = "CQ-WPX-RTTY", Name = "CQ WW WPX RTTY", CabrilloName = "CQ-WPX-RTTY",
            Description = "Februarie. Schimb: RST + număr. Duble pe bandă; multiplicatori prefixe WPX o dată în concurs.",
            SendsSerial = true,
            Received = [Variant("", Rst, Nr)],
            Multipliers = [new(MultiplierKind.Wpx, MultiplierScope.Contest)],
            CabrilloSent = "rst nr", CabrilloReceived = "rst nr",
        },
        new()
        {
            Id = "NAQP-RTTY", Name = "NAQP RTTY", CabrilloName = "NAQP-RTTY",
            Description = "Februarie. Stațiile din afara Americii de Nord trimit doar numele; cele NA dau nume + stat/provincie/țară. Contează doar QSO-urile cu NA. Duble pe bandă; multiplicatori NA pe bandă.",
            SentExchange = "{NAME}", SentExchangeLabel = "numele",
            Received = [Variant("NA,KH6", new(ContestField.Name, FieldFormat.Text, "Nume"), new(ContestField.Exchange, FieldFormat.Text, "Loc")),
                        Variant("", new ReceivedField(ContestField.Name, FieldFormat.Text, "Nume"))],
            Multipliers = [new(MultiplierKind.Exchange, MultiplierScope.Band, "NA,KH6")],
            CabrilloSent = "txt =DX", CabrilloReceived = "name exch:DX",
        },
        new()
        {
            Id = "YB-DX-RTTY", Name = "YB DX RTTY Contest", CabrilloName = "YB-DX-RTTY",
            Description = "Martie. Schimb: RST + număr. Duble pe bandă; multiplicatori DXCC pe bandă.",
            SendsSerial = true,
            Received = [Variant("", Rst, Nr)],
            Multipliers = [new(MultiplierKind.Dxcc)],
            CabrilloSent = "rst nr", CabrilloReceived = "rst nr",
        },
        new()
        {
            Id = "BARTG-RTTY", Name = "BARTG HF RTTY Contest", CabrilloName = "BARTG-RTTY",
            Description = "Martie. Schimb: RST + număr + ora UTC (HHMM). Duble pe bandă; multiplicatori DXCC pe bandă.",
            SendsSerial = true, SendsTime = true,
            Received = [Variant("", Rst, Nr, new(ContestField.Misc, FieldFormat.Time, "Ora"))],
            Multipliers = [new(MultiplierKind.Dxcc)],
            CabrilloSent = "rst nr time", CabrilloReceived = "rst nr misc",
        },
    ];

    /// <summary>A built-in contest by its <see cref="ContestDefinition.Id"/>, or null.</summary>
    public static ContestDefinition? Find(string id) => All.FirstOrDefault(c => c.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// A user contest from a few choices (the "my own contest" form): the Cabrillo columns follow the fields.
    /// </summary>
    public static ContestDefinition Custom(string id, string name, string cabrilloName, bool sendsSerial, string sentExchange,
        bool receivesReport, bool receivesSerial, string exchangeLabel, bool receivesName, DupeScope dupe, bool dxccMultiplier)
    {
        var fields = new List<ReceivedField>();
        if (receivesReport) fields.Add(Rst);
        if (receivesSerial) fields.Add(Nr);
        if (exchangeLabel.Trim().Length != 0) fields.Add(new(ContestField.Exchange, FieldFormat.Text, exchangeLabel.Trim()));
        if (receivesName) fields.Add(new(ContestField.Name, FieldFormat.Text, "Nume"));
        if (fields.Count == 0) throw new InvalidDataException("Choose at least one received field.");
        string sent = string.Join(" ", new[] { receivesReport ? "rst" : "", sendsSerial ? "nr" : "", sentExchange.Trim().Length != 0 ? "txt" : "" }.Where(t => t.Length != 0));
        string received = string.Join(" ", fields.Select(f => f.Field switch
        {
            ContestField.Report => "rst", ContestField.Serial => "nr", ContestField.Name => "name", _ => "exch"
        }));
        return new ContestDefinition
        {
            Id = id, Name = name.Trim(), CabrilloName = cabrilloName.Trim().ToUpperInvariant(),
            Description = "Concurs definit de utilizator.",
            SendsSerial = sendsSerial, SentExchange = sentExchange.Trim(), SentExchangeLabel = sentExchange.Trim().Length != 0 ? "schimb fix" : "",
            Received = [Variant("", [.. fields])], Dupe = dupe,
            Multipliers = dxccMultiplier ? [new(MultiplierKind.Dxcc)] : [],
            CabrilloSent = sent.Length == 0 ? "=-" : sent, CabrilloReceived = received,
        }.Checked();
    }
}
