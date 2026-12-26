using System.Xml;
using System.Xml.Linq;
using Xunit;

namespace VoiceGarden.UI.Tests;

/// <summary>
/// What a screen reader is told about each control, as the markup declares it. A screen reader names an
/// edit field, a list or a combo box only if the markup names it: the text beside it is no use, for it
/// has no way of knowing the two go together (issue #8: an edit field "only says blank"). A check box
/// or a button may take its name from its content, and a tab or an expander from its header.
/// These are read from the source files, so nothing here needs a window: the check is of the markup.
/// </summary>
public class AccessibilityMarkupTests
{
    private static readonly string[] NamedBySelf =
        { "TextBox", "PasswordBox", "SelectableTextBox", "ComboBox", "ListBox", "Slider", "RadioButton",
          "NumericUpDown", "AutoCompleteBox", "DatePicker", "ProgressBar" };
    private static readonly string[] NamedBySelfOrContent = { "CheckBox", "ToggleButton", "Button" };
    private static readonly string[] NamedBySelfOrHeader = { "TabItem", "Expander", "MenuItem" };

    [Fact]
    public void Every_input_control_names_itself_to_a_screen_reader()
    {
        var failures = new List<string>();
        foreach (var (file, xml) in Views())
        {
            foreach (var element in xml.Descendants())
            {
                var kind = element.Name.LocalName;
                var by = NamedBySelf.Contains(kind) ? "itself" : NamedBySelfOrContent.Contains(kind) ? "content"
                       : NamedBySelfOrHeader.Contains(kind) ? "header" : null;
                if (by is null) continue;

                var name = element.Attribute("AutomationProperties.Name")?.Value;
                var labeledBy = element.Attribute("AutomationProperties.LabeledBy")?.Value;
                var text = by == "content" ? element.Attribute("Content")?.Value : by == "header" ? element.Attribute("Header")?.Value : null;
                var hasInnerText = by != "itself" && element.HasElements && element.Elements().Any(e => e.Name.LocalName is "TextBlock" or "AccessText");

                var named = !string.IsNullOrWhiteSpace(name) || !string.IsNullOrWhiteSpace(labeledBy);
                var described = !string.IsNullOrWhiteSpace(text) || hasInnerText;
                if (named || (by != "itself" && described)) continue;

                var line = (element as IXmlLineInfo)?.LineNumber ?? 0;
                failures.Add($"{Path.GetFileName(file)}:{line}: <{kind}> has no AutomationProperties.Name" +
                    (by == "itself" ? "" : $" and no {by} to name it"));
            }
        }

        Assert.True(failures.Count == 0, "Controls a screen reader cannot name:\n  " + string.Join("\n  ", failures));
    }

    [Fact]
    public void The_views_are_found()
    {
        // The test above passes on nothing found as happily as on a clean markup; this one keeps it honest.
        var views = Views().ToList();
        Assert.Contains(views, v => Path.GetFileName(v.Item1) == "QuickStartWindow.axaml");
        var editFields = views.SelectMany(v => v.Item2.Descendants()).Count(e => e.Name.LocalName == "TextBox");
        Assert.True(editFields >= 10, $"expected at least ten edit fields across the views, found {editFields}");
    }

    private static IEnumerable<(string File, XDocument Xml)> Views()
    {
        var root = RepoRoot();
        return Directory.EnumerateFiles(Path.Combine(root, "VoiceGarden.UI"), "*.axaml", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}") &&
                        !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .Select(f => (f, XDocument.Load(f, LoadOptions.SetLineInfo)));
    }

    private static string RepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "VoiceGarden.UI", "VoiceGarden.UI.csproj"))) return dir.FullName;
        }
        throw new DirectoryNotFoundException("the repository root, looked for from " + AppContext.BaseDirectory);
    }
}
