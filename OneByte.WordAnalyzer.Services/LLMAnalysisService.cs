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
        private readonly LLMCacheService _cacheService;
        private LLMValidationRules? _modelRules;

        public LLMAnalysisService(HttpClient httpClient, LLMConfiguration configuration, ILogger<LLMAnalysisService> logger, LLMCacheService cacheService)
        {
            _httpClient = httpClient;
            _configuration = configuration;
            _logger = logger;
            _cacheService = cacheService;
            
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

            // Vérifier le cache d'abord
            var cachedResult = _cacheService.GetCachedAnalysis(text);
            if (cachedResult != null)
            {
                _logger.LogInformation("Analyse récupérée depuis le cache pour le texte: {Text}", 
                    text.Substring(0, Math.Min(text.Length, 50)));
                return cachedResult;
            }

            try
            {
                var prompt = BuildAnalysisPrompt(text);
                var response = await CallOllamaAsync(prompt);
                
                var result = ParseAnalysisResponse(response, text, paragraphIndex);
                
                // Mettre en cache le résultat
                _cacheService.CacheAnalysis(text, result);
                
                return result;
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
            // Prompt ultra-optimisé pour la vitesse
            return $@"TEXTE:
{text}

TROUVE: erreurs grammaire, espaces multiples, style.
FORMAT:
ANOMALIE_START
TYPE: Style|Repetition|Clarity|AdvancedGrammar|ExtraSpaces
DESCRIPTION: [court]
ORIGINAL: [erreur]
SUGGESTION: [fix]
EXPLICATION: [bref]
CONFIANCE: [0-100]
ANOMALIE_END

Si OK: AUCUNE_ANOMALIE
RAPIDE!";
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
                    Temperature = 0.1f, // Plus déterministe = plus rapide
                    NumPredict = 150, // Réponses encore plus courtes
                    TopK = 5, // Encore moins d'options à considérer
                    TopP = 0.3f // Plus focalisé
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
                            ParagraphText = originalText // Stocker le texte complet du paragraphe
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

        /// <summary>
        /// Configure les règles de validation générées à partir d'un document modèle
        /// </summary>
        public void SetModelRules(LLMValidationRules modelRules)
        {
            _modelRules = modelRules;
            _logger.LogInformation("Règles du modèle configurées. Patterns de validation : {PatternCount}", 
                modelRules.ValidationPatterns.Count);
        }

        /// <summary>
        /// Analyse un texte avec les règles du modèle si disponibles
        /// </summary>
        public async Task<List<LLMAnomaly>> AnalyzeWithModelRulesAsync(string text, int paragraphIndex = 0)
        {
            if (!_configuration.IsEnabled || string.IsNullOrWhiteSpace(text))
            {
                return new List<LLMAnomaly>();
            }

            var allAnomalies = new List<LLMAnomaly>();

            try
            {
                // 1. Analyse standard
                var standardAnomalies = await AnalyzeTextAsync(text, paragraphIndex);
                allAnomalies.AddRange(standardAnomalies);

                // 2. Analyse avec les règles du modèle si disponibles
                if (_modelRules != null && _modelRules.ValidationPatterns.Any())
                {
                    var modelAnomalies = await AnalyzeWithSpecificRulesAsync(text, _modelRules, paragraphIndex);
                    allAnomalies.AddRange(modelAnomalies);
                }

                return allAnomalies;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur lors de l'analyse avec règles du modèle: {Text}", 
                    text.Substring(0, Math.Min(text.Length, 100)));
                return allAnomalies;
            }
        }

        /// <summary>
        /// Analyse un texte avec des règles de validation spécifiques
        /// </summary>
        private async Task<List<LLMAnomaly>> AnalyzeWithSpecificRulesAsync(string text, LLMValidationRules rules, int paragraphIndex)
        {
            var anomalies = new List<LLMAnomaly>();

            foreach (var validationPattern in rules.ValidationPatterns)
            {
                try
                {
                    var prompt = $"{validationPattern.ValidationPrompt}\n\n{text}";
                    var response = await CallOllamaAsync(prompt);
                    
                    var patternAnomalies = ParseAnalysisResponse(response, text, paragraphIndex);
                    
                    // Filtrer les anomalies pour ne garder que celles du type attendu
                    var filteredAnomalies = patternAnomalies
                        .Where(a => a.LLMAnomalyType == validationPattern.Type)
                        .ToList();
                    
                    // Ajuster la sévérité selon les règles du modèle
                    foreach (var anomaly in filteredAnomalies)
                    {
                        anomaly.ModelRuleSeverity = validationPattern.Severity;
                        anomaly.ModelRuleDescription = validationPattern.Description;
                    }
                    
                    anomalies.AddRange(filteredAnomalies);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Erreur lors de l'analyse avec le pattern {PatternType}", 
                        validationPattern.Type);
                }
            }

            return anomalies;
        }

        /// <summary>
        /// Appel direct à Ollama avec un prompt personnalisé
        /// </summary>
        public async Task<string> CallOllamaDirectAsync(string prompt)
        {
            return await CallOllamaAsync(prompt);
        }
    }
}
