using System.Data;
using System.Text.Json;
using Microsoft.Data.SqlClient;

namespace WebAPIs.Services.Similarity;

// * Wakes the worker as soon as a meaning check is queued (singleton)
public class SimilarityWorkerSignal
{
    private readonly SemaphoreSlim _signal = new SemaphoreSlim(0, 1);

    public void Wake()
    {
        if (_signal.CurrentCount == 0)
        {
            try
            {
                _signal.Release();
            }
            catch (SemaphoreFullException)
            {
                // ? Already signalled
            }
        }
    }

    public async Task WaitAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        try
        {
            await _signal.WaitAsync(timeout, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            // ? Shutting down
        }
    }
}

// * Background worker that scores queued SEMANTIC similarity runs with the local MiniLM model
// ? Contract from the database:
// ?   dbo.usp_ReadSemanticJob      - hands out the oldest PENDING 'local-minilm-v1' run and its question texts;
// ?                                   a session lock on this connection keeps a second worker from taking it
// ?   dbo.usp_CompleteSemanticSimilarity - stores pairs (omitted pairs count as 0) and per-source averages;
// ?                                   refuses if the draft changed during the check
// ?   dbo.usp_FailSimilarityRun    - marks a run FAILED so the UI can offer a retry
public class SemanticSimilarityWorker : BackgroundService
{
    private readonly string _connectionString;
    private readonly TextEmbeddingService _embedding;
    private readonly SimilarityWorkerSignal _signal;
    private readonly ILogger<SemanticSimilarityWorker> _logger;
    private readonly TimeSpan _pollInterval;
    private readonly decimal _thresholdPercent;

    public SemanticSimilarityWorker(IConfiguration configuration, TextEmbeddingService embedding, SimilarityWorkerSignal signal, ILogger<SemanticSimilarityWorker> logger)
    {
        _connectionString = configuration.GetConnectionString("BiitDatabase")!;
        _embedding = embedding;
        _signal = signal;
        _logger = logger;
        _pollInterval = TimeSpan.FromSeconds(Math.Max(1, configuration.GetValue<int>("Similarity:WorkerPollSeconds", 5)));

        // ? Pairs below this score are left out (they count as 0), so unrelated questions do not inflate the average
        _thresholdPercent = configuration.GetValue<decimal>("Similarity:SemanticThresholdPercent", 60);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        SqlConnection? queueConnection = null;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (_embedding.IsAvailable)
                {
                    // ! One long-lived connection owns the queue lock for as long as this worker runs
                    if (queueConnection == null || queueConnection.State != ConnectionState.Open)
                    {
                        queueConnection?.Dispose();
                        queueConnection = new SqlConnection(_connectionString);
                        await queueConnection.OpenAsync(stoppingToken);
                    }

                    // ? Keep going while there is work; wait only when the queue is empty
                    if (await ProcessNextRunAsync(queueConnection, stoppingToken))
                    {
                        continue;
                    }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Semantic similarity worker error; reconnecting");
                queueConnection?.Dispose();
                queueConnection = null;
            }

            await _signal.WaitAsync(_pollInterval, stoppingToken);
        }

        queueConnection?.Dispose();
    }

    // * Score one queued run; returns false when the queue is empty
    private async Task<bool> ProcessNextRunAsync(SqlConnection queueConnection, CancellationToken cancellationToken)
    {
        int runId = 0;
        int currentVersionId = 0;
        List<(int VersionId, int ItemId, string Text)> questions = new List<(int, int, string)>();

        using (SqlCommand read = new SqlCommand("dbo.usp_ReadSemanticJob", queueConnection) { CommandType = CommandType.StoredProcedure })
        using (SqlDataReader reader = await read.ExecuteReaderAsync(cancellationToken))
        {
            // ? No result set means no pending run (or another worker owns the queue)
            if (reader.FieldCount == 0 || !await reader.ReadAsync(cancellationToken))
            {
                return false;
            }

            runId = reader.GetInt32(0);
            currentVersionId = reader.GetInt32(1);
            if (await reader.NextResultAsync(cancellationToken))
            {
                while (await reader.ReadAsync(cancellationToken))
                {
                    questions.Add((reader.GetInt32(0), reader.GetInt32(1), reader.IsDBNull(2) ? "" : reader.GetString(2)));
                }
            }
        }

        try
        {
            // * Meaning vectors from the question content (stem and all part texts)
            Dictionary<int, float[]> vectors = new Dictionary<int, float[]>();
            foreach (var question in questions)
            {
                vectors[question.ItemId] = _embedding.Embed(question.Text);
            }

            List<object> matches = new List<object>();
            foreach (var current in questions.Where(q => q.VersionId == currentVersionId))
            {
                foreach (var source in questions.Where(q => q.VersionId != currentVersionId))
                {
                    decimal score = TextEmbeddingService.SimilarityPercent(vectors[current.ItemId], vectors[source.ItemId]);
                    if (score >= _thresholdPercent)
                    {
                        matches.Add(new { current_item_id = current.ItemId, source_item_id = source.ItemId, score });
                    }
                }
            }

            await using SqlConnection completeConnection = new SqlConnection(_connectionString);
            await completeConnection.OpenAsync(cancellationToken);
            using SqlCommand complete = new SqlCommand("dbo.usp_CompleteSemanticSimilarity", completeConnection) { CommandType = CommandType.StoredProcedure };
            complete.Parameters.Add(new SqlParameter("@RunId", SqlDbType.Int) { Value = runId });
            complete.Parameters.Add(new SqlParameter("@MatchesJson", SqlDbType.NVarChar, -1) { Value = JsonSerializer.Serialize(matches) });
            await complete.ExecuteNonQueryAsync(cancellationToken);

            _logger.LogInformation("Semantic similarity run {RunId} completed: {Questions} questions, {Matches} pairs at or above {Threshold}%",
                runId, questions.Count, matches.Count, _thresholdPercent);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // ? For example the draft changed during the check; mark the run FAILED so the user can retry
            _logger.LogWarning("Semantic similarity run {RunId} failed: {Message}", runId, exception.Message);
            await using SqlConnection failConnection = new SqlConnection(_connectionString);
            await failConnection.OpenAsync(cancellationToken);
            using SqlCommand fail = new SqlCommand("dbo.usp_FailSimilarityRun", failConnection) { CommandType = CommandType.StoredProcedure };
            fail.Parameters.Add(new SqlParameter("@RunId", SqlDbType.Int) { Value = runId });
            await fail.ExecuteNonQueryAsync(cancellationToken);
        }

        return true;
    }
}
