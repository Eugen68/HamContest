using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace HamContest;

/// <summary>Cabrillo 3.0 with the QSO columns of the <see cref="ContestDefinition"/>. Never truncates a value.</summary>
public static class CabrilloExporter
{
    public static string Export(ContestSession session, IReadOnlyDictionary<string, string>? headers = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.Rules is not ContestRules rules) throw new NotSupportedException("Cabrillo export needs a ContestDefinition.");
        var definition = rules.Definition;
        var state = session.CaptureState();
        var lines = new List<string>
        {
            "START-OF-LOG: 3.0", "CREATED-BY: HamContest 0.2", "CONTEST: " + definition.CabrilloName, "CALLSIGN: " + state.OwnStation.Callsign
        };
        foreach (var pair in headers ?? new Dictionary<string, string>())
        {
            string key = Values.Key(pair.Key);
            if (!Regex.IsMatch(key, "^[A-Z][A-Z0-9-]*$") || key is "START-OF-LOG" or "END-OF-LOG" or "CREATED-BY" or "CONTEST" or "CALLSIGN" or "QSO" or "X-QSO")
                throw new ArgumentException($"Invalid or reserved Cabrillo header '{key}'.", nameof(headers));
            lines.Add(key + ": " + pair.Value);
        }
        string[] sent = ContestDefinition.Tokens(definition.CabrilloSent), received = ContestDefinition.Tokens(definition.CabrilloReceived);
        foreach (var contact in state.Contacts.OrderBy(q => q.Time))
        {
            if (contact.Mode != ContactMode.RTTY) throw new NotSupportedException($"Cabrillo mode mapping for {contact.Mode} is not supported.");
            var line = new StringBuilder("QSO: ");
            line.Append(((contact.FrequencyHz + 500) / 1000).ToString(CultureInfo.InvariantCulture).PadLeft(5));
            line.Append(" RY ").Append(contact.Time.UtcDateTime.ToString("yyyy-MM-dd HHmm", CultureInfo.InvariantCulture));
            line.Append(' ').Append(Column(state.OwnStation.Callsign, 13, "own callsign"));
            foreach (string token in sent)
            {
                string value = token switch
                {
                    "rst" => contact.Sent.Report, "nr" => Serial(contact.Sent.Serial), "txt" => contact.Sent.Value.Trim(),
                    "time" => contact.Sent.Misc, _ => token[1..]
                };
                line.Append(' ').Append(Column(value, token == "txt" ? 0 : Width(token), "sent " + token));
            }
            line.Append(' ').Append(Column(Values.Key(contact.Station.Callsign), 13, "callsign"));
            foreach (string token in received)
            {
                string[] parts = token.Split(':', 2);
                string value = "";
                foreach (string part in parts[0].Split('|'))
                {
                    var field = ContestDefinition.ReceivedColumn(part)!.Value;
                    value = field == ContestField.Serial ? Serial(contact.Received.Serial) : ContestRules.Value(contact.Received, field).Trim();
                    if (value.Length != 0) break;
                }
                if (value.Length == 0 && parts.Length == 2) value = parts[1];
                if (value.Length == 0) value = "-";
                line.Append(' ').Append(Column(Values.Key(value), Width(parts[0]), "received " + parts[0]));
            }
            lines.Add(line.ToString().TrimEnd());
        }
        lines.Add("END-OF-LOG:");
        foreach (string line in lines)
            if (line.Any(c => c < 32 || c > 126)) throw new ArgumentException("Cabrillo requires printable ASCII, without embedded newlines. Transliterate names/headers in the host if needed.");
        return string.Join("\r\n", lines) + "\r\n";
    }

    private static string Serial(int? number) => number?.ToString("D3", CultureInfo.InvariantCulture) ?? "";
    private static int Width(string token) => token switch { "rst" => 3, "nr" or "time" => 4, _ => 6 };

    private static string Column(string value, int width, string field)
    {
        if (value.Contains(' ') && width != 0) throw new InvalidOperationException($"{field} '{value}' contains a space; Cabrillo columns are separated by spaces.");
        return value.PadRight(width);
    }
}
