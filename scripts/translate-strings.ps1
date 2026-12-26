# Translates the strings a language file lacks, and writes them into it.
#
# Every string in VoiceGarden.UI\Resources\Strings.resx belongs in each
# Strings.<lang>.resx too, and VoiceGarden.UI.Tests\LocalizationTests.cs
# fails while one is not. This finds what each language lacks, translates
# only that, and writes the translations into the files in their own style.
# Only the distinct texts are sent, one request each, and the names that are
# the same in every language are left alone.
#
# The translations come from jsontt (https://github.com/mololab/json-translator)
# through its free modules: Google first, another if a request fails, one
# request at a time, with a pause between languages. Install it once:
#
#     npm i -g @parvineyvazov/json-translator
#
# Usage:
#   pwsh -File scripts\translate-strings.ps1                       every language that lacks anything
#   pwsh -File scripts\translate-strings.ps1 -Languages de,fr     some of them
#   pwsh -File scripts\translate-strings.ps1 -CheckOnly           what is lacking; nothing is written
#   pwsh -File scripts\translate-strings.ps1 -PauseSeconds 30     gentler on the service
#
# A machine translation is a first draft. Read the languages you know, and
# keep to the terms the file already uses: the test checks that {0} survives,
# and cannot check a word. Afterwards the script lists what to look at: a
# string with a name in it (the tool translates "Hugging Face" by its meaning),
# one whose English puts {1} before {0}, one that sends the reader to a tab
# (it must name the tab as the tab's own title does), and one with English
# left in it. An interrupted run costs nothing twice, since a language's
# output file is its cache.
param(
    [string[]]$Languages = @(),
    [switch]$CheckOnly,
    [int]$PauseSeconds = 15,
    [string]$WorkDirectory = (Join-Path $env:TEMP 'voicegarden-strings')
)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

$resources = Join-Path (Split-Path $PSScriptRoot -Parent) 'VoiceGarden.UI\Resources'
$neutralPath = Join-Path $resources 'Strings.resx'
$utf8 = New-Object System.Text.UTF8Encoding($false)

# Names that are the same in every language, copied as they are.
$Names = @('Qwen3LocalEngineName', 'OmniVoiceLocalEngineName', 'QwenCloudEngineName', 'QuickStartFamilyEdge')

function Read-Resx([string]$path) {
    $file = New-Object System.Xml.XmlDocument
    $file.Load($path)
    $table = [ordered]@{}
    foreach ($data in $file.SelectNodes('/root/data')) { $table[$data.GetAttribute('name')] = $data.SelectSingleNode('value').InnerText }
    return ,$table
}

function Placeholders([string]$text) {
    return @([regex]::Matches($text, '\{[^}]*\}') | ForEach-Object { $_.Value } | Sort-Object)
}

function Find-Jsontt {
    $node = Get-Command node -ErrorAction SilentlyContinue
    if (-not $node) { throw 'node is not installed; jsontt needs it (https://nodejs.org)' }
    $root = (& npm root -g 2>$null | Select-Object -First 1)
    $entry = Join-Path "$root" '@parvineyvazov/json-translator/bin/jsontt'
    if (-not (Test-Path $entry)) { throw 'jsontt is not installed:  npm i -g @parvineyvazov/json-translator' }
    return $entry
}

function Invoke-Jsontt([string]$entry, [string]$tool, [string]$input, [string]$work) {
    # The tool drops its cache files into the current directory: that is the work directory, never the repository.
    Push-Location $work
    try { $result = (& node $entry $input --module google --from en --to $tool --fallback yes --concurrencylimit 1 --cache yes --name vg 2>&1 | Out-String) }
    finally { Pop-Location }
    $output = Join-Path $work "vg.$tool.json"
    return ($LASTEXITCODE -eq 0) -and (Test-Path $output)
}

# What the tool calls a language, where that is not our code for it (it uses Google's, which says iw for Hebrew).
$ToolCodes = @{ he = 'iw' }
function Tool-Code([string]$language) { if ($ToolCodes.ContainsKey($language)) { return $ToolCodes[$language] } return $language }

# --- what is lacking -------------------------------------------------------------------------
if (-not (Test-Path $neutralPath)) { throw "no $neutralPath" }
$english = Read-Resx $neutralPath
if ($Languages.Count -eq 0) {
    $Languages = @(Get-ChildItem $resources -Filter 'Strings.*.resx' | ForEach-Object { $_.Name -replace '^Strings\.', '' -replace '\.resx$', '' })
}

$lacking = [ordered]@{}
$union = [ordered]@{}            # the key each distinct text is translated under -> its English
$ByText = @{}                    # an English text -> the key it is translated under
foreach ($language in $Languages) {
    $path = Join-Path $resources "Strings.$language.resx"
    if (-not (Test-Path $path)) { throw "there is no $path" }
    $have = Read-Resx $path
    $missing = @($english.Keys | Where-Object { -not $have.Contains($_) })
    if ($missing.Count -gt 0) {
        $lacking[$language] = $missing
        foreach ($key in $missing) {
            if ($Names -contains $key) { continue }
            $text = $english[$key]
            if (-not $ByText.ContainsKey($text)) { $ByText[$text] = $key; $union[$key] = $text }
        }
    }
}
"languages: $($Languages.Count);  lacking anything: $($lacking.Count);  distinct texts to translate: $($union.Count)"
if ($lacking.Count -eq 0) { 'every language carries every string'; return }

# --- translate --------------------------------------------------------------------------------
if (-not $CheckOnly) {
    New-Item -ItemType Directory -Force -Path $WorkDirectory | Out-Null
    $input = Join-Path $WorkDirectory 'translation-strings.json'
    [System.IO.File]::WriteAllText($input, ($union | ConvertTo-Json), $utf8)
    $entry = $null
    $asked = $false
    foreach ($language in @($lacking.Keys)) {
        $output = Join-Path $WorkDirectory ('vg.{0}.json' -f (Tool-Code $language))
        if (Test-Path $output) { continue }       # already translated: its file is the cache, and nothing is asked again
        if (-not $entry) { $entry = Find-Jsontt }
        if ($asked) { Start-Sleep -Seconds $PauseSeconds }
        $asked = $true
        $clock = [System.Diagnostics.Stopwatch]::StartNew()
        if (Invoke-Jsontt $entry (Tool-Code $language) $input $WorkDirectory) {
            "  {0,-6} translated in {1:N0} s" -f $language, $clock.Elapsed.TotalSeconds
        } else {
            "  {0,-6} FAILED in {1:N0} s: run again for this one; what is done is cached" -f $language, $clock.Elapsed.TotalSeconds
            $lacking.Remove($language)
        }
    }
}

# --- write ------------------------------------------------------------------------------------
# Names a translation must keep. The tool renders a company's name by its meaning — Hugging Face came out
# as "hugging face" in most languages — and a name with a common word in it fares no better: "TTS Voice
# Catalog" (the dataset's name) came out as "voice catalogue" in thirty languages. Reported, to be mended by hand.
$Keep = @('Hugging Face', 'VoiceGarden', 'PocketTTS', 'ZipVoice', 'Qwen3-TTS local', 'OmniVoice local', 'Qwen3-TTS cloud', 'TTS Voice Catalog', 'GGUF')
# The tabs a sentence can send a reader to: the tab's English name, and the string that holds its name in each language.
$Tabs = @{ 'Credentials' = 'TabCredentialsTitle'; 'Voices' = 'TabVoicesTitle'; 'Voice Engines' = 'TabEnginesTitle'; 'Advanced' = 'Advanced' }

function Words([string]$s) { return @([regex]::Matches($s, "[A-Za-z]+(?:[-'][A-Za-z]+)*") | ForEach-Object { $_.Value.ToLowerInvariant().TrimEnd('.') }) }
# A run of English left inside a translation: four or more words in a row that the English has in that order,
# and not all of them a name. The tool now and then stops half-way through a sentence.
function English-Run([string]$text, [string]$value) {
    $a = Words $text; $b = Words $value
    for ($i = 0; $i -lt $a.Length; $i++) {
        for ($j = 0; $j -lt $b.Length; $j++) {
            $k = 0
            while (($i + $k) -lt $a.Length -and ($j + $k) -lt $b.Length -and $a[$i + $k] -eq $b[$j + $k]) { $k++ }
            if ($k -ge 4) {
                $run = @($a[$i..($i + $k - 1)])
                if (@($run | Where-Object { $EnglishWords -notcontains $_ }).Count -gt 0) { return ($run -join ' ') }
            }
        }
    }
    return $null
}
$EnglishWords = @('azure', 'openai', 'google', 'elevenlabs', 'polly', 'windows', 'voicegarden', 'hugging', 'face', 'pockettts', 'zipvoice',
    'qwen', 'tts', 'local', 'cloud', 'omnivoice', 'setup', 'exe', 'sapi', 'gguf', 'wav', 'mb', 'gb', 'n', 'catalog', 'microsoft', 'edge', 'view')
$EnglishWords = @($EnglishWords + @($Keep | ForEach-Object { Words $_ }))

$problems = 0
$mend = New-Object System.Collections.Generic.List[string]
$tabbed = New-Object System.Collections.Generic.List[string]
$englishLeft = New-Object System.Collections.Generic.List[string]
foreach ($language in $lacking.Keys) {
    $path = Join-Path $resources "Strings.$language.resx"
    $translatedPath = Join-Path $WorkDirectory ('vg.{0}.json' -f (Tool-Code $language))
    $translated = $null
    if (Test-Path $translatedPath) {
        $json = Get-Content $translatedPath -Raw -Encoding UTF8 | ConvertFrom-Json
        $translated = @{}
        foreach ($property in $json.PSObject.Properties) { $translated[$property.Name] = [string]$property.Value }
    }

    $entries = New-Object System.Collections.Generic.List[string]
    $bad = New-Object System.Collections.Generic.List[string]
    foreach ($key in $lacking[$language]) {
        $text = $english[$key]
        if ($Names -contains $key) { $value = $text }
        elseif ($translated -and $translated.ContainsKey($ByText[$text]) -and -not [string]::IsNullOrWhiteSpace($translated[$ByText[$text]])) { $value = $translated[$ByText[$text]] }
        else { $bad.Add("$key has no translation"); continue }
        if (((Placeholders $text) -join '|') -ne ((Placeholders $value) -join '|')) {
            $bad.Add(("{0}: '{1}' became '{2}'" -f $key, (Placeholders $text), (Placeholders $value)))
            continue
        }
        # To look at by hand, though the string is written all the same.
        foreach ($name in $Keep) {
            if ($text.Contains($name) -and -not $value.Contains($name)) { $mend.Add(("{0} {1}: '{2}' was translated" -f $language, $key, $name)) }
        }
        $order = @([regex]::Matches($text, '\{(\d)') | ForEach-Object { [int]$_.Groups[1].Value })
        if ($order.Count -ge 2 -and (($order -join '')) -ne (($order | Sort-Object) -join '')) {
            $mend.Add(("{0} {1}: the English puts {{{2}}} before {{{3}}}; check the translation kept each in its place" -f $language, $key, $order[0], $order[1]))
        }
        foreach ($title in $Tabs.Keys) {
            if ($text.Contains($title)) { $tabbed.Add(("{0} {1}: the {2} tab" -f $language, $key, $title)) }
        }
        $run = English-Run $text $value
        if ($run) { $englishLeft.Add(("{0} {1}: '{2}'" -f $language, $key, $run)) }
        $entries.Add('  <data name="{0}" xml:space="preserve">' -f $key)
        $entries.Add('    <value>{0}</value>' -f $value.Replace('&', '&amp;').Replace('<', '&lt;').Replace('>', '&gt;'))
        $entries.Add('  </data>')
    }
    if ($bad.Count -gt 0) {
        $problems += $bad.Count
        "  {0,-6} {1} problem(s):" -f $language, $bad.Count
        $bad | Select-Object -First 6 | ForEach-Object { "          $_" }
        continue
    }
    if ($CheckOnly) { "  {0,-6} lacks {1}; every translation is there" -f $language, ($entries.Count / 3); continue }

    $bytes = [System.IO.File]::ReadAllBytes($path)
    $bom = ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF)
    $file = [System.IO.File]::ReadAllText($path)
    $newline = if ($file.Contains("`r`n")) { "`r`n" } else { "`n" }
    $lines = New-Object 'System.Collections.Generic.List[string]'
    $lines.AddRange([string[]]($file -split "`r?`n"))
    $end = $lines.LastIndexOf('</root>')
    if ($end -lt 0) { throw "${language}: no </root>" }
    $lines.InsertRange($end, $entries)
    [System.IO.File]::WriteAllText($path, ($lines -join $newline), (New-Object System.Text.UTF8Encoding($bom)))
    "  {0,-6} added {1}" -f $language, ($entries.Count / 3)
}
if ($problems -gt 0) { "problems: $problems; nothing written for a language with one" }
if ($mend.Count -gt 0) {
    $byLanguage = $mend | ForEach-Object { ($_ -split ' ')[0] } | Group-Object | Sort-Object Name
    "to mend by hand: $($mend.Count) string(s) in $(@($byLanguage).Count) language(s) - the machine translates a name by its meaning,"
    '   and renumbers placeholders where the English puts {1} before {0} (the count is {1}, the engine is {0}):'
    $mend | ForEach-Object { ($_ -split ' ')[1].TrimEnd(':') } | Group-Object | Sort-Object Count -Descending | ForEach-Object { '     {0,-30} in {1} language(s)' -f $_.Name, $_.Count }
    '   per language: ' + (($byLanguage | ForEach-Object { "$($_.Name) $($_.Count)" }) -join ', ')
}
if ($tabbed.Count -gt 0) {
    "sent to a tab: $($tabbed.Count) string(s) name a tab, and must call it what its title calls it in that language -"
    '   the machine says "Voices" where the tab is titled Stemmen, or another word for voices altogether. The titles are'
    '   TabCredentialsTitle, TabVoicesTitle, TabEnginesTitle and Advanced; read each sentence beside them:'
    $tabbed | ForEach-Object { ($_ -split ': ', 2)[1] } | Group-Object | Sort-Object Name | ForEach-Object { '     {0,-20} in {1} language(s)' -f $_.Name, $_.Count }
}
if ($englishLeft.Count -gt 0) {
    "left in English: $($englishLeft.Count) string(s) carry four or more English words in a row - the tool stops half-way now and then:"
    $englishLeft | Select-Object -First 40 | ForEach-Object { "     $_" }
}
if (-not $CheckOnly -and $problems -eq 0) { 'run the tests:  dotnet test VoiceGarden.UI.Tests\VoiceGarden.UI.Tests.csproj' }
