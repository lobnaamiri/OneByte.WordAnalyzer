namespace OneByte.WordAnalyzer.Domain
{
    /// <summary>
    /// Requête pour Ollama API
    /// </summary>
    public class OllamaGenerateRequest
    {
        public string model { get; set; } = string.Empty;
        public string prompt { get; set; } = string.Empty;
        public bool stream { get; set; } = false;
        public OllamaOptions? options { get; set; }
    }

    /// <summary>
    /// Options pour Ollama
    /// </summary>
    public class OllamaOptions
    {
        public float temperature { get; set; }
        public int num_predict { get; set; }
    }

    /// <summary>
    /// Réponse d'Ollama API
    /// </summary>
    public class OllamaGenerateResponse
    {
        public string response { get; set; } = string.Empty;
        public bool done { get; set; }
    }
}