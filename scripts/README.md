# Scripts

## Strings

- `scripts/translate-strings.ps1`: translates the strings each `Strings.<lang>.resx` lacks and writes them in. `-CheckOnly` looks without writing; `-Languages de,fr` narrows it. Needs `npm i -g @parvineyvazov/json-translator` once. Afterwards it lists the strings to read by hand: those with a name in it, those where the English puts `{1}` before `{0}`, those that send the reader to a tab (they must call it what the tab's title does in that language), and those with a run of English left inside.

## Core scripts (keep)

- `build-all.ps1` (repo root): local build + packaging + verification flow.
- `scripts/sapi-probe.ps1`: SAPI probe for token visibility, module load paths, and `Speak` success.
  - Add `-Audible` for synchronous audible playback.
- `scripts/verify-sapi-registration.ps1`: checks COM/TokenEnums registration health.
- `scripts/verify-sherpa-integration.ps1`: quick Sherpa integration check used by local/CI flows.
- `scripts/run-sherpa-smoke-test.ps1`: compiles/runs native Sherpa smoke test.
- `scripts/clean-naturalvoice-state.ps1`: clean/reset local registry + app data state (self-elevating).
- `scripts/promote-hkcu-sherpa-tokens-to-hklm.ps1`: exports HKCU Sherpa tokens and imports them into HKLM (self-elevating).
- `scripts/test-installer-cli.ps1`: regression smoke checks for `Installer.exe` plan/direct CLI modes.
  - Also validates sample plan fixtures from `samples/install-plans/` and `InstallPlanRunner.exe` auto-plan mode.

## Diagnostic/reference scripts (optional)

- `scripts/run-sherpa-vanilla-amy-test.ps1`
- `scripts/sherpa-vanilla-amy-test.c`
- `scripts/sherpa-smoke-test.cpp`

These are useful for engine parity/debugging, but not required for normal install/use.

## Typical recovery sequence

```powershell
# 1) Clean state
.\scripts\clean-naturalvoice-state.ps1

# 2) Build + package
.\build-all.ps1 -Configuration Release -Platform x64

# 3) Register adapter (elevated shell)
& "$env:WINDIR\System32\regsvr32.exe" /s "C:\github\VoiceGardenSAPIAdapter\out\VoiceGardenSAPIAdapter.dll"

# 4) Sync model tokens
C:\github\VoiceGardenSAPIAdapter\out\SherpaOnnxConfig.exe rescan

# 5) Probe
.\scripts\sapi-probe.ps1 -VoiceId piper-en-alan-low -TimeoutSeconds 20
.\scripts\sapi-probe.ps1 -VoiceId piper-en-alan-low -Audible -TimeoutSeconds 30
```
