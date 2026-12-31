# VoiceGarden-SAPI

Use offline and cloud voices in Windows speech applications such as Grid 3, Mind Express and Balabolka. VoiceGarden registers voices with SAPI 5 and uses [RustTtsWrapper](https://github.com/AACTools/rust-tts-wrapper) for synthesis. It grew out of [NaturalVoiceSAPIAdapter](https://github.com/gexgd0419/NaturalVoiceSAPIAdapter).

## Install your first voice

1. Download **setup.exe** and **VoiceGardenSAPIAdapter.msi** from the [latest release](https://github.com/openassistive/VoiceGarden-SAPI/releases/latest). Keep them together and run **setup.exe**. The Windows configuration app includes its .NET runtime.
2. In Quick Start, choose your language. Use **Hear it** to listen, then **Install this voice**. An offline preview may need to download the model first.
3. Reopen your speech app and select the voice by the name on the last page of Quick Start. To return to the walkthrough later, open **Advanced → Set up a voice**.

## Choose a voice

| If you want… | Where to start |
|---|---|
| Speech without internet access | Choose an offline voice such as Piper, Kokoro or MMS. Once downloaded, the model runs on your computer. **Unverified — try it and see** means the runtime has not verified that voice. |
| Phonon | The English 31m model needs no account. Some other models require a Hugging Face token and acceptance of the model’s terms. Phonon supports speed changes but not pitch. |
| Online speech without a key | Choose a Microsoft Edge voice in Quick Start. |
| A cloud service you already use | Enable the service under **Engines**, enter its details under **Credentials**, then select and install voices under **Voices**. |

Grid 3 users: choose **Install to SAPI** for the voice. If it appears but won’t speak, see [Grid 3 voice activation](docs/troubleshooting-grid3-voice-activation.md). Grid 3’s speed setting works with Piper. In the tested Grid 3 speech path its pitch slider sent the voice a neutral pitch; direct SAPI pitch tags do work.

### Clone a voice

Open **Voices → Clone a voice**, name the voice and select a model. Use **Browse** to choose a WAV file with 10–30 seconds of clear speech from one person, or **Record** to speak into your default microphone and choose **Stop recording**. **Cancel** discards the take and keeps the previous selection. Neither option uploads the audio.

The model list offers what can clone today. **PocketTTS** (English) and **ZipVoice** (Chinese + English) can be downloaded from the dialog; Qwen3-TTS local cloning is available in experimental builds. OmniVoice and the cloud services are listed with the reason they cannot be picked: the speech runtime does not yet expose their cloning to VoiceGarden.

The **Language** dropdown lists the model's own languages and feeds Windows transcription and the voice's SAPI locale. Pocket TTS needs only the recording. ZipVoice also needs the exact words spoken; you can use Windows transcription and correct the result.

These models pick their voice by sampling, so the same recording can sound different from one preview to the next ([rust-tts-wrapper#239](https://github.com/AACTools/rust-tts-wrapper/issues/239)). Save the clone, or save and install it for use in a SAPI app.

### Where voices are kept

Sherpa models live in `%LOCALAPPDATA%\VoiceGardenSAPIAdapter\models`; saved clones are under `clones` beside it. Uninstalling the adapter can leave downloads on disk. Reinstalling can therefore make old Piper, MMS or Coqui voices appear again without downloading them. To keep those models but start with an empty list, close your speech apps and move the `models` folder to a backup outside the VoiceGarden folder. Explicitly installed voice registrations are separate from model downloads.

## Command line

From the installation directory, use `voicegarden.cmd` for commands that wait and return an exit code:

```powershell
Set-Location "${env:ProgramFiles(x86)}\VoiceGardenSAPI"
.\voicegarden.cmd status
.\voicegarden.cmd voices
.\voicegarden.cmd quickstart de
.\voicegarden.cmd models list
.\voicegarden.cmd localengines list
.\voicegarden.cmd clones targets
```

## Build and test

On Windows, use Visual Studio C++ build tools (MSVC v143 and Windows SDK), the .NET 10 SDK and PowerShell. From the repository root:

```powershell
dotnet test VoiceGarden.UI.Tests\VoiceGarden.UI.Tests.csproj
dotnet test VoiceGarden.UI.UITests\VoiceGarden.UI.UITests.csproj
.\scripts\test-synthesis-pipeline.ps1
.\scripts\build-release-local.ps1 -Platforms x64,x86 -BuildSetup
```

Installer output goes to `installer-output`. See the [scripts guide](scripts/README.md) for SAPI diagnostics and the [build workflow](.github/workflows/msbuild.yml) for the release build.

[Changelog](release_notes.md) · [Privacy and optional analytics](docs/PRIVACY.md) · [License](LICENSE.txt)
