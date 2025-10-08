using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using OneByte.WordAnalyzer.Domain;

namespace OneByte.WordAnalyzer.Services
{
    /// <summary>
    /// Service d'analyse de documents utilisant un modèle de langage (LLM)
    /// </summary>
    public class LLMAnalysisService
    {
        private readonly HttpClient _httpClient;
        private readonly LLMConfiguration _configuration;
        private readonly ILogger<LLMAnalysisService> _logger;

        public LLMAnalysisService(HttpClient httpClient, LLMConfiguration configuration, ILogger<LLMAnalysisService> logger)
        {
            _httpClient = httpClient;
            _configuration = configuration;
            _logger = logger;
            
            _httpClient.BaseAddress = new Uri(_configuration.BaseUrl);
            _httpClient.Timeout = TimeSpan.FromSeconds(_configuration.TimeoutSeconds);
        }

        /// <summary>
        /// Analyse un texte pour détecter des anomalies
        /// </summary>
        public async Task<List<LLMAnomaly>> AnalyzeTextAsync(string text, int paragraphIndex = 0)
        {
            if (!_configuration.IsEnabled || string.IsNullOrWhiteSpace(text))
            {
                return new List<LLMAnomaly>();
            }

            try
            {
                var prompt = BuildAnalysisPrompt(text);
                var response = await CallOllamaAsync(prompt);
                
                return ParseAnalysisResponse(response, text, paragraphIndex);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur lors de l'analyse LLM du texte: {Text}", text.Substring(0, Math.Min(text.Length, 100)));
                return new List<LLMAnomaly>();
            }
        }

        /// <summary>
        /// Analyse multiple paragraphes
        /// </summary>
        public async Task<List<LLMAnomaly>> AnalyzeParagraphsAsync(Dictionary<int, string> paragraphs)
        {
            var allAnomalies = new List<LLMAnomaly>();

            foreach (var kvp in paragraphs)
            {
                var anomalies = await AnalyzeTextAsync(kvp.Value, kvp.Key);
                allAnomalies.AddRange(anomalies);
            }

            return allAnomalies;
        }

        /// <summary>
        /// Construit le prompt d'analyse pour le LLM
        /// </summary>
        private string BuildAnalysisPrompt(string text)
        {
            // Prompt simplifié et plus direct
            return $@"Analyse ce texte français et trouve les problèmes :

{text}

Cherche : style, grammaire, répétitions, clarté.

Pour chaque problème :
ANOMALIE_START
TYPE: Style|Repetition|Clarity|AdvancedGrammar
DESCRIPTION: description courte
ORIGINAL: texte problématique
SUGGESTION: correction
EXPLICATION: pourquoi
CONFIANCE: 0-100
ANOMALIE_END

Si rien : AUCUNE_ANOMALIE
Réponds vite et court.";
        }

        /// <summary>
        /// Appelle l'API Ollama
        /// </summary>
        private async Task<string> CallOllamaAsync(string prompt)
        {
            var request = new OllamaGenerateRequest
            {
                Model = _configuration.ModelName,
                Prompt = prompt,
                Stream = false,
                Options = new OllamaOptions
                {
                    Temperature = _configuration.Temperature,
                    NumPredict = Math.Min(_configuration.MaxTokens, 200), // Limiter pour des réponses plus rapides
                    TopK = 10, // Réduire pour accélérer
                    TopP = 0.5f
                }
            };

            var json = JsonSerializer.Serialize(request);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync("/api/generate", content);
            response.EnsureSuccessStatusCode();

            var responseContent = await response.Content.ReadAsStringAsync();
            var ollamaResponse = JsonSerializer.Deserialize<OllamaGenerateResponse>(responseContent);

            return ollamaResponse?.Response ?? string.Empty;
        }

        /// <summary>
        /// Parse la réponse du LLM pour extraire les anomalies
        /// </summary>
        private List<LLMAnomaly> ParseAnalysisResponse(string response, string originalText, int paragraphIndex)
        {
            var anomalies = new List<LLMAnomaly>();

            if (string.IsNullOrWhiteSpace(response) || response.Contains("AUCUNE_ANOMALIE"))
            {
                return anomalies;
            }

            // Regex pour extraire les anomalies
            var anomalyPattern = @"ANOMALIE_START\s*TYPE:\s*(?<type>[^\n]+)\s*DESCRIPTION:\s*(?<desc>[^\n]+)\s*ORIGINAL:\s*(?<orig>[^\n]+)\s*SUGGESTION:\s*(?<sugg>[^\n]+)\s*EXPLICATION:\s*(?<expl>[^\n]+)\s*CONFIANCE:\s*(?<conf>\d+)\s*ANOMALIE_END";
            var matches = Regex.Matches(response, anomalyPattern, RegexOptions.IgnoreCase | RegexOptions.Multiline);

            foreach (Match match in matches)
            {
                try
                {
                    var typeStr = match.Groups["type"].Value.Trim();
                    var description = match.Groups["desc"].Value.Trim();
                    var original = match.Groups["orig"].Value.Trim();
                    var suggestion = match.Groups["sugg"].Value.Trim();
                    var explanation = match.Groups["expl"].Value.Trim();
                    var confidence = int.Parse(match.Groups["conf"].Value.Trim());

                    if (Enum.TryParse<LLMAnomalyType>(typeStr, true, out var anomalyType))
                    {
                        var anomaly = new LLMAnomaly
                        {
                            LLMAnomalyType = anomalyType,
                            Message = description,
                            OriginalText = original,
                            SuggestedText = suggestion,
                            Explanation = explanation,
                            ConfidenceScore = Math.Max(0, Math.Min(100, confidence)),
                            Paragraph = paragraphIndex > 0 ? paragraphIndex : null,
                            Suggestion = suggestion,
                            ParagraphStart = originalText.Length > 50 ? originalText.Substring(0, 50) + "..." : originalText
                        };

                        anomalies.Add(anomaly);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Erreur lors du parsing d'une anomalie LLM: {Match}", match.Value);
                }
            }

            return anomalies;
        }

        /// <summary>
        /// Test de connectivité avec Ollama
        /// </summary>
        public async Task<bool> TestConnectionAsync()
        {
            try
            {
                var response = await _httpClient.GetAsync("/api/tags");
                return response.IsSuccessStatusCode;
            }
            catch
            {
                return false;
            }
        }
    }
}