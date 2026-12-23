using System.Text.Json;
using VoiceGarden.UI.Services;
using Xunit;

namespace VoiceGarden.UI.Tests;

public class VoiceNamesTests
{
    private static string SpokenOf(string id, string catalogueName, string language, string region = "") =>
        VoiceNames.Spoken(VoiceNames.Of(id, catalogueName, language, region));

    private static List<string> SpokenAll(params VoiceName[] voices)
    {
        var told = VoiceNames.ToldApartBy(voices);
        return voices.Select(voice => VoiceNames.Spoken(voice, told[voice.Id])).ToList();
    }

    [Fact]
    public void A_voice_is_called_by_its_family_its_own_name_and_its_language()
    {
        Assert.Equal("Piper Thorsten (German)", SpokenOf("piper-de_DE-thorsten-medium-int8", "Thorsten", "German"));
        Assert.Equal("Coqui Ljspeech (English)", SpokenOf("coqui-en-ljspeech", "ljspeech", "English"));
    }

    [Fact]
    public void Where_the_catalogue_leaves_a_voice_unnamed_its_id_names_it()
    {
        Assert.Equal("Coqui Cv (Bulgarian)", SpokenOf("coqui-bg-cv", "", "Bulgarian"));
        Assert.Equal("Coqui Ljspeech neon (English)", SpokenOf("coqui-en-ljspeech-neon", null, "English"));
        Assert.Equal("Mimic3 Google (Afrikaans)", SpokenOf("mimic3-af_ZA-google-low", "", "Afrikaans"));
    }

    [Fact]
    public void The_catalogues_name_is_the_voices_own_name()
    {
        // Where the catalogue says more than the id does, that is the name.
        Assert.Equal("VITS A friendly name (English)", SpokenOf("vits-en-some_dataset", "A friendly name", "English"));
        Assert.Equal("Willwade Mms tts multilingual models onnx (Multilingual)", SpokenOf("willwade-mms-patched", "mms-tts-multilingual-models-onnx", "Multilingual"));
    }

    [Fact]
    public void File_words_left_in_a_catalogue_name_are_not_said_as_part_of_the_name()
    {
        // A catalogue's name is its model's id's tail made readable, in all but a handful of cases;
        // where it is not, it is the tail with a file word left in, which would be said twice over.
        Assert.Equal("Mimic3 Rapunzelina (Greek)", SpokenOf("mimic3-el_GR-rapunzelina_low", "rapunzelina_low", "Greek"));
        Assert.Equal("Piper Haaniye (Persian)", SpokenOf("piper-fa-haaniye_low", "haaniye_low", "Persian"));
    }

    [Fact]
    public void A_version_written_small_says_how_the_file_is_made_and_is_no_name()
    {
        Assert.Equal("Kokoro (English)", SpokenOf("kokoro-en-v0_19", "v0_19", "English"));
        Assert.Equal("Nano (English)", SpokenOf("nano-en-v0_8", "v0_8", "English"));
        Assert.Equal("Micro (English)", SpokenOf("micro-en-v0_8", "v0_8", "English"));
        // A file word is a file word however the name joins it: "micro v2" is Micro, version 2.
        Assert.Equal("Inflect Micro (English)", SpokenOf("inflect-en-micro-v2", "micro v2", "English"));
        Assert.Equal("Inflect Micro v1 (English)", VoiceNames.Spoken(
            VoiceNames.Of("inflect-en-micro-v1", "micro v1", "English"),
            VoiceNames.ToldApartBy(new[]
            {
                VoiceNames.Of("inflect-en-micro-v1", "micro v1", "English"),
                VoiceNames.Of("inflect-en-micro-v2", "micro v2", "English"),
            })["inflect-en-micro-v1"]));
    }

    [Fact]
    public void What_kind_of_file_it_is_the_id_alone_says()
    {
        // The catalogue names "nano-en-v0_8-int8" for its version only; the int8 is in the id.
        var voice = VoiceNames.Of("nano-en-v0_8-int8", "v0_8", "English");
        Assert.Equal("int8", voice.Precision);
        Assert.Equal("v0 8", voice.Version);

        var names = SpokenAll(voice, VoiceNames.Of("nano-en-v0_8", "v0_8", "English"));
        Assert.Contains("Nano int8 (English)", names);
        Assert.Contains("Nano (English)", names);
    }

    [Fact]
    public void A_version_written_large_is_part_of_a_name()
    {
        Assert.Equal("Piper SA miro V2 (Arabic)", SpokenOf("piper-ar_JO-SA_miro_V2-high", "SA_miro_V2", "Arabic"));
    }

    [Fact]
    public void Where_an_id_is_of_another_shape_the_catalogues_name_is_the_voices()
    {
        Assert.Equal("Willwade Fleet alan (English)", SpokenOf("willwade-student-fleet-alan", "fleet-alan", "English"));
    }

    [Fact]
    public void A_catalogue_name_that_is_a_voice_id_with_its_language_in_front_is_read_as_one()
    {
        // The catalogue names these for the Piper voice they are: "en_GB-alan-medium".
        Assert.Equal("Willwade Alan (English)", SpokenOf("willwade-patched-en_GB-alan-medium", "en_GB-alan-medium", "English"));
        Assert.Equal("Willwade Bu tts (Welsh)", SpokenOf("willwade-patched-cy_GB-bu_tts-medium", "cy_GB-bu_tts-medium", "Welsh"));

        // And its file words are the file's, brought back only where they tell.
        var names = SpokenAll(
            VoiceNames.Of("willwade-patched-en_GB-alan-medium", "en_GB-alan-medium", "English"),
            VoiceNames.Of("willwade-patched-en_GB-alan-low", "en_GB-alan-low", "English"));
        Assert.Contains("Willwade Alan medium (English)", names);
        Assert.Contains("Willwade Alan low (English)", names);
    }

    [Fact]
    public void A_catalogue_name_made_of_nothing_but_file_words_is_no_name()
    {
        Assert.Equal("Kokoro (Chinese)", SpokenOf("kokoro-zh_en-int8", "int8", "Chinese"));
    }

    [Fact]
    public void The_family_is_said_once()
    {
        Assert.Equal("Vctk (English)", SpokenOf("vctk-en-vctk", "vctk", "English"));
        Assert.Equal("Melo tts (English)", SpokenOf("melo-en-melo-tts", "melo-tts", "English"));
        Assert.Equal("Ljspeech (English)", SpokenOf("ljs-en-ljspeech", "ljspeech", "English"));
    }

    [Fact]
    public void What_an_application_selects_a_voice_by_is_its_name_where_it_has_one()
    {
        // Attributes\Name, which System.Speech lists a voice by and selects by.
        Assert.Equal("Piper Amy low (English)", VoiceNames.SelectedBy("piper-en_US-amy-low", "Piper Amy low (English)"));
        // Where the catalogue could not name the model: its id, as it always was — not "Sherpa <id>".
        Assert.Equal("some-uncatalogued-model", VoiceNames.SelectedBy("some-uncatalogued-model", ""));
    }

    [Fact]
    public void Two_voices_are_never_selected_by_one_name()
    {
        var voices = new[]
        {
            VoiceNames.Of("piper-en_GB-miro-high", "Miro", "English", "United Kingdom"),
            VoiceNames.Of("piper-en_US-miro-high", "Miro", "English", "United States"),
            VoiceNames.Of("piper-en_US-miro-high-int8", "Miro", "English", "United States"),
            VoiceNames.Of("coqui-bg-cv", "", "Bulgarian"),
        };
        var told = VoiceNames.ToldApartBy(voices);

        var selectable = voices.Select(voice => VoiceNames.SelectedBy(voice.Id, VoiceNames.Spoken(voice, told[voice.Id]))).ToList();

        Assert.Equal(voices.Length, selectable.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void The_names_file_is_what_the_adapter_reads()
    {
        var json = VoiceNames.AsNamesFile(new Dictionary<string, string>
        {
            ["piper-tr_TR-foo-medium"] = "Piper Foo (Türkiye)",
            ["piper-en_US-amy-low"] = "Piper Amy low (English)",
            ["coqui-bg-cv"] = "Coqui Cv (Bulgarian)",
        });

        using var document = JsonDocument.Parse(json);
        Assert.Equal(1, document.RootElement.GetProperty("version").GetInt32());
        var names = document.RootElement.GetProperty("names");
        Assert.Equal(JsonValueKind.Object, names.ValueKind);
        Assert.Equal("Piper Amy low (English)", names.GetProperty("piper-en_US-amy-low").GetString());
        Assert.Equal("Coqui Cv (Bulgarian)", names.GetProperty("coqui-bg-cv").GetString());
        // A name is text, not an escape sequence.
        Assert.Contains("Piper Foo (Türkiye)", json);
        // By id in order, so the file is the same however the catalogue was read.
        Assert.Equal(
            new[] { "coqui-bg-cv", "piper-en_US-amy-low", "piper-tr_TR-foo-medium" },
            names.EnumerateObject().Select(property => property.Name));
    }

    [Fact]
    public void An_mms_voice_is_its_family_and_its_language_with_its_script_where_it_has_one()
    {
        Assert.Equal("MMS (Urdu)", SpokenOf("mms_urd", "Urdu", "Urdu"));
        Assert.Equal("MMS (Urdu, Arabic script)", SpokenOf("mms_urd-script_arabic", "Urdu", "Urdu"));
    }

    [Fact]
    public void Brackets_inside_a_language_or_regions_name_do_not_make_brackets_inside_brackets()
    {
        Assert.Equal("MMS (Malay, individual language)", SpokenOf("mms_zlm", "Malay (individual language)", "Malay (individual language)"));
        Assert.Equal("MMS (Awa, Papua New Guinea)", SpokenOf("mms_awb", "Awa (Papua New Guinea)", "Awa (Papua New Guinea)"));
        Assert.Equal("MMS (X, Y, Z)", SpokenOf("mms_xxx", "X (Y (Z))", "X (Y (Z))"));

        var voices = new[]
        {
            VoiceNames.Of("vits-ln_CD-foo-medium", "foo", "Lingala", "Congo (DRC)"),
            VoiceNames.Of("vits-ln_CG-foo-medium", "foo", "Lingala", "Congo"),
        };
        var names = SpokenAll(voices);
        Assert.Equal("VITS Foo medium (Lingala, Congo, DRC)", names[0]);
        Assert.Equal("VITS Foo medium (Lingala, Congo)", names[1]);
    }

    [Fact]
    public void A_voice_left_with_nothing_of_its_own_is_called_by_its_family()
    {
        // And a language the name does not know is left out, not shown as a blank.
        Assert.Equal("Piper", SpokenOf("piper-zz-low", "", ""));
    }

    [Fact]
    public void A_name_for_an_id_that_is_all_file_words_is_still_something_for_the_quick_start_to_show()
    {
        Assert.Equal("low", VoiceNames.NameFromId("piper-zz-low"));
    }

    [Fact]
    public void The_words_that_say_how_a_file_is_made_are_found_whatever_their_order()
    {
        var voice = VoiceNames.Of("piper-ab_CD-zen-x_low-int8", "Zen", "");
        Assert.Equal("Zen", voice.Own);
        Assert.Equal("x_low", voice.Quality);
        Assert.Equal("int8", voice.Precision);

        var versioned = VoiceNames.Of("piper-ab_CD-zen-v0_19-int8", "Zen", "");
        Assert.Equal("Zen", versioned.Own);
        Assert.Equal("v0 19", versioned.Version);
        Assert.Equal("int8", versioned.Precision);
    }

    [Fact]
    public void The_region_is_the_two_letters_after_the_language_and_nothing_else()
    {
        Assert.Equal("GB", VoiceNames.RegionOf("piper-en_GB-miro-high"));
        Assert.Equal("NP", VoiceNames.RegionOf("piper-ne_NP-google-medium-int8"));
        Assert.Equal("", VoiceNames.RegionOf("coqui-bg-cv"));          // "cv" is the voice
        Assert.Equal("", VoiceNames.RegionOf("mms_urd-script_arabic"));
        Assert.Equal("", VoiceNames.RegionOf("piper-es-glados-medium"));
        Assert.Equal("ES", VoiceNames.RegionOf("piper-es_ES-glados-medium"));
    }

    [Fact]
    public void Siblings_are_told_apart_by_how_their_files_are_made_and_no_one_else_is()
    {
        // Thorsten comes in three qualities, each in two precisions, and in a file with no quality word; Amy in one.
        var voices = new[]
        {
            VoiceNames.Of("piper-de_DE-thorsten-low", "Thorsten", "German"),
            VoiceNames.Of("piper-de_DE-thorsten-low-int8", "Thorsten", "German"),
            VoiceNames.Of("piper-de_DE-thorsten-medium", "Thorsten", "German"),
            VoiceNames.Of("piper-de_DE-thorsten-medium-int8", "Thorsten", "German"),
            VoiceNames.Of("piper-de_DE-thorsten-high", "Thorsten", "German"),
            VoiceNames.Of("piper-de_DE-thorsten-high-int8", "Thorsten", "German"),
            VoiceNames.Of("piper-de_DE-thorsten-fp16", "Thorsten", "German"),
            VoiceNames.Of("piper-en_US-amy-medium-int8", "Amy", "English"),
        };

        var names = SpokenAll(voices);

        Assert.Contains("Piper Thorsten low (German)", names);
        Assert.Contains("Piper Thorsten low int8 (German)", names);
        Assert.Contains("Piper Thorsten medium (German)", names);
        Assert.Contains("Piper Thorsten medium int8 (German)", names);
        Assert.Contains("Piper Thorsten high (German)", names);
        Assert.Contains("Piper Thorsten high int8 (German)", names);
        Assert.Contains("Piper Thorsten (German)", names); // the file that has no quality word
        Assert.Contains("Piper Amy (English)", names);      // no sibling: just herself
        Assert.Equal(names.Count, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void Where_only_a_version_tells_two_files_apart_it_is_brought_back()
    {
        var names = SpokenAll(
            VoiceNames.Of("inflect-en-micro-v1", "micro", "English"),
            VoiceNames.Of("inflect-en-micro-v2", "micro", "English"));

        Assert.Equal("Inflect Micro v1 (English)", names[0]);
        Assert.Equal("Inflect Micro v2 (English)", names[1]);
    }

    [Fact]
    public void Where_file_words_do_not_settle_it_a_voice_says_where_it_is_from()
    {
        // Miro is British and American; and Spanish has a Glados with a region in its id and one without.
        var voices = new[]
        {
            VoiceNames.Of("piper-en_GB-miro-high", "Miro", "English", "United Kingdom"),
            VoiceNames.Of("piper-en_US-miro-high", "Miro", "English", "United States"),
            VoiceNames.Of("piper-es-glados-medium", "glados", "Spanish", ""),
            VoiceNames.Of("piper-es_ES-glados-medium", "glados", "Spanish", "Spain"),
        };

        var names = voices.Select(voice => VoiceNames.Spoken(voice, VoiceNames.ToldApartBy(voices)[voice.Id])).ToList();

        Assert.Contains("Piper Miro high (English, United Kingdom)", names);
        Assert.Contains("Piper Miro high (English, United States)", names);
        Assert.Contains("Piper Glados medium (Spanish)", names);
        Assert.Contains("Piper Glados medium (Spanish, Spain)", names);
        Assert.Equal(names.Count, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void And_whatever_still_shares_a_finished_name_is_given_its_id()
    {
        // As the catalogue has one voice: three files named "southern_english_female" with the
        // quality in the id, and a fourth named "southern_english_female_medium" with it in the
        // name. Told apart from "low", the first medium says "medium"; the fourth says it by
        // its name; and so two files reach one name without ever looking like siblings.
        var voices = new[]
        {
            VoiceNames.Of("piper-en_GB-southern_english_female-low", "southern_english_female", "English"),
            VoiceNames.Of("piper-en_GB-southern_english_female-medium", "southern_english_female", "English"),
            VoiceNames.Of("piper-en_GB-southern_english_female_medium", "southern_english_female_medium", "English"),
        };

        var names = SpokenAll(voices);

        Assert.Equal(3, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal("Piper Southern english female low (English)", names[0]);
        Assert.Equal("Piper Southern english female medium (English) [piper-en_GB-southern_english_female-medium]", names[1]);
        Assert.Equal("Piper Southern english female medium (English) [piper-en_GB-southern_english_female_medium]", names[2]);
    }

    [Fact]
    public void A_voice_of_another_language_is_no_sibling()
    {
        // "cv" is thirteen voices, one to a language: none of them is told apart from another.
        var voices = new[] { "coqui-bg-cv", "coqui-cs-cv", "coqui-da-cv" }
            .Select(id => VoiceNames.Of(id, "", id.Split('-')[1]))
            .ToList();

        var told = VoiceNames.ToldApartBy(voices);

        Assert.All(told.Values, apart => Assert.Equal(ToldApart.Not, apart));
        Assert.Equal("Coqui Cv (bg)", VoiceNames.Spoken(voices[0], told[voices[0].Id]));
    }

    [Fact]
    public void Two_scripts_of_one_language_are_no_siblings_either()
    {
        var voices = new[]
        {
            VoiceNames.Of("mms_urd-script_arabic", "Urdu", "Urdu"),
            VoiceNames.Of("mms_urd-script_latin", "Urdu", "Urdu"),
        };

        var told = VoiceNames.ToldApartBy(voices);

        Assert.All(told.Values, apart => Assert.Equal(ToldApart.Not, apart));
    }
}
