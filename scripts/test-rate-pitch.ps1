# Speaks one sentence through SAPI in several ways and measures what came out: does the rate
# setting change how long it takes, does the pitch setting change how high it is, and does a
# change inside an utterance take effect. No engine of its own: a VoiceGarden voice has to be
# installed. It talks to SAPI as an application does, with the COM SpVoice and SAPI's own
# tags — created by CLSID, since the SpVoice object has no ProgID a 64-bit process can see.
#
#   pwsh -File scripts\test-rate-pitch.ps1                           the first VoiceGarden voice it finds
#   pwsh -File scripts\test-rate-pitch.ps1 -Voice amy-low            a voice, by token or description
#   pwsh -File scripts\test-rate-pitch.ps1 -Voice amy-low -Keep      keep the recordings, to listen to
#
# The exit code is the number of checks that failed. What the adapter logged for each
# utterance is printed too, from the adapter's own log: that is where to see what SAPI
# delivered for the rate and the pitch.
param(
    [string]$Voice = "",
    [switch]$Keep
)

$ErrorActionPreference = "Stop"
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

# Reads a recording and measures it.
Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.IO;

public static class Recording
{
    // Seconds of audio in a WAV file.
    public static double Seconds(string path)
    {
        using (var f = File.OpenRead(path))
        using (var r = new BinaryReader(f))
        {
            if (new string(r.ReadChars(4)) != "RIFF") return 0;
            r.ReadInt32();
            r.ReadChars(4);
            int channels = 1, bits = 16, rate = 22050;
            long dataPos = -1, dataLen = 0;
            while (f.Position <= f.Length - 8)
            {
                var id = new string(r.ReadChars(4));
                int size = r.ReadInt32();
                if (id == "fmt ")
                {
                    r.ReadInt16(); channels = r.ReadInt16(); rate = r.ReadInt32();
                    r.ReadInt32(); r.ReadInt16(); bits = r.ReadInt16();
                    f.Seek(size - 16, SeekOrigin.Current);
                }
                else if (id == "data") { dataLen = size; dataPos = f.Position; f.Seek(size + (size & 1), SeekOrigin.Current); }
                else f.Seek(size + (size & 1), SeekOrigin.Current);
            }
            if (dataPos < 0) return 0;
            return (double)dataLen / ((double)rate * channels * (bits / 8));
        }
    }

    static List<float> Samples(string path, out int rate)
    {
        rate = 22050;
        var samples = new List<float>();
        using (var f = File.OpenRead(path))
        using (var r = new BinaryReader(f))
        {
            if (new string(r.ReadChars(4)) != "RIFF") return samples;
            r.ReadInt32(); r.ReadChars(4);
            int channels = 1, bits = 16;
            while (f.Position <= f.Length - 8)
            {
                var id = new string(r.ReadChars(4));
                int size = r.ReadInt32();
                if (id == "fmt ")
                {
                    int format = r.ReadInt16(); channels = r.ReadInt16(); rate = r.ReadInt32();
                    r.ReadInt32(); r.ReadInt16(); bits = r.ReadInt16();
                    if (format != 1 || bits != 16) return samples;
                    f.Seek(size - 16, SeekOrigin.Current);
                }
                else if (id == "data")
                {
                    long end = f.Position + size;
                    while (f.Position < end - 1)
                    {
                        short s = r.ReadInt16();
                        float v = s / 32768f;
                        for (int c = 1; c < channels; c++) { if (f.Position < end - 1) r.ReadInt16(); }
                        samples.Add(v);
                    }
                    f.Seek(size & 1, SeekOrigin.Current);
                }
                else f.Seek(size + (size & 1), SeekOrigin.Current);
            }
        }
        return samples;
    }

    // The voice's fundamental frequency: the median, over the frames that are
    // voiced, of the lag at which a frame correlates best with itself. A
    // resampled voice reads higher or lower here by its factor.
    public static double Fundamental(string path)
    {
        int rate;
        var x = Samples(path, out rate);
        if (x.Count < rate / 2) return 0;
        int frame = rate * 30 / 1000, hop = rate * 15 / 1000;
        int minLag = rate / 500, maxLag = rate / 60;
        if (maxLag >= frame) maxLag = frame - 1;
        var found = new List<double>();
        for (int at = 0; at + frame <= x.Count; at += hop)
        {
            double energy = 0;
            for (int i = 0; i < frame; i++) energy += (double)x[at + i] * x[at + i];
            if (energy / frame < 1e-4) continue;
            double best = 0; int bestLag = 0;
            for (int lag = minLag; lag <= maxLag; lag++)
            {
                double s = 0, ea = 0, eb = 0;
                for (int i = 0; i < frame - maxLag; i++)
                {
                    double a = x[at + i], b = x[at + i + lag];
                    s += a * b; ea += a * a; eb += b * b;
                }
                double c = ea > 0 && eb > 0 ? s / Math.Sqrt(ea * eb) : 0;
                if (c > best) { best = c; bestLag = lag; }
            }
            if (best > 0.6) found.Add((double)rate / bestLag);
        }
        if (found.Count == 0) return 0;
        found.Sort();
        return found[found.Count / 2];
    }
}
'@

$CLSID_SpVoice = "96749377-3391-11D2-9EE3-00C04F797396"
$CLSID_SpFileStream = "947812B3-2AE1-4644-BA86-9E90DED7EC91"

# VoiceGarden's voices: tokens with a VoiceGardenType attribute, by the name of their key.
$ours = @{}
foreach ($hive in "HKLM:\SOFTWARE\Microsoft\Speech\Voices\Tokens", "HKCU:\SOFTWARE\Microsoft\Speech\Voices\Tokens") {
    foreach ($token in @(Get-ChildItem $hive -ErrorAction SilentlyContinue)) {
        $attributes = Get-ItemProperty (Join-Path $token.PSPath "Attributes") -ErrorAction SilentlyContinue
        if ($attributes -and $attributes.PSObject.Properties.Name -contains "VoiceGardenType") { $ours[$token.PSChildName] = $attributes.Name }
    }
}

$sp = [Activator]::CreateInstance([type]::GetTypeFromCLSID([guid]$CLSID_SpVoice))
$tokens = $sp.GetVoices()
$chosen = $null
for ($i = 0; $i -lt $tokens.Count; $i++) {
    $t = $tokens.Item($i)
    $key = ($t.Id -split "\\")[-1]
    if (-not $ours.ContainsKey($key)) { continue }
    $description = ""
    try { $description = $t.GetDescription() } catch { }
    if ([string]::IsNullOrWhiteSpace($Voice) -or $key -like "*$Voice*" -or $description -like "*$Voice*") { $chosen = $t; break }
}
if (-not $chosen) {
    Write-Host "No VoiceGarden voice found$(if ($Voice) { " like '$Voice'" })." -ForegroundColor Red
    exit 1
}
$sp.Voice = $chosen
$chosenKey = ($chosen.Id -split "\\")[-1]
Write-Host "=== Rate and pitch, through SAPI ===" -ForegroundColor Cyan
Write-Host "Voice: $($chosenKey)  '$($chosen.GetDescription())'" -ForegroundColor Yellow

$log = Join-Path $env:LOCALAPPDATA "VoiceGardenSAPIAdapter\log.txt"
$dir = Join-Path $env:TEMP ("voicegarden-rate-pitch-" + [guid]::NewGuid().ToString("N").Substring(0, 8))
New-Item -ItemType Directory -Force -Path $dir | Out-Null
$sentence = "The quick brown fox jumps over the lazy dog."
$failures = 0

# Speaks $what at the voice's own rate $rate, to a file, and returns what came out.
function Record([string]$name, [string]$what, [int]$rate = 0) {
    $path = Join-Path $dir "$name.wav"
    $before = if (Test-Path $log) { (Get-Item $log).Length } else { 0 }
    $file = [Activator]::CreateInstance([type]::GetTypeFromCLSID([guid]$CLSID_SpFileStream))
    $file.Open($path, 3, $false)
    $sp.AudioOutputStream = $file
    $sp.Rate = $rate
    $sp.Speak($what) | Out-Null
    $file.Close()
    $sp.AudioOutputStream = $null
    $script:logged = ""
    if (Test-Path $log) {
        $stream = [System.IO.File]::Open($log, 'Open', 'Read', 'ReadWrite')
        try {
            $null = $stream.Seek($before, [System.IO.SeekOrigin]::Begin)
            $text = (New-Object System.IO.StreamReader($stream, [System.Text.Encoding]::UTF8)).ReadToEnd()
        } finally { $stream.Close() }
        $line = @($text -split "`r?`n" | Where-Object { $_ -match 'generation begin' }) | Select-Object -Last 1
        if ($line -match 'rate (-?\d+), pitch (-?\d+)') { $script:logged = "SAPI delivered rate $($Matches[1]), pitch $($Matches[2])" }
    }
    [pscustomobject]@{
        Seconds = [Recording]::Seconds($path)
        Hz      = [Recording]::Fundamental($path)
    }
}

function Row([string]$label, $r) {
    "{0,-22} {1,6:N2} s   {2,5:N0} Hz   {3}" -f $label, $r.Seconds, $r.Hz, $script:logged
}

function Check([bool]$ok, [string]$what) {
    if ($ok) { Write-Host "  ok    $what" -ForegroundColor Green }
    else { Write-Host "  FAIL  $what" -ForegroundColor Red; $script:failures++ }
}

try {
    Write-Host ""
    Write-Host "The voice's own settings, the rate set as a property, and SAPI's tags:" -ForegroundColor Yellow
    $own = Record "own" $sentence
    Row "as itself" $own
    $slow = Record "slow-property" $sentence -5
    Row "rate -5 (property)" $slow
    $fast = Record "fast-property" $sentence 5
    Row "rate +5 (property)" $fast
    $slowTag = Record "slow-tag" "<rate absspeed='-5'>$sentence</rate>"
    Row "rate -5 (tag)" $slowTag
    $high = Record "high" "<pitch absmiddle='10'>$sentence</pitch>"
    Row "pitch +10" $high
    $low = Record "low" "<pitch absmiddle='-10'>$sentence</pitch>"
    Row "pitch -10" $low

    Write-Host ""
    Write-Host "A change inside one utterance: the second sentence at rate +10." -ForegroundColor Yellow
    # Both open with a tag: SAPI parses the tags of an utterance only when it opens
    # with one, and otherwise reads a tag in the middle of it aloud as words.
    $flat = Record "two-sentences" "<rate absspeed='0'>The quick brown fox jumps over the lazy dog. Pack my box with five dozen liquor jugs.</rate>"
    Row "both as itself" $flat
    $changed = Record "two-sentences-changed" "<rate absspeed='0'>The quick brown fox jumps over the lazy dog. <rate absspeed='10'>Pack my box with five dozen liquor jugs.</rate></rate>"
    Row "second at +10" $changed

    Write-Host ""
    Write-Host "Checks:" -ForegroundColor Yellow
    Check ($own.Seconds -gt 0) "the voice spoke at all"
    if ($own.Seconds -gt 0) {
        Check ($slow.Seconds -gt 1.25 * $own.Seconds) ("rate -5 is slower: {0:N2} s against {1:N2} s" -f $slow.Seconds, $own.Seconds)
        Check ($fast.Seconds -lt 0.80 * $own.Seconds) ("rate +5 is faster: {0:N2} s against {1:N2} s" -f $fast.Seconds, $own.Seconds)
        Check ([math]::Abs($slowTag.Seconds - $slow.Seconds) -lt 0.15 * $own.Seconds) ("a tag and a property come to the same thing: {0:N2} s and {1:N2} s" -f $slowTag.Seconds, $slow.Seconds)
        if ($own.Hz -gt 0) {
            Check ($high.Hz -gt 1.2 * $own.Hz) ("pitch +10 is higher: {0:N0} Hz against {1:N0} Hz" -f $high.Hz, $own.Hz)
            Check ($low.Hz -lt 0.85 * $own.Hz) ("pitch -10 is lower: {0:N0} Hz against {1:N0} Hz" -f $low.Hz, $own.Hz)
        } else {
            Check $false "no voiced frames found in the recording: the pitch cannot be measured"
        }
        Check ([math]::Abs($high.Seconds / $own.Seconds - 1) -lt 0.25 -and [math]::Abs($low.Seconds / $own.Seconds - 1) -lt 0.25) ("pitch alone keeps about the time it takes: {0:N2} s and {1:N2} s against {2:N2} s" -f $high.Seconds, $low.Seconds, $own.Seconds)
        Check ($changed.Seconds -lt 0.85 * $flat.Seconds) ("a change inside an utterance takes effect: {0:N2} s against {1:N2} s" -f $changed.Seconds, $flat.Seconds)
    }
} catch {
    Write-Host "ERROR: $_" -ForegroundColor Red
    $failures++
} finally {
    [void][System.Runtime.InteropServices.Marshal]::ReleaseComObject($sp)
}

if ($Keep) { Write-Host ""; Write-Host "Recordings kept in $dir" -ForegroundColor Yellow }
else { Remove-Item $dir -Recurse -Force -ErrorAction SilentlyContinue }
Write-Host ""
Write-Host "$(if ($failures -eq 0) { 'PASS' } else { 'FAIL' }): $failures check(s) failed" -ForegroundColor $(if ($failures -eq 0) { 'Green' } else { 'Red' })
exit $failures
