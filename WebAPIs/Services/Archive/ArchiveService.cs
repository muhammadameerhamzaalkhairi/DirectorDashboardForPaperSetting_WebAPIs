using System.Data;
using System.Data.Common;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using WebAPIs.Data;
using WebAPIs.Errors;
using WebAPIs.Models;
using WebAPIs.Models.Archive;
using WebAPIs.Models.Workspace;
using WebAPIs.Services.Auth;
using WebAPIs.Services.Workspace;

namespace WebAPIs.Services.Archive;

// * Reuse of approved past papers of the same course: list, editable Paste preview, check, and Paste
// ? Sources come from dbo.usp_GetArchiveSources: Director-approved papers of the same course from earlier
// ? sessions, plus this session's Mid when the current paper is a Final.
// ? Paste goes through dbo.usp_PasteArchiveQuestions, which adds the edited questions as MAIN questions,
// ? copies their images and records the source question.
public class ArchiveService
{
    private readonly BiitDbContext _db;
    private readonly PaperWorkspaceService _workspace;
    private readonly QuestionValidator _questionValidator;
    private readonly ILogger<ArchiveService> _logger;

    public ArchiveService(BiitDbContext db, PaperWorkspaceService workspace, QuestionValidator questionValidator, ILogger<ArchiveService> logger)
    {
        _db = db;
        _workspace = workspace;
        _questionValidator = questionValidator;
        _logger = logger;
    }

    public async Task<List<ArchiveSourceResponse>> GetSourcesAsync(ActorContext actor, int versionId)
    {
        await _workspace.RequireReaderAsync(actor, versionId);
        return await LoadSourcesAsync(actor.UserId, versionId);
    }

    // * The source paper's MAIN questions, ready to edit, with scope issues flagged
    public async Task<PastePreviewResponse> GetPreviewAsync(ActorContext actor, int versionId, int sourceVersionId)
    {
        VwCourseExam exam = await _workspace.RequireReaderAsync(actor, versionId);
        ArchiveSourceResponse source = await RequireSourceAsync(actor.UserId, versionId, sourceVersionId);

        // * Current scope: locked common topics and confirmed CLOs
        // ORIGINAL LINQ (kept for reference)
        // var commonTopics = await _db.ExamCommonTopics.AsNoTracking()
        //     .Where(t => t.CourseExamId == exam.CourseExamId)
        //     .Select(t => new { t.TopicId, t.Topic.TopicTitle })
        //     .ToListAsync();
        List<TopicRow> commonTopics = await _db.Database
            .SqlQuery<TopicRow>($@"
                SELECT e.topic_id AS TopicId, t.topic_title AS TopicTitle
                FROM dbo.EXAM_COMMON_TOPIC AS e
                INNER JOIN dbo.TOPIC AS t ON t.topic_id = e.topic_id
                WHERE e.course_exam_id = {exam.CourseExamId}")
            .ToListAsync();
        // ORIGINAL LINQ (kept for reference)
        // var examClos = await _db.ExamClos.AsNoTracking()
        //     .Where(e => e.CourseExamId == exam.CourseExamId)
        //     .Select(e => new { e.ExamCloId, e.CloId, e.Clo.CloCode })
        //     .ToListAsync();
        List<CloRow> examClos = await _db.Database
            .SqlQuery<CloRow>($@"
                SELECT e.exam_clo_id AS ExamCloId, e.clo_id AS CloId, c.clo_code AS CloCode
                FROM dbo.EXAM_CLO AS e
                INNER JOIN dbo.CLO AS c ON c.clo_id = e.clo_id
                WHERE e.course_exam_id = {exam.CourseExamId}")
            .ToListAsync();

        // ORIGINAL LINQ (kept for reference)
        // var items = await _db.PaperItems.AsNoTracking()
        //     .Where(i => i.PaperVersionId == sourceVersionId && i.Placement == Placements.Main)
        //     .OrderBy(i => i.SortOrder)
        //     .Select(i => new { i.PaperItemId, i.SortOrder, i.QuestionVersionId, i.QuestionVersion.PromptText, i.QuestionVersion.Difficulty })
        //     .ToListAsync();
        List<ItemRow> items = await _db.Database
            .SqlQuery<ItemRow>($@"
                SELECT
                    i.paper_item_id AS PaperItemId,
                    i.sort_order AS SortOrder,
                    i.question_version_id AS QuestionVersionId,
                    v.prompt_text AS PromptText,
                    v.difficulty AS Difficulty
                FROM dbo.PAPER_ITEM AS i
                INNER JOIN dbo.QUESTION_VERSION AS v ON v.question_version_id = i.question_version_id
                WHERE i.paper_version_id = {sourceVersionId} AND i.placement = N'MAIN'
                ORDER BY i.sort_order")
            .ToListAsync();
        List<int> questionVersionIds = items.Select(i => i.QuestionVersionId).ToList();
        // ORIGINAL LINQ (kept for reference)
        // var parts = await _db.QuestionParts.AsNoTracking()
        //     .Where(p => questionVersionIds.Contains(p.QuestionVersionId))
        //     .OrderBy(p => p.PartOrder)
        //     .Select(p => new { p.QuestionPartId, p.QuestionVersionId, p.ParentPartId, p.PartKind, p.PartLabel, p.PartOrder, p.PartText, p.TopicId, TopicTitle = p.Topic == null ? null : p.Topic.TopicTitle, p.Marks, p.Difficulty })
        //     .ToListAsync();
        string questionVersionIdsJson = JsonSerializer.Serialize(questionVersionIds);
        List<PartRow> parts = await _db.Database
            .SqlQuery<PartRow>($@"
                SELECT
                    p.question_part_id AS QuestionPartId,
                    p.question_version_id AS QuestionVersionId,
                    p.parent_part_id AS ParentPartId,
                    p.part_kind AS PartKind,
                    p.part_label AS PartLabel,
                    p.part_order AS PartOrder,
                    p.part_text AS PartText,
                    p.topic_id AS TopicId,
                    t.topic_title AS TopicTitle,
                    p.marks AS Marks,
                    p.difficulty AS Difficulty
                FROM dbo.QUESTION_PART AS p
                LEFT JOIN dbo.TOPIC AS t ON t.topic_id = p.topic_id
                WHERE p.question_version_id IN (SELECT CAST(value AS int) FROM OPENJSON({questionVersionIdsJson}))
                ORDER BY p.part_order")
            .ToListAsync();
        Dictionary<int, int> partKeys = parts.ToDictionary(p => p.QuestionPartId, p => p.PartOrder);
        // ORIGINAL LINQ (kept for reference)
        // var mappings = await _db.CloMappings.AsNoTracking()
        //     .Where(m => questionVersionIds.Contains(m.QuestionVersionId))
        //     .Select(m => new { m.QuestionVersionId, m.QuestionPartId, m.ExamClo.CloId, m.ExamClo.Clo.CloCode })
        //     .ToListAsync();
        List<MappingRow> mappings = await _db.Database
            .SqlQuery<MappingRow>($@"
                SELECT
                    m.question_version_id AS QuestionVersionId,
                    m.question_part_id AS QuestionPartId,
                    e.clo_id AS CloId,
                    c.clo_code AS CloCode
                FROM dbo.CLO_MAPPING AS m
                INNER JOIN dbo.EXAM_CLO AS e ON e.exam_clo_id = m.exam_clo_id
                INNER JOIN dbo.CLO AS c ON c.clo_id = e.clo_id
                WHERE m.question_version_id IN (SELECT CAST(value AS int) FROM OPENJSON({questionVersionIdsJson}))")
            .ToListAsync();
        // ORIGINAL LINQ (kept for reference)
        // var imageCounts = await _db.QuestionAttachments.AsNoTracking()
        //     .Where(a => questionVersionIds.Contains(a.QuestionVersionId))
        //     .GroupBy(a => a.QuestionVersionId)
        //     .Select(g => new { QuestionVersionId = g.Key, Count = g.Count() })
        //     .ToListAsync();
        List<ImageCountRow> imageCounts = await _db.Database
            .SqlQuery<ImageCountRow>($@"
                SELECT question_version_id AS QuestionVersionId, COUNT(*) AS [Count]
                FROM dbo.QUESTION_ATTACHMENT
                WHERE question_version_id IN (SELECT CAST(value AS int) FROM OPENJSON({questionVersionIdsJson}))
                GROUP BY question_version_id")
            .ToListAsync();

        PastePreviewResponse response = new PastePreviewResponse();
        response.Source = source;
        // ORIGINAL LINQ (kept for reference)
        // response.SourceInstructions = await _db.PaperVersions.AsNoTracking().Where(v => v.PaperVersionId == sourceVersionId).Select(v => v.Instructions).FirstOrDefaultAsync();
        List<InstructionsRow> instructionRows = await _db.Database
            .SqlQuery<InstructionsRow>($@"
                SELECT TOP (1) instructions AS Instructions
                FROM dbo.PAPER_VERSION
                WHERE paper_version_id = {sourceVersionId}")
            .ToListAsync();
        response.SourceInstructions = instructionRows.Count > 0 ? instructionRows[0].Instructions : null;

        foreach (ItemRow item in items)
        {
            PastePreviewQuestion question = new PastePreviewQuestion();
            question.SourceItemId = item.PaperItemId;
            question.SourceQuestionNumber = item.SortOrder;
            question.Prompt = item.PromptText;
            question.Difficulty = item.Difficulty;
            question.ImageCount = imageCounts.FirstOrDefault(c => c.QuestionVersionId == item.QuestionVersionId)?.Count ?? 0;

            foreach (PartRow part in parts.Where(p => p.QuestionVersionId == item.QuestionVersionId))
            {
                PastePreviewPart preview = new PastePreviewPart
                {
                    Key = part.PartOrder,
                    ParentKey = part.ParentPartId == null ? null : partKeys[part.ParentPartId.Value],
                    Kind = part.PartKind,
                    Label = part.PartLabel,
                    Text = part.PartText,
                    Marks = part.Marks,
                    Difficulty = part.Difficulty,
                    SourceTopicTitle = part.TopicTitle
                };

                if (part.PartKind == "ITEM")
                {
                    // ? Same topic, otherwise a common topic with the same title (a newer outline version)
                    preview.TopicId = commonTopics.FirstOrDefault(t => t.TopicId == part.TopicId)?.TopicId
                        ?? commonTopics.FirstOrDefault(t => string.Equals(t.TopicTitle, part.TopicTitle, StringComparison.OrdinalIgnoreCase))?.TopicId;
                    if (preview.TopicId == null)
                    {
                        question.Issues.Add($"Part '{part.PartLabel}': topic '{part.TopicTitle}' is outside the current exam's common topics.");
                    }
                }

                question.Parts.Add(preview);
            }

            foreach (MappingRow mapping in mappings.Where(m => m.QuestionVersionId == item.QuestionVersionId))
            {
                PastePreviewMapping preview = new PastePreviewMapping
                {
                    PartKey = mapping.QuestionPartId == null ? null : partKeys[mapping.QuestionPartId.Value],
                    SourceCloCode = mapping.CloCode,
                    // ? Same CLO, otherwise a confirmed CLO with the same code
                    ExamCloId = examClos.FirstOrDefault(c => c.CloId == mapping.CloId)?.ExamCloId
                        ?? examClos.FirstOrDefault(c => string.Equals(c.CloCode, mapping.CloCode, StringComparison.OrdinalIgnoreCase))?.ExamCloId
                };
                if (preview.ExamCloId == null)
                {
                    question.Issues.Add($"{mapping.CloCode} is not one of this exam's confirmed CLOs.");
                }

                question.CloMappings.Add(preview);
            }

            question.Marks = question.Parts.Where(p => p.Kind == "ITEM").Sum(p => p.Marks ?? 0);
            response.Questions.Add(question);
        }

        response.Impact = await BuildImpactAsync(versionId, response.Questions.Count, response.Questions.Sum(q => q.Marks), response.Questions.Count(q => q.Issues.Count > 0));
        return response;
    }

    // * Check an edited selection without saving: problems and marks impact
    public async Task<PasteCheckResponse> CheckAsync(ActorContext actor, int versionId, int sourceVersionId, PasteCheckRequest request)
    {
        VwCourseExam exam = await _workspace.RequireReaderAsync(actor, versionId);
        await RequireSourceAsync(actor.UserId, versionId, sourceVersionId);
        return await CheckSelectionAsync(exam, versionId, sourceVersionId, request);
    }

    // * Paste the edited selection into the setter's draft
    public async Task<DraftChangeResponse> PasteAsync(ActorContext actor, int versionId, int sourceVersionId, PasteRequest request)
    {
        VwCourseExam exam = await _workspace.RequireEditingSetterAsync(actor, versionId, request.ExpectedRowVersion);
        await RequireSourceAsync(actor.UserId, versionId, sourceVersionId);

        PasteCheckResponse check = await CheckSelectionAsync(exam, versionId, sourceVersionId, request);
        if (!check.CanPaste)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, "Fix or remove the questions with problems before pasting.", check.Problems);
        }

        string questionsJson = JsonSerializer.Serialize(request.Questions.Select(q => new
        {
            sourceItemId = q.SourceItemId,
            prompt = q.Prompt,
            difficulty = q.Difficulty,
            parts = QuestionValidator.ToProcedureParts(q.Parts),
            mappings = QuestionValidator.ToProcedureMappings(q.CloMappings)
        }));

        DraftChangeResponse response = await _workspace.RunSetterProcedureAsync(versionId, request.ExpectedRowVersion, "dbo.usp_PasteArchiveQuestions",
            new SqlParameter("@ActorId", SqlDbType.Int) { Value = actor.UserId },
            new SqlParameter("@VersionId", SqlDbType.Int) { Value = versionId },
            new SqlParameter("@ExpectedRowVersion", SqlDbType.Binary, 8) { Value = PaperWorkspaceService.RowVersionBytes(request.ExpectedRowVersion) },
            new SqlParameter("@SourceVersionId", SqlDbType.Int) { Value = sourceVersionId },
            new SqlParameter("@Questions", SqlDbType.NVarChar, -1) { Value = questionsJson },
            new SqlParameter("@IncludeInstructions", SqlDbType.Bit) { Value = request.IncludeInstructions });

        _logger.LogInformation("Setter {UserId} pasted {Count} questions from source version {Source} into paper version {VersionId}",
            actor.UserId, request.Questions.Count, sourceVersionId, versionId);
        return response;
    }

    private async Task<PasteCheckResponse> CheckSelectionAsync(VwCourseExam exam, int versionId, int sourceVersionId, PasteCheckRequest request)
    {
        PasteCheckResponse response = new PasteCheckResponse();
        // ORIGINAL LINQ (kept for reference)
        // Dictionary<int, int> sourceItems = await _db.PaperItems.AsNoTracking()
        //     .Where(i => i.PaperVersionId == sourceVersionId && i.Placement == Placements.Main)
        //     .ToDictionaryAsync(i => i.PaperItemId, i => i.SortOrder);
        List<SourceItemRow> sourceRows = await _db.Database
            .SqlQuery<SourceItemRow>($@"
                SELECT paper_item_id AS PaperItemId, sort_order AS SortOrder
                FROM dbo.PAPER_ITEM
                WHERE paper_version_id = {sourceVersionId} AND placement = N'MAIN'")
            .ToListAsync();
        Dictionary<int, int> sourceItems = sourceRows.ToDictionary(i => i.PaperItemId, i => i.SortOrder);

        HashSet<int> seen = new HashSet<int>();
        foreach (PasteQuestionRequest question in request.Questions)
        {
            string key = sourceItems.TryGetValue(question.SourceItemId, out int number) ? $"Source question {number}" : $"Source item {question.SourceItemId}";
            List<string> problems = new List<string>();
            if (!sourceItems.ContainsKey(question.SourceItemId))
            {
                problems.Add("This question is not a MAIN question of the selected past paper.");
            }
            else if (!seen.Add(question.SourceItemId))
            {
                problems.Add("This question is selected more than once.");
            }

            if (string.IsNullOrWhiteSpace(question.Prompt))
            {
                problems.Add("The question text is empty.");
            }

            problems.AddRange(await _questionValidator.ValidateAsync(exam.CourseExamId, question.Parts, question.CloMappings));
            if (problems.Count > 0)
            {
                response.Problems[key] = problems.ToArray();
            }
        }

        decimal pastedMarks = request.Questions.Sum(q => q.Parts.Where(p => p.Kind == "ITEM").Sum(p => p.Marks ?? 0));
        response.Impact = await BuildImpactAsync(versionId, request.Questions.Count, pastedMarks, response.Problems.Count);
        response.CanPaste = response.Problems.Count == 0;
        return response;
    }

    private async Task<PasteImpactResponse> BuildImpactAsync(int versionId, int questionCount, decimal pastedMarks, int questionsWithIssues)
    {
        // ORIGINAL LINQ (kept for reference)
        // var summary = await _db.VwPaperVersionSummaries.AsNoTracking()
        //     .Where(s => s.PaperVersionId == versionId)
        //     .Select(s => new { s.AddedMarks, s.RequiredMarksSnapshot })
        //     .FirstAsync();
        List<MarksRow> marksRows = await _db.Database
            .SqlQuery<MarksRow>($@"
                SELECT TOP (1) added_marks AS AddedMarks, required_marks_snapshot AS RequiredMarksSnapshot
                FROM dbo.vw_PaperVersionSummary
                WHERE paper_version_id = {versionId}")
            .ToListAsync();
        MarksRow summary = marksRows.First();

        PasteImpactResponse impact = new PasteImpactResponse();
        impact.QuestionCount = questionCount;
        impact.PastedMarks = pastedMarks;
        impact.CurrentMainMarks = summary.AddedMarks ?? 0;
        impact.MainMarksAfterPaste = impact.CurrentMainMarks + pastedMarks;
        impact.RequiredMarks = summary.RequiredMarksSnapshot;
        impact.QuestionsWithIssues = questionsWithIssues;
        return impact;
    }

    private async Task<ArchiveSourceResponse> RequireSourceAsync(int actorId, int versionId, int sourceVersionId)
    {
        List<ArchiveSourceResponse> sources = await LoadSourcesAsync(actorId, versionId);
        ArchiveSourceResponse? source = sources.FirstOrDefault(s => s.SourceVersionId == sourceVersionId);
        if (source == null)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "Select an approved past paper of this subject.");
        }

        return source;
    }

    // * dbo.usp_GetArchiveSources, plus each source's MAIN question count and marks
    private async Task<List<ArchiveSourceResponse>> LoadSourcesAsync(int actorId, int versionId)
    {
        List<ArchiveSourceResponse> sources = new List<ArchiveSourceResponse>();
        DbConnection connection = _db.Database.GetDbConnection();
        await _db.Database.OpenConnectionAsync();
        try
        {
            using DbCommand command = connection.CreateCommand();
            command.CommandText = "dbo.usp_GetArchiveSources";
            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add(new SqlParameter("@ActorId", SqlDbType.Int) { Value = actorId });
            command.Parameters.Add(new SqlParameter("@VersionId", SqlDbType.Int) { Value = versionId });
            using DbDataReader reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                sources.Add(new ArchiveSourceResponse
                {
                    SourceVersionId = reader.GetInt32(0),
                    CourseCode = reader.GetString(1),
                    SessionName = reader.GetString(2),
                    ExamType = reader.GetString(3),
                    RevisionNumber = reader.GetInt32(4)
                });
            }
        }
        finally
        {
            await _db.Database.CloseConnectionAsync();
        }

        List<int> ids = sources.Select(s => s.SourceVersionId).ToList();
        // ORIGINAL LINQ (kept for reference)
        // var summaries = await _db.VwPaperVersionSummaries.AsNoTracking()
        //     .Where(s => ids.Contains(s.PaperVersionId))
        //     .Select(s => new { s.PaperVersionId, s.MainQuestionCount, s.AddedMarks })
        //     .ToListAsync();
        string idsJson = JsonSerializer.Serialize(ids);
        List<SummaryRow> summaries = await _db.Database
            .SqlQuery<SummaryRow>($@"
                SELECT paper_version_id AS PaperVersionId, main_question_count AS MainQuestionCount, added_marks AS AddedMarks
                FROM dbo.vw_PaperVersionSummary
                WHERE paper_version_id IN (SELECT CAST(value AS int) FROM OPENJSON({idsJson}))")
            .ToListAsync();
        foreach (ArchiveSourceResponse source in sources)
        {
            SummaryRow? summary = summaries.FirstOrDefault(s => s.PaperVersionId == source.SourceVersionId);
            source.QuestionCount = summary?.MainQuestionCount ?? 0;
            source.Marks = summary?.AddedMarks ?? 0;
        }

        return sources.OrderByDescending(s => s.SessionName).ToList();
    }

    // * Rows returned by the raw SQL above
    private class TopicRow
    {
        public int TopicId { get; set; }

        public string TopicTitle { get; set; } = null!;
    }

    private class CloRow
    {
        public int ExamCloId { get; set; }

        public int CloId { get; set; }

        public string CloCode { get; set; } = null!;
    }

    private class ItemRow
    {
        public int PaperItemId { get; set; }

        public int SortOrder { get; set; }

        public int QuestionVersionId { get; set; }

        public string PromptText { get; set; } = null!;

        public string Difficulty { get; set; } = null!;
    }

    private class PartRow
    {
        public int QuestionPartId { get; set; }

        public int QuestionVersionId { get; set; }

        public int? ParentPartId { get; set; }

        public string PartKind { get; set; } = null!;

        public string PartLabel { get; set; } = null!;

        public int PartOrder { get; set; }

        public string PartText { get; set; } = null!;

        public int? TopicId { get; set; }

        public string? TopicTitle { get; set; }

        public decimal? Marks { get; set; }

        public string? Difficulty { get; set; }
    }

    private class MappingRow
    {
        public int QuestionVersionId { get; set; }

        public int? QuestionPartId { get; set; }

        public int CloId { get; set; }

        public string CloCode { get; set; } = null!;
    }

    private class ImageCountRow
    {
        public int QuestionVersionId { get; set; }

        public int Count { get; set; }
    }

    private class InstructionsRow
    {
        public string? Instructions { get; set; }
    }

    private class SourceItemRow
    {
        public int PaperItemId { get; set; }

        public int SortOrder { get; set; }
    }

    private class MarksRow
    {
        public decimal? AddedMarks { get; set; }

        public decimal RequiredMarksSnapshot { get; set; }
    }

    private class SummaryRow
    {
        public int PaperVersionId { get; set; }

        public int? MainQuestionCount { get; set; }

        public decimal? AddedMarks { get; set; }
    }
}
