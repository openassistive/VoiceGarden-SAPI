using System.Text.RegularExpressions;

namespace VoiceGarden.UI.Services;

/// <summary>What a model's catalogue entry says it is: enough to name it.</summary>
public sealed record VoiceName(
    string Id,
    string Family,
    string Language,
    string Region,
    string Own,
    string Variant,
    string Quality,
    string Precision);

/// <summary>
/// How a voice is told from the others that would otherwise have its name:
/// by words added after its own name, by saying where it is from, and, at
/// the last, by its id.
/// </summary>
public sealed record ToldApart(string Words, bool ByRegion, string Id)
{
    public static readonly ToldApart Not = new("", false, "");
}

/// <summary>
/// The names a voice goes by. An offline voice is called "Piper Thorsten
/// (German)": the family it belongs to, its own name, and its language. The
/// token's name, and the id an application selects a voice by, are not names
/// in this sense and are never touched.
/// </summary>
public static class VoiceNames
{
    // Words at the end of an id that only say how a file is made.
    private static readonly string[] Precisions = { "int8", "fp16", "f32" };
    private static readonly string[] Qualities = { "low", "medium", "high" };

    // family - language [_ region] - the rest: "piper-de_DE-thorsten-medium",
    // "mms_urd-script_arabic". The family and the language are joined either
    // way. A region is two letters with more after them: in "coqui-bg-cv",
    // "cv" is the voice, not a region.
    private const string IdShape = @"^[a-z0-9]+[-_](?<language>[a-z]{2,3})(?:[-_](?<region>[A-Z]{2}|[a-z]{2})(?=[-_]))?(?<rest>[-_].+)?$";

    /// <summary>"custom_female" and "ljspeech-neon" made readable: "Custom female", "Ljspeech neon". Nothing for nothing.</summary>
    public static string Readable(string? name)
    {
        var words = (name ?? "").Replace('_', ' ').Replace('-', ' ').Trim();
        return words.Length == 0 ? "" : char.ToUpperInvariant(words[0]) + words[1..];
    }

    /// <summary>The family a model's id names: "Piper", "Coqui", "Mimic3", "MMS".</summary>
    public static string FamilyOf(string id)
    {
        var family = id.Split('-', '_')[0].ToLowerInvariant();
        return family is "mms" or "vits" ? family.ToUpperInvariant() : Readable(family);
    }

    /// <summary>The region a model's id names, as a code: "GB" for "piper-en_GB-amy". Empty where it names none.</summary>
    public static string RegionOf(string id)
    {
        var match = Regex.Match(id, IdShape);
        return match.Success ? match.Groups["region"].Value.ToUpperInvariant() : "";
    }

    /// <summary>
    /// A name for a voice the catalogue leaves unnamed, as it does those it
    /// once named for the data they were trained on, leaving the id to tell
    /// them apart. What is left of the id, without its family, its language
    /// and the words that only say how a file is made, is a name of sorts:
    /// "coqui-de-css10" is "css10", "coqui-en-ljspeech-neon" is
    /// "ljspeech neon", "mimic3-af_ZA-google-low" is "google". That can
    /// still be a service's name; the quick start has that rule.
    /// </summary>
    public static string NameFromId(string id)
    {
        var rest = RestOf(id);
        if (rest is null) return id;
        var (own, _, _) = Parts(rest);
        return string.Join(' ', own);
    }

    /// <summary>
    /// What a model is: from its id, the name the catalogue gives it (which
    /// may be none), its language's name in English and its region's (either
    /// of which may be none).
    /// </summary>
    /// <param name="region">The region as it should be read: "United States", or its code.</param>
    public static VoiceName Of(string id, string? catalogueName, string languageName, string region = "")
    {
        var family = FamilyOf(id);
        var rest = RestOf(id);
        var (ownWords, quality, precision) = rest is null ? (new List<string>(), "", "") : Parts(rest);

        string own;
        var variant = "";
        if (family == "MMS")
        {
            // An MMS model is named for its language, which the language says;
            // what tells two of them apart is the script or the dialect in the id.
            own = "";
            if (ownWords.Count >= 2 && ownWords[0] is "script" or "dialect")
                variant = Readable(string.Join(' ', ownWords.Skip(1))) + " " + ownWords[0];
        }
        else
        {
            own = catalogueName is { Length: > 0 } && catalogueName.Trim().Length > 0
                ? Readable(catalogueName)
                : Readable(string.Join(' ', ownWords));
            // A version is no name: "kokoro-en-v0_19" is Kokoro.
            if (Regex.IsMatch(own, @"^v\d+\s+\d+$", RegexOptions.IgnoreCase)) own = "";
        }

        return new VoiceName(id, family, languageName ?? "", region ?? "", own, variant, quality, precision);
    }

    /// <summary>
    /// How voices that would otherwise share a name are told apart. Thorsten
    /// comes as low, medium and high, and each of those in two precisions, so
    /// his voices are "Thorsten low", "Thorsten medium" and "Thorsten medium
    /// int8" to an application. Where that does not settle it, they say where
    /// they are from: Miro is British and American. Where even that does not,
    /// the id is given. A voice with no sibling is just itself.
    /// </summary>
    public static IReadOnlyDictionary<string, ToldApart> ToldApartBy(IEnumerable<VoiceName> voices)
    {
        var result = new Dictionary<string, ToldApart>(StringComparer.OrdinalIgnoreCase);
        var families = voices.GroupBy(voice => (
            Family: voice.Family.ToUpperInvariant(),
            Language: voice.Language.ToUpperInvariant(),
            Own: voice.Own.ToUpperInvariant(),
            Variant: voice.Variant.ToUpperInvariant()));

        foreach (var family in families)
        {
            if (!family.Skip(1).Any())
            {
                result[family.First().Id] = ToldApart.Not;
                continue;
            }

            // First by quality, where they differ in it; then by precision too.
            var words = new Dictionary<VoiceName, string>();
            foreach (var byQuality in family.GroupBy(voice => voice.Quality.ToUpperInvariant()))
            {
                foreach (var voice in byQuality)
                    words[voice] = byQuality.Skip(1).Any() ? Join(voice.Quality, voice.Precision) : voice.Quality;
            }

            foreach (var tied in family.GroupBy(voice => words[voice].ToUpperInvariant()))
            {
                var first = tied.First();
                if (!tied.Skip(1).Any())
                {
                    result[first.Id] = new ToldApart(words[first], ByRegion: false, Id: "");
                    continue;
                }

                foreach (var byPlace in tied.GroupBy(voice => voice.Region.ToUpperInvariant()))
                {
                    var one = byPlace.First();
                    if (!byPlace.Skip(1).Any())
                        result[one.Id] = new ToldApart(words[one], ByRegion: true, Id: "");
                    else
                        foreach (var voice in byPlace)
                            result[voice.Id] = new ToldApart(words[voice], ByRegion: true, Id: voice.Id);
                }
            }
        }

        // Last, on the finished names: whatever still shares one is given its
        // id. No rule above can see every way a catalogue has of naming two
        // files of one voice differently.
        var byId = voices.ToDictionary(voice => voice.Id, StringComparer.OrdinalIgnoreCase);
        foreach (var same in result.GroupBy(pair => Spoken(byId[pair.Key], pair.Value), StringComparer.OrdinalIgnoreCase))
        {
            if (!same.Skip(1).Any()) continue;
            foreach (var pair in same) result[pair.Key] = result[pair.Key] with { Id = pair.Key };
        }
        return result;
    }

    /// <summary>
    /// The name an application shows for the voice: "Piper Thorsten (German)",
    /// "Coqui Cv (Bulgarian)", "MMS (Urdu, Arabic script)", and, where a
    /// voice has a sibling of another region, "Piper Miro high (English,
    /// United Kingdom)".
    /// </summary>
    /// <param name="toldApart">From <see cref="ToldApartBy"/>; none for a voice without siblings.</param>
    public static string Spoken(VoiceName voice, ToldApart? toldApart = null)
    {
        var apart = toldApart ?? ToldApart.Not;
        var name = new System.Text.StringBuilder(voice.Family);
        if (voice.Own.Length > 0) name.Append(' ').Append(voice.Own);
        if (apart.Words.Length > 0) name.Append(' ').Append(apart.Words);

        var place = voice.Language;
        if (apart.ByRegion && voice.Region.Length > 0)
            place += (place.Length > 0 ? ", " : "") + voice.Region;
        var inBrackets = new[] { place, voice.Variant }.Where(part => part.Length > 0).ToList();
        if (inBrackets.Count > 0) name.Append(" (").Append(string.Join(", ", inBrackets)).Append(')');

        if (apart.Id.Length > 0) name.Append(" [").Append(apart.Id).Append(']');
        return name.ToString();
    }

    private static string Join(string first, string second) =>
        string.Join(' ', new[] { first, second }.Where(part => part.Length > 0));

    // The words of the id after its family, its language and, where it has
    // one, its region. Null for an id of another shape.
    private static List<string>? RestOf(string id)
    {
        var match = Regex.Match(id, IdShape);
        if (!match.Success || !match.Groups["rest"].Success) return match.Success ? new List<string>() : null;
        return match.Groups["rest"].Value.Trim('-', '_').Split('-', '_').ToList();
    }

    // The words that are the voice's own, and those that only say how its
    // file is made. The last word is always left as the voice's own: a model
    // called nothing but "low" is "low".
    private static (List<string> Own, string Quality, string Precision) Parts(List<string> words)
    {
        var quality = new List<string>();
        var precision = new List<string>();
        while (words.Count > 1)
        {
            var last = words[^1].ToLowerInvariant();
            if (Precisions.Contains(last))
            {
                precision.Insert(0, last);
                words.RemoveAt(words.Count - 1);
            }
            else if (last == "low" && words.Count >= 2 && words[^2].Equals("x", StringComparison.OrdinalIgnoreCase))
            {
                quality.Insert(0, "x_low");
                words.RemoveRange(words.Count - 2, 2);
            }
            else if (Qualities.Contains(last))
            {
                quality.Insert(0, last);
                words.RemoveAt(words.Count - 1);
            }
            else break;
        }
        return (words, string.Join(' ', quality), string.Join(' ', precision));
    }
}
