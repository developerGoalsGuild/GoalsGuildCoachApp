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
            ["practice_title"] = "Practice Interview",
            ["career_title"] = "Career Tools",
            ["settings_title"] = "Settings",
            ["help_title"] = "Help & Guide",
            ["tray_show"] = "Show GoalsGuild Coach",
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
            ["overlay_empty"] = "Tips will appear here during calls.",
            ["btn_save"] = "Save Settings",
            ["btn_refresh"] = "Refresh",
            ["btn_browse"] = "Browse…",
            ["settings_language"] = "UI language",
            ["settings_saved"] = "Settings saved.",
            ["help_body"] = "Use Dashboard to start a live session. Knowledge adds documents for better tips. History and Review show past sessions. Practice runs mock interviews. Career tools reshape CVs and cover letters."
        },
        ["pt"] = new()
        {
            ["app_name"] = "GoalsGuild Coach",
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
            ["practice_title"] = "Entrevista prática",
            ["career_title"] = "Ferramentas de carreira",
            ["settings_title"] = "Configurações",
            ["help_title"] = "Ajuda e guia",
            ["tray_show"] = "Mostrar GoalsGuild Coach",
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
            ["overlay_empty"] = "Dicas aparecerão aqui durante as chamadas.",
            ["btn_save"] = "Salvar configurações",
            ["btn_refresh"] = "Atualizar",
            ["btn_browse"] = "Procurar…",
            ["settings_language"] = "Idioma da interface",
            ["settings_saved"] = "Configurações salvas.",
            ["help_body"] = "Use o Painel para iniciar uma sessão ao vivo. Conhecimento adiciona documentos para melhores dicas. Histórico e Revisão mostram sessões passadas."
        },
        ["es"] = new()
        {
            ["app_name"] = "GoalsGuild Coach",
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
            ["practice_title"] = "Entrevista de práctica",
            ["career_title"] = "Herramientas de carrera",
            ["settings_title"] = "Ajustes",
            ["help_title"] = "Ayuda y guía",
            ["tray_show"] = "Mostrar GoalsGuild Coach",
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
            ["overlay_empty"] = "Los consejos aparecerán aquí durante las llamadas.",
            ["btn_save"] = "Guardar ajustes",
            ["btn_refresh"] = "Actualizar",
            ["btn_browse"] = "Examinar…",
            ["settings_language"] = "Idioma de la interfaz",
            ["settings_saved"] = "Ajustes guardados.",
            ["help_body"] = "Usa el Panel para iniciar una sesión en vivo. Conocimiento añade documentos para mejores consejos."
        },
        ["fr"] = new()
        {
            ["app_name"] = "GoalsGuild Coach",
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
            ["practice_title"] = "Entretien d'entraînement",
            ["career_title"] = "Outils carrière",
            ["settings_title"] = "Paramètres",
            ["help_title"] = "Aide et guide",
            ["tray_show"] = "Afficher GoalsGuild Coach",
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
            ["overlay_empty"] = "Les conseils apparaîtront ici pendant les appels.",
            ["btn_save"] = "Enregistrer les paramètres",
            ["btn_refresh"] = "Actualiser",
            ["btn_browse"] = "Parcourir…",
            ["settings_language"] = "Langue de l'interface",
            ["settings_saved"] = "Paramètres enregistrés.",
            ["help_body"] = "Utilisez le tableau de bord pour démarrer une session en direct. Connaissances ajoute des documents pour de meilleurs conseils."
        }
    };
}
