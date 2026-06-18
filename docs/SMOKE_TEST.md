# Manual smoke test checklist

Run after a release build or `GOALSGUILD_DEV_MODE=1 dotnet run --project src/Coach.App`.

## Startup

- [ ] App launches without crash (macOS: from Terminal.app, not only IDE)
- [ ] Onboarding appears on first run; language selection persists after Save
- [ ] Tray icon visible; Show/Hide toggles main window

## Live coaching

- [ ] Settings: LLM + STT providers configured; **Test LLM** and **Test STT** succeed
- [ ] Dashboard: **Start transcribing** enables **End call**
- [ ] Overlay appears top-right with empty hint, draggable header, minimize ▲/▼
- [ ] During session: transcript lines append; overlay shows styled tip cards with urgency bar
- [ ] **End call** writes session folder under Application Support; History lists session
- [ ] Review tabs load summary, actions (edit status), Q&A, feedback
- [ ] Self-reflection fields save; **Export weekly digest** produces Markdown

## Knowledge & career

- [ ] Ingest PDF/TXT; document count updates
- [ ] Career: browse CV file; each tab runs and shows **Generating…** on active button
- [ ] Export career result as MD/PDF/DOCX

## Practice

- [ ] Start practice session; Record → Stop → review → **Submit**
- [ ] Results appear in Review

## Licensing & deep links

- [ ] `goalscoach://activate?email=test@example.com&key=TEST` opens app (after MSI/install or first run on macOS)
- [ ] License/trial activation in Settings works against API (or dev mode skips)

## i18n & help

- [ ] Switch UI to pt/es/fr; panels and **? Help** dialogs show translated content
- [ ] Help nav panel lists all topics in selected language

## Packaging (release only)

- [ ] macOS: `bash scripts/package-macos.sh --arch arm64 --dmg` produces signed-ready bundle
- [ ] Windows: `pwsh scripts/package-windows.ps1 -BuildMsi` produces MSI with Start Menu shortcut + protocol
