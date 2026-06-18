# GoalsGuild Coach — Architecture Documentation

Cross-platform desktop application for live interview coaching, post-call review, practice mode, and career tooling. Built in **C# / .NET 8** with **Avalonia UI 12**, ported from the Python/PySide6 [HRCoach](https://github.com/goalsguild/HRCoach) app.

This document describes the **backend** (library assemblies) and **frontend** (`Coach.App` desktop shell), how they connect, and the runtime data flows.

---

## Table of Contents

1. [System Overview](#1-system-overview)
2. [Solution Structure](#2-solution-structure)
3. [Backend Architecture](#3-backend-architecture)
4. [Frontend Architecture](#4-frontend-architecture)
5. [Integration Layer](#5-integration-layer)
6. [Event Bus & Data Flow](#6-event-bus--data-flow)
7. [Session Lifecycle](#7-session-lifecycle)
8. [Configuration & Persistence](#8-configuration--persistence)
9. [External Integrations](#9-external-integrations)
10. [MCP Servers](#10-mcp-servers)
11. [Build, Packaging & CI](#11-build-packaging--ci)
12. [Testing Strategy](#12-testing-strategy)

---

## 1. System Overview

GoalsGuild Coach is a **single-process desktop app** with optional **external MCP stdio processes** for IDE/agent tooling. There is no traditional web frontend or remote backend server owned by this repo — the "backend" is a set of .NET class libraries orchestrated at startup, and the "frontend" is the Avalonia UI layer.

### High-level architecture

```mermaid
flowchart TB
    subgraph App["Coach.App — Avalonia UI"]
        Views["Views / ViewModels"]
        Coord["ApplicationCoordinator"]
        Services["Services<br/>(tray, i18n, notifications)"]
        Relay["UiEventRelay"]
        Host["AppHost / AppComponents<br/>(composition root)"]
    end

    subgraph Backend["Backend Libraries"]
        Core["Coach.Core<br/>EventBus · Sessions · Settings"]
        Audio["Coach.Audio<br/>Capture · CallDetector"]
        STT["Coach.Transcription<br/>Whisper pipeline"]
        Agents["Coach.Agents<br/>LLM · Coaching agents"]
        RAG["Coach.Rag<br/>Vector store · Ingest"]
        License["Coach.Licensing<br/>Validate · Heartbeat"]
        MLX["Coach.Mlx<br/>Apple Silicon bridge"]
    end

    subgraph External["External Services"]
        LLM["LLM APIs<br/>Ollama · OpenAI · MLX …"]
        STTCloud["Cloud STT<br/>OpenAI · Groq · Deepgram"]
        LicenseAPI["GoalsGuild License API"]
        Notion["Notion API"]
    end

    subgraph MCP["Optional — separate processes"]
        McpHost["Coach.Mcp.Host<br/>transcription · rag · calendar · notion"]
    end

    Views --> Coord
    Coord --> Host
    Coord --> Services
    Relay --> Views
    Host --> Backend
    Core <-->|"pub/sub"| Relay
    Audio --> STT
    STT --> Agents
    RAG --> Agents
    License --> Agents
    MLX --> Agents
    MLX --> RAG
    Agents --> LLM
    STT --> STTCloud
    License --> LicenseAPI
    Agents --> Notion
    McpHost -.->|"stdio MCP"| Backend
```

### Design principles

| Principle | Implementation |
|-----------|----------------|
| **Event-driven decoupling** | `EventBus` pub/sub between audio, transcription, agents, and UI |
| **Platform isolation** | `Coach.Audio` encapsulates Windows/macOS capture differences |
| **Provider abstraction** | `ITranscriptionEngine`, `ILlmClient`, `IEmbedder` factories |
| **License as cross-cutting concern** | `LicenseGuard` gates sessions and all LLM/agent calls |
| **Coordinator pattern** | `ApplicationCoordinator` centralizes UI ↔ backend wiring |
| **MVVM separation** | ViewModels emit events; coordinator runs side effects |

---

## 2. Solution Structure

### Projects

| Project | Layer | Role |
|---------|-------|------|
| `Coach.Core` | Backend | Settings, event bus, sessions, outputs, engagement |
| `Coach.Audio` | Backend | Audio capture, resampling, call detection |
| `Coach.Transcription` | Backend | Whisper pipeline, cloud STT |
| `Coach.Agents` | Backend | LLM clients, coaching/practice/career agents |
| `Coach.Rag` | Backend | Document ingest, SQLite vector store |
| `Coach.Licensing` | Backend | Validate, heartbeat, trial, prompt bundle |
| `Coach.Mlx` | Backend | MLX-LM / MLX embeddings bridge (macOS arm64) |
| `Coach.Mcp` | Backend | Model Context Protocol server definitions |
| `Coach.Mcp.Host` | Backend | Standalone MCP stdio process entry point |
| `Coach.App` | Frontend | Avalonia desktop UI, composition root |
| `tests/*` | — | Unit/integration tests per assembly |

### Dependency graph

```mermaid
flowchart BT
    Core["Coach.Core<br/><i>foundation — no project refs</i>"]

    Audio["Coach.Audio"]
    Licensing["Coach.Licensing"]
    Mlx["Coach.Mlx"]
    Transcription["Coach.Transcription"]
    Rag["Coach.Rag"]
    Agents["Coach.Agents"]
    Mcp["Coach.Mcp"]
    App["Coach.App"]
    McpHost["Coach.Mcp.Host"]

    Audio --> Core
    Licensing --> Core
    Mlx --> Core
    Transcription --> Core
    Transcription --> Audio
    Rag --> Core
    Rag --> Mlx
    Agents --> Core
    Agents --> Licensing
    Agents --> Rag
    Mcp --> Core
    Mcp --> Transcription
    Mcp --> Rag

    App --> Core
    App --> Audio
    App --> Transcription
    App --> Agents
    App --> Rag
    App --> Licensing
    App --> Mlx
    App --> Mcp

    McpHost --> Mcp
```

---

## 3. Backend Architecture

### 3.1 Coach.Core — Foundation

**Path:** `src/Coach.Core/`

Central domain and infrastructure with no dependencies on other Coach projects.

#### Key components

| Component | File(s) | Responsibility |
|-----------|---------|----------------|
| **EventBus** | `Core/EventBus.cs` | Thread-safe async pub/sub: queue + dispatch loop; parallel handler invocation |
| **AppEvent / EventTopics** | `Core/AppEvent.cs`, `Core/EventTopics.cs` | Event envelope and canonical topic constants |
| **MeetingSession** | `Core/MeetingSession.cs` | Session entity: id, source, title, segments, language, output dir, state |
| **SessionManager** | `Core/SessionManager.cs` | Single active session; start/end orchestration; emits bus events |
| **SessionOutputWriter** | `Outputs/SessionOutputWriter.cs` | Post-call artifact writer (markdown, JSON, iCal, Notion) |
| **SessionHistoryLoader** | `History/SessionHistoryLoader.cs` | Reads past sessions from disk for history UI |
| **Settings** | `Config/Settings.cs` | Central configuration (LLM, STT, RAG, paths, license) |
| **SettingsProvider** | `Config/Settings.cs` | Loads settings from env vars + JSON |
| **EngagementStore** | `Engagement/EngagementStore.cs` | Weekly goals and session engagement metrics |
| **SingleInstanceLock** | `SingleInstanceLock.cs` | Prevents multiple app instances |

#### Session states

```mermaid
stateDiagram-v2
    [*] --> Idle
    Idle --> Active : StartSessionAsync()
    Active --> Review : EndSessionAsync()
    Review --> Idle : ClearCurrentSession()

    note right of Active
        Live capture + transcription
        Suggestion generation
    end note
    note right of Review
        Post-call agents run
        Artifacts written to disk
    end note
```

`Detecting` and `Ending` exist in the enum but are not actively driven by current code.

#### Call sources

`Teams`, `WhatsApp`, `Meet`, `Manual`, `Unknown`

---

### 3.2 Coach.Audio — Capture & Detection

**Path:** `src/Coach.Audio/`

Platform-specific audio capture and automatic call detection.

#### Abstractions

```csharp
interface IAudioCapture {
    Task StartAsync(ChannelWriter<AudioFrame> writer, CancellationToken ct);
    Task StopAsync();
}

// Factory
AudioCaptureFactory.Create(AudioCaptureSettings, Func<IAudioCapture?>? tryNative)
```

#### Capture backends

| Class | Platform | Description |
|-------|----------|-------------|
| `WindowsLoopbackCapture` | Windows | NAudio WASAPI loopback + mic |
| `MacScreenCaptureKitCapture` | macOS | ScreenCaptureKit via `sck-audio-helper` + PortAudio mic |
| `MacCompositeCapture` | macOS | BlackHole system audio + mic composite |
| `MicOnlyCapture` | All | Microphone-only fallback |
| `CompositeAudioCapture` | All | Interleaves system + mic channels |
| `WavFileCapture` | Dev | Replay WAV for testing |
| `MockAudioCapture` | Dev | Silent demo fallback |

#### Capture selection priority (`AudioCaptureMode.Auto`)

```mermaid
flowchart LR
    A["1. Dev WAV replay"] --> B["2. Native<br/>SCK / WASAPI loopback"]
    B --> C["3. Virtual<br/>BlackHole composite"]
    C --> D["4. Mic-only"]
    D --> E["5. Mock<br/>(silent fallback)"]

    style A fill:#2d3748
    style E fill:#2d3748
```

#### Call detection

`CallDetector` polls for active calls:

- **macOS:** AppleScript (`osascript`) for Teams, Meet, WhatsApp window titles
- **Windows:** Process/window title inspection

When a call is detected and `CallMonitoringEnabled` is true, the coordinator auto-starts a session.

#### Native dependencies

```mermaid
flowchart TB
    subgraph Windows
        NAudio["NAudio<br/>WASAPI loopback"]
    end

    subgraph macOS
        SCK["sck-audio-helper<br/>ScreenCaptureKit"]
        PortAudio["PortAudioSharp2<br/>microphone"]
        BH["BlackHole<br/>virtual device"]
    end

    Factory["AudioCaptureFactory"] --> Windows
    Factory --> macOS
```

| Integration | Platform |
|-------------|----------|
| NAudio (WASAPI) | Windows |
| PortAudioSharp2 | macOS mic |
| `sck-audio-helper` (Swift/ScreenCaptureKit) | macOS arm64 |
| BlackHole virtual device | macOS virtual mode |

---

### 3.3 Coach.Transcription — Speech-to-Text

**Path:** `src/Coach.Transcription/`

Streaming STT: buffers audio, segments with overlap, transcribes, emits transcript events.

#### Pipeline

```mermaid
flowchart LR
    AF["AudioFrame<br/>(from capture)"] --> AB["AudioBuffer<br/>segment + overlap"]
    AB --> ENG["ITranscriptionEngine<br/>.Transcribe()"]
    ENG --> TS["TranscriptSegment"]
    TS --> EB["EventBus"]
    EB --> S1["transcript.segment"]
    EB --> S2["transcript.updated"]
```

#### Engine abstraction

```csharp
interface ITranscriptionEngine {
    Task Load();
    Task<TranscriptResult> Transcribe(ReadOnlySpan<float> samples, int sampleRate);
}

// Factory
TranscriptionFactory.Create(TranscriptionSettings)  // local | openai | groq | deepgram
```

#### Implementations

| Engine | Provider |
|--------|----------|
| `WhisperNetEngine` | Local Whisper.net (GGML models) |
| `CloudWhisperEngine` | OpenAI `/v1/audio/transcriptions` |
| `GroqWhisperEngine` | Groq Whisper endpoint |
| `DeepgramEngine` | Deepgram listen API |
| `MockTranscriptionEngine` | Testing |

#### Speaker attribution

Compares rolling RMS of system (BlackHole/SCK) vs mic channels to label segments as `"me"` or `"them"`. `micOnlyMode` forces all segments to `"me"`.

---

### 3.4 Coach.Agents — LLM & Coaching

**Path:** `src/Coach.Agents/`

LLM-powered agents for live coaching, post-call analysis, career tools, and practice interviews.

#### Agent hierarchy

```mermaid
flowchart TD
    Base["BaseAgent<br/>RAG context · LicenseGuard · JSON parsing"]

    Base --> Suggestion["SuggestionAgent<br/>live coaching tips"]
    Base --> Summary["SummaryAgent<br/>executive summary"]
    Base --> Action["ActionAgent<br/>action items"]
    Base --> Feedback["FeedbackAgent<br/>scored feedback"]

  Base --> Cv["CvAgent"]
    Base --> Cover["CoverLetterAgent"]
    Base --> Match["MatchAgent"]
    Base --> Keyword["KeywordAgent"]
    Base --> LinkedIn["LinkedInAgent"]
    Base --> Interview["InterviewAgent<br/>practice mode Q&A"]

    style Suggestion fill:#1a365d
    style Summary fill:#1a365d
    style Action fill:#1a365d
    style Feedback fill:#1a365d
```

#### Orchestrator

`AgentOrchestrator` subscribes to session/transcript events:

| Event | Action |
|-------|--------|
| `transcript.updated` | Rate-limited suggestion generation (default every 20s) |
| `session.ended` | Sequential: Summary → Actions → Feedback → disk output |

#### LLM abstraction

```csharp
interface ILlmClient {
    Task<string> GenerateAsync(string systemPrompt, string userPrompt, CancellationToken ct);
    Task<T?> ParseJsonResponseAsync<T>(string response);
    Task<bool> HealthCheckAsync();
}

// Factory
LlmClientFactory.Create(Settings, HttpClient)
```

Supported providers: **Ollama**, **MLX-LM**, **OpenAI**, **Anthropic**, **Gemini**, **Groq**, **OpenRouter**.

#### Research service

`DuckDuckGoResearchService` scrapes company info for practice interview context.

---

### 3.5 Coach.Rag — Knowledge Base

**Path:** `src/Coach.Rag/`

Document ingestion, chunking, embedding, and SQLite vector search.

#### Pipeline

```mermaid
flowchart LR
    Doc["PDF · DOCX · TXT · MD"] --> Chunk["SmartChunker<br/>size + overlap"]
    Chunk --> Embed["IEmbedder<br/>.EmbedBatchAsync()"]
    Embed --> Store["SqliteVectorStore<br/>.AddChunks()"]
    Store --> EB["EventBus<br/>document.ingested"]
```

#### Components

| Component | Role |
|-----------|------|
| `DocumentIngestor` | Parse, chunk, embed, store; emits bus events |
| `SmartChunker` | Text chunking with overlap |
| `RagRetriever` | Semantic query + context formatting for agent prompts |
| `SqliteVectorStore` | SQLite-backed vector storage + cosine search |
| `DocsWatcher` | Polls `DocsDir` and auto-ingests new files |
| `HashEmbeddingFallback` | Deterministic fallback when embedder fails |

#### Embedder factory

```csharp
EmbedderFactory.Create(Settings, HttpClient, EventBus?)
// Providers: ollama (default), mlx
```

Storage path: `{ChromaDbDir}/vectors.db`

---

### 3.6 Coach.Licensing — License Management

**Path:** `src/Coach.Licensing/`

License validation, runtime session tokens, encrypted prompt bundles, heartbeat.

#### Runtime model

```mermaid
sequenceDiagram
    participant App
    participant API as GoalsGuild License API
    participant Store as LicenseStore
    participant Guard as LicenseGuard
    participant Agent as Agents / SessionManager

    App->>API: validate(license_key, machine_id)
    API-->>App: session_token + prompt_bundle
    App->>Store: persist token + bundle
    App->>Guard: SetRuntimeLicenseState()
    Guard->>Guard: derive audio_gate HMAC

    loop Every licensed operation
        Agent->>Guard: AssertLicensed()
        Guard->>Guard: validate token + audio_gate
        Guard-->>Agent: OK or throw
    end

    loop Background heartbeat
        App->>API: heartbeat(session_token)
    end
```

#### Key classes

| Class | Role |
|-------|------|
| `LicenseGuard` | `AssertLicensed()` — gates sessions and agent calls |
| `LicenseService` | Validate, trial activation, cached validation, heartbeat loop |
| `LicenseApiClient` | HTTP client to license API |
| `LicenseStore` | Persist keys, tokens, expiry, trial flag |
| `PromptCrypto` | Encrypted licensed prompt bundle handling |
| `DevMode` / `BuildFlavor` | Dev bypass (`GOALSGUILD_DEV_MODE=1`) and no-license builds |

#### Dev mode

Set `GOALSGUILD_DEV_MODE=1` to skip license validation during development.

---

### 3.7 Coach.Mlx — Apple Silicon Bridge

**Path:** `src/Coach.Mlx/`

MLX-LM and MLX embeddings via Python subprocesses. **macOS arm64 only.**

| Class | Role |
|-------|------|
| `MlxLmClient` | LLM generation via `mlx_lm` Python package |
| `MlxEmbedderBridge` | Embeddings via `mlx_embeddings` Python package |
| `MlxSubprocessRunner` | `python3 -c` subprocess IPC |

Used when `LLM_PROVIDER=mlx_lm` or `RAG_EMBED_PROVIDER=mlx`.

---

### 3.8 Coach.Mcp — Model Context Protocol

**Path:** `src/Coach.Mcp/`

MCP server definitions exposing tools over **stdio** for external agent/IDE integration.

| Server | Tools |
|--------|-------|
| **Transcription** | `GetLiveTranscript`, `GetFullTranscript`, `SearchTranscript`, `ListSessions`, `GetSessionTranscript` |
| **RAG** | `SearchKnowledgeBase`, `IngestDocument`, `ListDocuments`, `DeleteDocument` |
| **Calendar** | `CreateCalendarEvent`, `CreateEventsFromActions` |
| **Notion** | `GetNotionDatabases`, `ExportSummaryToNotion` |

`Coach.Mcp.Host` is a standalone entry point:

```bash
dotnet run --project src/Coach.Mcp.Host -- transcription
dotnet run --project src/Coach.Mcp.Host -- rag
```

---

## 4. Frontend Architecture

### 4.1 Technology Stack

| Technology | Version | Purpose |
|------------|---------|---------|
| Avalonia | 12.0.4 | Cross-platform UI framework |
| CommunityToolkit.Mvvm | 8.4.0 | MVVM helpers (`ObservableObject`, `[RelayCommand]`) |
| Fluent Theme | — | Dark theme (default) |
| Inter font | — | Typography |

### 4.2 Application Bootstrap

```mermaid
flowchart TD
    Main["Program.Main()"]
    Main --> Crash["Crash logging handlers"]
    Main --> Settings["SettingsProvider.GetSettings()<br/>EnsureDirs()"]
    Main --> Lock["SingleInstanceLock<br/>(relay deep-link if 2nd instance)"]
    Main --> Avalonia["Avalonia AppBuilder<br/>ClassicDesktopLifetime"]

    Avalonia --> AppInit["App.OnFrameworkInitializationCompleted()"]
    AppInit --> Startup["StartupAsync()"]

    Startup --> Splash["SplashWindow"]
    Startup --> Build["AppHost.BuildComponents()<br/><i>background thread</i>"]
    Startup --> Coord["ApplicationCoordinator"]
    Startup --> Windows["MainWindow + OverlayWindow"]
    Startup --> Tray["NativeTrayHost + NativeApplicationMenu"]
    Startup --> Onboard{"First run?"}
    Onboard -->|yes| OnbWin["OnboardingWindow"]
    Onboard -->|no| Init
    OnbWin --> Init["coordinator.InitializeAsync()"]
```

### 4.3 Project Layout

```mermaid
flowchart TD
    Root["Coach.App/"]

    Root --> Entry["Program.cs · App.axaml(.cs)"]
    Root --> Comp["AppHost.cs · AppComponents.cs"]
    Root --> Coord["ApplicationCoordinator.cs"]
    Root --> Bridge["AudioPipelineBridge.cs"]

    Root --> VM["ViewModels/"]
    VM --> VM1["MainWindowViewModel"]
    VM --> VM2["DashboardViewModel"]
    VM --> VM3["PanelViewModels<br/>(8 panels)"]
    VM --> VM4["PracticeWindowViewModel"]

    Root --> Views["Views/"]
    Views --> V1["MainWindow · OverlayWindow"]
    Views --> V2["Onboarding · Practice · Splash"]
    Views --> V3["Panels/ (8 feature panels)"]

    Root --> Svc["Services/"]
    Svc --> S1["UiEventRelay · UiThread"]
    Svc --> S2["TrayIconService · NativeTrayHost"]
    Svc --> S3["DesktopShell · Notifications"]

    Root --> Other["I18n/ · DeepLink/ · Converters/ · Styles/ · Assets/"]
```

### 4.4 Windows

| Window | DataContext | Purpose |
|--------|-------------|---------|
| **SplashWindow** | Code-behind | Loading during backend initialization |
| **MainWindow** | `MainWindowViewModel` | Primary shell: sidebar nav + panel content |
| **OverlayWindow** | `OverlayViewModel` | Always-on-top floating live coaching tips |
| **OnboardingWindow** | `OnboardingViewModel` | First-run wizard (license, prereqs, language) |
| **PracticeWindow** | `PracticeWindowViewModel` | Separate modal flow for mock interviews |
| **HelpDialog** | — | Context help per panel |

### 4.5 Navigation & Panels

MainWindow uses **DataTemplates keyed by ViewModel type** — no explicit navigation frame:

```xml
<ContentControl Content="{Binding ActivePanel}" />

<Window.DataTemplates>
  <DataTemplate DataType="vm:DashboardViewModel">
    <panels:DashboardPanel />
  </DataTemplate>
  <!-- ... 7 more panels ... -->
</Window.DataTemplates>
```

#### Feature panels

| Panel | ViewModel | Features |
|-------|-----------|----------|
| **Dashboard** | `DashboardViewModel` | Live session controls, transcript, tips, audio levels |
| **Knowledge** | `KnowledgeViewModel` | Document upload, ingest status, delete |
| **History** | `HistoryViewModel` | Past sessions list, open for review |
| **Review** | `ReviewViewModel` | Post-call summary, feedback, actions |
| **Practice** | `PracticeViewModel` | Mock interview launcher |
| **Career** | `CareerViewModel` | CV, cover letter, JD match, keywords, LinkedIn |
| **Settings** | `SettingsViewModel` | LLM, STT, audio, RAG, license, language |
| **Help** | `HelpViewModel` | In-app documentation |

Navigation is driven by sidebar `ListBox` bound to `NavigationItems`. Programmatic navigation via `MainWindowViewModel.NavigateTo("review")` (e.g., after session end).

```mermaid
flowchart LR
    Sidebar["Sidebar ListBox<br/>NavigationItems"] -->|select| Active["ActivePanel<br/>ContentControl"]
    Active --> DT{"DataTemplate<br/>by ViewModel type"}
    DT --> Dashboard["DashboardPanel"]
    DT --> Knowledge["KnowledgePanel"]
    DT --> History["HistoryPanel"]
    DT --> Review["ReviewPanel"]
    DT --> Practice["PracticePanel"]
    DT --> Career["CareerPanel"]
    DT --> Settings["SettingsPanel"]
    DT --> Help["HelpPanel"]

    Coord["ApplicationCoordinator"] -.->|"NavigateTo('review')"| Sidebar
```

### 4.6 MVVM Pattern

#### ViewModelBase

```csharp
public abstract class ViewModelBase : ObservableObject {
    protected string T(string key) => Strings.T(key);
    public virtual void RefreshStrings() { }
    public string? PanelHelpTopic { get; protected set; }
}
```

#### Coordinator-as-presenter

ViewModels **do not call backend directly**:

```mermaid
sequenceDiagram
    participant View as View (AXAML)
    participant VM as ViewModel
    participant Coord as ApplicationCoordinator
    participant Backend as Backend Services
    participant Relay as UiEventRelay
    participant EB as EventBus

    View->>VM: User action (command)
    VM->>Coord: C# event<br/>(StartSessionRequested, etc.)
    Coord->>Backend: async operation
    Backend->>EB: publish event
    EB->>Relay: topic handler
    Relay->>VM: UiThread.Post() → update properties
    VM-->>View: INotifyPropertyChanged
```

```csharp
// ViewModel
public event Func<string, string?, Task>? StartSessionRequested;

[RelayCommand(CanExecute = nameof(CanStart))]
private async Task StartSession() =>
    await (StartSessionRequested?.Invoke("Manual", null) ?? Task.CompletedTask);

// Coordinator
dashboard.StartSessionRequested += (source, title) => StartSessionAsync(source, title);
```

#### CommunityToolkit.Mvvm usage

- `[ObservableProperty]` for bindable fields
- `[RelayCommand]` / `[RelayCommand(CanExecute = ...)]` for user actions
- `partial void OnXChanged` for derived state

### 4.7 ApplicationCoordinator

Central orchestrator owning all ViewModels and wiring backend services.

#### Responsibilities

| Concern | Mechanism |
|---------|-----------|
| Session lifecycle | `StartSessionAsync` / `EndSessionAsync` → SessionManager + AudioPipelineBridge |
| Auto call detection | `CallDetector` when `CallMonitoringEnabled` |
| Practice interviews | `RunPracticeAsync` → PracticeWindow + PracticeRecordingService |
| Career tools | Runs agents, publishes to EventBus, relay updates Career panel |
| Settings persistence | `SaveSettings()` writes env + secrets, rebuilds STT engine |
| History/Review | Loads session manifests, populates ReviewViewModel |
| License gating | `CheckLicenseOrNotify()` before gated operations |
| Background work | DocsWatcher, license heartbeat |
| Onboarding | `ShouldShowOnboarding()` / `CompleteOnboarding()` |

### 4.8 Services

#### AudioPipelineBridge

Bridges audio capture to transcription pipeline:

```mermaid
flowchart LR
    Cap["IAudioCapture<br/>.StartAsync()"] --> FW["ChannelWriter<br/>AudioFrame"]
    FW --> Bridge["AudioPipelineBridge<br/>BridgeLoopAsync<br/><i>capacity 200</i>"]
    Bridge --> PR["ChannelReader<br/>PipelineAudioChunk"]
    PR --> TP["TranscriptionPipeline<br/>.StartAsync()"]
```

Created per session; disposed on session end.

#### UiEventRelay

```mermaid
flowchart LR
    EB["EventBus<br/>publish"] --> Relay["UiEventRelay<br/>.Subscribe()"]
    Relay --> UI["UiThread.Post()"]
    UI --> VM["ViewModel<br/>property updates"]
```

#### Tray & Notifications

- `TrayIconService` — session state, notification queue, menu action events
- `NativeTrayHost` — Avalonia `TrayIcon` with native menu
- `SystemNotificationService` — OS-level notifications

### 4.9 Overlay Window

```mermaid
flowchart LR
    subgraph MainApp["MainWindow"]
        Dashboard["DashboardPanel<br/>transcript + tips"]
    end

    subgraph Overlay["OverlayWindow — topmost"]
        Cards["Suggestion cards<br/>max 24"]
        Controls["Live badge · minimize · drag"]
    end

    Orch["AgentOrchestrator"] -->|"suggestions.ready"| Relay["UiEventRelay"]
    Relay --> Dashboard
    Relay --> Cards
    Session["session.started"] -->|"show"| Overlay
    SessionEnd["session.ended"] -->|"auto-hide after 2 min"| Overlay
```

Separate **topmost, transparent, non-taskbar** window for live coaching during calls.

- Shows AI suggestion cards (max 24)
- Live badge, minimize, drag support
- Auto-hides 2 minutes after session ends
- Visibility synced with `OverlayViewModel.IsVisible`

### 4.10 Internationalization

Static catalog in `I18n/Strings.cs`:

- Languages: **en**, **pt**, **es**, **fr**
- API: `Strings.SetLanguage()`, `Strings.T(key)`, `Strings.T(key, args)`
- ViewModels implement `RefreshStrings()`; `MainWindowViewModel.RetranslateUi()` cascades to all panels

### 4.11 Deep Links

```mermaid
sequenceDiagram
    participant User
    participant OS as OS / Browser
    participant Inst2 as 2nd App Instance
    participant Relay as pending_activation.json
    participant Inst1 as Running Instance
    participant DL as DeepLinkHandler
    participant UI as Settings / Onboarding

    User->>OS: goalscoach://activate?email&token&key
    OS->>Inst2: launch with URL argv

    alt App already running
        Inst2->>Relay: write activation payload
        Inst2->>Inst2: exit
        Inst1->>DL: poll relay (750ms)
        DL->>UI: ApplyActivation()
    else First instance
        Inst2->>DL: parse argv URL
        DL->>UI: ApplyActivation()
    end
```

- **Scheme:** `goalscoach://activate?email=&token=&key=`
- Activation prefills Settings/Onboarding, navigates to Settings

---

## 5. Integration Layer

### 5.1 Composition Root (AppHost)

`AppHost.BuildComponents()` constructs the full backend stack:

```mermaid
flowchart TD
    Settings["Settings"] --> Host["AppHost.BuildComponents()"]

    Host --> EB["EventBus"]
    Host --> LLM["LlmClientFactory → ILlmClient"]
    Host --> Embed["EmbedderFactory → IEmbedder"]
    Host --> Store["SqliteVectorStore"]
    Host --> Ingest["DocumentIngestor"]
    Host --> Retriever["RagRetriever"]
    Host --> Orch["AgentOrchestrator"]
    Host --> Capture["AudioCaptureFactory → CaptureSelection"]
    Host --> Engine["TranscriptionFactory → ITranscriptionEngine"]
    Host --> Pipe["TranscriptionPipeline"]
    Host --> SM["SessionManager"]
    Host --> Lic["LicenseService"]
    Host --> Agents["Career + Practice agents"]

    EB --> Orch
    EB --> Pipe
    EB --> Ingest
    Embed --> Retriever
    Retriever --> Orch
    LLM --> Orch
    Capture --> Pipe
    Engine --> Pipe

    Host --> AC["AppComponents<br/>(typed service bag)"]
```

```csharp
public static AppComponents BuildComponents(Settings settings, ...) {
    var eventBus = new EventBus(...);
    var llm = LlmClientFactory.Create(settings, httpClient);
    var embedder = EmbedderFactory.Create(settings, httpClient, eventBus);
    var store = new SqliteVectorStore(storePath);
    var ingestor = new DocumentIngestor(chunker, embedder, store, eventBus);
    var retriever = new RagRetriever(embedder, store);
    var orchestrator = new AgentOrchestrator(eventBus, ...);
    var captureSelection = AudioCaptureFactory.Create(...);
    var engine = TranscriptionFactory.Create(...);
    var pipeline = new TranscriptionPipeline(eventBus, engine, ...);
    var sessionManager = new SessionManager(eventBus, settings, ...);
    // ... career agents, practice agent, license service
    return new AppComponents { ... };
}
```

### 5.2 AppComponents

Typed bag of all backend services, disposed on shutdown:

```csharp
public sealed class AppComponents : IAsyncDisposable {
    public Settings Settings { get; init; }
    public EventBus EventBus { get; init; }
    public SessionManager SessionManager { get; init; }
    public CaptureSelection CaptureSelection { get; init; }
    public TranscriptionPipeline Pipeline { get; init; }
    public AgentOrchestrator Orchestrator { get; init; }
    public LicenseService LicenseService { get; init; }
    public DocumentIngestor Ingestor { get; init; }
    public RagRetriever Retriever { get; init; }
    public ILlmClient LlmClient { get; init; }
    // ... optional: DocsWatcher, PracticeAgent, Career agents
}
```

---

## 6. Event Bus & Data Flow

### 6.1 Event Topics

```mermaid
flowchart LR
    subgraph Publishers
        SM["SessionManager"]
        TP["TranscriptionPipeline"]
        AO["AgentOrchestrator"]
        DI["DocumentIngestor"]
        Coord["ApplicationCoordinator"]
    end

    subgraph EventBus["EventBus"]
        EB(("pub/sub"))
    end

    subgraph Subscribers
        AO2["AgentOrchestrator"]
        Relay["UiEventRelay"]
    end

    SM -->|"session.started / ended"| EB
    TP -->|"transcript.*"| EB
    AO -->|"suggestions / summary / actions / feedback"| EB
    DI -->|"document.*"| EB
    Coord -->|"career.*"| EB

    EB --> AO2
    EB --> Relay
```

| Topic | Publisher | Subscriber(s) | Payload |
|-------|-----------|---------------|---------|
| `session.started` | SessionManager | AgentOrchestrator, UiEventRelay | `MeetingSession` |
| `session.ended` | SessionManager | AgentOrchestrator, UiEventRelay | `{ session, full_transcript, metadata, language }` |
| `transcript.segment` | TranscriptionPipeline | UiEventRelay | `TranscriptSegment` |
| `transcript.updated` | TranscriptionPipeline | AgentOrchestrator | `TranscriptSegment` |
| `suggestions.ready` | AgentOrchestrator | UiEventRelay | `{ suggestions, quick_topics, ... }` |
| `summary.ready` | AgentOrchestrator | UiEventRelay | Summary dict |
| `actions.ready` | AgentOrchestrator | UiEventRelay | `{ actions: [...] }` |
| `feedback.ready` | AgentOrchestrator | UiEventRelay | Feedback dict |
| `status.changed` | Pipeline, Orchestrator, Embedders | UiEventRelay | `{ status, detail?, bh_rms?, mic_rms? }` |
| `document.ingested` | DocumentIngestor | UiEventRelay | `IngestResult` |
| `document.deleted` | DocumentIngestor | — | `{ doc_id }` |
| `career.*` | ApplicationCoordinator | UiEventRelay | Career agent result dicts |

### 6.2 Live Session Flow

```mermaid
flowchart TD
    Trigger["CallDetector or UI"] --> Start["SessionManager.StartSessionAsync()"]
    Start --> E1["session.started"]
    E1 --> Capture["IAudioCapture"]
    Capture --> Bridge["AudioPipelineBridge"]
    Bridge --> Pipe["TranscriptionPipeline"]
    Pipe --> E2["transcript.segment"]
    Pipe --> E3["transcript.updated"]
    E2 --> Relay["UiEventRelay → Dashboard / Overlay"]
    E3 --> Orch["AgentOrchestrator<br/><i>throttled suggestions</i>"]
    Orch --> E4["suggestions.ready"]
    E4 --> Relay
```

### 6.3 Post-Call Flow

```mermaid
flowchart TD
    End["User ends session<br/>or call window closes"] --> SM["SessionManager.EndSessionAsync()"]
    SM --> E1["session.ended"]
    E1 --> Orch["AgentOrchestrator"]

    Orch --> S["SummaryAgent"]
    S --> A["ActionAgent"]
    A --> F["FeedbackAgent"]

    S --> E2["summary.ready"]
    A --> E3["actions.ready"]
    F --> E4["feedback.ready"]

    F --> Out["SessionOutputWriter"]
    Out --> Files["transcript.md · summary.md<br/>actions.json · feedback.json<br/>manifest.json · optional .ics / Notion"]

    E4 --> UI["UI navigates to Review panel"]
```

---

## 7. Session Lifecycle

```mermaid
stateDiagram-v2
    [*] --> Idle

    state Idle {
        [*] --> Waiting
    }

    state Active {
        [*] --> Capturing
        Capturing --> Transcribing : audio frames
        Transcribing --> Suggesting : transcript.updated
        Suggesting --> Capturing : throttled interval
    }

    state Review {
        [*] --> PostCallAgents
        PostCallAgents --> WritingArtifacts
        WritingArtifacts --> ShowReviewUI
    }

    Idle --> Active : license OK + StartSessionAsync()
    Active --> Review : EndSessionAsync()
    Review --> Idle : ClearCurrentSession()

    note right of Active
        Overlay visible
        transcript.md snapshots
    end note
```

### 7.1 Start Session

1. License check (`LicenseGuard.AssertLicensed`)
2. `SessionManager.StartSessionAsync(source, title?)`
3. `MeetingSession.Start()` creates output dir: `{timestamp}_{source}_{slug}`
4. `session.started` event emitted
5. `AudioPipelineBridge` created connecting capture → pipeline
6. `IAudioCapture.StartAsync()` + `TranscriptionPipeline.StartAsync()`
7. Overlay window shown

### 7.2 Live Session

1. Audio frames flow: Capture → Bridge → Pipeline
2. Pipeline segments audio, transcribes, emits `transcript.segment` / `transcript.updated`
3. Segments appended to `MeetingSession.Segments`
4. `transcript.md` snapshots persisted to output dir
5. `AgentOrchestrator` generates suggestions on `transcript.updated` (throttled by `SuggestionInterval`, default 20s)
6. Suggestions displayed in overlay + dashboard

### 7.3 End Session

1. Stop capture + pipeline
2. `SessionManager.EndSessionAsync()`
3. `session.ended` event with full transcript
4. Post-call agent chain: Summary → Actions → Feedback
5. `SessionOutputWriter` writes artifacts to `session.OutputDir`
6. `SessionManager.ClearCurrentSession()`
7. Overlay auto-hides after delay
8. UI navigates to Review panel

### 7.4 Auto-Detection

When `CallMonitoringEnabled` is true:

```mermaid
sequenceDiagram
    participant CD as CallDetector
    participant Coord as ApplicationCoordinator
    participant SM as SessionManager

    loop Poll interval
        CD->>CD: check Teams / Meet / WhatsApp
    end

    CD->>Coord: call detected
    Coord->>SM: StartSessionAsync(source)
    Note over Coord: _autoDetectedSession = true

    loop Until call window closes
        CD->>CD: poll
    end

    CD->>Coord: call ended
    Coord->>SM: EndSessionAsync()
```

---

## 8. Configuration & Persistence

### 8.1 Settings

Loaded from environment variables and JSON config file via `SettingsProvider`.

#### Key settings groups

| Group | Settings |
|-------|----------|
| **LLM** | `LlmProvider`, `LlmModel`, API keys, `OllamaBaseUrl`, `MlxLmMaxTokens` |
| **STT** | `TranscriptionProvider`, `WhisperModel`, `DeepgramApiKey`, segment/overlap duration |
| **Audio** | `AudioCaptureMode`, `SampleRate`, `BlackholeDeviceName`, `SpeakerSwap` |
| **RAG** | `RagChunkSize`, `RagChunkOverlap`, `RagTopK`, `RagEmbedProvider` |
| **Coaching** | `SuggestionInterval`, `SilenceThreshold`, `EngagementWeeklyGoal` |
| **License** | `LicenseApiUrl`, `LicenseHeartbeatIntervalSeconds` |
| **Paths** | `DataDir`, `SessionsDir`, `KnowledgeBaseDir`, `ChromaDbDir`, `DocsDir` |
| **UI** | `UiLanguage`, `CallMonitoringEnabled` |
| **Integrations** | `NotionToken`, `NotionDefaultPageId` |

### 8.2 Data directories

Default locations (platform-specific via `SettingsPaths`):

```mermaid
flowchart TD
    Root["{AppSupport}/"]

    Root --> Sessions["sessions/<br/>per-session output dirs"]
    Root --> KB["knowledge_base/<br/>ingested doc metadata"]
    Root --> Chroma["chroma_db/vectors.db<br/>SQLite vector store"]
    Root --> Docs["docs/<br/>watched folder"]

    Sessions --> SessionDir["{timestamp}_{source}_{slug}/"]
    SessionDir --> M1["manifest.json"]
    SessionDir --> M2["transcript.md"]
    SessionDir --> M3["summary.md"]
    SessionDir --> M4["actions.json · feedback.json"]
    SessionDir --> M5["optional: calendar.ics"]
```

### 8.3 Secrets

API keys and license keys stored via `FileSecretStore` / `InMemorySecretStore`, separate from settings JSON.

---

## 9. External Integrations

```mermaid
flowchart TB
    subgraph App["GoalsGuild Coach"]
        Agents["Coach.Agents"]
        STT["Coach.Transcription"]
        RAG["Coach.Rag"]
        Lic["Coach.Licensing"]
    end

    subgraph LLM["LLM Providers"]
        Ollama["Ollama"]
        MLX["MLX-LM<br/>(Python)"]
        OpenAI["OpenAI"]
        Anthropic["Anthropic"]
        Gemini["Gemini"]
        GroqLLM["Groq"]
        OR["OpenRouter"]
    end

    subgraph STTProviders["STT Providers"]
        Whisper["Whisper.net<br/>(local)"]
        OpenAISTT["OpenAI Whisper"]
        GroqSTT["Groq Whisper"]
        Deepgram["Deepgram"]
    end

    subgraph Embed["Embedding Providers"]
        OllamaEmb["Ollama embeddings"]
        MlxEmb["MLX embeddings"]
    end

    subgraph Other["Other"]
        LicenseAPI["GoalsGuild License API"]
        NotionAPI["Notion API"]
        DDG["DuckDuckGo<br/>(practice research)"]
    end

    Agents --> LLM
    STT --> STTProviders
    RAG --> Embed
    MLX --> LLM
    MLX --> Embed
    Lic --> LicenseAPI
    Agents --> NotionAPI
    Agents --> DDG
```

### 9.1 LLM Providers

| Provider | Client | Endpoint |
|----------|--------|----------|
| Ollama | `OllamaLlmClient` | Local `/api/generate` |
| MLX-LM | `MlxLlmClientAdapter` | Python subprocess (`Coach.Mlx`) |
| OpenAI | `OpenAiLlmClient` | Chat completions |
| Anthropic | `AnthropicLlmClient` | Messages API |
| Gemini | `GeminiLlmClient` | Google Generative Language API |
| Groq | `GroqLlmClient` | OpenAI-compatible API |
| OpenRouter | `OpenRouterLlmClient` | OpenAI-compatible API |

### 9.2 STT Providers

| Provider | Engine | API |
|----------|--------|-----|
| Local | `WhisperNetEngine` | Whisper.net (on-device) |
| OpenAI | `CloudWhisperEngine` | `/v1/audio/transcriptions` |
| Groq | `GroqWhisperEngine` | Groq Whisper endpoint |
| Deepgram | `DeepgramEngine` | `api.deepgram.com/v1/listen` |

### 9.3 Embedding Providers

| Provider | Embedder | API |
|----------|----------|-----|
| Ollama | `OllamaEmbedder` | `/api/embeddings` |
| MLX | `MlxEmbedder` | Python subprocess (`Coach.Mlx`) |

### 9.4 Other Integrations

| Service | Usage |
|---------|-------|
| **GoalsGuild License API** | Validation, trial, heartbeat |
| **Notion API** | Post-call export, MCP tools |
| **DuckDuckGo** | Practice mode company research |

### 9.5 Native Code

| Component | Platform | Purpose |
|-----------|----------|---------|
| `sck-audio-helper` | macOS arm64 | ScreenCaptureKit system audio |
| NAudio | Windows | WASAPI loopback |
| PortAudioSharp2 | macOS | Microphone input |
| BlackHole | macOS | Virtual audio device |

---

## 10. MCP Servers

Model Context Protocol servers run as **separate stdio processes** for IDE/agent tooling.

```mermaid
flowchart LR
    IDE["IDE / Agent<br/>(Cursor, Claude Desktop, …)"]
    IDE <-->|"stdio MCP"| Host["Coach.Mcp.Host"]

    Host --> T["transcription<br/>GetLiveTranscript · SearchTranscript · …"]
    Host --> R["rag<br/>SearchKnowledgeBase · IngestDocument · …"]
    Host --> C["calendar<br/>CreateCalendarEvent · …"]
    Host --> N["notion<br/>ExportSummaryToNotion · …"]

    T --> Disk["Session transcripts<br/>on disk"]
    R --> DB["SqliteVectorStore"]
    N --> Notion["Notion API"]
```

### Server types

```bash
# Transcription tools (live + historical transcripts)
dotnet run --project src/Coach.Mcp.Host -- transcription

# RAG tools (knowledge base search/ingest)
dotnet run --project src/Coach.Mcp.Host -- rag

# Calendar tools (iCal event creation)
dotnet run --project src/Coach.Mcp.Host -- calendar

# Notion tools (database list, summary export)
dotnet run --project src/Coach.Mcp.Host -- notion
```

### Tool summary

| Server | Tools |
|--------|-------|
| Transcription | `GetLiveTranscript`, `GetFullTranscript`, `SearchTranscript`, `ListSessions`, `GetSessionTranscript` |
| RAG | `SearchKnowledgeBase`, `IngestDocument`, `ListDocuments`, `DeleteDocument` |
| Calendar | `CreateCalendarEvent`, `CreateEventsFromActions` |
| Notion | `GetNotionDatabases`, `ExportSummaryToNotion` |

---

## 11. Build, Packaging & CI

### 11.1 Development

```bash
dotnet restore
GOALSGUILD_DEV_MODE=1 dotnet run --project src/Coach.App
```

### 11.2 Packaging

| Platform | Script | Output |
|----------|--------|--------|
| macOS | `scripts/package-macos.sh` | `.app` bundle, optional `.dmg` |
| macOS (App Store) | `scripts/package-app-store-macos.sh` | Sandboxed build |
| Windows | `scripts/package-windows.ps1` | Folder + optional MSI |
| SCK helper | `scripts/build-sck-helper.sh` | Native audio helper binary |

### 11.3 CI

```mermaid
flowchart LR
    Push["git push / PR"] --> GHA["GitHub Actions<br/>.github/workflows/ci.yml"]
    GHA --> Build["dotnet build"]
    GHA --> Test["dotnet test + coverage"]
    Test --> Gate{"≥ 85% line coverage<br/>on library assemblies?"}
    Gate -->|pass| OK["CI green"]
    Gate -->|fail| Fail["CI red"]
```

GitHub Actions enforces **85% line coverage** on library assemblies (`Coach.Core` through `Coach.Mlx`; UI glue excluded — see `coverlet.runsettings`).

---

## 12. Testing Strategy

```mermaid
flowchart TB
    subgraph Tests["Test Projects"]
        T1["Coach.Core.Tests"]
        T2["Coach.Audio.Tests"]
        T3["Coach.Transcription.Tests"]
        T4["Coach.Agents.Tests"]
        T5["Coach.Rag.Tests"]
        T6["Coach.Licensing.Tests"]
        T7["Coach.Mlx.Tests"]
        T8["Coach.Mcp.Tests"]
        T9["Coach.App.Tests"]
    end

    Tests --> Run["dotnet test -c Release<br/>+ coverlet.runsettings"]
    Run --> Report["Coverage report<br/>85% gate on libraries"]
```

### Test projects

| Project | Coverage |
|---------|----------|
| `Coach.Core.Tests` | EventBus, SessionManager, outputs, settings |
| `Coach.Audio.Tests` | Capture factories, resampling, call detection |
| `Coach.Transcription.Tests` | Pipeline, engines, audio buffer |
| `Coach.Agents.Tests` | Orchestrator, agents, LLM parsing |
| `Coach.Rag.Tests` | Ingestion, chunking, vector store |
| `Coach.Licensing.Tests` | Guard, API client, crypto |
| `Coach.Mlx.Tests` | Subprocess runner (mocked) |
| `Coach.Mcp.Tests` | MCP tool handlers |
| `Coach.App.Tests` | ViewModels, helpers, headless smoke |

### Running tests

```bash
dotnet test -c Release --settings coverlet.runsettings --collect:"XPlat Code Coverage"
```

Manual QA checklist: [docs/SMOKE_TEST.md](SMOKE_TEST.md)

---

## Appendix A: Key File Reference

| Concern | Primary Files |
|---------|---------------|
| Entry point | `src/Coach.App/Program.cs` |
| Avalonia app | `src/Coach.App/App.axaml.cs` |
| Composition root | `src/Coach.App/AppHost.cs` |
| UI orchestrator | `src/Coach.App/ApplicationCoordinator.cs` |
| Event bus | `src/Coach.Core/Core/EventBus.cs` |
| Session management | `src/Coach.Core/Core/SessionManager.cs` |
| Audio capture | `src/Coach.Audio/AudioCaptureFactory.cs` |
| Transcription | `src/Coach.Transcription/TranscriptionPipeline.cs` |
| Agent orchestration | `src/Coach.Agents/AgentOrchestrator.cs` |
| RAG retrieval | `src/Coach.Rag/Retrieval/RagRetriever.cs` |
| License guard | `src/Coach.Licensing/LicenseGuard.cs` |
| Main shell VM | `src/Coach.App/ViewModels/MainWindowViewModel.cs` |
| Event → UI bridge | `src/Coach.App/Services/UiEventRelay.cs` |
| i18n | `src/Coach.App/I18n/Strings.cs` |
| MCP servers | `src/Coach.Mcp/McpServers.cs` |

---

## Appendix B: End-to-End Sequence

Full session sequence from user action through post-call review:

```mermaid
sequenceDiagram
    participant UI as Dashboard / Tray
    participant Coord as ApplicationCoordinator
    participant SM as SessionManager
    participant EB as EventBus
    participant Cap as AudioCapture
    participant Bridge as AudioPipelineBridge
    participant TP as TranscriptionPipeline
    participant AO as AgentOrchestrator
    participant Out as SessionOutputWriter

    UI->>Coord: Start session
    Coord->>SM: StartSessionAsync()
    SM->>EB: session.started
    EB->>AO: capture session ref
    Coord->>Bridge: Create
    Coord->>Cap: StartAsync()
    Coord->>TP: StartAsync()

    loop Live session
        Cap->>Bridge: AudioFrame
        Bridge->>TP: PipelineAudioChunk
        TP->>EB: transcript.segment
        TP->>EB: transcript.updated
        EB->>AO: generate suggestions (throttled)
        AO->>EB: suggestions.ready
    end

    UI->>Coord: End session
    Coord->>Cap: StopAsync()
    Coord->>TP: StopAsync()
    Coord->>SM: EndSessionAsync()
    SM->>EB: session.ended

    AO->>AO: Summary → Actions → Feedback
    AO->>EB: summary / actions / feedback.ready
    AO->>Out: WriteAsync()
    Coord->>UI: Navigate to Review
```

---

*Last updated: June 2026*
