using System.Text.RegularExpressions;

namespace HamContest.Tests;

public class ContestCatalogTests
{
    internal static string Wpx(string call) => Regex.Match(call, "^([A-Z0-9]*[0-9])[A-Z]+$").Groups[1].Value;
    private static readonly DateTimeOffset T0 = new(2027, 1, 2, 18, 0, 0, TimeSpan.Zero);
    private static ContestRules Rules(string id) => new(ContestCatalog.Find(id)!);
    private static Qso Q(StationInfo station, Exchange received, int minute = 0, long hz = 14_080_000, int? sent = null, string fixedText = "") => new()
    {
        Time = T0.AddMinutes(minute), FrequencyHz = hz, Station = station, Received = received,
        Sent = new() { Serial = sent, Value = fixedText }
    };

    [Fact]
    public void EveryBuiltInContestIsValidAndHasAUniqueId()
    {
        Assert.Equal(9, ContestCatalog.All.Length);
        Assert.Equal(ContestCatalog.All.Length, ContestCatalog.All.Select(c => c.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        foreach (var contest in ContestCatalog.All)
        {
            var rules = new ContestRules(contest);
            Assert.Equal(16, rules.DefinitionId.Length);
            Assert.Equal(contest.ToJson(), ContestDefinition.FromJson(contest.ToJson()).ToJson());
        }
    }

    [Fact]
    public void RoundupAsksStateFromWveAndSerialFromDx()
    {
        var rules = Rules("ARRL-RTTY");
        var us = Fixtures.Station("W1AW", "K", "NA", 5);
        Assert.Equal([ContestField.Report, ContestField.Exchange], rules.VariantFor(us).Fields.Select(f => f.Field));
        Assert.Equal([ContestField.Report, ContestField.Serial], rules.VariantFor(Fixtures.Station("DL1ABC")).Fields.Select(f => f.Field));
        Assert.Contains(rules.Validate(Q(us, new() { Serial = 5 }, sent: 1), Fixtures.Own), i => i.Field == "Received.Exchange");
        Assert.Empty(rules.Validate(Q(us, new() { Value = "CT" }, sent: 1), Fixtures.Own));
        Assert.Equal([ContestField.Report, ContestField.Exchange, ContestField.Serial], rules.AllFields.Select(f => f.Field));

        // multiplicatori o data in concurs: statul, DXCC fara W/VE
        var score = rules.Score([Q(us, new() { Value = "CT" }, 0, sent: 1), Q(Fixtures.Station("W2XX", "K", "NA", 5), new() { Value = "CT" }, 1, 7_080_000, sent: 2),
            Q(Fixtures.Station("DL1ABC"), new() { Serial = 3 }, 2, sent: 3), Q(Fixtures.Station("DL1ABC"), new() { Serial = 3 }, 3, sent: 4)], Fixtures.Own);
        Assert.Equal(["1:CT"], score.Contacts[0].NewMultipliers.Select(m => m.Group + ":" + m.Key));
        Assert.Empty(score.Contacts[1].NewMultipliers);
        Assert.Equal(["2:DL"], score.Contacts[2].NewMultipliers.Select(m => m.Group + ":" + m.Key));
        Assert.True(score.Contacts[3].IsDupe);
        Assert.Equal(3, score.QsoPoints);
    }

    [Fact]
    public void OkDxUsesDistrictForOkAndNumericZoneForOthers()
    {
        var rules = Rules("OK-DX-RTTY");
        var ok = Fixtures.Station("OK1ABC", "OK", "EU", 15);
        Assert.Empty(rules.Validate(Q(ok, new() { Value = "APH" }), Fixtures.Own));
        Assert.NotEmpty(rules.Validate(Q(Fixtures.Station("DL1ABC"), new() { Value = "APH" }), Fixtures.Own));
        Assert.Empty(rules.Validate(Q(Fixtures.Station("DL1ABC"), new() { Value = "14" }), Fixtures.Own));
    }

    [Fact]
    public void SartgIsOnlyOn80And40AndBartgChecksTheTime()
    {
        var sartg = Rules("SARTG-NY-RTTY");
        var received = new Exchange { Serial = 1, Name = "HANS", Misc = "HNY" };
        Assert.Contains(sartg.Validate(Q(Fixtures.Station("DL1ABC"), received, sent: 1), Fixtures.Own), i => i.Field == "FrequencyHz");
        Assert.Empty(sartg.Validate(Q(Fixtures.Station("DL1ABC"), received, hz: 3_580_000, sent: 1), Fixtures.Own));

        var bartg = Rules("BARTG-RTTY");
        Assert.Empty(bartg.Validate(Q(Fixtures.Station("DL1ABC"), new() { Serial = 1, Misc = "1805" }, sent: 1), Fixtures.Own));
        Assert.NotEmpty(bartg.Validate(Q(Fixtures.Station("DL1ABC"), new() { Serial = 1, Misc = "2575" }, sent: 1), Fixtures.Own));
    }

    [Fact]
    public void PreviewColorsDupesAndStationMultipliersPerBand()
    {
        var rules = Rules("YB-DX-RTTY");
        var log = new[] { Q(Fixtures.Station("DL1ABC"), new() { Serial = 1 }, sent: 1) };
        var context = rules.CreatePreview(log, Fixtures.Own);
        Assert.True(context.Evaluate(Fixtures.Station("DL1ABC"), 14_085_000, ContactMode.RTTY).IsWorked);
        var sameCountry = context.Evaluate(Fixtures.Station("DL2XYZ"), 14_085_000, ContactMode.RTTY);
        Assert.False(sameCountry.IsWorked); Assert.Empty(sameCountry.NewMultipliers);
        var otherBand = context.Evaluate(Fixtures.Station("DL1ABC"), 7_085_000, ContactMode.RTTY);
        Assert.False(otherBand.IsWorked); Assert.Single(otherBand.NewMultipliers);

        var wpx = Rules("CQ-WPX-RTTY").CreatePreview(log, Fixtures.Own);
        Assert.Empty(wpx.Evaluate(Fixtures.Station("DL1XX"), 7_085_000, ContactMode.RTTY).NewMultipliers);
        Assert.Equal("DL2", wpx.Evaluate(Fixtures.Station("DL2XX"), 7_085_000, ContactMode.RTTY).NewMultipliers.Single().Key);
    }

    [Fact]
    public void CabrilloFollowsTheContestColumns()
    {
        var session = new ContestSession(Rules("ARRL-RTTY"), Fixtures.Own);
        session.Log(Q(Fixtures.Station("W1AW", "K", "NA", 5), new() { Value = "ct" }), session.ReserveSerial());
        session.Log(Q(Fixtures.Station("DL1ABC"), new() { Serial = 7 }, 1), session.ReserveSerial());
        string log = CabrilloExporter.Export(session, new Dictionary<string, string> { ["CATEGORY-OPERATOR"] = "SINGLE-OP" });
        Assert.Contains("CONTEST: ARRL-RTTY\r\n", log);
        Assert.DoesNotContain("CLAIMED-SCORE", log);
        Assert.Contains("QSO: 14080 RY 2027-01-02 1800 YO9VA         599 001  W1AW          599 CT\r\n", log);
        Assert.Contains("QSO: 14080 RY 2027-01-02 1801 YO9VA         599 002  DL1ABC        599 007\r\n", log);

        var naqp = new ContestSession(Rules("NAQP-RTTY"), Fixtures.Own);
        naqp.Log(Q(Fixtures.Station("W1AW", "K", "NA", 5), new() { Name = "JOE", Value = "CT" }, fixedText: "EUGEN"));
        naqp.Log(Q(Fixtures.Station("DL1ABC"), new() { Name = "HANS" }, 1, fixedText: "EUGEN"));
        string naqpLog = CabrilloExporter.Export(naqp);
        Assert.Contains("YO9VA         EUGEN DX     W1AW          JOE    CT\r\n", naqpLog);
        Assert.Contains("DL1ABC        HANS   DX\r\n", naqpLog);
    }

    [Fact]
    public void CustomContestBuildsItsColumnsAndRejectsBadDefinitions()
    {
        var custom = ContestCatalog.Custom("MY-1", "Al meu", "my-test", true, "BU", true, true, "Judet", false, DupeScope.Contest, false);
        Assert.Equal("rst nr txt", custom.CabrilloSent);
        Assert.Equal("rst nr exch", custom.CabrilloReceived);
        Assert.Equal("MY-TEST", custom.CabrilloName);
        Assert.Equal(custom.Fingerprint(), ContestDefinition.FromJson(custom.ToJson()).Fingerprint());
        Assert.Throws<InvalidDataException>(() => ContestCatalog.Custom("bad id", "x", "X", false, "", true, false, "", false, DupeScope.Band, false));
        Assert.Throws<InvalidDataException>(() => ContestCatalog.Custom("X", "x", "X", false, "", false, false, "", false, DupeScope.Band, false));
        Assert.Throws<InvalidDataException>(() => ContestDefinition.FromJson(custom.ToJson().Replace("\"rst nr exch\"", "\"rst foo\"")));
        Assert.ThrowsAny<Exception>(() => ContestDefinition.FromJson(custom.ToJson().Replace("\"Dupe\"", "\"Unknown\": 1, \"Dupe\"")));
    }
}
