namespace Coach.App.I18n;

public static class Strings
{
    public static readonly IReadOnlyDictionary<string, string> SupportedLanguages = new Dictionary<string, string>
    {
        ["en"] = "English",
        ["pt"] = "Português (BR)",
        ["es"] = "Español",
        ["fr"] = "Français"
    };

    private static string _language = "en";

    public static string CurrentLanguage => _language;

    public static void SetLanguage(string? language)
    {
        _language = language is not null && Catalog.ContainsKey(language) ? language : "en";
    }

    public static string T(string key) =>
        Catalog.GetValueOrDefault(_language)?.GetValueOrDefault(key)
        ?? Catalog["en"].GetValueOrDefault(key)
        ?? key;

    public static string TForLanguage(string key, string? language) =>
        ResolveLanguage(language) is { } lang && Catalog.TryGetValue(lang, out var table) && table.TryGetValue(key, out var value)
            ? value
            : Catalog["en"].GetValueOrDefault(key)
              ?? key;

    private static string ResolveLanguage(string? language) =>
        language is not null && Catalog.ContainsKey(language) ? language : _language;

    public static string T(string key, params object[] args)
    {
        var template = T(key);
        try
        {
            return string.Format(template, args);
        }
        catch
        {
            return template;
        }
    }

    private static readonly Dictionary<string, Dictionary<string, string>> Catalog = new()
    {
        ["en"] = new()
        {
            ["app_name"] = "GoalsGuild Coach",
            ["splash_loading"] = "Loading…",
            ["menu_about"] = "About GoalsGuild Coach",
            ["menu_settings"] = "Settings…",
            ["app_tagline"] = "AI Interview Assistant",
            ["nav_dashboard"] = "Dashboard",
            ["nav_knowledge"] = "Knowledge",
            ["nav_history"] = "History",
            ["nav_review"] = "Review",
            ["nav_practice"] = "Practice",
            ["nav_career"] = "Career Tools",
            ["nav_settings"] = "Settings",
            ["nav_help"] = "Help",
            ["status_idle"] = "Idle",
            ["status_live"] = "Live",
            ["status_processing"] = "Processing",
            ["status_ready"] = "Ready. Monitoring for calls…",
            ["dashboard_title"] = "Dashboard",
            ["dashboard_live_banner"] = "● Live Session",
            ["dashboard_rag_count"] = "Knowledge base: {0} documents",
            ["dashboard_transcribing"] = "🎤  Transcribing…",
            ["dashboard_transcript_hdr"] = "Live Transcript",
            ["dashboard_live_tips"] = "Live tips",
            ["dashboard_engagement_hdr"] = "Your progress",
            ["btn_start_recording"] = "▶  Start Recording",
            ["btn_end_call"] = "■  End Call",
            ["btn_invert_speakers"] = "Invert Speakers",
            ["start_title_dialog_title"] = "Start recording",
            ["start_title_dialog_label"] = "Interview title:",
            ["knowledge_title"] = "Knowledge Base",
            ["history_title"] = "Session History",
            ["review_title"] = "Session Review",
            ["review_processing_banner"] = "Analyzing your interview — summary and feedback will appear shortly…",
            ["practice_title"] = "Practice Interview",
            ["career_title"] = "Career Tools",
            ["settings_title"] = "Settings",
            ["help_title"] = "Help & Guide",
            ["tray_show"] = "Show GoalsGuild Coach",
            ["tray_start"] = "Start Session",
            ["tray_end"] = "End Session",
            ["tray_quit"] = "Quit",
            ["tray_tooltip_idle"] = "GoalsGuild Coach — Idle",
            ["tray_tooltip_live"] = "GoalsGuild Coach — Live session",
            ["onboard_title"] = "Welcome to GoalsGuild Coach",
            ["onboard_welcome_hdr"] = "Welcome",
            ["onboard_welcome_body"] = "Your AI interview coach. Set up license, language, and audio to get started.",
            ["onboard_btn_skip"] = "Skip",
            ["onboard_btn_next"] = "Next",
            ["onboard_license_hdr"] = "Activate your license",
            ["onboard_ready_hdr"] = "You're ready",
            ["overlay_title"] = "Live Coaching",
            ["overlay_empty"] = "Listening for coaching tips…",
            ["overlay_live"] = "● LIVE",
            ["overlay_minimize"] = "▲",
            ["overlay_expand"] = "▼",
            ["btn_save"] = "Save Settings",
            ["btn_refresh"] = "Refresh",
            ["btn_browse"] = "Browse…",
            ["settings_language"] = "UI language",
            ["settings_saved"] = "Settings saved.",
            ["btn_help"] = "? Help",
            ["help_title_dashboard"] = "Dashboard Help",
            ["help_title_knowledge"] = "Knowledge Base Help",
            ["help_title_history"] = "Session History Help",
            ["help_title_review"] = "Review Help",
            ["help_title_practice"] = "Practice Interview Help",
            ["help_title_career"] = "Career Tools Help",
            ["help_title_settings"] = "Settings Help",
            ["settings_ollama_embed"] = "Ollama embed model",
            ["settings_openai_base_url"] = "OpenAI base URL",
            ["settings_mlx_lm_note"] = "Apple Silicon only. Set Model (above) to a Hugging Face MLX repo id or a local converted folder. Install: pip install mlx-lm",
            ["settings_mlx_lm_max_tokens"] = "MLX max tokens",
            ["settings_mlx_embed_model"] = "MLX embedding model",
            ["settings_mlx_embed_max_length"] = "MLX max sequence length",
            ["settings_embed_note"] = "Embedding model is used for RAG regardless of LLM provider.",
            ["settings_api_key_openai"] = "OpenAI API key",
            ["settings_api_key_anthropic"] = "Anthropic API key",
            ["settings_api_key_gemini"] = "Gemini API key",
            ["settings_api_key_groq"] = "Groq API key",
            ["settings_api_key_openrouter"] = "OpenRouter API key",
            ["settings_api_key_deepgram"] = "Deepgram API key",
            ["help_body"] = "Browse topics below or use ? Help on any panel for contextual guidance. Content follows your UI language.",
            ["help_topics"] = "Topics",
            ["help_topic_license"] = "License & Trial",
            ["help_content_dashboard"] = """
Start or end live coaching sessions from the dashboard. During a call you see live transcription, audio level meters, and coaching tips in the overlay window.

Start Recording — begin a manual session when auto-detection does not trigger.
End Call — stops capture and generates summary, actions, and feedback in Review.
Invert Speakers — swap [Me] and [Other] labels for the current call.
Engagement cards — streak, weekly goal, open actions, and coaching focus themes.
Export weekly digest — save a Markdown summary of your week (sessions, scores, reflections).
""",
            ["help_content_knowledge"] = """
Upload documents so the AI can retrieve relevant context during live coaching (RAG).

1. Browse to select a file or paste a path (PDF, TXT, MD, or DOCX).
2. Click Ingest — documents are chunked and embedded locally in your knowledge store.
3. Use Delete to remove a document from the vector store.
4. The dashboard shows how many documents are indexed.

Tip: ingest job descriptions, company notes, and prep materials before important calls.
""",
            ["help_content_history"] = """
Past sessions are stored locally under your Application Support folder.

Open — load summary, actions, and feedback in Review.
Delete — remove the session folder from disk.
Filters — all, this week, practice sessions, or sessions with overdue actions.
Metrics bar — streak, weekly progress, open actions, and overdue count.

Practice sessions appear here alongside live interview sessions.
""",
            ["help_content_review"] = """
After each call or practice session, review AI-generated outputs here.

Summary tab — executive summary and HR-style assessment.
Actions tab — edit status (todo / in progress / done); changes save to manifest.json.
Questions tab — Q&A pairs extracted from the transcript.
Feedback tab — strengths, improvements, and overall score.
Self-reflection — optional notes saved locally and included in the weekly digest export.
Reprocess — regenerate summary from transcript.txt (optionally invert speakers).
Export to Notion / Open iCal / Open folder.
""",
            ["help_content_practice"] = """
Run a mock interview with AI-generated questions, live recording, and post-session scoring.

1. Enter company, role, objective, job description, and background (or browse a CV file).
2. Choose language and planned duration, then start the session.
3. In the practice window: Record your answer, Stop, review, then Submit.
4. Skip questions you do not want to answer; End Session when finished.
5. Results appear in Review like a live session, including score and feedback.
""",
            ["help_content_career"] = """
Optimize your CV, cover letter, and LinkedIn profile for a target role.

Shared inputs — CV file (optional browse), CV text, and job description used by all tools.
CV Reshape — tailor your resume to the job description and target role.
Cover Letter — generate a letter with company name and tone (professional / conversational).
JD Match — score how well your CV matches the posting.
Keywords — highlight missing ATS keywords.
LinkedIn — optimize profile text for a target role.
Export results as Markdown, PDF, or DOCX.
""",
            ["help_content_settings_manual"] = """
General — UI language, default speaker swap, background call monitoring, weekly coaching goal.

License — activate with a purchase key or trial token from GoalsGuild.

LLM — provider (Ollama, MLX-LM, OpenAI, Anthropic, Gemini, Groq, OpenRouter), model override, Ollama URL, online/post-call eval model overrides, suggestion interval. Test LLM verifies connectivity.

MLX-LM (Apple Silicon) — set Model to a Hugging Face MLX repo or local folder. Requires: pip install mlx-lm. Adjust max tokens for longer summaries.

Speech-to-text — local Whisper or cloud (OpenAI, Groq, Deepgram). Tune segment duration and overlap for latency vs accuracy.

Audio capture — native (ScreenCaptureKit on macOS 13+), virtual device (BlackHole / Voicemeeter), mic-only, or auto. Set virtual/aggregate device names on macOS when not using SCK.

RAG embeddings — Ollama (nomic-embed-text) or MLX on Apple Silicon. MLX embedding model and max sequence length control truncation.

API keys — stored locally in your secrets file. OpenAI base URL supports proxies and compatible APIs.

Save writes to .env; restart if audio or providers do not pick up changes immediately.
""",
            ["help_content_settings"] = """
Configure LLM provider, speech-to-text, audio capture, API keys, license, and Notion integration.

Use the Help button for the full settings reference.
Activate license or trial from Settings or onboarding.
Test LLM / Test STT — verify connectivity before a call.
""",
            ["help_content_license"] = """
GoalsGuild Coach requires a valid license or trial for coaching features.

Activate with a license key from your purchase email, or use a trial token from the GoalsGuild website.
Dev mode: GOALSGUILD_DEV_MODE=1 skips validation for local development.
""",
            ["dashboard_audio_levels"] = "Audio levels",
            ["dashboard_streak"] = "Streak",
            ["dashboard_streak_sub"] = "days with activity",
            ["dashboard_this_week"] = "This week",
            ["dashboard_sessions_sub"] = "sessions",
            ["dashboard_open_actions"] = "Open actions",
            ["dashboard_open_actions_sub"] = "from past calls",
            ["dashboard_coaching_focus"] = "Coaching focus",
            ["start_title_watermark"] = "Interview title",
            ["knowledge_subtitle"] = "Documents improve AI coaching suggestions.",
            ["review_tab_summary"] = "Summary",
            ["review_tab_actions"] = "Actions",
            ["review_tab_questions"] = "Questions",
            ["review_tab_feedback"] = "Feedback",
            ["review_no_feedback"] = "No feedback available.",
            ["review_score_breakdown"] = "Score breakdown:",
            ["review_strengths"] = "Strengths",
            ["review_improvements"] = "Areas for Improvement",
            ["review_tips"] = "Tips for Next Time",
            ["review_hr_compliance"] = "HR compliance",
            ["review_references_from_call"] = "References from the Call — how to say it better",
            ["review_you_said"] = "You said:",
            ["review_issue"] = "Issue:",
            ["review_better"] = "Better:",
            ["review_actions_col_priority"] = "Priority",
            ["review_actions_col_status"] = "Status",
            ["review_actions_col_title"] = "Title",
            ["review_actions_col_description"] = "Description",
            ["review_actions_col_reference"] = "Reference",
            ["review_actions_col_candidate_said"] = "Candidate said",
            ["review_actions_col_why_better"] = "Why better",
            ["review_actions_col_owner"] = "Owner",
            ["review_actions_col_due_date"] = "Due date",
            ["action_status_todo"] = "To do",
            ["action_status_in_progress"] = "In progress",
            ["action_status_done"] = "Done",
            ["review_questions_col_question"] = "Question",
            ["review_questions_col_your_answer"] = "Your answer",
            ["review_questions_col_better_answer"] = "Better answer",
            ["review_export_notion"] = "Export to Notion",
            ["review_open_ical"] = "Open iCal",
            ["review_open_folder"] = "Open folder",
            ["review_reprocess"] = "Reprocess",
            ["review_invert_speakers"] = "Invert speakers on reprocess",
            ["onboard_btn_back"] = "Back",
            ["onboard_check_hdr"] = "System checks",
            ["onboard_check_note"] = "Continue once LLM and STT checks pass. Audio virtual device is recommended for system sound.",
            ["onboard_lang_hdr"] = "UI language",
            ["onboard_lang_body"] = "GoalsGuild Coach will use this language for the interface.",
            ["onboard_ready_body"] = "Start a session from the Dashboard or tray menu.",
            ["onboard_license_email"] = "Email",
            ["onboard_license_key"] = "License key",
            ["onboard_trial_token"] = "Trial activation token",
            ["onboard_btn_activate_license"] = "Activate license",
            ["onboard_btn_activate_trial"] = "Activate trial",
            ["onboard_prereq_llm_checking"] = "Checking LLM…",
            ["onboard_prereq_stt_checking"] = "Checking STT…",
            ["onboard_prereq_audio_hint_win"] = "Voicemeeter / loopback: configure in Settings if needed",
            ["onboard_prereq_audio_hint_mac"] = "BlackHole / virtual device: configure in Settings if needed",
            ["onboard_prereq_llm_ok"] = "✓ LLM connection OK",
            ["onboard_prereq_llm_fail"] = "✗ LLM check failed",
            ["onboard_prereq_stt_ok"] = "✓ STT engine loaded",
            ["onboard_prereq_stt_fail"] = "✗ STT engine failed to load",
            ["onboard_prereq_llm_err"] = "✗ LLM: {0}",
            ["onboard_prereq_stt_err"] = "✗ STT: {0}",
            ["practice_company_wm"] = "Company",
            ["practice_role_wm"] = "Role",
            ["practice_language_label"] = "Language",
            ["practice_btn_start"] = "Start Practice Session",
            ["practice_win_title"] = "Practice Interview",
            ["practice_win_record"] = "Record Answer",
            ["practice_win_btn_stop"] = "Stop",
            ["practice_win_btn_submit"] = "Submit",
            ["practice_win_skip"] = "Skip",
            ["practice_win_end"] = "End Session",
            ["practice_win_press_record"] = "Press Record when ready to answer.",
            ["practice_win_recording"] = "Recording…",
            ["practice_win_recorded"] = "Answer recorded. Submit when ready.",
            ["practice_win_transcribing"] = "Transcribing…",
            ["practice_win_transcribed"] = "Answer transcribed.",
            ["practice_progress"] = "Question {0} of ~{1}",
            ["practice_progress_followups"] = "Question {0} · {1} follow-up(s) queued",
            ["career_cv_wm"] = "CV text",
            ["career_browse_cv"] = "Browse CV file…",
            ["career_jd_wm"] = "Job description",
            ["career_role_wm"] = "Target role (optional)",
            ["career_company_wm"] = "Company name (for cover letter)",
            ["career_btn_reshape"] = "Reshape CV",
            ["career_btn_cover"] = "Cover Letter",
            ["career_btn_match"] = "JD Match",
            ["career_btn_keywords"] = "Keywords",
            ["career_btn_linkedin"] = "LinkedIn",
            ["history_filter"] = "Filter:",
            ["history_engagement_metrics"] = "Streak: {0} days · This week: {1}/{2} · Open actions: {3} · Overdue: {4}",
            ["history_filter_all"] = "All",
            ["history_filter_this_week"] = "This week",
            ["history_filter_practice"] = "Practice",
            ["history_filter_overdue"] = "Has overdue",
            ["history_filter_empty"] = "No sessions match this filter.",
            ["dashboard_export_weekly_digest"] = "Export weekly digest (Markdown)",
            ["dashboard_digest_title"] = "Weekly coaching digest",
            ["dashboard_digest_exported"] = "Exported: {0}",
            ["review_reflection_grp"] = "Self-reflection",
            ["review_reflection_went_better"] = "What went better than last time?",
            ["review_reflection_went_better_hint"] = "Optional — saved with this session only (local).",
            ["review_reflection_change_next"] = "What will you change for the next interview?",
            ["review_reflection_change_next_hint"] = "Optional — included in weekly digest export.",
            ["review_reflection_save"] = "Save reflection",
            ["review_reflection_saved"] = "Reflection saved.",
            ["history_open"] = "Open Session",
            ["btn_delete"] = "Delete",
            ["knowledge_path_wm"] = "File path…",
            ["knowledge_ingest"] = "Ingest",
            ["settings_restart_note"] = "Changes are saved to your local .env file. Restart the app if audio or model providers do not pick up immediately.",
            ["settings_grp_general"] = "General",
            ["settings_speaker_swap"] = "Invert speakers by default",
            ["settings_call_monitoring"] = "Background call monitoring (Teams / Meet / WhatsApp)",
            ["settings_weekly_goal"] = "Weekly coaching goal (sessions)",
            ["settings_grp_license"] = "License",
            ["settings_license_email"] = "License email",
            ["settings_license_key"] = "License key",
            ["settings_trial_token"] = "Trial activation token",
            ["settings_activate_license"] = "Activate license",
            ["settings_activate_trial"] = "Activate trial",
            ["settings_grp_llm"] = "LLM (coaching AI)",
            ["settings_llm_provider"] = "Provider",
            ["settings_llm_model"] = "Model (blank = provider default)",
            ["settings_ollama_url"] = "Ollama base URL",
            ["settings_online_eval"] = "Online eval model override",
            ["settings_postcall_eval"] = "Post-call eval model override",
            ["settings_suggestion_interval"] = "Suggestion interval (seconds)",
            ["settings_test_llm"] = "Test LLM connection",
            ["settings_grp_stt"] = "Speech-to-text",
            ["settings_stt_provider"] = "STT provider",
            ["settings_stt_model"] = "Cloud model override (OpenAI / Groq / Deepgram)",
            ["settings_whisper_model"] = "Local Whisper model",
            ["settings_lang_hint"] = "Transcription language hint",
            ["settings_segment_duration"] = "Segment duration (seconds)",
            ["settings_segment_overlap"] = "Segment overlap (seconds)",
            ["settings_test_stt"] = "Test STT engine",
            ["settings_grp_audio"] = "Audio capture",
            ["settings_capture_mode"] = "Capture mode",
            ["settings_virtual_device"] = "Virtual device name (BlackHole / Voicemeeter)",
            ["settings_aggregate_device"] = "Aggregate device name (macOS)",
            ["settings_grp_rag"] = "RAG / embeddings",
            ["settings_embed_provider"] = "Embedding provider",
            ["settings_grp_notion"] = "Notion & API keys",
            ["settings_notion_token"] = "Notion integration token",
            ["settings_notion_page"] = "Notion default page ID",
            ["settings_notion_database"] = "Notion default database ID (for action items)",
            ["settings_clear_sessions"] = "Clear sessions",
            ["settings_clear_knowledge"] = "Clear knowledge base",
            ["practice_subtitle"] = "AI will research the company, generate a tailored question plan, and coach you through a simulated interview.",
            ["practice_grp_job"] = "Job details",
            ["practice_objective"] = "Objective",
            ["practice_objective_hint"] = "What do you want to improve?",
            ["practice_job_desc"] = "Job description",
            ["practice_job_desc_hint"] = "Paste the job posting here (optional)",
            ["practice_grp_background"] = "Your background",
            ["practice_cv_file"] = "CV file",
            ["practice_select_cv"] = "Select CV file",
            ["practice_background"] = "Background",
            ["practice_background_hint"] = "Paste your CV / key experience here (optional)",
            ["practice_grp_options"] = "Session options",
            ["practice_duration"] = "Planned duration (minutes)",
            ["min_suffix"] = "min",
            ["practice_err_required"] = "Company and Role are required.",
            ["practice_parse_failed"] = "Could not parse CV file.",
            ["career_subtitle"] = "Optimize your CV, cover letter, and LinkedIn profile for a target role.",
            ["career_result_placeholder"] = "Results will appear here.",
            ["career_export_md"] = "Export Markdown",
            ["career_export_pdf"] = "Export PDF",
            ["career_export_docx"] = "Export DOCX",
            ["career_export_title"] = "Export career result",
            ["career_exported"] = "Exported: {0}",
            ["career_export_failed"] = "Export failed.",
            ["career_nothing_to_export"] = "Nothing to export yet.",
            ["career_shared_inputs"] = "CV and job description (used by all tools)",
            ["career_tab_cv"] = "CV Reshape",
            ["career_tab_cover_letter"] = "Cover Letter",
            ["career_tab_match"] = "JD Match",
            ["career_tab_keywords"] = "Keywords",
            ["career_tab_linkedin"] = "LinkedIn",
            ["career_cv_file"] = "CV file",
            ["career_cv_file_hint"] = "Optional: choose a PDF/DOCX/TXT file",
            ["career_cv_text"] = "CV text",
            ["career_cv_text_hint"] = "Paste your CV content here",
            ["career_job_description"] = "Job description",
            ["career_jd_hint"] = "Paste the target job description",
            ["career_target_role"] = "Target role",
            ["career_role_hint"] = "e.g. Senior Product Manager",
            ["career_company"] = "Company",
            ["career_company_hint"] = "e.g. Acme Corp",
            ["career_tone"] = "Tone",
            ["career_tone_hint"] = "professional | conversational",
            ["career_btn_cover_letter"] = "Generate Cover Letter",
            ["career_tab_match_hint"] = "Uses the CV and job description above.",
            ["career_tab_keywords_hint"] = "Uses the CV and job description above.",
            ["career_tab_linkedin_hint"] = "Uses your CV text as the current profile and the job description above. Set the target role below.",
            ["career_generating"] = "Generating…",
            ["career_done"] = "Done.",
            ["career_err_required_cv_jd"] = "Fill in CV text and job description to run this analysis.",
            ["career_err_required_linkedin_shared"] = "Fill shared CV, job description, and target role for LinkedIn optimization.",
            ["career_result_cv"] = "CV Reshape Result",
            ["career_result_cover_letter"] = "Cover Letter Result",
            ["career_result_match"] = "JD Match Result",
            ["career_result_keywords"] = "Keyword Analysis Result",
            ["career_result_linkedin"] = "LinkedIn Optimization Result"
        },
        ["pt"] = new()
        {
            ["app_name"] = "GoalsGuild Coach",
            ["splash_loading"] = "Carregando…",
            ["menu_about"] = "Sobre o GoalsGuild Coach",
            ["menu_settings"] = "Configurações…",
            ["app_tagline"] = "Assistente de entrevistas com IA",
            ["nav_dashboard"] = "Painel",
            ["nav_knowledge"] = "Conhecimento",
            ["nav_history"] = "Histórico",
            ["nav_review"] = "Revisão",
            ["nav_practice"] = "Prática",
            ["nav_career"] = "Carreira",
            ["nav_settings"] = "Configurações",
            ["nav_help"] = "Ajuda",
            ["status_idle"] = "Ocioso",
            ["status_live"] = "Ao vivo",
            ["status_processing"] = "Processando",
            ["status_ready"] = "Pronto. Monitorando chamadas…",
            ["dashboard_title"] = "Painel",
            ["dashboard_live_banner"] = "● Sessão ao vivo",
            ["dashboard_rag_count"] = "Base de conhecimento: {0} documentos",
            ["dashboard_transcribing"] = "🎤  Transcrevendo…",
            ["dashboard_transcript_hdr"] = "Transcrição ao vivo",
            ["dashboard_live_tips"] = "Dicas ao vivo",
            ["dashboard_engagement_hdr"] = "Seu progresso",
            ["btn_start_recording"] = "▶  Iniciar gravação",
            ["btn_end_call"] = "■  Encerrar chamada",
            ["btn_invert_speakers"] = "Inverter falantes",
            ["start_title_dialog_title"] = "Iniciar gravação",
            ["start_title_dialog_label"] = "Título da entrevista:",
            ["knowledge_title"] = "Base de conhecimento",
            ["history_title"] = "Histórico de sessões",
            ["review_title"] = "Revisão da sessão",
            ["review_processing_banner"] = "Analisando sua entrevista — resumo e feedback aparecerão em breve…",
            ["practice_title"] = "Entrevista prática",
            ["career_title"] = "Ferramentas de carreira",
            ["settings_title"] = "Configurações",
            ["help_title"] = "Ajuda e guia",
            ["tray_show"] = "Mostrar GoalsGuild Coach",
            ["tray_start"] = "Iniciar sessão",
            ["tray_end"] = "Encerrar sessão",
            ["tray_quit"] = "Sair",
            ["tray_tooltip_idle"] = "GoalsGuild Coach — Ocioso",
            ["tray_tooltip_live"] = "GoalsGuild Coach — Sessão ao vivo",
            ["onboard_title"] = "Bem-vindo ao GoalsGuild Coach",
            ["onboard_welcome_hdr"] = "Bem-vindo",
            ["onboard_welcome_body"] = "Seu coach de entrevistas com IA. Configure licença, idioma e áudio para começar.",
            ["onboard_btn_skip"] = "Pular",
            ["onboard_btn_next"] = "Próximo",
            ["onboard_license_hdr"] = "Ative sua licença",
            ["onboard_ready_hdr"] = "Tudo pronto",
            ["overlay_title"] = "Coaching ao vivo",
            ["overlay_empty"] = "Ouvindo dicas de coaching…",
            ["overlay_live"] = "● AO VIVO",
            ["overlay_minimize"] = "▲",
            ["overlay_expand"] = "▼",
            ["btn_save"] = "Salvar configurações",
            ["btn_refresh"] = "Atualizar",
            ["btn_browse"] = "Procurar…",
            ["settings_language"] = "Idioma da interface",
            ["settings_saved"] = "Configurações salvas.",
            ["btn_help"] = "? Ajuda",
            ["help_title_dashboard"] = "Ajuda — Painel",
            ["help_title_knowledge"] = "Ajuda — Base de Conhecimento",
            ["help_title_history"] = "Ajuda — Histórico",
            ["help_title_review"] = "Ajuda — Revisão",
            ["help_title_practice"] = "Ajuda — Prática",
            ["help_title_career"] = "Ajuda — Carreira",
            ["help_title_settings"] = "Ajuda — Configurações",
            ["settings_ollama_embed"] = "Modelo de embedding Ollama",
            ["settings_openai_base_url"] = "URL base OpenAI",
            ["settings_mlx_lm_note"] = "Somente Apple Silicon. Defina Modelo como id MLX no Hugging Face ou pasta local. Instale: pip install mlx-lm",
            ["settings_mlx_lm_max_tokens"] = "Máx. tokens MLX",
            ["settings_mlx_embed_model"] = "Modelo de embedding MLX",
            ["settings_mlx_embed_max_length"] = "Comprimento máx. sequência MLX",
            ["settings_embed_note"] = "O modelo de embedding é usado no RAG independentemente do provedor LLM.",
            ["settings_api_key_openai"] = "Chave API OpenAI",
            ["settings_api_key_anthropic"] = "Chave API Anthropic",
            ["settings_api_key_gemini"] = "Chave API Gemini",
            ["settings_api_key_groq"] = "Chave API Groq",
            ["settings_api_key_openrouter"] = "Chave API OpenRouter",
            ["settings_api_key_deepgram"] = "Chave API Deepgram",
            ["help_body"] = "Navegue pelos tópicos abaixo ou use ? Ajuda em qualquer painel. O conteúdo segue o idioma da interface.",
            ["help_topics"] = "Tópicos",
            ["help_topic_license"] = "Licença e trial",
            ["help_content_dashboard"] = """
Inicie ou encerre sessões ao vivo no painel. Durante a chamada você vê transcrição, medidores de áudio e dicas no overlay.

Gravar — sessão manual quando a detecção automática não dispara.
Encerrar — para a captura e gera resumo, ações e feedback na Revisão.
Inverter falantes — troca rótulos [Eu] e [Outro].
Cartões de engajamento — sequência, meta semanal, ações abertas e foco de coaching.
Exportar resumo semanal — Markdown com sessões, notas e reflexões da semana.
""",
            ["help_content_knowledge"] = """
Envie documentos para a IA recuperar contexto durante o coaching ao vivo (RAG).

1. Procurar arquivo ou colar caminho (PDF, TXT, MD ou DOCX).
2. Ingerir — documentos são fragmentados e embedados localmente.
3. Excluir remove da base vetorial.
4. O painel mostra quantos documentos estão indexados.

Dica: ingira descrições de vaga e materiais de preparo antes de entrevistas importantes.
""",
            ["help_content_history"] = """
Sessões passadas ficam salvas localmente na pasta Application Support.

Abrir — carrega resumo, ações e feedback na Revisão.
Excluir — remove a pasta da sessão do disco.
Filtros — todas, esta semana, prática ou com ações atrasadas.
Barra de métricas — sequência, progresso semanal, ações abertas e atrasadas.

Sessões de prática aparecem junto com entrevistas ao vivo.
""",
            ["help_content_review"] = """
Após cada chamada ou prática, revise os resultados gerados pela IA.

Aba Resumo — resumo executivo e avaliação estilo RH.
Aba Ações — edite status (a fazer / em progresso / concluído); salvo em manifest.json.
Aba Perguntas — pares pergunta/resposta extraídos da transcrição.
Aba Feedback — pontos fortes, melhorias e nota geral.
Auto-reflexão — notas opcionais salvas localmente e incluídas no resumo semanal.
Reprocessar — regera resumo a partir de transcript.txt (opcionalmente invertendo falantes).
Exportar Notion / iCal / abrir pasta.
""",
            ["help_content_practice"] = """
Entrevista simulada com perguntas geradas por IA, gravação e pontuação pós-sessão.

1. Informe empresa, cargo, objetivo, descrição da vaga e background (ou selecione um CV).
2. Escolha idioma e duração planejada e inicie a sessão.
3. Na janela de prática: Gravar → Parar → revisar → Enviar.
4. Pule perguntas se quiser; Encerrar sessão ao terminar.
5. Resultados aparecem na Revisão como uma sessão ao vivo, com nota e feedback.
""",
            ["help_content_career"] = """
Otimize CV, carta de apresentação e LinkedIn para uma vaga alvo.

Entradas compartilhadas — arquivo/texto do CV e descrição da vaga usados por todas as ferramentas.
Reestruturar CV — adapte o currículo à vaga e ao cargo alvo.
Carta de apresentação — gere com empresa e tom (profissional / conversacional).
Aderência à vaga — pontue o match do CV com a descrição.
Palavras-chave — destaque termos ATS faltantes.
LinkedIn — otimize o texto do perfil para um cargo alvo.
Exporte resultados em Markdown, PDF ou DOCX.
""",
            ["help_content_settings_manual"] = """
Geral — idioma da interface, inverter falantes, monitoramento de chamadas, meta semanal.

Licença — ative com chave de compra ou token de trial da GoalsGuild.

LLM — provedor (Ollama, MLX-LM, OpenAI, Anthropic, Gemini, Groq, OpenRouter), modelo, URL Ollama, overrides de avaliação online/pós-chamada, intervalo de sugestões. Testar LLM verifica conectividade.

MLX-LM (Apple Silicon) — defina Modelo como repositório MLX no Hugging Face ou pasta local. Requer: pip install mlx-lm. Ajuste tokens máximos para resumos longos.

STT — Whisper local ou nuvem (OpenAI, Groq, Deepgram). Ajuste duração e sobreposição de segmentos.

Áudio — nativo (ScreenCaptureKit no macOS 13+), dispositivo virtual (BlackHole / Voicemeeter), só microfone ou automático.

RAG — embeddings Ollama ou MLX no Apple Silicon. Modelo MLX e comprimento máximo controlam truncamento.

Chaves API — armazenadas localmente. URL base OpenAI suporta proxies e APIs compatíveis.

Salvar grava no .env; reinicie se áudio ou provedores não atualizarem imediatamente.
""",
            ["help_content_settings"] = """
Configure LLM, STT, áudio, chaves de API, licença e Notion.

Use o botão Ajuda para a referência completa.
Ative licença ou trial em Configurações ou no onboarding.
Testar LLM / Testar STT — verifique conectividade antes de uma chamada.
""",
            ["help_content_license"] = """
GoalsGuild Coach exige licença válida ou trial para recursos de coaching.

Ative com a chave do e-mail de compra ou token de trial do site GoalsGuild.
Modo dev: GOALSGUILD_DEV_MODE=1 ignora validação para desenvolvimento local.
""",
            ["dashboard_audio_levels"] = "Níveis de áudio",
            ["dashboard_streak"] = "Sequência",
            ["dashboard_streak_sub"] = "dias com atividade",
            ["dashboard_this_week"] = "Esta semana",
            ["dashboard_sessions_sub"] = "sessões",
            ["dashboard_open_actions"] = "Ações abertas",
            ["dashboard_open_actions_sub"] = "de chamadas anteriores",
            ["dashboard_coaching_focus"] = "Foco do coaching",
            ["start_title_watermark"] = "Título da entrevista",
            ["knowledge_subtitle"] = "Documentos melhoram as sugestões de coaching da IA.",
            ["review_tab_summary"] = "Resumo",
            ["review_tab_actions"] = "Ações",
            ["review_tab_questions"] = "Perguntas",
            ["review_tab_feedback"] = "Feedback",
            ["review_no_feedback"] = "Nenhum feedback disponível.",
            ["review_score_breakdown"] = "Detalhamento da nota:",
            ["review_strengths"] = "Pontos Fortes",
            ["review_improvements"] = "Áreas de Melhoria",
            ["review_tips"] = "Dicas para a Próxima Vez",
            ["review_hr_compliance"] = "Conformidade de RH",
            ["review_references_from_call"] = "Referências da chamada — como seria melhor falar",
            ["review_you_said"] = "Você disse:",
            ["review_issue"] = "Problema:",
            ["review_better"] = "Melhor:",
            ["review_actions_col_priority"] = "Prioridade",
            ["review_actions_col_status"] = "Status",
            ["review_actions_col_title"] = "Título",
            ["review_actions_col_description"] = "Descrição",
            ["review_actions_col_reference"] = "Referência",
            ["review_actions_col_candidate_said"] = "Candidato disse",
            ["review_actions_col_why_better"] = "Por que é melhor",
            ["review_actions_col_owner"] = "Responsável",
            ["review_actions_col_due_date"] = "Prazo",
            ["action_status_todo"] = "A fazer",
            ["action_status_in_progress"] = "Em andamento",
            ["action_status_done"] = "Concluído",
            ["review_questions_col_question"] = "Pergunta",
            ["review_questions_col_your_answer"] = "Sua resposta",
            ["review_questions_col_better_answer"] = "Resposta melhor",
            ["review_export_notion"] = "Exportar para Notion",
            ["review_open_ical"] = "Abrir iCal",
            ["review_open_folder"] = "Abrir pasta",
            ["review_reprocess"] = "Reprocessar",
            ["review_invert_speakers"] = "Inverter falantes ao reprocessar",
            ["onboard_btn_back"] = "Voltar",
            ["onboard_check_hdr"] = "Verificações do sistema",
            ["onboard_check_note"] = "Continue quando LLM e STT passarem. Dispositivo de áudio virtual é recomendado.",
            ["onboard_lang_hdr"] = "Idioma da interface",
            ["onboard_lang_body"] = "O GoalsGuild Coach usará este idioma na interface.",
            ["onboard_ready_body"] = "Inicie uma sessão pelo Painel ou menu da bandeja.",
            ["onboard_license_email"] = "E-mail",
            ["onboard_license_key"] = "Chave de licença",
            ["onboard_trial_token"] = "Token de ativação de trial",
            ["onboard_btn_activate_license"] = "Ativar licença",
            ["onboard_btn_activate_trial"] = "Ativar trial",
            ["onboard_prereq_llm_checking"] = "Verificando LLM…",
            ["onboard_prereq_stt_checking"] = "Verificando STT…",
            ["onboard_prereq_audio_hint_win"] = "Voicemeeter / loopback: configure em Configurações se necessário",
            ["onboard_prereq_audio_hint_mac"] = "BlackHole / dispositivo virtual: configure em Configurações se necessário",
            ["onboard_prereq_llm_ok"] = "✓ Conexão LLM OK",
            ["onboard_prereq_llm_fail"] = "✗ Falha na verificação LLM",
            ["onboard_prereq_stt_ok"] = "✓ Motor STT carregado",
            ["onboard_prereq_stt_fail"] = "✗ Falha ao carregar STT",
            ["onboard_prereq_llm_err"] = "✗ LLM: {0}",
            ["onboard_prereq_stt_err"] = "✗ STT: {0}",
            ["practice_company_wm"] = "Empresa",
            ["practice_role_wm"] = "Cargo",
            ["practice_language_label"] = "Idioma",
            ["practice_btn_start"] = "Iniciar sessão prática",
            ["practice_win_title"] = "Entrevista prática",
            ["practice_win_record"] = "Gravar resposta",
            ["practice_win_btn_stop"] = "Parar",
            ["practice_win_btn_submit"] = "Enviar",
            ["practice_win_skip"] = "Pular",
            ["practice_win_end"] = "Encerrar sessão",
            ["practice_win_press_record"] = "Pressione Gravar quando estiver pronto.",
            ["practice_win_recording"] = "Gravando…",
            ["practice_win_recorded"] = "Resposta gravada. Envie quando estiver pronto.",
            ["practice_win_transcribing"] = "Transcrevendo…",
            ["practice_win_transcribed"] = "Resposta transcrita.",
            ["practice_progress"] = "Pergunta {0} de ~{1}",
            ["practice_progress_followups"] = "Pergunta {0} · {1} follow-up(s) na fila",
            ["career_cv_wm"] = "Texto do CV",
            ["career_browse_cv"] = "Procurar arquivo CV…",
            ["career_jd_wm"] = "Descrição da vaga",
            ["career_role_wm"] = "Cargo alvo (opcional)",
            ["career_company_wm"] = "Nome da empresa (carta de apresentação)",
            ["career_btn_reshape"] = "Reformatar CV",
            ["career_btn_cover"] = "Carta de apresentação",
            ["career_btn_match"] = "Match com vaga",
            ["career_btn_keywords"] = "Palavras-chave",
            ["career_btn_linkedin"] = "LinkedIn",
            ["history_filter"] = "Filtro:",
            ["history_engagement_metrics"] = "Sequência: {0} dias · Esta semana: {1}/{2} · Ações abertas: {3} · Atrasadas: {4}",
            ["history_filter_all"] = "Todas",
            ["history_filter_this_week"] = "Esta semana",
            ["history_filter_practice"] = "Prática",
            ["history_filter_overdue"] = "Com atraso",
            ["history_filter_empty"] = "Nenhuma sessão corresponde ao filtro.",
            ["dashboard_export_weekly_digest"] = "Exportar resumo semanal (Markdown)",
            ["dashboard_digest_title"] = "Resumo semanal de coaching",
            ["dashboard_digest_exported"] = "Exportado: {0}",
            ["review_reflection_grp"] = "Auto-reflexão",
            ["review_reflection_went_better"] = "O que foi melhor que da última vez?",
            ["review_reflection_went_better_hint"] = "Opcional — salvo só nesta sessão (local).",
            ["review_reflection_change_next"] = "O que você mudará na próxima entrevista?",
            ["review_reflection_change_next_hint"] = "Opcional — incluído na exportação do resumo semanal.",
            ["review_reflection_save"] = "Salvar reflexão",
            ["review_reflection_saved"] = "Reflexão salva.",
            ["history_open"] = "Abrir sessão",
            ["btn_delete"] = "Excluir",
            ["knowledge_path_wm"] = "Caminho do arquivo…",
            ["knowledge_ingest"] = "Ingerir",
            ["settings_restart_note"] = "Alterações são salvas no .env local. Reinicie o app se áudio ou modelos não atualizarem.",
            ["settings_grp_general"] = "Geral",
            ["settings_speaker_swap"] = "Inverter falantes por padrão",
            ["settings_call_monitoring"] = "Monitoramento de chamadas (Teams / Meet / WhatsApp)",
            ["settings_weekly_goal"] = "Meta semanal de coaching (sessões)",
            ["settings_grp_license"] = "Licença",
            ["settings_license_email"] = "E-mail da licença",
            ["settings_license_key"] = "Chave de licença",
            ["settings_trial_token"] = "Token de trial",
            ["settings_activate_license"] = "Ativar licença",
            ["settings_activate_trial"] = "Ativar trial",
            ["settings_grp_llm"] = "LLM (IA de coaching)",
            ["settings_llm_provider"] = "Provedor",
            ["settings_llm_model"] = "Modelo (vazio = padrão do provedor)",
            ["settings_ollama_url"] = "URL base Ollama",
            ["settings_online_eval"] = "Modelo de avaliação online",
            ["settings_postcall_eval"] = "Modelo pós-chamada",
            ["settings_suggestion_interval"] = "Intervalo de sugestões (segundos)",
            ["settings_test_llm"] = "Testar conexão LLM",
            ["settings_grp_stt"] = "Fala para texto",
            ["settings_stt_provider"] = "Provedor STT",
            ["settings_stt_model"] = "Modelo cloud (OpenAI / Groq / Deepgram)",
            ["settings_whisper_model"] = "Modelo Whisper local",
            ["settings_lang_hint"] = "Dica de idioma da transcrição",
            ["settings_segment_duration"] = "Duração do segmento (segundos)",
            ["settings_segment_overlap"] = "Sobreposição do segmento (segundos)",
            ["settings_test_stt"] = "Testar motor STT",
            ["settings_grp_audio"] = "Captura de áudio",
            ["settings_capture_mode"] = "Modo de captura",
            ["settings_virtual_device"] = "Dispositivo virtual (BlackHole / Voicemeeter)",
            ["settings_aggregate_device"] = "Dispositivo agregado (macOS)",
            ["settings_grp_rag"] = "RAG / embeddings",
            ["settings_embed_provider"] = "Provedor de embeddings",
            ["settings_grp_notion"] = "Notion e chaves API",
            ["settings_notion_token"] = "Token de integração Notion",
            ["settings_notion_page"] = "ID da página Notion padrão",
            ["settings_notion_database"] = "ID do banco Notion (action items)",
            ["settings_clear_sessions"] = "Limpar sessões",
            ["settings_clear_knowledge"] = "Limpar base de conhecimento",
            ["practice_subtitle"] = "A IA pesquisará a empresa, gerará um plano de perguntas e conduzirá uma entrevista simulada.",
            ["practice_grp_job"] = "Detalhes da vaga",
            ["practice_objective"] = "Objetivo",
            ["practice_objective_hint"] = "O que você quer melhorar?",
            ["practice_job_desc"] = "Descrição da vaga",
            ["practice_job_desc_hint"] = "Cole a oferta de emprego aqui (opcional)",
            ["practice_grp_background"] = "Seu perfil",
            ["practice_cv_file"] = "Arquivo CV",
            ["practice_select_cv"] = "Selecionar arquivo CV",
            ["practice_background"] = "Currículo",
            ["practice_background_hint"] = "Cole seu CV / experiência aqui (opcional)",
            ["practice_grp_options"] = "Opções da sessão",
            ["practice_duration"] = "Duração planejada (minutos)",
            ["min_suffix"] = "min",
            ["practice_err_required"] = "Empresa e Cargo são obrigatórios.",
            ["practice_parse_failed"] = "Não foi possível ler o arquivo CV.",
            ["career_subtitle"] = "Otimize CV, carta de apresentação e LinkedIn para a vaga desejada.",
            ["career_result_placeholder"] = "Os resultados aparecerão aqui.",
            ["career_export_md"] = "Exportar Markdown",
            ["career_export_pdf"] = "Exportar PDF",
            ["career_export_docx"] = "Exportar DOCX",
            ["career_export_title"] = "Exportar resultado",
            ["career_exported"] = "Exportado: {0}",
            ["career_export_failed"] = "Falha na exportação.",
            ["career_nothing_to_export"] = "Nada para exportar ainda.",
            ["career_shared_inputs"] = "CV e descrição da vaga (usados em todas as ferramentas)",
            ["career_tab_cv"] = "Reestruturar CV",
            ["career_tab_cover_letter"] = "Carta de Apresentação",
            ["career_tab_match"] = "Aderência à Vaga",
            ["career_tab_keywords"] = "Palavras-chave",
            ["career_tab_linkedin"] = "LinkedIn",
            ["career_cv_file"] = "Arquivo do CV",
            ["career_cv_file_hint"] = "Opcional: selecione PDF/DOCX/TXT",
            ["career_cv_text"] = "Texto do CV",
            ["career_cv_text_hint"] = "Cole aqui o conteúdo do seu CV",
            ["career_job_description"] = "Descrição da vaga",
            ["career_jd_hint"] = "Cole a descrição da vaga alvo",
            ["career_target_role"] = "Cargo alvo",
            ["career_role_hint"] = "ex. Gerente de Produto Sênior",
            ["career_company"] = "Empresa",
            ["career_company_hint"] = "ex. Acme Corp",
            ["career_tone"] = "Tom",
            ["career_tone_hint"] = "professional | conversational",
            ["career_btn_cover_letter"] = "Gerar carta de apresentação",
            ["career_tab_match_hint"] = "Usa o CV e a descrição da vaga acima.",
            ["career_tab_keywords_hint"] = "Usa o CV e a descrição da vaga acima.",
            ["career_tab_linkedin_hint"] = "Usa o texto do CV como perfil atual e a vaga acima. Informe o cargo alvo abaixo.",
            ["career_generating"] = "Gerando…",
            ["career_done"] = "Concluído.",
            ["career_err_required_cv_jd"] = "Preencha o texto do CV e a descrição da vaga.",
            ["career_err_required_linkedin_shared"] = "Preencha CV, vaga e cargo alvo para otimizar o LinkedIn.",
            ["career_result_cv"] = "Resultado — Reformatar CV",
            ["career_result_cover_letter"] = "Resultado — Carta de apresentação",
            ["career_result_match"] = "Resultado — Aderência à vaga",
            ["career_result_keywords"] = "Resultado — Palavras-chave",
            ["career_result_linkedin"] = "Resultado — LinkedIn"
        },
        ["es"] = new()
        {
            ["app_name"] = "GoalsGuild Coach",
            ["splash_loading"] = "Cargando…",
            ["menu_about"] = "Acerca de GoalsGuild Coach",
            ["menu_settings"] = "Ajustes…",
            ["app_tagline"] = "Asistente de entrevistas con IA",
            ["nav_dashboard"] = "Panel",
            ["nav_knowledge"] = "Conocimiento",
            ["nav_history"] = "Historial",
            ["nav_review"] = "Revisión",
            ["nav_practice"] = "Práctica",
            ["nav_career"] = "Carrera",
            ["nav_settings"] = "Ajustes",
            ["nav_help"] = "Ayuda",
            ["status_idle"] = "Inactivo",
            ["status_live"] = "En vivo",
            ["status_processing"] = "Procesando",
            ["status_ready"] = "Listo. Monitoreando llamadas…",
            ["dashboard_title"] = "Panel",
            ["dashboard_live_banner"] = "● Sesión en vivo",
            ["dashboard_rag_count"] = "Base de conocimiento: {0} documentos",
            ["dashboard_transcribing"] = "🎤  Transcribiendo…",
            ["dashboard_transcript_hdr"] = "Transcripción en vivo",
            ["dashboard_live_tips"] = "Consejos en vivo",
            ["dashboard_engagement_hdr"] = "Tu progreso",
            ["btn_start_recording"] = "▶  Iniciar grabación",
            ["btn_end_call"] = "■  Finalizar llamada",
            ["btn_invert_speakers"] = "Invertir hablantes",
            ["start_title_dialog_title"] = "Iniciar grabación",
            ["start_title_dialog_label"] = "Título de la entrevista:",
            ["knowledge_title"] = "Base de conocimiento",
            ["history_title"] = "Historial de sesiones",
            ["review_title"] = "Revisión de sesión",
            ["review_processing_banner"] = "Analizando tu entrevista — el resumen y feedback aparecerán pronto…",
            ["practice_title"] = "Entrevista de práctica",
            ["career_title"] = "Herramientas de carrera",
            ["settings_title"] = "Ajustes",
            ["help_title"] = "Ayuda y guía",
            ["tray_show"] = "Mostrar GoalsGuild Coach",
            ["tray_start"] = "Iniciar sesión",
            ["tray_end"] = "Finalizar sesión",
            ["tray_quit"] = "Salir",
            ["tray_tooltip_idle"] = "GoalsGuild Coach — Inactivo",
            ["tray_tooltip_live"] = "GoalsGuild Coach — Sesión en vivo",
            ["onboard_title"] = "Bienvenido a GoalsGuild Coach",
            ["onboard_welcome_hdr"] = "Bienvenido",
            ["onboard_welcome_body"] = "Tu coach de entrevistas con IA. Configura licencia, idioma y audio para empezar.",
            ["onboard_btn_skip"] = "Omitir",
            ["onboard_btn_next"] = "Siguiente",
            ["onboard_license_hdr"] = "Activa tu licencia",
            ["onboard_ready_hdr"] = "Listo",
            ["overlay_title"] = "Coaching en vivo",
            ["overlay_empty"] = "Escuchando consejos de coaching…",
            ["overlay_live"] = "● EN VIVO",
            ["overlay_minimize"] = "▲",
            ["overlay_expand"] = "▼",
            ["btn_save"] = "Guardar ajustes",
            ["btn_refresh"] = "Actualizar",
            ["btn_browse"] = "Examinar…",
            ["settings_language"] = "Idioma de la interfaz",
            ["settings_saved"] = "Ajustes guardados.",
            ["btn_help"] = "? Ayuda",
            ["help_title_dashboard"] = "Ayuda — Panel",
            ["help_title_knowledge"] = "Ayuda — Base de Conocimiento",
            ["help_title_history"] = "Ayuda — Historial",
            ["help_title_review"] = "Ayuda — Revisión",
            ["help_title_practice"] = "Ayuda — Práctica",
            ["help_title_career"] = "Ayuda — Carrera",
            ["help_title_settings"] = "Ayuda — Configuración",
            ["settings_ollama_embed"] = "Modelo de embedding Ollama",
            ["settings_openai_base_url"] = "URL base OpenAI",
            ["settings_mlx_lm_note"] = "Solo Apple Silicon. Configure Modelo con un repo MLX de Hugging Face o carpeta local. Instale: pip install mlx-lm",
            ["settings_mlx_lm_max_tokens"] = "Máx. tokens MLX",
            ["settings_mlx_embed_model"] = "Modelo de embedding MLX",
            ["settings_mlx_embed_max_length"] = "Longitud máx. secuencia MLX",
            ["settings_embed_note"] = "El modelo de embedding se usa en RAG independientemente del proveedor LLM.",
            ["settings_api_key_openai"] = "Clave API OpenAI",
            ["settings_api_key_anthropic"] = "Clave API Anthropic",
            ["settings_api_key_gemini"] = "Clave API Gemini",
            ["settings_api_key_groq"] = "Clave API Groq",
            ["settings_api_key_openrouter"] = "Clave API OpenRouter",
            ["settings_api_key_deepgram"] = "Clave API Deepgram",
            ["help_body"] = "Explore los temas abajo o use ? Ayuda en cualquier panel. El contenido sigue el idioma de la interfaz.",
            ["help_topics"] = "Temas",
            ["help_topic_license"] = "Licencia y prueba",
            ["help_content_dashboard"] = """
Inicie o finalice sesiones en vivo desde el panel. Durante la llamada verá transcripción, medidores de audio y consejos en el overlay.

Grabar — sesión manual cuando la detección automática no se activa.
Finalizar llamada — detiene la captura y genera resumen, acciones y feedback en Revisión.
Invertir hablantes — intercambia etiquetas [Yo] y [Otro].
Tarjetas de progreso — racha, meta semanal, acciones abiertas y foco de coaching.
Exportar resumen semanal — Markdown con sesiones, puntuaciones y reflexiones.
""",
            ["help_content_knowledge"] = """
Suba documentos para que la IA recupere contexto durante el coaching en vivo (RAG).

1. Examinar archivo o pegar ruta (PDF, TXT, MD o DOCX).
2. Ingerir — los documentos se fragmentan y embedan localmente.
3. Eliminar quita el documento de la base vectorial.
4. El panel muestra cuántos documentos están indexados.

Consejo: ingiera descripciones de puesto y notas de preparación antes de entrevistas importantes.
""",
            ["help_content_history"] = """
Las sesiones pasadas se guardan localmente en Application Support.

Abrir — carga resumen, acciones y feedback en Revisión.
Eliminar — borra la carpeta de la sesión del disco.
Filtros — todas, esta semana, práctica o con acciones vencidas.
Barra de métricas — racha, progreso semanal, acciones abiertas y vencidas.

Las sesiones de práctica aparecen junto a las entrevistas en vivo.
""",
            ["help_content_review"] = """
Tras cada llamada o práctica, revise los resultados generados por la IA.

Pestaña Resumen — resumen ejecutivo y evaluación tipo RR. HH.
Pestaña Acciones — edite estado (pendiente / en curso / hecho); se guarda en manifest.json.
Pestaña Preguntas — pares pregunta/respuesta del transcripto.
Pestaña Comentarios — fortalezas, mejoras y puntuación global.
Autorreflexión — notas opcionales incluidas en el resumen semanal.
Reprocesar — regenera desde transcript.txt (opcionalmente invirtiendo hablantes).
Exportar a Notion / iCal / abrir carpeta.
""",
            ["help_content_practice"] = """
Entrevista simulada con preguntas de IA, grabación y puntuación posterior.

1. Indique empresa, puesto, objetivo, descripción del puesto y background (o seleccione un CV).
2. Elija idioma y duración planificada e inicie la sesión.
3. En la ventana de práctica: Grabar → Detener → revisar → Enviar.
4. Omita preguntas si lo desea; Finalizar sesión al terminar.
5. Los resultados aparecen en Revisión como una sesión en vivo.
""",
            ["help_content_career"] = """
Optimice CV, carta de presentación y LinkedIn para un puesto objetivo.

Entradas compartidas — archivo/texto del CV y descripción del puesto.
Reformular CV — adapte el currículum al puesto y rol objetivo.
Carta de presentación — genere con empresa y tono (profesional / conversacional).
Match con JD — puntúe la coincidencia del CV con la oferta.
Palabras clave — resalte términos ATS faltantes.
LinkedIn — optimice el texto del perfil para un rol objetivo.
Exporte resultados en Markdown, PDF o DOCX.
""",
            ["help_content_settings_manual"] = """
General — idioma de interfaz, invertir hablantes, monitoreo de llamadas, meta semanal.

Licencia — active con clave de compra o token de prueba de GoalsGuild.

LLM — proveedor (Ollama, MLX-LM, OpenAI, Anthropic, Gemini, Groq, OpenRouter), modelo, URL Ollama, overrides de evaluación, intervalo de sugerencias. Probar LLM verifica conectividad.

MLX-LM (Apple Silicon) — configure Modelo con repo MLX de Hugging Face o carpeta local. Requiere: pip install mlx-lm. Ajuste tokens máximos para resúmenes largos.

STT — Whisper local o nube (OpenAI, Groq, Deepgram). Ajuste duración y solapamiento de segmentos.

Audio — nativo (ScreenCaptureKit en macOS 13+), dispositivo virtual (BlackHole / Voicemeeter), solo micrófono o automático.

RAG — embeddings Ollama o MLX en Apple Silicon. Modelo y longitud máxima controlan truncamiento.

Claves API — almacenadas localmente. URL base OpenAI admite proxies y APIs compatibles.

Guardar escribe en .env; reinicie si audio o proveedores no se actualizan de inmediato.
""",
            ["help_content_settings"] = """
Configure LLM, STT, audio, claves API, licencia e integración Notion.

Use el botón Ayuda para la referencia completa.
Active licencia o prueba en Ajustes o en el onboarding.
Probar LLM / Probar STT — verifique conectividad antes de una llamada.
""",
            ["help_content_license"] = """
GoalsGuild Coach requiere licencia válida o prueba para funciones de coaching.

Active con la clave del correo de compra o token de prueba del sitio GoalsGuild.
Modo dev: GOALSGUILD_DEV_MODE=1 omite validación para desarrollo local.
""",
            ["dashboard_audio_levels"] = "Niveles de audio",
            ["dashboard_streak"] = "Racha",
            ["dashboard_streak_sub"] = "días con actividad",
            ["dashboard_this_week"] = "Esta semana",
            ["dashboard_sessions_sub"] = "sesiones",
            ["dashboard_open_actions"] = "Acciones abiertas",
            ["dashboard_open_actions_sub"] = "de llamadas anteriores",
            ["dashboard_coaching_focus"] = "Enfoque de coaching",
            ["start_title_watermark"] = "Título de la entrevista",
            ["knowledge_subtitle"] = "Los documentos mejoran las sugerencias de coaching de la IA.",
            ["review_tab_summary"] = "Resumen",
            ["review_tab_actions"] = "Acciones",
            ["review_tab_questions"] = "Preguntas",
            ["review_tab_feedback"] = "Comentarios",
            ["review_no_feedback"] = "No hay retroalimentación disponible.",
            ["review_score_breakdown"] = "Desglose de puntuación:",
            ["review_strengths"] = "Fortalezas",
            ["review_improvements"] = "Áreas de Mejora",
            ["review_tips"] = "Consejos para la Próxima Vez",
            ["review_hr_compliance"] = "Cumplimiento de RR. HH.",
            ["review_references_from_call"] = "Referencias de la llamada — cómo sería mejor decirlo",
            ["review_you_said"] = "Dijiste:",
            ["review_issue"] = "Problema:",
            ["review_better"] = "Mejor:",
            ["review_actions_col_priority"] = "Prioridad",
            ["review_actions_col_status"] = "Estado",
            ["review_actions_col_title"] = "Título",
            ["review_actions_col_description"] = "Descripción",
            ["review_actions_col_reference"] = "Referencia",
            ["review_actions_col_candidate_said"] = "Candidato dijo",
            ["review_actions_col_why_better"] = "Por qué es mejor",
            ["review_actions_col_owner"] = "Responsable",
            ["review_actions_col_due_date"] = "Fecha límite",
            ["action_status_todo"] = "Por hacer",
            ["action_status_in_progress"] = "En curso",
            ["action_status_done"] = "Hecho",
            ["review_questions_col_question"] = "Pregunta",
            ["review_questions_col_your_answer"] = "Tu respuesta",
            ["review_questions_col_better_answer"] = "Mejor respuesta",
            ["review_export_notion"] = "Exportar a Notion",
            ["review_open_ical"] = "Abrir iCal",
            ["review_open_folder"] = "Abrir carpeta",
            ["review_reprocess"] = "Reprocesar",
            ["review_invert_speakers"] = "Invertir hablantes al reprocesar",
            ["onboard_btn_back"] = "Atrás",
            ["onboard_check_hdr"] = "Comprobaciones del sistema",
            ["onboard_check_note"] = "Continúa cuando LLM y STT pasen. Se recomienda dispositivo de audio virtual.",
            ["onboard_lang_hdr"] = "Idioma de la interfaz",
            ["onboard_lang_body"] = "GoalsGuild Coach usará este idioma en la interfaz.",
            ["onboard_ready_body"] = "Inicia una sesión desde el Panel o el menú de la bandeja.",
            ["onboard_license_email"] = "Correo",
            ["onboard_license_key"] = "Clave de licencia",
            ["onboard_trial_token"] = "Token de activación de prueba",
            ["onboard_btn_activate_license"] = "Activar licencia",
            ["onboard_btn_activate_trial"] = "Activar prueba",
            ["onboard_prereq_llm_checking"] = "Comprobando LLM…",
            ["onboard_prereq_stt_checking"] = "Comprobando STT…",
            ["onboard_prereq_audio_hint_win"] = "Voicemeeter / loopback: configura en Ajustes si es necesario",
            ["onboard_prereq_audio_hint_mac"] = "BlackHole / dispositivo virtual: configura en Ajustes si es necesario",
            ["onboard_prereq_llm_ok"] = "✓ Conexión LLM OK",
            ["onboard_prereq_llm_fail"] = "✗ Falló la comprobación LLM",
            ["onboard_prereq_stt_ok"] = "✓ Motor STT cargado",
            ["onboard_prereq_stt_fail"] = "✗ Falló al cargar STT",
            ["onboard_prereq_llm_err"] = "✗ LLM: {0}",
            ["onboard_prereq_stt_err"] = "✗ STT: {0}",
            ["practice_company_wm"] = "Empresa",
            ["practice_role_wm"] = "Puesto",
            ["practice_language_label"] = "Idioma",
            ["practice_btn_start"] = "Iniciar sesión de práctica",
            ["practice_win_title"] = "Entrevista de práctica",
            ["practice_win_record"] = "Grabar respuesta",
            ["practice_win_btn_stop"] = "Detener",
            ["practice_win_btn_submit"] = "Enviar",
            ["practice_win_skip"] = "Omitir",
            ["practice_win_end"] = "Finalizar sesión",
            ["practice_win_press_record"] = "Presiona Grabar cuando estés listo.",
            ["practice_win_recording"] = "Grabando…",
            ["practice_win_recorded"] = "Respuesta grabada. Envía cuando estés listo.",
            ["practice_win_transcribing"] = "Transcribiendo…",
            ["practice_win_transcribed"] = "Respuesta transcrita.",
            ["practice_progress"] = "Pregunta {0} de ~{1}",
            ["practice_progress_followups"] = "Pregunta {0} · {1} seguimiento(s) en cola",
            ["career_cv_wm"] = "Texto del CV",
            ["career_browse_cv"] = "Examinar archivo CV…",
            ["career_jd_wm"] = "Descripción del puesto",
            ["career_role_wm"] = "Puesto objetivo (opcional)",
            ["career_company_wm"] = "Nombre de la empresa (carta)",
            ["career_btn_reshape"] = "Reformular CV",
            ["career_btn_cover"] = "Carta de presentación",
            ["career_btn_match"] = "Match con JD",
            ["career_btn_keywords"] = "Palabras clave",
            ["career_btn_linkedin"] = "LinkedIn",
            ["history_filter"] = "Filtro:",
            ["history_engagement_metrics"] = "Racha: {0} días · Esta semana: {1}/{2} · Abiertas: {3} · Vencidas: {4}",
            ["history_filter_all"] = "Todas",
            ["history_filter_this_week"] = "Esta semana",
            ["history_filter_practice"] = "Práctica",
            ["history_filter_overdue"] = "Con vencidas",
            ["history_filter_empty"] = "Ninguna sesión coincide.",
            ["dashboard_export_weekly_digest"] = "Exportar resumen semanal (Markdown)",
            ["dashboard_digest_title"] = "Resumen semanal",
            ["dashboard_digest_exported"] = "Exportado: {0}",
            ["review_reflection_grp"] = "Autorreflexión",
            ["review_reflection_went_better"] = "¿Qué salió mejor que la vez anterior?",
            ["review_reflection_went_better_hint"] = "Opcional — guardado solo en esta sesión (local).",
            ["review_reflection_change_next"] = "¿Qué cambiarás para la próxima entrevista?",
            ["review_reflection_change_next_hint"] = "Opcional — incluido en la exportación del resumen semanal.",
            ["review_reflection_save"] = "Guardar reflexión",
            ["review_reflection_saved"] = "Reflexión guardada.",
            ["history_open"] = "Abrir sesión",
            ["btn_delete"] = "Eliminar",
            ["knowledge_path_wm"] = "Ruta del archivo…",
            ["knowledge_ingest"] = "Ingerir",
            ["settings_restart_note"] = "Los cambios se guardan en el .env local. Reinicia la app si audio o modelos no se actualizan.",
            ["settings_grp_general"] = "General",
            ["settings_speaker_swap"] = "Invertir hablantes por defecto",
            ["settings_call_monitoring"] = "Monitoreo de llamadas (Teams / Meet / WhatsApp)",
            ["settings_weekly_goal"] = "Meta semanal de coaching (sesiones)",
            ["settings_grp_license"] = "Licencia",
            ["settings_license_email"] = "Correo de licencia",
            ["settings_license_key"] = "Clave de licencia",
            ["settings_trial_token"] = "Token de prueba",
            ["settings_activate_license"] = "Activar licencia",
            ["settings_activate_trial"] = "Activar prueba",
            ["settings_grp_llm"] = "LLM (IA de coaching)",
            ["settings_llm_provider"] = "Proveedor",
            ["settings_llm_model"] = "Modelo (vacío = predeterminado)",
            ["settings_ollama_url"] = "URL base Ollama",
            ["settings_online_eval"] = "Modelo de evaluación online",
            ["settings_postcall_eval"] = "Modelo post-llamada",
            ["settings_suggestion_interval"] = "Intervalo de sugerencias (segundos)",
            ["settings_test_llm"] = "Probar conexión LLM",
            ["settings_grp_stt"] = "Voz a texto",
            ["settings_stt_provider"] = "Proveedor STT",
            ["settings_stt_model"] = "Modelo cloud (OpenAI / Groq / Deepgram)",
            ["settings_whisper_model"] = "Modelo Whisper local",
            ["settings_lang_hint"] = "Pista de idioma de transcripción",
            ["settings_segment_duration"] = "Duración del segmento (segundos)",
            ["settings_segment_overlap"] = "Solapamiento del segmento (segundos)",
            ["settings_test_stt"] = "Probar motor STT",
            ["settings_grp_audio"] = "Captura de audio",
            ["settings_capture_mode"] = "Modo de captura",
            ["settings_virtual_device"] = "Dispositivo virtual (BlackHole / Voicemeeter)",
            ["settings_aggregate_device"] = "Dispositivo agregado (macOS)",
            ["settings_grp_rag"] = "RAG / embeddings",
            ["settings_embed_provider"] = "Proveedor de embeddings",
            ["settings_grp_notion"] = "Notion y claves API",
            ["settings_notion_token"] = "Token de integración Notion",
            ["settings_notion_page"] = "ID de página Notion predeterminada",
            ["settings_notion_database"] = "ID de base Notion (action items)",
            ["settings_clear_sessions"] = "Borrar sesiones",
            ["settings_clear_knowledge"] = "Borrar base de conocimiento",
            ["practice_subtitle"] = "La IA investigará la empresa, generará preguntas y guiará una entrevista simulada.",
            ["practice_grp_job"] = "Detalles del puesto",
            ["practice_objective"] = "Objetivo",
            ["practice_objective_hint"] = "¿Qué quieres mejorar?",
            ["practice_job_desc"] = "Descripción del puesto",
            ["practice_job_desc_hint"] = "Pega la oferta aquí (opcional)",
            ["practice_grp_background"] = "Tu perfil",
            ["practice_cv_file"] = "Archivo CV",
            ["practice_select_cv"] = "Seleccionar archivo CV",
            ["practice_background"] = "Currículum",
            ["practice_background_hint"] = "Pega tu CV / experiencia aquí (opcional)",
            ["practice_grp_options"] = "Opciones de sesión",
            ["practice_duration"] = "Duración planificada (minutos)",
            ["min_suffix"] = "min",
            ["practice_err_required"] = "Empresa y Cargo son obligatorios.",
            ["practice_parse_failed"] = "No se pudo leer el archivo CV.",
            ["career_subtitle"] = "Optimiza CV, carta y LinkedIn para el puesto objetivo.",
            ["career_result_placeholder"] = "Los resultados aparecerán aquí.",
            ["career_export_md"] = "Exportar Markdown",
            ["career_export_pdf"] = "Exportar PDF",
            ["career_export_docx"] = "Exportar DOCX",
            ["career_export_title"] = "Exportar resultado",
            ["career_exported"] = "Exportado: {0}",
            ["career_export_failed"] = "Error al exportar.",
            ["career_nothing_to_export"] = "Nada para exportar todavía.",
            ["career_shared_inputs"] = "CV y descripción del puesto (usados por todas las herramientas)",
            ["career_tab_cv"] = "Reformular CV",
            ["career_tab_cover_letter"] = "Carta de presentación",
            ["career_tab_match"] = "Match con JD",
            ["career_tab_keywords"] = "Palabras clave",
            ["career_tab_linkedin"] = "LinkedIn",
            ["career_cv_file"] = "Archivo CV",
            ["career_cv_file_hint"] = "Opcional: selecciona PDF/DOCX/TXT",
            ["career_cv_text"] = "Texto del CV",
            ["career_cv_text_hint"] = "Pega aquí el contenido de tu CV",
            ["career_job_description"] = "Descripción del puesto",
            ["career_jd_hint"] = "Pega la descripción del puesto objetivo",
            ["career_target_role"] = "Puesto objetivo",
            ["career_role_hint"] = "ej. Senior Product Manager",
            ["career_company"] = "Empresa",
            ["career_company_hint"] = "ej. Acme Corp",
            ["career_tone"] = "Tono",
            ["career_tone_hint"] = "professional | conversational",
            ["career_btn_cover_letter"] = "Generar carta de presentación",
            ["career_tab_match_hint"] = "Usa el CV y la descripción del puesto de arriba.",
            ["career_tab_keywords_hint"] = "Usa el CV y la descripción del puesto de arriba.",
            ["career_tab_linkedin_hint"] = "Usa el texto del CV como perfil actual y la vaga de arriba. Indica el puesto objetivo abajo.",
            ["career_generating"] = "Generando…",
            ["career_done"] = "Listo.",
            ["career_err_required_cv_jd"] = "Completa el texto del CV y la descripción del puesto.",
            ["career_err_required_linkedin_shared"] = "Completa CV, vaga y puesto objetivo para optimizar LinkedIn.",
            ["career_result_cv"] = "Resultado — Reformular CV",
            ["career_result_cover_letter"] = "Resultado — Carta de presentación",
            ["career_result_match"] = "Resultado — Match con JD",
            ["career_result_keywords"] = "Resultado — Palabras clave",
            ["career_result_linkedin"] = "Resultado — LinkedIn"
        },
        ["fr"] = new()
        {
            ["app_name"] = "GoalsGuild Coach",
            ["splash_loading"] = "Chargement…",
            ["menu_about"] = "À propos de GoalsGuild Coach",
            ["menu_settings"] = "Réglages…",
            ["app_tagline"] = "Assistant d'entretien IA",
            ["nav_dashboard"] = "Tableau de bord",
            ["nav_knowledge"] = "Connaissances",
            ["nav_history"] = "Historique",
            ["nav_review"] = "Revue",
            ["nav_practice"] = "Pratique",
            ["nav_career"] = "Carrière",
            ["nav_settings"] = "Paramètres",
            ["nav_help"] = "Aide",
            ["status_idle"] = "Inactif",
            ["status_live"] = "En direct",
            ["status_processing"] = "Traitement",
            ["status_ready"] = "Prêt. Surveillance des appels…",
            ["dashboard_title"] = "Tableau de bord",
            ["dashboard_live_banner"] = "● Session en direct",
            ["dashboard_rag_count"] = "Base de connaissances : {0} documents",
            ["dashboard_transcribing"] = "🎤  Transcription…",
            ["dashboard_transcript_hdr"] = "Transcription en direct",
            ["dashboard_live_tips"] = "Conseils en direct",
            ["dashboard_engagement_hdr"] = "Votre progression",
            ["btn_start_recording"] = "▶  Démarrer l'enregistrement",
            ["btn_end_call"] = "■  Terminer l'appel",
            ["btn_invert_speakers"] = "Inverser les locuteurs",
            ["start_title_dialog_title"] = "Démarrer l'enregistrement",
            ["start_title_dialog_label"] = "Titre de l'entretien :",
            ["knowledge_title"] = "Base de connaissances",
            ["history_title"] = "Historique des sessions",
            ["review_title"] = "Revue de session",
            ["review_processing_banner"] = "Analyse de votre entretien — le résumé et le feedback arrivent bientôt…",
            ["practice_title"] = "Entretien d'entraînement",
            ["career_title"] = "Outils carrière",
            ["settings_title"] = "Paramètres",
            ["help_title"] = "Aide et guide",
            ["tray_show"] = "Afficher GoalsGuild Coach",
            ["tray_start"] = "Démarrer la session",
            ["tray_end"] = "Terminer la session",
            ["tray_quit"] = "Quitter",
            ["tray_tooltip_idle"] = "GoalsGuild Coach — Inactif",
            ["tray_tooltip_live"] = "GoalsGuild Coach — Session en direct",
            ["onboard_title"] = "Bienvenue sur GoalsGuild Coach",
            ["onboard_welcome_hdr"] = "Bienvenue",
            ["onboard_welcome_body"] = "Votre coach d'entretien IA. Configurez licence, langue et audio pour commencer.",
            ["onboard_btn_skip"] = "Passer",
            ["onboard_btn_next"] = "Suivant",
            ["onboard_license_hdr"] = "Activez votre licence",
            ["onboard_ready_hdr"] = "Prêt",
            ["overlay_title"] = "Coaching en direct",
            ["overlay_empty"] = "Écoute des conseils de coaching…",
            ["overlay_live"] = "● EN DIRECT",
            ["overlay_minimize"] = "▲",
            ["overlay_expand"] = "▼",
            ["btn_save"] = "Enregistrer les paramètres",
            ["btn_refresh"] = "Actualiser",
            ["btn_browse"] = "Parcourir…",
            ["settings_language"] = "Langue de l'interface",
            ["settings_saved"] = "Paramètres enregistrés.",
            ["btn_help"] = "? Aide",
            ["help_title_dashboard"] = "Aide — Tableau de bord",
            ["help_title_knowledge"] = "Aide — Base de connaissances",
            ["help_title_history"] = "Aide — Historique",
            ["help_title_review"] = "Aide — Revue",
            ["help_title_practice"] = "Aide — Pratique",
            ["help_title_career"] = "Aide — Carrière",
            ["help_title_settings"] = "Aide — Paramètres",
            ["settings_ollama_embed"] = "Modèle d'embedding Ollama",
            ["settings_openai_base_url"] = "URL de base OpenAI",
            ["settings_mlx_lm_note"] = "Apple Silicon uniquement. Renseignez Modèle avec un dépôt MLX Hugging Face ou un dossier local. Installez : pip install mlx-lm",
            ["settings_mlx_lm_max_tokens"] = "Jetons max MLX",
            ["settings_mlx_embed_model"] = "Modèle d'embedding MLX",
            ["settings_mlx_embed_max_length"] = "Longueur max. séquence MLX",
            ["settings_embed_note"] = "Le modèle d'embedding est utilisé pour le RAG quel que soit le fournisseur LLM.",
            ["settings_api_key_openai"] = "Clé API OpenAI",
            ["settings_api_key_anthropic"] = "Clé API Anthropic",
            ["settings_api_key_gemini"] = "Clé API Gemini",
            ["settings_api_key_groq"] = "Clé API Groq",
            ["settings_api_key_openrouter"] = "Clé API OpenRouter",
            ["settings_api_key_deepgram"] = "Clé API Deepgram",
            ["help_body"] = "Parcourez les sujets ci-dessous ou utilisez ? Aide sur n'importe quel panneau. Le contenu suit la langue de l'interface.",
            ["help_topics"] = "Sujets",
            ["help_topic_license"] = "Licence et essai",
            ["help_content_dashboard"] = """
Démarrez ou terminez des sessions en direct depuis le tableau de bord. Pendant l'appel, vous voyez la transcription, les niveaux audio et les conseils dans l'overlay.

Enregistrer — session manuelle quand la détection automatique ne se déclenche pas.
Terminer l'appel — arrête la capture et génère résumé, actions et retour dans Revue.
Inverser les locuteurs — échange les libellés [Moi] et [Autre].
Cartes d'engagement — série, objectif hebdo, actions ouvertes et focus coaching.
Exporter le résumé hebdo — Markdown avec sessions, scores et réflexions.
""",
            ["help_content_knowledge"] = """
Importez des documents pour que l'IA récupère du contexte pendant le coaching en direct (RAG).

1. Parcourir un fichier ou coller un chemin (PDF, TXT, MD ou DOCX).
2. Ingérer — les documents sont découpés et embedés localement.
3. Supprimer retire le document de la base vectorielle.
4. Le tableau de bord indique combien de documents sont indexés.

Conseil : ingérez fiches de poste et notes de préparation avant les entretiens importants.
""",
            ["help_content_history"] = """
Les sessions passées sont enregistrées localement dans Application Support.

Ouvrir — charge résumé, actions et retour dans Revue.
Supprimer — efface le dossier de session du disque.
Filtres — tout, cette semaine, pratique ou avec actions en retard.
Barre de métriques — série, progression hebdo, actions ouvertes et en retard.

Les sessions de pratique apparaissent avec les entretiens en direct.
""",
            ["help_content_review"] = """
Après chaque appel ou pratique, consultez les résultats générés par l'IA.

Onglet Résumé — synthèse exécutive et évaluation RH.
Onglet Actions — modifiez le statut (à faire / en cours / terminé) ; enregistré dans manifest.json.
Onglet Questions — paires question/réponse extraites de la transcription.
Onglet Retour — points forts, améliorations et score global.
Auto-réflexion — notes optionnelles incluses dans l'export hebdomadaire.
Retraiter — régénère depuis transcript.txt (inversion des locuteurs en option).
Exporter vers Notion / iCal / ouvrir le dossier.
""",
            ["help_content_practice"] = """
Entretien simulé avec questions IA, enregistrement et notation post-session.

1. Saisissez entreprise, poste, objectif, description du poste et parcours (ou sélectionnez un CV).
2. Choisissez la langue et la durée prévue, puis démarrez.
3. Dans la fenêtre de pratique : Enregistrer → Arrêter → relire → Soumettre.
4. Passez des questions si besoin ; Terminez la session à la fin.
5. Les résultats apparaissent dans Revue comme une session en direct.
""",
            ["help_content_career"] = """
Optimisez CV, lettre de motivation et LinkedIn pour un poste cible.

Entrées partagées — fichier/texte CV et description du poste pour tous les outils.
Reformater le CV — adaptez le CV au poste et au rôle cible.
Lettre de motivation — générez avec entreprise et ton (professionnel / conversationnel).
Match JD — scorez l'adéquation CV / offre.
Mots-clés — mettez en évidence les termes ATS manquants.
LinkedIn — optimisez le texte du profil pour un rôle cible.
Exportez en Markdown, PDF ou DOCX.
""",
            ["help_content_settings_manual"] = """
Général — langue de l'interface, inversion des locuteurs, surveillance des appels, objectif hebdo.

Licence — activez avec clé d'achat ou jeton d'essai GoalsGuild.

LLM — fournisseur (Ollama, MLX-LM, OpenAI, Anthropic, Gemini, Groq, OpenRouter), modèle, URL Ollama, overrides d'évaluation, intervalle de suggestions. Tester LLM vérifie la connectivité.

MLX-LM (Apple Silicon) — renseignez Modèle avec un dépôt MLX Hugging Face ou dossier local. Requis : pip install mlx-lm. Ajustez les jetons max pour les longs résumés.

STT — Whisper local ou cloud (OpenAI, Groq, Deepgram). Réglez durée et chevauchement des segments.

Audio — natif (ScreenCaptureKit sur macOS 13+), périphérique virtuel (BlackHole / Voicemeeter), micro seul ou auto.

RAG — embeddings Ollama ou MLX sur Apple Silicon. Modèle MLX et longueur max contrôlent la troncature.

Clés API — stockées localement. URL de base OpenAI compatible proxies et API tierces.

Enregistrer écrit dans .env ; redémarrez si l'audio ou les fournisseurs ne se mettent pas à jour immédiatement.
""",
            ["help_content_settings"] = """
Configurez LLM, STT, audio, clés API, licence et Notion.

Utilisez le bouton Aide pour la référence complète.
Activez licence ou essai dans Paramètres ou à l'onboarding.
Tester LLM / Tester STT — vérifiez la connectivité avant un appel.
""",
            ["help_content_license"] = """
GoalsGuild Coach requiert une licence valide ou un essai pour les fonctions de coaching.

Activez avec la clé reçue par e-mail ou le jeton d'essai du site GoalsGuild.
Mode dev : GOALSGUILD_DEV_MODE=1 ignore la validation en développement local.
""",
            ["dashboard_audio_levels"] = "Niveaux audio",
            ["dashboard_streak"] = "Série",
            ["dashboard_streak_sub"] = "jours d'activité",
            ["dashboard_this_week"] = "Cette semaine",
            ["dashboard_sessions_sub"] = "sessions",
            ["dashboard_open_actions"] = "Actions ouvertes",
            ["dashboard_open_actions_sub"] = "des appels passés",
            ["dashboard_coaching_focus"] = "Focus coaching",
            ["start_title_watermark"] = "Titre de l'entretien",
            ["knowledge_subtitle"] = "Les documents améliorent les suggestions de coaching IA.",
            ["review_tab_summary"] = "Résumé",
            ["review_tab_actions"] = "Actions",
            ["review_tab_questions"] = "Questions",
            ["review_tab_feedback"] = "Retour",
            ["review_no_feedback"] = "Aucun retour disponible.",
            ["review_score_breakdown"] = "Détail des notes :",
            ["review_strengths"] = "Points forts",
            ["review_improvements"] = "Points à améliorer",
            ["review_tips"] = "Conseils pour la prochaine fois",
            ["review_hr_compliance"] = "Conformité RH",
            ["review_references_from_call"] = "Références de l'appel — comment mieux dire",
            ["review_you_said"] = "Vous avez dit :",
            ["review_issue"] = "Problème :",
            ["review_better"] = "Mieux :",
            ["review_actions_col_priority"] = "Priorité",
            ["review_actions_col_status"] = "Statut",
            ["review_actions_col_title"] = "Titre",
            ["review_actions_col_description"] = "Description",
            ["review_actions_col_reference"] = "Référence",
            ["review_actions_col_candidate_said"] = "Le candidat a dit",
            ["review_actions_col_why_better"] = "Pourquoi c'est mieux",
            ["review_actions_col_owner"] = "Responsable",
            ["review_actions_col_due_date"] = "Date limite",
            ["action_status_todo"] = "À faire",
            ["action_status_in_progress"] = "En cours",
            ["action_status_done"] = "Terminé",
            ["review_questions_col_question"] = "Question",
            ["review_questions_col_your_answer"] = "Votre réponse",
            ["review_questions_col_better_answer"] = "Meilleure réponse",
            ["review_export_notion"] = "Exporter vers Notion",
            ["review_open_ical"] = "Ouvrir iCal",
            ["review_open_folder"] = "Ouvrir le dossier",
            ["review_reprocess"] = "Retraiter",
            ["review_invert_speakers"] = "Inverser les locuteurs lors du retraitement",
            ["onboard_btn_back"] = "Retour",
            ["onboard_check_hdr"] = "Vérifications système",
            ["onboard_check_note"] = "Continuez une fois LLM et STT validés. Un périphérique audio virtuel est recommandé.",
            ["onboard_lang_hdr"] = "Langue de l'interface",
            ["onboard_lang_body"] = "GoalsGuild Coach utilisera cette langue pour l'interface.",
            ["onboard_ready_body"] = "Démarrez une session depuis le tableau de bord ou le menu barre.",
            ["onboard_license_email"] = "E-mail",
            ["onboard_license_key"] = "Clé de licence",
            ["onboard_trial_token"] = "Jeton d'activation d'essai",
            ["onboard_btn_activate_license"] = "Activer la licence",
            ["onboard_btn_activate_trial"] = "Activer l'essai",
            ["onboard_prereq_llm_checking"] = "Vérification LLM…",
            ["onboard_prereq_stt_checking"] = "Vérification STT…",
            ["onboard_prereq_audio_hint_win"] = "Voicemeeter / loopback : configurez dans Paramètres si besoin",
            ["onboard_prereq_audio_hint_mac"] = "BlackHole / périphérique virtuel : configurez dans Paramètres si besoin",
            ["onboard_prereq_llm_ok"] = "✓ Connexion LLM OK",
            ["onboard_prereq_llm_fail"] = "✗ Échec de la vérification LLM",
            ["onboard_prereq_stt_ok"] = "✓ Moteur STT chargé",
            ["onboard_prereq_stt_fail"] = "✗ Échec du chargement STT",
            ["onboard_prereq_llm_err"] = "✗ LLM : {0}",
            ["onboard_prereq_stt_err"] = "✗ STT : {0}",
            ["practice_company_wm"] = "Entreprise",
            ["practice_role_wm"] = "Poste",
            ["practice_language_label"] = "Langue",
            ["practice_btn_start"] = "Démarrer la session d'entraînement",
            ["practice_win_title"] = "Entretien d'entraînement",
            ["practice_win_record"] = "Enregistrer la réponse",
            ["practice_win_btn_stop"] = "Arrêter",
            ["practice_win_btn_submit"] = "Soumettre",
            ["practice_win_skip"] = "Passer",
            ["practice_win_end"] = "Terminer la session",
            ["practice_win_press_record"] = "Appuyez sur Enregistrer quand vous êtes prêt.",
            ["practice_win_recording"] = "Enregistrement…",
            ["practice_win_recorded"] = "Réponse enregistrée. Soumettez quand vous êtes prêt.",
            ["practice_win_transcribing"] = "Transcription…",
            ["practice_win_transcribed"] = "Réponse transcrite.",
            ["practice_progress"] = "Question {0} sur ~{1}",
            ["practice_progress_followups"] = "Question {0} · {1} relance(s) en attente",
            ["career_cv_wm"] = "Texte du CV",
            ["career_browse_cv"] = "Parcourir le fichier CV…",
            ["career_jd_wm"] = "Description du poste",
            ["career_role_wm"] = "Poste cible (optionnel)",
            ["career_company_wm"] = "Nom de l'entreprise (lettre de motivation)",
            ["career_btn_reshape"] = "Reformater le CV",
            ["career_btn_cover"] = "Lettre de motivation",
            ["career_btn_match"] = "Match JD",
            ["career_btn_keywords"] = "Mots-clés",
            ["career_btn_linkedin"] = "LinkedIn",
            ["history_filter"] = "Filtre :",
            ["history_engagement_metrics"] = "Série : {0} j · Semaine : {1}/{2} · Actions : {3} · En retard : {4}",
            ["history_filter_all"] = "Tout",
            ["history_filter_this_week"] = "Cette semaine",
            ["history_filter_practice"] = "Pratique",
            ["history_filter_overdue"] = "En retard",
            ["history_filter_empty"] = "Aucune session ne correspond.",
            ["dashboard_export_weekly_digest"] = "Exporter le résumé hebdo (Markdown)",
            ["dashboard_digest_title"] = "Résumé hebdomadaire",
            ["dashboard_digest_exported"] = "Exporté : {0}",
            ["review_reflection_grp"] = "Auto-réflexion",
            ["review_reflection_went_better"] = "Qu'est-ce qui s'est mieux passé que la dernière fois ?",
            ["review_reflection_went_better_hint"] = "Optionnel — enregistré avec cette session uniquement (local).",
            ["review_reflection_change_next"] = "Que changerez-vous pour la prochaine entrevue ?",
            ["review_reflection_change_next_hint"] = "Optionnel — inclus dans l'export du résumé hebdomadaire.",
            ["review_reflection_save"] = "Enregistrer la réflexion",
            ["review_reflection_saved"] = "Réflexion enregistrée.",
            ["history_open"] = "Ouvrir la session",
            ["btn_delete"] = "Supprimer",
            ["knowledge_path_wm"] = "Chemin du fichier…",
            ["knowledge_ingest"] = "Ingérer",
            ["settings_restart_note"] = "Les modifications sont enregistrées dans le .env local. Redémarrez si l'audio ou les modèles ne se mettent pas à jour.",
            ["settings_grp_general"] = "Général",
            ["settings_speaker_swap"] = "Inverser les locuteurs par défaut",
            ["settings_call_monitoring"] = "Surveillance des appels (Teams / Meet / WhatsApp)",
            ["settings_weekly_goal"] = "Objectif hebdomadaire de coaching (sessions)",
            ["settings_grp_license"] = "Licence",
            ["settings_license_email"] = "E-mail de licence",
            ["settings_license_key"] = "Clé de licence",
            ["settings_trial_token"] = "Jeton d'essai",
            ["settings_activate_license"] = "Activer la licence",
            ["settings_activate_trial"] = "Activer l'essai",
            ["settings_grp_llm"] = "LLM (IA de coaching)",
            ["settings_llm_provider"] = "Fournisseur",
            ["settings_llm_model"] = "Modèle (vide = défaut du fournisseur)",
            ["settings_ollama_url"] = "URL de base Ollama",
            ["settings_online_eval"] = "Modèle d'évaluation en ligne",
            ["settings_postcall_eval"] = "Modèle post-appel",
            ["settings_suggestion_interval"] = "Intervalle de suggestions (secondes)",
            ["settings_test_llm"] = "Tester la connexion LLM",
            ["settings_grp_stt"] = "Parole en texte",
            ["settings_stt_provider"] = "Fournisseur STT",
            ["settings_stt_model"] = "Modèle cloud (OpenAI / Groq / Deepgram)",
            ["settings_whisper_model"] = "Modèle Whisper local",
            ["settings_lang_hint"] = "Indice de langue de transcription",
            ["settings_segment_duration"] = "Durée du segment (secondes)",
            ["settings_segment_overlap"] = "Chevauchement du segment (secondes)",
            ["settings_test_stt"] = "Tester le moteur STT",
            ["settings_grp_audio"] = "Capture audio",
            ["settings_capture_mode"] = "Mode de capture",
            ["settings_virtual_device"] = "Périphérique virtuel (BlackHole / Voicemeeter)",
            ["settings_aggregate_device"] = "Périphérique agrégé (macOS)",
            ["settings_grp_rag"] = "RAG / embeddings",
            ["settings_embed_provider"] = "Fournisseur d'embeddings",
            ["settings_grp_notion"] = "Notion et clés API",
            ["settings_notion_token"] = "Jeton d'intégration Notion",
            ["settings_notion_page"] = "ID de page Notion par défaut",
            ["settings_notion_database"] = "ID de base Notion (action items)",
            ["settings_clear_sessions"] = "Effacer les sessions",
            ["settings_clear_knowledge"] = "Effacer la base de connaissances",
            ["practice_subtitle"] = "L'IA recherche l'entreprise, génère un plan de questions et simule l'entretien.",
            ["practice_grp_job"] = "Détails du poste",
            ["practice_objective"] = "Objectif",
            ["practice_objective_hint"] = "Que voulez-vous améliorer ?",
            ["practice_job_desc"] = "Description du poste",
            ["practice_job_desc_hint"] = "Collez l'offre ici (optionnel)",
            ["practice_grp_background"] = "Votre profil",
            ["practice_cv_file"] = "Fichier CV",
            ["practice_select_cv"] = "Sélectionner un fichier CV",
            ["practice_background"] = "Parcours",
            ["practice_background_hint"] = "Collez votre CV / expérience ici (optionnel)",
            ["practice_grp_options"] = "Options de session",
            ["practice_duration"] = "Durée prévue (minutes)",
            ["min_suffix"] = "min",
            ["practice_err_required"] = "Entreprise et poste sont requis.",
            ["practice_parse_failed"] = "Impossible de lire le fichier CV.",
            ["career_subtitle"] = "Optimisez CV, lettre de motivation et LinkedIn pour le poste cible.",
            ["career_result_placeholder"] = "Les résultats apparaîtront ici.",
            ["career_export_md"] = "Exporter Markdown",
            ["career_export_pdf"] = "Exporter PDF",
            ["career_export_docx"] = "Exporter DOCX",
            ["career_export_title"] = "Exporter le résultat",
            ["career_exported"] = "Exporté : {0}",
            ["career_export_failed"] = "Échec de l'export.",
            ["career_nothing_to_export"] = "Rien à exporter pour l'instant.",
            ["career_shared_inputs"] = "CV et description du poste (utilisés par tous les outils)",
            ["career_tab_cv"] = "Reformater le CV",
            ["career_tab_cover_letter"] = "Lettre de motivation",
            ["career_tab_match"] = "Match JD",
            ["career_tab_keywords"] = "Mots-clés",
            ["career_tab_linkedin"] = "LinkedIn",
            ["career_cv_file"] = "Fichier CV",
            ["career_cv_file_hint"] = "Optionnel : PDF/DOCX/TXT",
            ["career_cv_text"] = "Texte du CV",
            ["career_cv_text_hint"] = "Collez le contenu de votre CV ici",
            ["career_job_description"] = "Description du poste",
            ["career_jd_hint"] = "Collez la description du poste cible",
            ["career_target_role"] = "Poste cible",
            ["career_role_hint"] = "ex. Senior Product Manager",
            ["career_company"] = "Entreprise",
            ["career_company_hint"] = "ex. Acme Corp",
            ["career_tone"] = "Ton",
            ["career_tone_hint"] = "professional | conversational",
            ["career_btn_cover_letter"] = "Générer la lettre de motivation",
            ["career_tab_match_hint"] = "Utilise le CV et la description du poste ci-dessus.",
            ["career_tab_keywords_hint"] = "Utilise le CV et la description du poste ci-dessus.",
            ["career_tab_linkedin_hint"] = "Utilise le texte du CV comme profil actuel et la fiche de poste ci-dessus. Indiquez le poste cible ci-dessous.",
            ["career_generating"] = "Génération…",
            ["career_done"] = "Terminé.",
            ["career_err_required_cv_jd"] = "Remplissez le texte du CV et la description du poste.",
            ["career_err_required_linkedin_shared"] = "Remplissez CV, fiche de poste et poste cible pour LinkedIn.",
            ["career_result_cv"] = "Résultat — Reformater le CV",
            ["career_result_cover_letter"] = "Résultat — Lettre de motivation",
            ["career_result_match"] = "Résultat — Match JD",
            ["career_result_keywords"] = "Résultat — Mots-clés",
            ["career_result_linkedin"] = "Résultat — LinkedIn"
        }
    };
}
