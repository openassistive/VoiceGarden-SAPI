using System.Xml.Linq;
using Xunit;

namespace VoiceGarden.UI.Tests;

/// <summary>
/// Every language carries every string. A string added to Strings.resx and to no other file is shown in
/// English there, with nothing to say so: by December 2026 each of the 36 languages had quietly fallen
/// 156 strings behind. This fails as soon as one is added without the rest, and on a translation that
/// has lost a placeholder or been left empty.
/// </summary>
public class LocalizationTests
{
    [Fact]
    public void Every_language_carries_every_string()
    {
        var resources = RepoPaths.Resources();
        var english = Read(Path.Combine(resources, "Strings.resx"));
        var failures = new List<string>();

        foreach (var file in Directory.GetFiles(resources, "Strings.*.resx").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
        {
            var language = Path.GetFileNameWithoutExtension(file).Replace("Strings.", "");
            var strings = Read(file);
            foreach (var (key, value) in english)
            {
                if (!strings.TryGetValue(key, out var translated))
                    failures.Add($"{language}: {key} is missing");
                else if (string.IsNullOrWhiteSpace(translated))
                    failures.Add($"{language}: {key} is empty");
                else if (!Placeholders(value).SequenceEqual(Placeholders(translated)))
                    failures.Add($"{language}: {key}: '{string.Join(" ", Placeholders(value))}' became '{string.Join(" ", Placeholders(translated))}'");
            }
            foreach (var key in strings.Keys.Where(k => !english.ContainsKey(k)))
                failures.Add($"{language}: {key} is not in the English file");
        }

        Assert.True(failures.Count == 0, "Strings a language lacks or mangles:\n  " + string.Join("\n  ", failures.Take(40)) +
            (failures.Count > 40 ? $"\n  … and {failures.Count - 40} more" : ""));
    }

    [Fact]
    public void There_are_languages_to_check()
    {
        var files = Directory.GetFiles(RepoPaths.Resources(), "Strings.*.resx");
        Assert.True(files.Length >= 30, $"expected at least thirty language files, found {files.Length}");
        Assert.Contains(files, f => Path.GetFileName(f) == "Strings.de.resx");
    }

    /// <summary>The strings of one file, in its order. A key that appears twice is a failure of the file itself.</summary>
    private static IReadOnlyDictionary<string, string> Read(string path)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var data in XDocument.Load(path).Descendants("data"))
        {
            var key = (string?)data.Attribute("name") ?? "";
            var value = (string?)data.Element("value") ?? "";
            if (result.ContainsKey(key)) throw new InvalidDataException($"{Path.GetFileName(path)}: '{key}' appears twice");
            result[key] = value;
        }
        return result;
    }

    private static string[] Placeholders(string value) =>
        System.Text.RegularExpressions.Regex.Matches(value, @"\{[^}]*\}").Select(m => m.Value).OrderBy(p => p, StringComparer.Ordinal).ToArray();
}
