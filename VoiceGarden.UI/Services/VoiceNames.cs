using System.Text.Encodings.Web;
using System.Text.Json;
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
    string Precision,
    string Version);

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
/// medium int8 (German)": the family it belongs to, its own name, and its
/// language. It is its description, and — since System.Speech lists a
/// voice by it and selects by it — its <c>Attributes\Name</c> too. The
/// token's own name, "Sherpa-&lt;id&gt;", is not a name in this sense and
/// is never touched.
/// </summary>
public static class VoiceNames
{
    // Words at the end of an id that only say how a file is made.
    private static readonly string[] Precisions = { "int8", "fp16", "f32" };
    private static readonly string[] Qualities = { "low", "medium", "high" };

    // family - language [- region] - the voice's own words: "piper-de_DE-thorsten-medium",
    // "mms_urd-script_arabic". The family and the language are joined either way.
    // A region is two letters with more after them: in "coqui-bg-cv", "cv" is the voice, not a region.
    private const string IdShape = @"^[a-z0-9]+[-_](?<language>[a-z]{2,3})(?:[-_](?<region>[A-Z]{2}|[a-z]{2})(?=[-_]))?(?<rest>[-_].+)?$";

    // A Piper voice's own id, as some catalogues name a model: "en_GB-alan-medium".
    private const string VoiceIdShape = @"^[a-z]{2,3}[-_][A-Z]{2}[-_]";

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
        var (own, _, _, _) = Parts(rest);
        // The quick start has nothing else to show, so an id that is all file words is shown as it is.
        return own.Count > 0 ? string.Join(' ', own) : string.Join(' ', rest);
    }

    /// <summary>
    /// What a model is: from its id, the name the catalogue gives it, its
    /// language's name in English and its region's. The voice's own name is
    /// the catalogue's, without the words that say how its file is made —
    /// for a catalogue's name is its model's id's tail made readable, in all
    /// but a handful of cases, and where it is a voice's own id with the
    /// language in front, "en_GB-alan-medium", it is read as one. Where the
    /// catalogue gives no name, or none but file words, the id's tail is the
    /// name. What kind of file it is, the id alone says.
    /// </summary>
    /// <param name="region">The region as it should be read: "United States", or its code.</param>
    public static VoiceName Of(string id, string? catalogueName, string languageName, string region = "")
    {
        var family = FamilyOf(id);
        var tail = RestOf(id);

        // What the id says: the voice's own words, and what kind of file it is.
        var (idWords, quality, precision, version) = tail is null ? (new List<string>(), "", "", "") : Parts(tail);

        // What the catalogue's name says. Its words are cut where an id's are, and at spaces too.
        var name = (catalogueName ?? "").Trim();
        var nameWords = name.Length == 0 ? new List<string>() : name.Split('-', '_', ' ').Where(word => word.Length > 0).ToList();
        if (Regex.IsMatch(name, VoiceIdShape)) nameWords = nameWords.Skip(2).ToList();
        var (nameOwn, nameQuality, namePrecision, nameVersion) = nameWords.Count == 0
            ? (new List<string>(), "", "", "")
            : Parts(nameWords);
        // An id of another shape leaves it to the name to say what kind of file it is.
        if (tail is null) (quality, precision, version) = (nameQuality, namePrecision, nameVersion);

        string own;
        var variant = "";
        if (family == "MMS")
        {
            // An MMS model is named for its language, which the language says;
            // what tells two of them apart is the script or the dialect in the id.
            own = "";
            if (idWords.Count >= 2 && idWords[0] is "script" or "dialect")
                variant = Readable(string.Join(' ', idWords.Skip(1))) + " " + idWords[0];
        }
        else
        {
            own = Readable(string.Join(' ', nameOwn.Count > 0 ? nameOwn : idWords));
        }

        return new VoiceName(id, family, Flatten(languageName ?? ""), Flatten(region ?? ""), own, variant, quality, precision, version);
    }

    /// <summary>
    /// How voices that would otherwise share a name are told apart. The
    /// words that say how their files are made come back one kind at a time,
    /// and only where they tell: Thorsten comes as low, medium and high, and
    /// each of those in two precisions, so his voices are "Thorsten low",
    /// "Thorsten medium" and "Thorsten medium int8" to an application, while
    /// a voice with no sibling is just itself. Where those do not settle it,
    /// they say where they are from: Miro is British and American. Where
    /// even that does not, the id is given.
    /// </summary>
    public static IReadOnlyDictionary<string, ToldApart> ToldApartBy(IEnumerable<VoiceName> voices)
    {
        var all = voices.ToList();
        var byId = all.ToDictionary(voice => voice.Id, StringComparer.OrdinalIgnoreCase);
        var result = new Dictionary<string, ToldApart>(StringComparer.OrdinalIgnoreCase);

        var siblings = all.GroupBy(voice => (
            Family: voice.Family.ToUpperInvariant(),
            Language: voice.Language.ToUpperInvariant(),
            Own: voice.Own.ToUpperInvariant(),
            Variant: voice.Variant.ToUpperInvariant()));

        foreach (var family in siblings)
        {
            var members = family.ToList();
            if (members.Count < 2)
            {
                result[members[0].Id] = ToldApart.Not;
                continue;
            }

            var words = members.ToDictionary(voice => voice.Id, _ => "", StringComparer.OrdinalIgnoreCase);
            foreach (var says in new Func<VoiceName, string>[] { voice => voice.Quality, voice => voice.Precision, voice => voice.Version })
            {
                foreach (var tied in members.GroupBy(voice => words[voice.Id], StringComparer.OrdinalIgnoreCase))
                {
                    if (tied.Count() < 2) continue;
                    foreach (var voice in tied) words[voice.Id] = Join(words[voice.Id], says(voice));
                }
            }

            foreach (var tied in members.GroupBy(voice => words[voice.Id], StringComparer.OrdinalIgnoreCase))
            {
                var first = tied.First();
                if (tied.Count() == 1)
                {
                    result[first.Id] = new ToldApart(words[first.Id], ByRegion: false, Id: "");
                    continue;
                }

                // Where they are from tells them apart only where they are from different places.
                var placesVary = tied.Select(voice => voice.Region.ToUpperInvariant()).Distinct().Count() > 1;
                foreach (var byPlace in tied.GroupBy(voice => voice.Region.ToUpperInvariant()))
                {
                    var one = byPlace.First();
                    if (byPlace.Count() == 1)
                        result[one.Id] = new ToldApart(words[one.Id], placesVary, Id: "");
                    else
                        foreach (var voice in byPlace)
                            result[voice.Id] = new ToldApart(words[voice.Id], placesVary, Id: voice.Id);
                }
            }
        }

        // Last, on the finished names: whatever still shares one is given its
        // id. No rule above can see every way a catalogue has of naming two
        // files of one voice differently.
        foreach (var same in result.GroupBy(pair => Spoken(byId[pair.Key], pair.Value), StringComparer.OrdinalIgnoreCase))
        {
            if (same.Count() < 2) continue;
            foreach (var pair in same) result[pair.Key] = result[pair.Key] with { Id = pair.Key };
        }
        return result;
    }

    /// <summary>
    /// The name an application shows for the voice: "Piper Thorsten medium
    /// int8 (German)", "Coqui Cv (Bulgarian)", "MMS (Urdu, Arabic script)",
    /// and, where a voice has a sibling of another region, "Piper Miro high
    /// (English, United Kingdom)".
    /// </summary>
    /// <param name="toldApart">From <see cref="ToldApartBy"/>; none for a voice without siblings.</param>
    public static string Spoken(VoiceName voice, ToldApart? toldApart = null)
    {
        var apart = toldApart ?? ToldApart.Not;
        // The family is said once: not before a name that begins with it ("Ljspeech" after
        // the family "Ljs", "Melo tts" after "Melo", "Vctk" after "Vctk").
        var name = new System.Text.StringBuilder(
            voice.Own.StartsWith(voice.Family, StringComparison.OrdinalIgnoreCase) ? voice.Own : Join(voice.Family, voice.Own));
        if (apart.Words.Length > 0) name.Append(' ').Append(apart.Words);

        var place = voice.Language;
        if (apart.ByRegion && voice.Region.Length > 0)
            place += (place.Length > 0 ? ", " : "") + voice.Region;
        var inBrackets = new[] { place, voice.Variant }.Where(part => part.Length > 0).ToList();
        if (inBrackets.Count > 0) name.Append(" (").Append(string.Join(", ", inBrackets)).Append(')');

        if (apart.Id.Length > 0) name.Append(" [").Append(apart.Id).Append(']');
        return name.ToString();
    }

    /// <summary>
    /// What goes in a voice's <c>Attributes\Name</c>: the field an
    /// application lists a voice by and selects it by, as System.Speech —
    /// Grid 3 among its users — does. It is the name the voice is shown by,
    /// which is unique over the catalogue, as selecting needs; where the
    /// catalogue could not name the voice, its id, as it always was.
    /// </summary>
    /// <param name="id">The model's id.</param>
    /// <param name="spokenName">The name from <see cref="Spoken"/>; empty where there is none.</param>
    public static string SelectedBy(string id, string spokenName) =>
        spokenName.Length > 0 ? spokenName : id;

    private static string Join(string first, string second) =>
        string.Join(' ', new[] { first, second }.Where(part => part.Length > 0));

    // A file a person may open: "Türkiye" is not written \u00fcrkiye, and the
    // names are not HTML.
    private static readonly JsonSerializerOptions NamesFileOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private sealed record NamesFile(int Version, SortedDictionary<string, string> Names);

    /// <summary>
    /// The names of voices by model id, as the file the speech adapter reads
    /// them from: <c>{"version":1,"names":{"piper-en_US-amy-low":"Piper Amy
    /// low (English)"}}</c>, by id in order. The adapter lists a voice that
    /// is downloaded and not yet installed of its own accord, and has
    /// nothing to name it by but its folder; from the file it shows the
    /// name the app gives the voice it installs.
    /// </summary>
    public static string AsNamesFile(IEnumerable<KeyValuePair<string, string>> names)
    {
        var sorted = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var (id, name) in names) sorted[id] = name;
        return JsonSerializer.Serialize(new NamesFile(Version: 1, Names: sorted), NamesFileOptions);
    }

    // "Malay (individual language)" is said "Malay, individual language", and
    // "Congo (DRC)" "Congo, DRC": the name already sits in brackets, and
    // brackets within brackets are no help to anyone.
    private static string Flatten(string name)
    {
        var flat = name.Trim();
        while (flat.EndsWith(')'))
        {
            var open = flat.LastIndexOf(" (", StringComparison.Ordinal);
            if (open < 0) break;
            flat = flat[..open] + ", " + flat[(open + 2)..^1];
        }
        return flat;
    }

    // The words of the id after its family, its language and, where it has
    // one, its region. Null for an id of another shape.
    private static List<string>? RestOf(string id)
    {
        var match = Regex.Match(id, IdShape);
        if (!match.Success || !match.Groups["rest"].Success) return match.Success ? new List<string>() : null;
        return match.Groups["rest"].Value.Trim('-', '_').Split('-', '_').ToList();
    }

    // The words that are the voice's own, and those that only say how its
    // file is made: its quality, its precision, and a version written
    // small, "v0_19" — where "V2" is part of a name. A voice left with
    // nothing of its own is called by its family, as MMS and Kokoro are.
    // The words given are left as they are.
    private static (List<string> Own, string Quality, string Precision, string Version) Parts(List<string> given)
    {
        var words = new List<string>(given);
        var quality = new List<string>();
        var precision = new List<string>();
        var version = new List<string>();
        while (words.Count > 0)
        {
            var last = words[^1];
            var lower = last.ToLowerInvariant();
            if (Precisions.Contains(lower))
            {
                precision.Insert(0, lower);
                words.RemoveAt(words.Count - 1);
            }
            else if (lower == "low" && words.Count >= 2 && words[^2].Equals("x", StringComparison.OrdinalIgnoreCase))
            {
                quality.Insert(0, "x_low");
                words.RemoveRange(words.Count - 2, 2);
            }
            else if (Qualities.Contains(lower))
            {
                quality.Insert(0, lower);
                words.RemoveAt(words.Count - 1);
            }
            else if (Regex.IsMatch(last, @"^v\d+$"))
            {
                version.Insert(0, last);
                words.RemoveAt(words.Count - 1);
            }
            else if (Regex.IsMatch(last, @"^\d+$") && words.Count >= 2 && Regex.IsMatch(words[^2], @"^v\d+$"))
            {
                version.InsertRange(0, new[] { words[^2], last });
                words.RemoveRange(words.Count - 2, 2);
            }
            else break;
        }
        return (words, string.Join(' ', quality), string.Join(' ', precision), string.Join(' ', version));
    }
}
