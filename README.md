# GoalsGuild Coach (.NET)

Cross-platform rewrite of **GoalsGuild Coach** in C# / .NET 8 with Avalonia UI. One codebase builds for **macOS** (arm64 + x86_64) and **Windows** x64.

Ported from the Python/PySide6 app in [HRCoach](https://github.com/goalsguild/HRCoach) (`wingman/` package).

## Features

- Live interview coaching with real-time transcription and AI suggestions
- Audio capture: WASAPI loopback (Windows), ScreenCaptureKit + BlackHole fallback (macOS 13+)
- Local Whisper (`Whisper.net`) + cloud STT (OpenAI, Groq, Deepgram)
- LLM providers: Ollama, **MLX-LM** (Apple Silicon via Python bridge), OpenAI, Anthropic, Gemini, Groq, OpenRouter
- RAG knowledge base (SQLite + vector search)
- Practice mode, career tools (CV, cover letter, JD match, keywords, LinkedIn)
- License validation against `https://www.goalsguild.com/api`
- Deep links (`goalscoach://`), native tray menu, OS notifications
- MCP servers (transcription, RAG, calendar, Notion)
- i18n: en, pt, es, fr (nav, panels, onboarding, settings, help)
- Coaching overlay: styled tip cards, minimize, drag, auto-hide after session end

## Requirements

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- macOS 13+ (ScreenCaptureKit) or Windows 10+
- Optional: Python 3.11+ with `mlx-lm` for local MLX LLM on Apple Silicon
- Optional: Ollama for local LLM/embeddings
- Optional: Xcode command-line tools (Swift) to build the SCK audio helper on macOS
- Windows MSI: [WiX Toolset](https://wixtoolset.org/) (`candle.exe`, `light.exe`) on PATH

## Quick start

```bash
git clone https://github.com/YOUR_USER/GoalsGuildCoach.git
cd GoalsGuildCoach
dotnet restore
GOALSGUILD_DEV_MODE=1 dotnet run --project src/Coach.App
```

Dev mode skips license validation (mirrors Python `GOALSGUILD_DEV_MODE=1`).

## Tests & coverage

```bash
dotnet test -c Release --settings coverlet.runsettings --collect:"XPlat Code Coverage" --results-directory ./coverage-results
reportgenerator -reports:"coverage-results/**/coverage.cobertura.xml" -targetdir:"coverage-report" -reporttypes:"TextSummary"
cat coverage-report/Summary.txt
```

**449 tests**, all passing. CI enforces **85% line coverage** on library assemblies (`Coach.Core` through `Coach.Mlx`; UI glue and platform-native stubs excluded — see `coverlet.runsettings`). Full solution coverage including `Coach.App` is reported locally but not gated.

Manual QA: [docs/SMOKE_TEST.md](docs/SMOKE_TEST.md)

## Packaging

```bash
# macOS (optional: --dmg --sign --notarize --upload)
bash scripts/package-macos.sh --arch arm64 --dmg

# Build ScreenCaptureKit helper (bundled automatically by package-macos.sh)
bash scripts/build-sck-helper.sh arm64

# Windows MSI: Start Menu shortcut + goalscoach:// protocol registration
pwsh scripts/package-windows.ps1 -BuildMsi
```

No-license internal builds use `scripts/package-no-license-macos.sh` / `package-no-license-windows.ps1` on branch `build/no-license` only.

## Solution layout

| Project | Role |
|---------|------|
| `Coach.Core` | Settings, event bus, sessions, outputs, engagement |
| `Coach.Audio` | Capture backends, resampling, call detection |
| `Coach.Transcription` | Whisper pipeline, cloud STT |
| `Coach.Agents` | LLM clients, coaching/practice/career agents |
| `Coach.Rag` | Document ingest, sqlite-vec store |
| `Coach.Licensing` | Validate, heartbeat, trial, prompt bundle |
| `Coach.Mlx` | MLX-LM / MLX embeddings bridge (macOS arm64) |
| `Coach.Mcp` | Model Context Protocol servers |
| `Coach.App` | Avalonia desktop UI |

## MLX on Apple Silicon

When `LLM_PROVIDER=mlx_lm`, the app spawns a Python subprocess using `mlx_lm` (same models as the Python app). Install:

```bash
pip install 'mlx-lm>=0.21.0'
```

## License

Proprietary — GoalsGuild. Backend license API unchanged from the Python app.
