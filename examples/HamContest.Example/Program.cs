using HamContest;

// Built-in contests: exchange, dupes, multipliers and the Cabrillo line (no scoring).
foreach (var contest in ContestCatalog.All) Console.WriteLine($"{contest.Id,-14} {contest.Name}");

var rules = new ContestRules(ContestCatalog.Find("CQ-WPX-RTTY")!);
var own = new StationInfo("YO9VA") { CountryPrefix = "YO", Continent = "EU", CqZone = 20, WpxPrefix = "YO9" };
var session = new ContestSession(rules, own);
var serial = session.ReserveSerial();
// Persist BEFORE TX. A repeat must reuse this reservation, including after restart.
string path = Path.Combine(Path.GetTempPath(), "hamcontest-demo-" + Guid.NewGuid().ToString("N") + ".json");
try
{
    SessionStore.Save(path, session);
    session = SessionStore.Load(path, rules);
    session.Log(new Qso
    {
        Time = new DateTimeOffset(2027, 2, 13, 12, 0, 0, TimeSpan.Zero), FrequencyHz = 14_080_000,
        Station = new("YO3ABC") { CountryPrefix = "YO", Continent = "EU", WpxPrefix = "YO3" }, Received = new() { Serial = 12 }
    }, session.PendingSerial);
    SessionStore.Save(path, session);
    var score = session.Score();
    Console.WriteLine($"QSO={score.QsoPoints}; Multipliers={score.Multipliers}");
    Console.Write(CabrilloExporter.Export(session, new Dictionary<string, string> { ["CATEGORY-MODE"] = "RTTY" }));
    return 0;
}
finally { File.Delete(path); }
