# GoalsGuild Coach (.NET)

Cross-platform rewrite of **GoalsGuild Coach** in C# / .NET 8 with Avalonia UI. One codebase builds for **macOS** (arm64 + x86_64) and **Windows** x64.

Ported from the Python/PySide6 app in [HRCoach](https://github.com/goalsguild/HRCoach) (`wingman/` package).

## Features

- Live interview coaching with real-time transcription and AI suggestions
- Audio capture: WASAPI loopback (Windows), ScreenCaptureKit stub + virtual devices (macOS)
- Local Whisper (`Whisper.net`) + cloud STT (OpenAI, Groq, Deepgram)
- LLM providers: Ollama, **MLX-LM** (Apple Silicon via Python bridge), OpenAI, Anthropic, Gemini, Groq, OpenRouter
- RAG knowledge base (SQLite + vector search)
- Practice mode, career tools (CV, cover letter, JD match, keywords, LinkedIn)
- License validation against `https://www.goalsguild.com/api`
- MCP servers (transcription, RAG, calendar, Notion)
- i18n: en, pt, es, fr

## Requirements

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- macOS 12+ or Windows 10+
- Optional: Python 3.11+ with `mlx-lm` for local MLX LLM on Apple Silicon
- Optional: Ollama for local LLM/embeddings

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
dotnet test --settings coverlet.runsettings --collect:"XPlat Code Coverage"
```

**419 tests**, **90% line coverage** across core libraries (see `TestResults/CoverageReport/Summary.txt` after running with ReportGenerator).

## Packaging

```bash
# macOS
bash scripts/package-macos.sh arm64

# Windows (on a Windows machine)
pwsh scripts/package-windows.ps1
```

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
