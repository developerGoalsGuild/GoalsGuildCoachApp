using Coach.Agents.Llm;
using Coach.Agents.Prompts;
using Coach.Core.Config;
using Coach.Rag.Retrieval;

namespace Coach.Agents.Practice;

public sealed record QaPair(
    int QuestionId,
    string QuestionType,
    string Question,
    string Answer,
    int Score,
    IReadOnlyDictionary<string, bool> StarCheck,
    IReadOnlyList<string> Strengths,
    IReadOnlyList<string> Improvements,
    bool FollowUpAsked,
    double DurationSecs,
    string ImprovementQuote = "",
    string ImprovementBetter = "");

public sealed class PracticeSession
{
    private int _questionIndex;

    public PracticeSession(
        IReadOnlyDictionary<string, object?> setup,
        IReadOnlyDictionary<string, object?> research,
        IReadOnlyList<Dictionary<string, object?>> questionPlan,
        string? outputDir = null)
    {
        Setup = setup;
        Research = research;
        QuestionPlan = questionPlan;
        OutputDir = outputDir;
        if (!string.IsNullOrWhiteSpace(outputDir))
            Directory.CreateDirectory(outputDir);
    }

    public IReadOnlyDictionary<string, object?> Setup { get; }
    public IReadOnlyDictionary<string, object?> Research { get; }
    public IReadOnlyList<Dictionary<string, object?>> QuestionPlan { get; }
    public string? OutputDir { get; }
    public List<QaPair> QaPairs { get; } = [];

    public string Language => Setup.GetValueOrDefault("language")?.ToString() ?? "en";

    public int QuestionsAnswered => QaPairs.Count;

    public double AverageScore => QaPairs.Count == 0 ? 0 : QaPairs.Average(p => p.Score);

    public void AddQaPair(QaPair pair) => QaPairs.Add(pair);

    public Dictionary<string, object?>? NextPlannedQuestion()
    {
        if (_questionIndex >= QuestionPlan.Count)
            return null;
        return QuestionPlan[_questionIndex++];
    }

    public void AdvanceQuestion() => _questionIndex++;

    public string ToTranscriptText() =>
        string.Join("\n\n", QaPairs.Select(p => $"Q: {p.Question}\nA: {p.Answer}"));

    public string ToQaSummary() =>
        string.Join("\n", QaPairs.Select(p => $"- [{p.QuestionType}] score {p.Score}/10"));

    public void SaveOutputs()
    {
        if (string.IsNullOrWhiteSpace(OutputDir))
            return;

        var transcript = ToTranscriptText();
        Coach.Core.Outputs.MarkdownWriter.WriteTranscript(OutputDir, transcript);

        var qaPayload = QaPairs.Select(p => new Dictionary<string, object?>
        {
            ["question_id"] = p.QuestionId,
            ["question_type"] = p.QuestionType,
            ["question"] = p.Question,
            ["answer"] = p.Answer,
            ["score"] = p.Score,
            ["duration_secs"] = p.DurationSecs
        }).ToList();

        File.WriteAllText(
            Path.Combine(OutputDir, "qa_pairs.json"),
            System.Text.Json.JsonSerializer.Serialize(qaPayload, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
    }
}

public sealed class InterviewAgent : BaseAgent
{
    public InterviewAgent(Settings settings, ILlmClient llmClient, RagRetriever? retriever = null)
        : base(settings, llmClient, retriever)
    {
    }

    public override Task<IReadOnlyDictionary<string, object?>> RunAsync(IReadOnlyDictionary<string, object?> context, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<string, object?>>(new Dictionary<string, object?>());

    public async Task<IReadOnlyList<Dictionary<string, object?>>> GenerateQuestionPlanAsync(
        IReadOnlyDictionary<string, object?> setup,
        IReadOnlyDictionary<string, object?> research,
        CancellationToken cancellationToken = default)
    {
        var language = setup.GetValueOrDefault("language")?.ToString() ?? "en";
        var plannedTime = int.TryParse(setup.GetValueOrDefault("planned_time")?.ToString(), out var t) ? t : 30;
        var nQuestions = Math.Clamp((int)Math.Ceiling(plannedTime / 4.0), 5, 15);
        var userPrompt = PracticePrompts.PlanUser(setup, research, language);

        try
        {
            using var doc = await LlmClient.ParseJsonResponseAsync(
                userPrompt,
                AgentPrompts.PracticePlanSystem(language),
                temperature: 0.5,
                cancellationToken: cancellationToken).ConfigureAwait(false);

            var questions = new List<Dictionary<string, object?>>();
            if (doc.RootElement.TryGetProperty("questions", out var arr) && arr.ValueKind == System.Text.Json.JsonValueKind.Array)
            {
                var i = 0;
                foreach (var item in arr.EnumerateArray().Take(nQuestions))
                {
                    questions.Add(new Dictionary<string, object?>
                    {
                        ["id"] = item.TryGetProperty("id", out var id) ? id.GetInt32() : ++i,
                        ["type"] = item.TryGetProperty("type", out var type) ? type.GetString() ?? "behavioral" : "behavioral",
                        ["question"] = item.TryGetProperty("question", out var q) ? q.GetString()?.Trim() ?? string.Empty : string.Empty,
                        ["expected_keywords"] = new List<object>(),
                        ["difficulty"] = item.TryGetProperty("difficulty", out var d) ? d.GetString() ?? "medium" : "medium",
                    });
                }
            }

            if (questions.Count > 0)
                return questions;
        }
        catch
        {
            // fallback below
        }

        return FallbackQuestions(nQuestions, setup);
    }

    public async Task<IReadOnlyDictionary<string, object?>> EvaluateAnswerAsync(
        string question,
        string questionType,
        string answer,
        IReadOnlyDictionary<string, object?> setup,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(answer))
            return EmptyEvaluation();

        var language = setup.GetValueOrDefault("language")?.ToString() ?? "en";
        var rag = Retriever is null
            ? string.Empty
            : await Retriever.GetContextForPromptAsync($"{question} {answer[..Math.Min(answer.Length, 200)]}", 3, 1000, cancellationToken)
                .ConfigureAwait(false);

        var context = new Dictionary<string, object?>
        {
            ["company"] = setup.GetValueOrDefault("company")?.ToString() ?? string.Empty,
            ["role"] = setup.GetValueOrDefault("role")?.ToString() ?? string.Empty,
            ["objective"] = setup.GetValueOrDefault("objective")?.ToString() ?? string.Empty,
            ["rag_context"] = rag,
        };

        try
        {
            using var doc = await LlmClient.ParseJsonResponseAsync(
                PracticePrompts.EvaluateUser(question, questionType, answer, context, language),
                AgentPrompts.PracticeEvaluateSystem(language),
                temperature: 0.3,
                cancellationToken: cancellationToken).ConfigureAwait(false);

            var merged = EmptyEvaluation();
            foreach (var kv in JsonToDictionary(doc))
                merged[kv.Key] = kv.Value;
            if (merged.TryGetValue("score", out var scoreObj) && int.TryParse(scoreObj?.ToString(), out var score))
                merged["score"] = Math.Clamp(score, 1, 10);
            return merged;
        }
        catch
        {
            return EmptyEvaluation();
        }
    }

    public QaPair BuildQaPair(int questionId, string questionType, string question, string answer, IReadOnlyDictionary<string, object?> evaluation, double durationSecs, bool followUpAsked = false)
    {
        var starCheck = evaluation.TryGetValue("star_check", out var star) && star is IReadOnlyDictionary<string, object?> starDict
            ? starDict.ToDictionary(kv => kv.Key, kv => kv.Value is true)
            : new Dictionary<string, bool>();

        var strengths = ToStringList(evaluation, "strengths");
        var improvements = ToStringList(evaluation, "improvements");

        string quote = "", better = "";
        if (evaluation.TryGetValue("improvement_example", out var imp) && imp is IReadOnlyDictionary<string, object?> impDict)
        {
            quote = impDict.GetValueOrDefault("quote")?.ToString()?.Trim() ?? "";
            better = impDict.GetValueOrDefault("better")?.ToString()?.Trim() ?? "";
        }

        return new QaPair(
            questionId,
            questionType,
            question,
            answer,
            int.TryParse(evaluation.GetValueOrDefault("score")?.ToString(), out var score) ? score : 5,
            starCheck,
            strengths,
            improvements,
            followUpAsked,
            durationSecs,
            quote,
            better);
    }

    public async Task<(Dictionary<string, object?> Summary, Dictionary<string, object?> Feedback, List<Dictionary<string, object?>> Actions)>
        GenerateSessionReportAsync(PracticeSession session, CancellationToken cancellationToken = default)
    {
        if (session.QaPairs.Count == 0)
            return EmptyReportTuple(session);

        var language = session.Language;
        var transcript = session.ToTranscriptText();
        var qaSummary = session.ToQaSummary();

        try
        {
            using var doc = await LlmClient.ParseJsonResponseAsync(
                PracticePrompts.ReportUser(transcript, qaSummary, session.Setup, language),
                AgentPrompts.PracticeReportSystem(language),
                temperature: 0.3,
                cancellationToken: cancellationToken).ConfigureAwait(false);

            var merged = EmptyReport();
            foreach (var kv in JsonToDictionary(doc))
                merged[kv.Key] = kv.Value;

            if (int.TryParse(merged.GetValueOrDefault("overall_score")?.ToString(), out var score))
                merged["overall_score"] = Math.Clamp(score, 1, 10);

            var company = session.Setup.GetValueOrDefault("company")?.ToString() ?? "";
            var role = session.Setup.GetValueOrDefault("role")?.ToString() ?? "";
            var summary = new Dictionary<string, object?>
            {
                ["title"] = !string.IsNullOrWhiteSpace(role) && !string.IsNullOrWhiteSpace(company)
                    ? $"Practice Interview — {role} at {company}"
                    : "Practice Interview",
                ["executive_summary"] = merged.GetValueOrDefault("executive_summary") ?? "",
                ["hr_assessment"] = merged.GetValueOrDefault("hr_assessment") ?? "",
                ["key_points"] = merged.GetValueOrDefault("key_points") ?? new List<object>(),
                ["tone"] = merged.GetValueOrDefault("tone") ?? "neutral",
                ["meeting_type"] = "Practice Interview",
                ["language"] = language,
                ["participants_noted"] = !string.IsNullOrWhiteSpace(role) && !string.IsNullOrWhiteSpace(company)
                    ? new List<object> { role, company }
                    : new List<object>()
            };

            var feedback = new Dictionary<string, object?>
            {
                ["overall_score"] = merged.GetValueOrDefault("overall_score") ?? 5,
                ["strengths"] = merged.GetValueOrDefault("strengths") ?? new List<object>(),
                ["areas_for_improvement"] = merged.GetValueOrDefault("improvements")
                    ?? merged.GetValueOrDefault("areas_for_improvement")
                    ?? new List<object>(),
                ["tips_for_next_time"] = merged.GetValueOrDefault("next_session_tips")
                    ?? merged.GetValueOrDefault("tips_for_next_time")
                    ?? new List<object>(),
                ["improvement_examples"] = merged.GetValueOrDefault("improvement_examples") ?? new List<object>()
            };

            var actions = new List<Dictionary<string, object?>>();
            var improvements = ToObjectList(merged, "improvements");
            for (var i = 0; i < Math.Min(improvements.Count, 5); i++)
            {
                var text = improvements[i]?.ToString() ?? "";
                if (string.IsNullOrWhiteSpace(text))
                    continue;
                actions.Add(new Dictionary<string, object?>
                {
                    ["title"] = text.Length > 60 ? text[..60] : text,
                    ["description"] = text,
                    ["owner"] = "Me",
                    ["priority"] = i == 0 ? "high" : "medium",
                    ["type"] = "commitment"
                });
            }

            return (summary, feedback, actions);
        }
        catch
        {
            return EmptyReportTuple(session);
        }
    }

    private static (Dictionary<string, object?> Summary, Dictionary<string, object?> Feedback, List<Dictionary<string, object?>> Actions)
        EmptyReportTuple(PracticeSession session)
    {
        var avg = (int)Math.Round(session.AverageScore);
        var summary = new Dictionary<string, object?>
        {
            ["title"] = "Practice Interview",
            ["executive_summary"] = $"Completed {session.QaPairs.Count} questions. Average score: {avg}/10.",
            ["meeting_type"] = "Practice Interview",
            ["language"] = session.Language
        };
        var feedback = new Dictionary<string, object?> { ["overall_score"] = Math.Clamp(avg, 1, 10) };
        return (summary, feedback, []);
    }

    private static Dictionary<string, object?> EmptyReport() => new()
    {
        ["executive_summary"] = "",
        ["hr_assessment"] = "",
        ["key_points"] = new List<object>(),
        ["tone"] = "neutral",
        ["overall_score"] = 5,
        ["strengths"] = new List<object>(),
        ["improvements"] = new List<object>(),
        ["next_session_tips"] = new List<object>()
    };

    private static List<string> ToStringList(IReadOnlyDictionary<string, object?> dict, string key) =>
        dict.TryGetValue(key, out var value) && value is IEnumerable<object> items
            ? items.Select(i => i?.ToString() ?? "").Where(s => !string.IsNullOrWhiteSpace(s)).ToList()
            : [];

    private static List<object> ToObjectList(IReadOnlyDictionary<string, object?> dict, string key) =>
        dict.TryGetValue(key, out var value) && value is IEnumerable<object> items
            ? items.ToList()
            : [];

    private static Dictionary<string, object?> EmptyEvaluation() => new()
    {
        ["score"] = 5,
        ["star_check"] = new Dictionary<string, bool>(),
        ["strengths"] = new List<object>(),
        ["improvements"] = new List<object>(),
        ["follow_up"] = string.Empty,
        ["needs_follow_up"] = false,
    };

    private static List<Dictionary<string, object?>> FallbackQuestions(int n, IReadOnlyDictionary<string, object?> setup)
    {
        var role = setup.GetValueOrDefault("role")?.ToString() ?? "this position";
        var company = setup.GetValueOrDefault("company")?.ToString() ?? "the company";
        var all = new List<Dictionary<string, object?>>
        {
            new() { ["id"] = 1, ["type"] = "culture", ["question"] = $"Tell me about yourself and why you're applying for {role} at {company}." },
            new() { ["id"] = 2, ["type"] = "behavioral", ["question"] = "Tell me about a time you had to solve a difficult problem under pressure." },
            new() { ["id"] = 3, ["type"] = "technical", ["question"] = $"What skills make you a strong candidate for {role}?" },
        };
        return all.Take(n).ToList();
    }
}

internal static class PracticePrompts
{
    public static string PlanUser(IReadOnlyDictionary<string, object?> setup, IReadOnlyDictionary<string, object?> research, string language)
    {
        var company = setup.GetValueOrDefault("company")?.ToString() ?? "the company";
        var role = setup.GetValueOrDefault("role")?.ToString() ?? "the position";
        var plannedTime = setup.GetValueOrDefault("planned_time")?.ToString() ?? "30";
        return $"Company: {company}\nRole: {role}\nPlanned time: {plannedTime}\nResearch: {research.GetValueOrDefault("company_overview")}";
    }

    public static string EvaluateUser(string question, string questionType, string answer, IReadOnlyDictionary<string, object?> context, string language) =>
        $"Role: {context.GetValueOrDefault("role")} | Company: {context.GetValueOrDefault("company")}\nQuestion ({questionType}): {question}\nAnswer: {answer}";

    public static string ReportUser(string transcript, string qaSummary, IReadOnlyDictionary<string, object?> setup, string language) =>
        $"Company: {setup.GetValueOrDefault("company")}\nRole: {setup.GetValueOrDefault("role")}\nLanguage: {language}\n\nTranscript:\n{transcript}\n\nPer-question scores:\n{qaSummary}";
}

public sealed class PracticeFlowController
{
    private readonly List<Dictionary<string, object?>> _followupQueue = [];
    private readonly HashSet<Task> _pendingEvalTasks = [];
    private int _followupCounter;
    private int _plannedTotal;

    public void Start(int plannedTotal)
    {
        _plannedTotal = plannedTotal;
        _followupQueue.Clear();
        _followupCounter = 0;
        _pendingEvalTasks.Clear();
    }

    public void TrackEvalTask(Task task)
    {
        _pendingEvalTasks.Add(task);
        _ = task.ContinueWith(_ => _pendingEvalTasks.Remove(task), TaskScheduler.Default);
    }

    public async Task AwaitPendingEvalsAsync(TimeSpan timeout)
    {
        if (_pendingEvalTasks.Count == 0)
            return;

        var tasks = _pendingEvalTasks.ToArray();
        using var cts = new CancellationTokenSource(timeout);
        try
        {
            await Task.WhenAll(tasks).WaitAsync(cts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
    }

    public void CancelPendingEvals()
    {
        _pendingEvalTasks.Clear();
    }

    public void QueueFollowUp(IReadOnlyDictionary<string, object?> evaluation, int questionId)
    {
        if (evaluation.GetValueOrDefault("needs_follow_up") is not true)
            return;
        var followUp = evaluation.GetValueOrDefault("follow_up")?.ToString()?.Trim();
        if (string.IsNullOrWhiteSpace(followUp))
            return;

        _followupCounter++;
        _followupQueue.Add(new Dictionary<string, object?>
        {
            ["id"] = 10000 + _followupCounter,
            ["question"] = followUp,
            ["type"] = "follow_up",
            ["question_type"] = "follow_up",
            ["parent_question_id"] = questionId,
        });
    }

    public Dictionary<string, object?>? NextQuestion(PracticeSession? session)
    {
        if (session is null)
            return null;
        var planned = session.NextPlannedQuestion();
        if (planned is not null)
            return planned;
        if (_followupQueue.Count == 0)
            return null;
        var next = _followupQueue[0];
        _followupQueue.RemoveAt(0);
        return next;
    }

    public (int PlannedTotal, int PendingFollowups) TotalDisplay() => (_plannedTotal, _followupQueue.Count);

    public Dictionary<string, object?>? SkipQuestion(PracticeSession? session)
    {
        session?.AdvanceQuestion();
        return NextQuestion(session);
    }

    public static void SortQaPairs(PracticeSession? session)
    {
        if (session is null || session.QaPairs.Count == 0)
            return;
        session.QaPairs.Sort((a, b) => a.QuestionId.CompareTo(b.QuestionId));
    }

    public void Reset()
    {
        CancelPendingEvals();
        _followupQueue.Clear();
        _followupCounter = 0;
        _plannedTotal = 0;
    }
}
