using System.Text.Json;
using Coach.Agents.Career;
using Coach.Agents.Llm;
using Coach.Core.Config;
using Coach.Rag.Chunking;
using Coach.Rag.Retrieval;
using Coach.Rag.Storage;
using FluentAssertions;

namespace Coach.Agents.Tests;

public class CareerAgentsTests
{
    public CareerAgentsTests() => TestEnvironment.EnableDevMode();

    private static (Settings settings, FakeLlmClient fake, RagRetriever? retriever) CreateContext(bool withRag = false)
    {
        var settings = new Settings();
        var fake = new FakeLlmClient
        {
            JsonHandler = (_, _, _, _) => JsonDocument.Parse("""
                {
                  "rewritten_cv":"Updated CV body",
                  "cover_letter":"Dear hiring manager",
                  "overall_score":85,
                  "extracted_keywords":["C#","leadership"],
                  "headline":"Senior Engineer",
                  "summary":"Experienced builder"
                }
                """)
        };

        RagRetriever? retriever = null;
        if (withRag)
        {
            var path = Path.Combine(TestEnvironment.CreateTempDirectory(), "rag.db");
            var store = new SqliteVectorStore(path);
            store.Initialize();
            retriever = new RagRetriever(new FakeEmbedder(), store);
        }

        return (settings, fake, retriever);
    }

    [Fact]
    public async Task CvAgent_ReturnsEmpty_WhenInputsMissing()
    {
        var (settings, fake, _) = CreateContext();
        var agent = new CvAgent(settings, fake);
        var result = await agent.RunAsync(new Dictionary<string, object?>());
        result["rewritten_cv"].Should().Be(string.Empty);
    }

    [Fact]
    public async Task CvAgent_ReturnsRewrittenCv_FromLlm()
    {
        var (settings, fake, retriever) = CreateContext(withRag: true);
        var agent = new CvAgent(settings, fake, retriever);
        var result = await agent.RunAsync(new Dictionary<string, object?>
        {
            ["cv_text"] = "Old resume content here",
            ["job_description"] = "Looking for a senior engineer",
            ["target_role"] = "Engineer",
            ["language"] = "en"
        });
        result["rewritten_cv"].Should().Be("Updated CV body");
    }

    [Theory]
    [InlineData(typeof(CoverLetterAgent), "cover_letter")]
    [InlineData(typeof(MatchAgent), "overall_score")]
    [InlineData(typeof(KeywordAgent), "extracted_keywords")]
    [InlineData(typeof(LinkedInAgent), "headline")]
    public async Task CareerAgents_ParseLlmResponse(Type agentType, string expectedKey)
    {
        var (settings, fake, retriever) = CreateContext(withRag: true);
        var agent = (BaseAgent)Activator.CreateInstance(agentType, settings, fake, retriever)!;
        var context = new Dictionary<string, object?>
        {
            ["cv_text"] = "Resume",
            ["job_description"] = "Job",
            ["current_profile"] = "Profile text",
            ["target_role"] = "Engineer",
            ["company_name"] = "Acme",
            ["language"] = "en"
        };
        var result = await agent.RunAsync(context);
        result.Should().ContainKey(expectedKey);
    }
}

public class CareerExporterExtendedTests
{
    [Fact]
    public void FormatValue_FormatsListsAndDicts()
    {
        var md = CareerExporters.ToMarkdown("Export", new Dictionary<string, object?>
        {
            ["items"] = new List<object> { "one", "two" },
            ["meta"] = new Dictionary<string, object?> { ["k"] = "v" }
        });
        md.Should().Contain("- one");
        md.Should().Contain("- k: v");
    }

    [Fact]
    public void LooksLikeHeading_DetectsColonAndCaps()
    {
        CareerExporters.LooksLikeHeading("EXPERIENCE:").Should().BeTrue();
        CareerExporters.LooksLikeHeading("ALL CAPS HEADING").Should().BeTrue();
        CareerExporters.LooksLikeHeading("").Should().BeFalse();
    }

    [Fact]
    public async Task ExportMarkdownAsync_WritesFile()
    {
        var dir = TestEnvironment.CreateTempDirectory();
        var path = Path.Combine(dir, "out.md");
        await CareerExporters.ExportMarkdownAsync(path, "Title", new Dictionary<string, object?> { ["body"] = "text" });
        File.Exists(path).Should().BeTrue();
        File.ReadAllText(path).Should().Contain("# Title");
    }

    [Fact]
    public async Task ExportDocxAsync_WritesFile()
    {
        var dir = TestEnvironment.CreateTempDirectory();
        var path = Path.Combine(dir, "out.docx");
        await CareerExporters.ExportDocxAsync(path, "Title", new Dictionary<string, object?> { ["body"] = "text" });
        File.Exists(path).Should().BeTrue();
    }

    [Fact]
    public void AtsResumeBlocks_ParsesBulletsAndHeadings()
    {
        var blocks = CareerExporters.AtsResumeBlocks(new Dictionary<string, object?>
        {
            ["rewritten_cv"] = "EXPERIENCE:\n- Built APIs\nSummary line"
        });
        blocks.Should().Contain(b => b.Kind == "heading" && b.Text == "EXPERIENCE");
        blocks.Should().Contain(b => b.Kind == "bullet" && b.Text == "Built APIs");
    }

    [Fact]
    public async Task ExportPdfAsync_WritesFile()
    {
        var dir = TestEnvironment.CreateTempDirectory();
        var path = Path.Combine(dir, "out.pdf");
        await CareerExporters.ExportPdfAsync(path, "Title", new Dictionary<string, object?> { ["body"] = "text" });
        File.Exists(path).Should().BeTrue();
    }
}
