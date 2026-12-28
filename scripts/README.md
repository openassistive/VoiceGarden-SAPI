# Scripts

Run these from the repository root in PowerShell on Windows.

| Task | Command |
|---|---|
| Build app, adapters and installer | `.\scripts\build-release-local.ps1 -Platforms x64,x86 -BuildSetup` |
| Check the native synthesis pipeline without installing voices | `.\scripts\test-synthesis-pipeline.ps1` |
| Measure speed, pitch and mid-utterance changes through SAPI | `.\scripts\test-rate-pitch.ps1 -Voice amy-low` (requires an installed matching voice; add `-Keep` to keep the WAV files) |
| Diagnose word highlighting | `.\scripts\test-word-boundaries.ps1` |
| Check the runtime DLL pin or ABI | `.\scripts\test-rust-dll-pin.ps1` and `.\scripts\test-rust-abi.ps1` |
| Preview registry cleanup after uninstall | `.\scripts\cleanup-voices.ps1 -DryRun` |
| Check translation coverage | `.\scripts\translate-strings.ps1 -CheckOnly` |

Registry cleanup is separate from uninstalling the MSI or deleting model downloads. For the full demo-machine reset, read [Reset-VoiceGarden.ps1](../Reset-VoiceGarden.ps1) and use `-DryRun` first: the full reset can delete models, saved settings and credentials.

Packaging helpers (`build-setup`, `build-bootstrapper`, `create-setup-payload` and `generate-setup-payload-wxs`) are called by the build. `build-catalog-snapshot.ps1` refreshes the committed quick-start tables; `generate-icons.py` regenerates the app and installer artwork.
