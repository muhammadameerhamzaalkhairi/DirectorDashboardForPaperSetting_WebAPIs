using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using WebAPIs.Data;
using WebAPIs.Errors;
using WebAPIs.Models.Similarity;
using WebAPIs.Services.Auth;
using WebAPIs.Services.Workspace;

namespace WebAPIs.Services.Similarity;

// * Row for the stale check of a similarity run
public class RunStaleRow
{
    public int RunId { get; set; }

    public bool IsStale { get; set; }
}

// * Similarity checks of a draft against approved past papers of the same course
// ? EXACT runs immediately in SQL Server (dbo.usp_RunExactSimilarity).
// ? SEMANTIC is queued (dbo.usp_StartSemanticSimilarity) and scored by SemanticSimilarityWorker.
// ? Reports come from dbo.usp_GetSimilarityReport, which refuses a report once the draft has changed.
public class SimilarityService
{
    // ? THROW number used by the similarity procedures, including "Paper changed after this check"
    private const int SqlSimilarityRejected = 51050;

    private readonly BiitDbContext _db;
    private readonly PaperWorkspaceService _workspace;
    private readonly TextEmbeddingService _embedding;
    private readonly SimilarityWorkerSignal _workerSignal;
    private readonly ILogger<SimilarityService> _logger;

    public SimilarityService(BiitDbContext db, PaperWorkspaceService workspace, TextEmbeddingService embedding, SimilarityWorkerSignal workerSignal, ILogger<SimilarityService> logger)
    {
        _db = db;
        _workspace = workspace;
        _embedding = embedding;
        _workerSignal = workerSignal;
        _logger = logger;
    }

    // * Start a check; EXACT returns the finished report, SEMANTIC returns a PENDING report to poll
    public async Task<SimilarityReportResponse> StartAsync(ActorContext actor, int versionId, string mode)
    {
        await _workspace.RequireReaderAsync(actor, versionId);

        int runId;
        if (mode == SimilarityModes.Exact)
        {
            runId = await RunForIdAsync("dbo.usp_RunExactSimilarity",
                new SqlParameter("@ActorId", SqlDbType.Int) { Value = actor.UserId },
                new SqlParameter("@VersionId", SqlDbType.Int) { Value = versionId });
        }
        else
        {
            // ! The meaning check needs the local model; without it the API says so instead of queueing work no one will do
            if (!_embedding.IsAvailable)
            {
                throw new ApiException(StatusCodes.Status503ServiceUnavailable, ErrorCodes.SimilarityUnavailable,
                    "The wording/meaning check is unavailable because the similarity model is not installed on the server. Exact matching still works.");
            }

            runId = await RunForIdAsync("dbo.usp_StartSemanticSimilarity",
                new SqlParameter("@ActorId", SqlDbType.Int) { Value = actor.UserId },
                new SqlParameter("@VersionId", SqlDbType.Int) { Value = versionId },
                new SqlParameter("@AlgorithmVersion", SqlDbType.NVarChar, 200) { Value = TextEmbeddingService.AlgorithmVersion });
            _workerSignal.Wake();
        }

        _logger.LogInformation("User {UserId} started {Mode} similarity run {RunId} for paper version {VersionId}", actor.UserId, mode, runId, versionId);
        return await GetReportAsync(actor, runId);
    }

    public async Task<SimilarityReportResponse> GetReportAsync(ActorContext actor, int runId)
    {
        // ORIGINAL LINQ (kept for reference)
        // int? versionId = await _db.SimilarityRuns.AsNoTracking().Where(r => r.SimilarityRunId == runId).Select(r => (int?)r.PaperVersionId).FirstOrDefaultAsync();
        List<int> versionIds = await _db.Database
            .SqlQuery<int>($@"SELECT TOP (1) paper_version_id AS Value FROM dbo.SIMILARITY_RUN WHERE similarity_run_id = {runId}")
            .ToListAsync();
        int? versionId = versionIds.Count > 0 ? versionIds[0] : null;
        if (versionId == null)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "Similarity check not found.");
        }

        await _workspace.RequireReaderAsync(actor, versionId.Value);
        return await ReadReportAsync(actor.UserId, runId);
    }

    // * Earlier checks of this version, newest first
    public async Task<List<SimilarityRunSummary>> ListRunsAsync(ActorContext actor, int versionId)
    {
        await _workspace.RequireReaderAsync(actor, versionId);

        // ? The run stores the draft's token when it starts. The comparison is made in SQL exactly as
        // ? usp_GetSimilarityReport makes it, because the stored token is CONVERT(varchar(18), row_version, 1),
        // ? which keeps the raw bytes rather than producing "0x..." hex.
        List<RunStaleRow> stale = await _db.Database.SqlQuery<RunStaleRow>($@"
            SELECT sr.similarity_run_id AS RunId,
                   CAST(CASE WHEN JSON_VALUE(sr.corpus_scope,'$.workspace_token') = CONVERT(varchar(18),v.row_version,1) THEN 0 ELSE 1 END AS bit) AS IsStale
            FROM dbo.SIMILARITY_RUN sr JOIN dbo.PAPER_VERSION v ON v.paper_version_id = sr.paper_version_id
            WHERE sr.paper_version_id = {versionId}").ToListAsync();

        // ORIGINAL LINQ (kept for reference)
        // var runs = await _db.SimilarityRuns.AsNoTracking()
        //     .Where(r => r.PaperVersionId == versionId)
        //     .OrderByDescending(r => r.SimilarityRunId)
        //     .Select(r => new { r.SimilarityRunId, r.MatchMode, r.RunStatus, r.OverallPercent, r.ComputedAt })
        //     .ToListAsync();
        List<RunRow> runs = await _db.Database
            .SqlQuery<RunRow>($@"
                SELECT
                    similarity_run_id AS SimilarityRunId,
                    match_mode AS MatchMode,
                    run_status AS RunStatus,
                    overall_percent AS OverallPercent,
                    computed_at AS ComputedAt
                FROM dbo.SIMILARITY_RUN
                WHERE paper_version_id = {versionId}
                ORDER BY similarity_run_id DESC")
            .ToListAsync();

        List<SimilarityRunSummary> list = new List<SimilarityRunSummary>();
        foreach (RunRow run in runs)
        {
            list.Add(new SimilarityRunSummary
            {
                RunId = run.SimilarityRunId,
                Mode = run.MatchMode,
                Status = run.RunStatus,
                OverallPercent = run.OverallPercent,
                ComputedAtUtc = run.ComputedAt == null ? null : DateTime.SpecifyKind(run.ComputedAt.Value, DateTimeKind.Utc),
                IsStale = stale.FirstOrDefault(s => s.RunId == run.SimilarityRunId)?.IsStale ?? true
            });
        }

        return list;
    }

    // * One row of the earlier-checks list
    private class RunRow
    {
        public int SimilarityRunId { get; set; }

        public string MatchMode { get; set; } = null!;

        public string RunStatus { get; set; } = null!;

        public decimal? OverallPercent { get; set; }

        public DateTime? ComputedAt { get; set; }
    }

    // * Three result sets: header, score per source paper, matched question pairs
    private async Task<SimilarityReportResponse> ReadReportAsync(int actorId, int runId)
    {
        SimilarityReportResponse report = new SimilarityReportResponse();
        DbConnection connection = _db.Database.GetDbConnection();
        SqlException? rejection = null;
        await _db.Database.OpenConnectionAsync();
        try
        {
            using DbCommand command = connection.CreateCommand();
            command.CommandText = "dbo.usp_GetSimilarityReport";
            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add(new SqlParameter("@ActorId", SqlDbType.Int) { Value = actorId });
            command.Parameters.Add(new SqlParameter("@RunId", SqlDbType.Int) { Value = runId });
            using DbDataReader reader = await command.ExecuteReaderAsync();

            if (await reader.ReadAsync())
            {
                report.RunId = runId;
                report.PaperVersionId = (int)reader["paper_version_id"];
                report.Mode = (string)reader["match_mode"];
                report.MatchKind = report.Mode == SimilarityModes.Exact ? "exact match" : "similar in wording or meaning";
                report.Status = (string)reader["run_status"];
                report.Algorithm = (string)reader["algorithm_version"];
                report.AggregationMethod = (string)reader["aggregation_method"];
                report.OverallPercent = reader["overall_percent"] is DBNull ? null : (decimal)reader["overall_percent"];
                report.ComputedAtUtc = reader["computed_at"] is DBNull ? null : DateTime.SpecifyKind((DateTime)reader["computed_at"], DateTimeKind.Utc);
                report.CourseCode = (string)reader["course_code"];
                report.SessionName = (string)reader["session_name"];
                report.ExamType = (string)reader["exam_type"];
                report.RevisionNumber = (int)reader["revision_number"];
            }

            if (await reader.NextResultAsync())
            {
                while (await reader.ReadAsync())
                {
                    report.Sources.Add(new SimilaritySourceResponse
                    {
                        SourceVersionId = (int)reader["source_paper_version_id"],
                        SessionName = (string)reader["session_name"],
                        ExamType = (string)reader["exam_type"],
                        RevisionNumber = (int)reader["revision_number"],
                        SimilarityPercent = (decimal)reader["similarity_percent"],
                        MatchedCurrentQuestions = (int)reader["matched_current_questions"],
                        CurrentMainQuestions = (int)reader["current_main_questions"]
                    });
                }
            }

            if (await reader.NextResultAsync())
            {
                while (await reader.ReadAsync())
                {
                    report.Matches.Add(new QuestionMatchResponse
                    {
                        CurrentItemId = (int)reader["current_item_id"],
                        CurrentQuestionNumber = (int)reader["current_question_number"],
                        CurrentQuestion = (string)reader["current_question"],
                        SourceItemId = (int)reader["source_item_id"],
                        SourceVersionId = (int)reader["source_version_id"],
                        SourceQuestionNumber = (int)reader["source_question_number"],
                        SourceQuestion = (string)reader["source_question"],
                        SimilarityPercent = (decimal)reader["similarity_percent"]
                    });
                }
            }
        }
        catch (SqlException exception) when (exception.Number == SqlSimilarityRejected)
        {
            rejection = exception;
        }
        finally
        {
            await _db.Database.CloseConnectionAsync();
        }

        if (rejection != null)
        {
            throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.StaleReport, rejection.Message);
        }

        // * Readable line per match, naming the source paper
        foreach (QuestionMatchResponse match in report.Matches)
        {
            SimilaritySourceResponse? source = report.Sources.FirstOrDefault(s => s.SourceVersionId == match.SourceVersionId);
            match.SourceSessionName = source?.SessionName ?? "";
            match.SourceExamType = source?.ExamType ?? "";
            string from = $"Q{match.SourceQuestionNumber} from {match.SourceSessionName} {match.SourceExamType}".TrimEnd();
            match.Summary = report.Mode == SimilarityModes.Exact
                ? $"Q{match.CurrentQuestionNumber} is an exact match of {from}."
                : $"Q{match.CurrentQuestionNumber} is {match.SimilarityPercent.ToString("0.##", CultureInfo.InvariantCulture)}% similar to {from}.";
        }

        return report;
    }

    private async Task<int> RunForIdAsync(string procedureName, params SqlParameter[] parameters)
    {
        DbConnection connection = _db.Database.GetDbConnection();
        await _db.Database.OpenConnectionAsync();
        try
        {
            using DbCommand command = connection.CreateCommand();
            command.CommandText = procedureName;
            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.AddRange(parameters);

            // ? Both procedures return similarity_run_id in the first column of their last result
            object? value = await command.ExecuteScalarAsync();
            return Convert.ToInt32(value);
        }
        finally
        {
            await _db.Database.CloseConnectionAsync();
        }
    }
}
