# A voice appears in Windows but does not speak in Grid 3

1. In VoiceGarden, find the voice under **Voices** and choose **Install to SAPI**. A downloaded Sherpa model may already appear in Balabolka because the adapter enumerates its model folder. Grid 3 uses `System.Speech` and needs a registry-backed voice it can select by name.
2. Close and reopen Grid 3. Select the voice again by its display name, for example **Piper Amy low (English)**. Voices installed before 0.9.2 may have been saved in Grid 3 under their old model IDs.
3. Try the same voice in Balabolka. If native SAPI speaks but Grid 3 does not, check the names and registrations below. If neither speaks, open `%LOCALAPPDATA%\VoiceGardenSAPIAdapter\log.txt` immediately after a test. Look for voice initialization, the model being opened and the start of synthesis.

## Check what System.Speech can select

Run this in Windows PowerShell with the same bitness as the speech app:

```powershell
Add-Type -AssemblyName System.Speech
$synth = New-Object System.Speech.Synthesis.SpeechSynthesizer
try {
    $voices = $synth.GetInstalledVoices() | ForEach-Object { $_.VoiceInfo }
    $voices | Select-Object Name, Id
    $voices | Group-Object Name | Where-Object Count -gt 1
    # Substitute a name from the list:
    $synth.SelectVoice('Piper Amy low (English)')
    $synth.Speak('Voice selection test.')
} finally {
    $synth.Dispose()
}
```

Two entries with the same **name** can make selection ambiguous even if their IDs differ. Compare the IDs before changing any registrations. VoiceGarden checks for a machine-wide Sherpa token before adding a dynamic voice. Downloaded models left under `%LOCALAPPDATA%\VoiceGardenSAPIAdapter\models` can reappear after reinstall.

If initialization fails with `0x7E` (module not found), close speech apps and repair or reinstall the matching release. `onnxruntime.dll`, `sherpa-onnx-c-api.dll`, the Rust runtime and the adapter must be from the appropriate build and architecture. Older releases had a packaging issue where DLLs from a different build overwrote the expected versions.

## Rate and pitch

Grid 3’s speed setting reached the tested Piper voice. Its pitch slider used a percentage such as `+50%`; the adapter logged `pitch 0`. The result depends on the speech path: Microsoft Hazel responded to percentages with .NET Framework 4.8, whereas its .NET 10 recordings with `+50%`, `-50%` and neutral pitch were identical.

To check the adapter independently, run `.\scripts\test-rate-pitch.ps1 -Voice amy-low` from the repository root with Amy low installed. Through native SAPI on 0.9.5, neutral measured 262 Hz, +10 measured 387 Hz and −10 measured 133 Hz, with less than 0.06 seconds’ difference in duration.
