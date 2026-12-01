using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using Microsoft.ML.Tokenizers;

namespace WebAPIs.Services.Similarity;

// * Turns question text into a meaning vector with the local all-MiniLM-L6-v2 model (singleton)
// ? This is the "local-minilm-v1" algorithm that dbo.usp_ReadSemanticJob expects.
// ? Steps: BERT tokens -> ONNX model -> mean of token vectors (ignoring padding) -> unit length.
// ? Two vectors' dot product is their cosine similarity: near 1 = same meaning, near 0 = unrelated.
// ! Runs entirely on this machine; question text is never sent to an outside service.
public sealed class TextEmbeddingService : IDisposable
{
    public const string AlgorithmVersion = "local-minilm-v1";

    // ? MiniLM was trained on sequences up to 256 tokens; longer questions are cut at that length
    private const int MaxTokens = 256;

    private readonly string _modelDirectory;
    private readonly ILogger<TextEmbeddingService> _logger;
    private readonly object _loadLock = new object();
    private InferenceSession? _session;
    private BertTokenizer? _tokenizer;
    private bool _loadFailed;

    public TextEmbeddingService(IConfiguration configuration, IWebHostEnvironment environment, ILogger<TextEmbeddingService> logger)
    {
        string configured = configuration.GetValue<string>("Similarity:ModelDirectory") ?? "SemanticModel/all-MiniLM-L6-v2";
        _modelDirectory = Path.GetFullPath(Path.IsPathRooted(configured) ? configured : Path.Combine(environment.ContentRootPath, configured));
        _logger = logger;
    }

    // * True when the model files are present and load correctly
    public bool IsAvailable
    {
        get
        {
            EnsureLoaded();
            return _session != null && _tokenizer != null;
        }
    }

    // * Meaning vector of one text (384 numbers, unit length)
    public float[] Embed(string text)
    {
        EnsureLoaded();
        if (_session == null || _tokenizer == null)
        {
            throw new InvalidOperationException("The meaning-similarity model is not available.");
        }

        // ? [CLS] ... [SEP] token ids, cut to the model's length while keeping [SEP] last
        List<int> ids = _tokenizer.EncodeToIds(text ?? "", addSpecialTokens: true, considerPreTokenization: true, considerNormalization: true).ToList();
        if (ids.Count > MaxTokens)
        {
            int separator = ids[^1];
            ids = ids.Take(MaxTokens - 1).ToList();
            ids.Add(separator);
        }

        int length = ids.Count;
        DenseTensor<long> inputIds = new DenseTensor<long>(new[] { 1, length });
        DenseTensor<long> attentionMask = new DenseTensor<long>(new[] { 1, length });
        DenseTensor<long> tokenTypes = new DenseTensor<long>(new[] { 1, length });
        for (int index = 0; index < length; index++)
        {
            inputIds[0, index] = ids[index];
            attentionMask[0, index] = 1;
            tokenTypes[0, index] = 0;
        }

        List<NamedOnnxValue> inputs = new List<NamedOnnxValue>
        {
            NamedOnnxValue.CreateFromTensor("input_ids", inputIds),
            NamedOnnxValue.CreateFromTensor("attention_mask", attentionMask),
            NamedOnnxValue.CreateFromTensor("token_type_ids", tokenTypes)
        };

        using IDisposableReadOnlyCollection<DisposableNamedOnnxValue> outputs = _session.Run(inputs);
        Tensor<float> hidden = outputs.First().AsTensor<float>();
        int size = hidden.Dimensions[2];

        // * Mean pooling over the real tokens, then scale to unit length
        float[] vector = new float[size];
        for (int token = 0; token < length; token++)
        {
            for (int dimension = 0; dimension < size; dimension++)
            {
                vector[dimension] += hidden[0, token, dimension];
            }
        }

        double norm = 0;
        for (int dimension = 0; dimension < size; dimension++)
        {
            vector[dimension] /= length;
            norm += vector[dimension] * vector[dimension];
        }

        norm = Math.Sqrt(norm);
        if (norm > 0)
        {
            for (int dimension = 0; dimension < size; dimension++)
            {
                vector[dimension] = (float)(vector[dimension] / norm);
            }
        }

        return vector;
    }

    // * Cosine similarity of two unit vectors as a 0-100 percentage (negative similarity counts as 0)
    public static decimal SimilarityPercent(float[] first, float[] second)
    {
        double dot = 0;
        for (int index = 0; index < first.Length; index++)
        {
            dot += first[index] * second[index];
        }

        double percent = Math.Clamp(dot, 0, 1) * 100;
        return Math.Round((decimal)percent, 2);
    }

    private void EnsureLoaded()
    {
        if (_session != null || _loadFailed)
        {
            return;
        }

        lock (_loadLock)
        {
            if (_session != null || _loadFailed)
            {
                return;
            }

            string modelPath = Path.Combine(_modelDirectory, "model.onnx");
            string vocabPath = Path.Combine(_modelDirectory, "vocab.txt");
            if (!File.Exists(modelPath) || !File.Exists(vocabPath))
            {
                _loadFailed = true;
                _logger.LogWarning("Meaning-similarity model files not found in {Directory}; semantic checks are unavailable", _modelDirectory);
                return;
            }

            try
            {
                // ? all-MiniLM-L6-v2 is uncased: lower-case the text like the original tokenizer
                _tokenizer = BertTokenizer.Create(vocabPath, new BertOptions { LowerCaseBeforeTokenization = true });
                Microsoft.ML.OnnxRuntime.SessionOptions options = new Microsoft.ML.OnnxRuntime.SessionOptions { GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL };
                _session = new InferenceSession(modelPath, options);
                _logger.LogInformation("Loaded meaning-similarity model from {Directory}", _modelDirectory);
            }
            catch (Exception exception)
            {
                _loadFailed = true;
                _session?.Dispose();
                _session = null;
                _logger.LogError(exception, "Could not load the meaning-similarity model from {Directory}", _modelDirectory);
            }
        }
    }

    public void Dispose()
    {
        _session?.Dispose();
    }
}
