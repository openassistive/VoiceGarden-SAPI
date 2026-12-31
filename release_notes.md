# Changelog

## Unreleased

- **Added:** Record a reference clip with the default microphone in **Voices → Clone a voice**. Choosing an existing WAV still works.
- **Changed:** The clone dialog's language field is a dropdown of the model's own languages (PocketTTS: English; ZipVoice: Chinese and English; Qwen3-TTS: its ten languages), instead of a free-text field defaulting to `en`.
- **Changed:** Engines that cannot clone say why instead of a generic "unavailable": the speech runtime does not yet expose OmniVoice cloning through its Windows interface, and cloud cloning is not offered through the runtime. `voicegarden clones targets` lists each model's languages.
- **Known limitation:** PocketTTS and ZipVoice clones pick their voice by sampling, so the same recording can sound different from one preview to the next ([AACTools/rust-tts-wrapper#239](https://github.com/AACTools/rust-tts-wrapper/issues/239)). The dialog says so beside the model.

## 0.9.5 — 2026-12-27

- **Fixed:** Windows and SAPI application rate changes reach offline voices, including mid-utterance changes. Piper pitch changes preserve speaking duration. Phonon supports rate changes but not pitch (RustTtsWrapper 1.22.4).
- **Fixed:** Space toggles the focused voice in the Voices list. Controls have screen-reader names, and translations in 36 languages include previously missing interface text.
- **Changed:** The configuration app and setup launcher bundle .NET 10.
- **Known limitation:** Grid 3’s pitch slider still has no effect on the tested VoiceGarden voice. Direct SAPI pitch tags work.

## 0.9.4 — 2026-12-26

- **Fixed:** Piper Huayan speaks using the Mandarin pronunciation dictionary; bilingual Chinese/English Kokoro reads numbers written as digits (runtime 1.22.3). Huayan remains **Unverified**.
- **Removed:** The Polish Bass entries, whose model downloads were no longer available.

## 0.9.3 — 2026-12-26

- **Added:** Verified Cantonese Xiaomaiiwn support, including reading numbers written as digits.
- **Fixed:** Pocket TTS no longer stretches a one-word message into long speech. Out-of-range word events no longer point beyond the utterance; some accented words may still miss a highlight.
- **Fixed:** Vietnamese, Lithuanian and Gujarati offline voices can be installed. Pronunciation data improves reading of digits. Availability does not mean a voice’s pronunciation is verified.

## 0.9.2 — 2026-12-23

- **Changed:** Offline voices that generate whole sentences start sooner by speaking a shorter first clause.
- **Fixed:** Five Coqui models install without unnecessary pronunciation data. Offline voices have descriptive names in speech apps; after reinstalling a voice, you may need to select its new name.

## 0.9.1 — 2026-12-18

- **Added:** Unverified Kurdish and Tswana offline options. MMS listings show model size and verification status.
- **Fixed:** Clearer errors for unavailable pronunciation data and clearer names for voices named after training datasets.

## 0.9.0 — 2026-12-18

- **Added:** Quick Start lets you choose a language, preview a voice, install it and find it in your speech app.
- **Changed:** Long plain-text utterances start sentence by sentence. Word events follow playback more closely, and SAPI volume and stop requests reach the runtime.
- **Changed:** The installer handles registration and opens Quick Start. Unverified voices are distinguished from checked choices.

## 0.8.0

- **Added:** Phonon offline voices, model downloads through the speech runtime and optional credentials for gated models.

## 0.7.1 — 2026-12-10

- **Fixed:** Playback at incorrect sample rates and word events arriving in batches.
- **Added:** The `voicegarden.cmd` launcher waits for CLI commands and returns their exit codes.

## 0.7.0 — 2026-12-09

- **Added:** Create, preview and install local voice clones. Expanded cloud engine support and updated the Voices tab.
- **Changed:** Installer branding and administrator prompts.

## 0.6.0 — 2026-08-19

- **Changed:** Redesigned the configuration UI for keyboard and screen-reader access. Voice tokens use their actual language, with compatibility aliases where needed.
- **Fixed:** Model discovery and installation reliability. Reduced installer contents and updated translations.

## 0.5.8 — 2026-07-28

- **Changed:** Engine discovery and credential management use runtime capabilities. Improved screen-reader navigation.
- **Fixed:** Manage Models crashes and duplicate app instances.

## 0.5.2 — 2026-07-15

- **Added:** SSML and Speech Markdown pass-through, browser voice support, translated UI and a setup walkthrough.
- **Fixed:** Grid 3 and System.Speech voice selection, and language names for MMS models.

## 0.4.0

- **Changed:** Moved synthesis to RustTtsWrapper. The legacy .NET speech wrapper and EngineConfig tool are no longer supported.

[Full release archive and downloads](https://github.com/openassistive/VoiceGarden-SAPI/releases)
