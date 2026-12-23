using VoiceGarden.UI.Services;
using Xunit;

namespace VoiceGarden.UI.Tests;

public class VoiceNamesTests
{
    private static string SpokenOf(string id, string catalogueName, string language, string region = "") =>
        VoiceNames.Spoken(VoiceNames.Of(id, catalogueName, language, region));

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
    public void An_mms_voice_is_its_family_and_its_language_with_its_script_where_it_has_one()
    {
        Assert.Equal("MMS (Urdu)", SpokenOf("mms_urd", "Urdu", "Urdu"));
        Assert.Equal("MMS (Urdu, Arabic script)", SpokenOf("mms_urd-script_arabic", "Urdu", "Urdu"));
    }

    [Fact]
    public void A_version_is_no_name()
    {
        Assert.Equal("Kokoro (English)", SpokenOf("kokoro-en-v0_19", "v0_19", "English"));
    }

    [Fact]
    public void With_nothing_to_go_on_a_voice_is_still_called_something()
    {
        // The last word of an id is the voice's own, never a word that says how its file is made.
        Assert.Equal("Piper Low", SpokenOf("piper-zz-low", "", ""));
        // And a language the name does not know is left out, not shown as a blank.
        Assert.DoesNotContain("(", SpokenOf("piper-zz-low", "", ""));
    }

    [Fact]
    public void The_words_that_say_how_a_file_is_made_are_found_whatever_their_order()
    {
        var voice = VoiceNames.Of("piper-ab_CD-zen-x_low-int8", "Zen", "");
        Assert.Equal("Zen", voice.Own);
        Assert.Equal("x_low", voice.Quality);
        Assert.Equal("int8", voice.Precision);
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

        var told = VoiceNames.ToldApartBy(voices);
        var names = voices.Select(voice => VoiceNames.Spoken(voice, told[voice.Id])).ToList();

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

        var told = VoiceNames.ToldApartBy(voices);
        var names = voices.Select(voice => VoiceNames.Spoken(voice, told[voice.Id])).ToList();

        Assert.Contains("Piper Miro high (English, United Kingdom)", names);
        Assert.Contains("Piper Miro high (English, United States)", names);
        Assert.Contains("Piper Glados medium (Spanish)", names);
        Assert.Contains("Piper Glados medium (Spanish, Spain)", names);
        Assert.Equal(names.Count, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void And_where_nothing_settles_it_the_id_is_given()
    {
        // Two spellings of one voice in the catalogue.
        var voices = new[]
        {
            VoiceNames.Of("piper-en_GB-southern_english_female-medium", "southern_english_female", "English", "United Kingdom"),
            VoiceNames.Of("piper-en_GB-southern_english_female_medium", "southern_english_female", "English", "United Kingdom"),
        };

        var told = VoiceNames.ToldApartBy(voices);
        var names = voices.Select(voice => VoiceNames.Spoken(voice, told[voice.Id])).ToList();

        Assert.Contains("Piper Southern english female medium (English, United Kingdom) [piper-en_GB-southern_english_female-medium]", names);
        Assert.Contains("Piper Southern english female medium (English, United Kingdom) [piper-en_GB-southern_english_female_medium]", names);
        Assert.Equal(2, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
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

        var told = VoiceNames.ToldApartBy(voices);
        var names = voices.Select(voice => VoiceNames.Spoken(voice, told[voice.Id])).ToList();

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
