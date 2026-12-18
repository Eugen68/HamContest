namespace HamContest.Tests;

internal static class Fixtures
{
    internal static ContestRules Rules(DupeScope dupe = DupeScope.Band) => new(ContestCatalog.Custom("TEST", "Test", "TEST-RTTY", false, "20",
        receivesReport: true, receivesSerial: false, exchangeLabel: "Zona", receivesName: false, dupe, dxccMultiplier: true));
    internal static ContestRules SerialRules(DupeScope dupe = DupeScope.Band) => new(ContestCatalog.Custom("TESTNR", "Test nr", "TEST-NR", true, "",
        receivesReport: true, receivesSerial: true, exchangeLabel: "", receivesName: false, dupe, dxccMultiplier: true));
    internal static StationInfo Own => new("YO9VA") { CountryPrefix = "YO", Continent = "EU", CqZone = 20, ItuZone = 28, WpxPrefix = "YO9" };
    internal static StationInfo Station(string call, string country = "DL", string continent = "EU", int zone = 14) =>
        new(call) { CountryPrefix = country, Continent = continent, CqZone = zone, ItuZone = 28, WpxPrefix = ContestCatalogTests.Wpx(call) };
    internal static Qso Contact(string call = "DL1ABC", long frequency = 14_080_000) => new()
    {
        Station = Station(call), Time = new(2026, 11, 6, 12, 0, 0, TimeSpan.Zero), FrequencyHz = frequency,
        Received = new() { Value = "14", Serial = 12 }
    };
}
