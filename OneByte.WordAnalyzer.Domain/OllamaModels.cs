using System.Text.Json.Serialization;

namespace OneByte.WordAnalyzer.Domain
{
    /// <summary>
    /// Requête pour l'API Ollama Generate
    /// </summary>
    public class OllamaGenerateRequest
    {
        [JsonPropertyName("model")]
        public string Model { get; set; } = string.Empty;

        [JsonPropertyName("prompt")]
        public string Prompt { get; set; } = string.Empty;

        [JsonPropertyName("stream")]
        public bool Stream { get; set; } = false;

        [JsonPropertyName("options")]
        public OllamaOptions? Options { get; set; }
    }

    /// <summary>
    /// Options pour la génération Ollama
    /// </summary>
    public class OllamaOptions
    {
        [JsonPropertyName("temperature")]
        public float Temperature { get; set; } = 0.3f;

        [JsonPropertyName("num_predict")]
        public int NumPredict { get; set; } = 500;

        [JsonPropertyName("top_k")]
        public int TopK { get; set; } = 40;

        [JsonPropertyName("top_p")]
        public float TopP { get; set; } = 0.9f;
    }

    /// <summary>
    /// Réponse de l'API Ollama Generate
    /// </summary>
    public class OllamaGenerateResponse
    {
        [JsonPropertyName("model")]
        public string Model { get; set; } = string.Empty;

        [JsonPropertyName("created_at")]
        public DateTime CreatedAt { get; set; }

        [JsonPropertyName("response")]
        public string Response { get; set; } = string.Empty;

        [JsonPropertyName("done")]
        public bool Done { get; set; }

        [JsonPropertyName("total_duration")]
        public long TotalDuration { get; set; }

        [JsonPropertyName("load_duration")]
        public long LoadDuration { get; set; }

        [JsonPropertyName("prompt_eval_count")]
        public int PromptEvalCount { get; set; }

        [JsonPropertyName("eval_count")]
        public int EvalCount { get; set; }

        [JsonPropertyName("eval_duration")]
        public long EvalDuration { get; set; }
    }

    /// <summary>
    /// Réponse structurée d'analyse de texte par le LLM
    /// </summary>
    public class LLMAnalysisResponse
    {
        public List<LLMAnomalyDetection> Anomalies { get; set; } = new();
        public string GeneralAssessment { get; set; } = string.Empty;
        public int OverallScore { get; set; }
    }

    /// <summary>
    /// Anomalie détectée par le LLM
    /// </summary>
    public class LLMAnomalyDetection
    {
        public LLMAnomalyType Type { get; set; }
        public string Description { get; set; } = string.Empty;
        public string OriginalText { get; set; } = string.Empty;
        public string SuggestedText { get; set; } = string.Empty;
        public string Explanation { get; set; } = string.Empty;
        public int ConfidenceScore { get; set; }
        public int? ParagraphIndex { get; set; }
    }
}