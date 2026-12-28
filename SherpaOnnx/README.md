# SherpaOnnx build dependencies

From the repository root, run `.\download-sherpa-deps.ps1 -Platforms x64,x86` to fetch the Release dependencies. Use `-Configuration Debug` for a Debug build; `-Platforms all` includes ARM64.

The script downloads matching shared-library archives from [sherpa-onnx](https://github.com/k2-fsa/sherpa-onnx/releases/tag/v1.12.23) and stages their native libraries under `SherpaOnnx/libs` and `SherpaOnnx/dlls`. These are build inputs. Download speech models in the VoiceGarden app instead.
