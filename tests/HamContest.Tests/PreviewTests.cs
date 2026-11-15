using HamContest.Udc;

namespace HamContest.Tests;

/// <summary>UdcContestRules.Preview: a heard station before its exchange is known.</summary>
public class PreviewTests
{
    private static StationInfo Station(string call, string country = "DL", int zone = 14) =>
        new(call) { CountryPrefix = country, Continent = "EU", CqZone = zone, ItuZone = 28, WpxPrefix = call[..3] };

    [Fact]
    public void WorkedFollowsTheDupeScope()
    {
        var rules = Fixtures.Rules(("DupeType", "2"));   // per band
        Qso[] log = [Fixtures.Contact("DL1ABC")];
        Assert.True(rules.Preview(log, Fixtures.Own, Station("dl1abc"), 14_090_000, ContactMode.RTTY).IsWorked);
        Assert.False(rules.Preview(log, Fixtures.Own, Station("DL1ABC"), 7_040_000, ContactMode.RTTY).IsWorked);
        Assert.False(rules.Preview(log, Fixtures.Own, Station("DL2XYZ"), 14_090_000, ContactMode.RTTY).IsWorked);
        Assert.True(Fixtures.Rules(("DupeType", "1")).Preview(log, Fixtures.Own, Station("DL1ABC"), 7_040_000, ContactMode.RTTY).IsWorked);
        Assert.False(Fixtures.Rules(("DupeType", "4")).Preview(log, Fixtures.Own, Station("DL1ABC"), 14_090_000, ContactMode.RTTY).IsWorked);
    }

    [Fact]
    public void StationDerivedMultipliersAreReportedBeforeTheExchange()
    {
        var rules = Fixtures.Rules(("NumMults", "2"), ("IsMultPer", "1"), ("MultSqlString", "CountryPrefix"), ("MultSqlString2", "CQZONE"));
        Qso[] log = [Fixtures.Contact("DL1ABC")];   // DL, zona 14 (din schimb), pe 20 m
        // aceeasi tara si zona, alt indicativ: nimic nou
        Assert.Empty(rules.Preview(log, Fixtures.Own, Station("DL2XYZ"), 14_090_000, ContactMode.RTTY).NewMultipliers);
        // tara noua (zona tot 14)
        var f = rules.Preview(log, Fixtures.Own, Station("F5ABC", "F", 14), 14_090_000, ContactMode.RTTY);
        Assert.Equal(new[] { "F" }, f.NewMultipliers.Select(m => m.Key));
        // multiplicatori pe banda: pe 40 m si DL e nou
        Assert.Equal(2, rules.Preview(log, Fixtures.Own, Station("DL2XYZ"), 7_040_000, ContactMode.RTTY).NewMultipliers.Length);
        // lucrat deja: fara multiplicatori
        Assert.Empty(rules.Preview(log, Fixtures.Own, Station("DL1ABC"), 14_090_000, ContactMode.RTTY).NewMultipliers);
    }

    [Fact]
    public void ExchangeBasedMultipliersAndDupesAreNotGuessed()
    {
        var rules = Fixtures.Rules(("NumMults", "1"), ("IsMultPer", "4"), ("MultSqlString", "Exchange"));
        Assert.Empty(rules.Preview([], Fixtures.Own, Station("DL1ABC"), 14_080_000, ContactMode.RTTY).NewMultipliers);
        Assert.False(rules.Preview([], Fixtures.Own, Station("DL1ABC"), 14_080_000, ContactMode.RTTY).DupeNeedsExchange);
    }

    [Fact]
    public void ContextGivesTheSameResultsWithoutRescoring()
    {
        var rules = Fixtures.Rules(("NumMults", "2"), ("IsMultPer", "1"), ("MultSqlString", "CountryPrefix"), ("MultSqlString2", "CQZONE"), ("DupeType", "2"));
        Qso[] log = [Fixtures.Contact("DL1ABC")];
        var context = rules.CreatePreview(log, Fixtures.Own);
        foreach (var (station, hz) in new[]
                 {
                     (Station("DL1ABC"), 14_090_000L), (Station("DL1ABC"), 7_040_000L), (Station("DL2XYZ"), 14_090_000L),
                     (Station("F5ABC", "F", 14), 14_090_000L), (Station("DL2XYZ"), 7_040_000L),
                 })
        {
            var direct = rules.Preview(log, Fixtures.Own, station, hz, ContactMode.RTTY);
            var cached = context.Evaluate(station, hz, ContactMode.RTTY);
            Assert.Equal(direct.IsWorked, cached.IsWorked);
            Assert.Equal(direct.IsWorkable, cached.IsWorkable);
            Assert.Equal(direct.NewMultipliers.Select(m => m.Group + m.Key), cached.NewMultipliers.Select(m => m.Group + m.Key));
        }
    }

    [Fact]
    public void ManyStationsAgainstALargeLogStayFast()
    {
        var rules = Fixtures.Rules(("NumMults", "1"), ("IsMultPer", "1"), ("MultSqlString", "CountryPrefix"), ("DupeType", "2"));
        var log = Enumerable.Range(0, 1500).Select(i => Fixtures.Contact("DL" + (i % 9 + 1) + "A" + (char)('A' + i % 26) + (char)('A' + i / 26 % 26)) with
        {
            Id = Guid.NewGuid(), Time = DateTimeOffset.UnixEpoch.AddMinutes(i),
        }).ToArray();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var context = rules.CreatePreview(log, Fixtures.Own);
        for (int i = 0; i < 2000; i++) context.Evaluate(Station("F5A" + (char)('A' + i % 26), "F"), 14_090_000, ContactMode.RTTY);
        // un singur punctaj pentru tot jurnalul, nu cate unul pe statie
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5), watch.Elapsed.ToString());
    }
}
