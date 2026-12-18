# HamContest

Biblioteca .NET pentru jurnal de concurs radioamator RTTY: schimbul cerut, dublele,
multiplicatorii (pentru colorarea statiilor auzite) si exportul Cabrillo.
Independenta de WPF, audio, decodor si controlul statiei.

**Versiunea curenta: 0.2.0-preview.1**, pentru .NET 8 si .NET 10, Windows/Linux.

Nu calculeaza punctajul: scorul il face organizatorul din jurnalul Cabrillo.
Importul de fisiere N1MM UDC/SEC din versiunile 0.1 a fost scos.

## Concursuri incluse

`ContestCatalog.All`: OK DX RTTY, SARTG New Year RTTY, ARRL RTTY Roundup, BARTG RTTY Sprint,
XE RTTY (FMRE), CQ WW WPX RTTY, NAQP RTTY, YB DX RTTY, BARTG HF RTTY.
Verificati regulamentul curent inainte de concurs.

Un concurs care lipseste se descrie cu `ContestCatalog.Custom(...)` sau ca fisier JSON
(`ContestDefinition.ToJson()` / `FromJson()`):

- `SendsSerial`, `SentExchange` (partea fixa, cu {CQZ} {NAME} {QTH} {GRID} {JUD} completate de gazda), `SendsTime`;
- `Received`: variante de campuri primite dupa statie (`Stations`: prefixe de tara cty.dat sau
  continente, `!` exclude; ultima varianta se aplica tuturor);
- `Dupe`: o data in concurs, pe banda, pe banda/mod sau fara;
- `Multipliers`: DXCC, prefix WPX, zona CQ sau valoarea schimbului, pe banda sau o data in concurs;
- `Bands`: benzile permise (gol = cele sase benzi HF de concurs);
- `CabrilloSent` / `CabrilloReceived`: coloanele liniei QSO (`rst nr txt time`, `rst nr exch name misc sect grid`,
  `a|b` = primul completat, `a:X` = X cand e gol, `=X` = textul X).

## Exemplu

```csharp
using HamContest;

var rules = new ContestRules(ContestCatalog.Find("CQ-WPX-RTTY")!);
var session = new ContestSession(rules, new StationInfo("YO9VA") { CountryPrefix = "YO", WpxPrefix = "YO9" });
var serial = session.ReserveSerial();
SessionStore.Save("session.json", session); // obligatoriu INAINTE de transmiterea serialului

session.Log(new Qso
{
    Time = DateTimeOffset.UtcNow, FrequencyHz = 14_080_000, Mode = ContactMode.RTTY,
    Station = new("YO3ABC") { CountryPrefix = "YO", WpxPrefix = "YO3" },
    Received = new() { Serial = 12 }
}, serial);
SessionStore.Save("session.json", session);

// statie auzita: dublu? multiplicator nou?
var preview = rules.CreatePreview(session.Contacts, session.OwnStation)
    .Evaluate(new StationInfo("DL1ABC") { CountryPrefix = "DL", WpxPrefix = "DL1" }, 14_085_000, ContactMode.RTTY);
File.WriteAllText("contest.log", CabrilloExporter.Export(session));
```

## Integrare

`StationInfo` primeste din gazda prefixul principal al tarii (cty.dat), continentul, zona CQ si
prefixul WPX; HamContest nu ghiceste tara dupa indicativ. Gazda pune campurile primite in
`Exchange` (`Report`, `Serial`, `Value` = schimbul, `Name`, `Misc`, `Section`, `Grid`, `Comment`).
`Sent.Value` contine partea fixa a schimbului transmis; serialul este separat, ora (BARTG) in `Sent.Misc`.
Frecventa este frecventa RF a QSO-ului, nu tonul audio.

## Salvare si seriale

O sesiune foloseste o singura secventa de seriale. `ReserveSerial()` intoarce aceeasi rezervare
pana la logarea QSO-ului sau `AbandonSerial()`. Salvati dupa rezervare **inainte de TX**, apoi
dupa fiecare logare, editare, stergere sau abandon. Snapshot-ul contine amprenta definitiei
(`ContestDefinition.Fingerprint()`); o definitie schimbata nu se incarca peste o sesiune veche.

## Compilare si verificare

```sh
dotnet test tests/HamContest.Tests -c Release
dotnet run --project examples/HamContest.Example -c Release
dotnet pack src/HamContest -c Release -o artifacts
```
