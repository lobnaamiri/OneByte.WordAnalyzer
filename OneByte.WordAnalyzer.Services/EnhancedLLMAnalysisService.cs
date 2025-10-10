using Microsoft.Extensions.Logging;
using OneByte.WordAnalyzer.Domain;
using System.Text.RegularExpressions;

namespace OneByte.WordAnalyzer.Services
{
    /// <summary>
    /// Service LLM amélioré qui utilise le multi-provider pour une performance optimale
    /// </summary>
    public class EnhancedLLMAnalysisService
    {
        private readonly MultiProviderLLMService _multiProvider;
        private readonly ILogger<EnhancedLLMAnalysisService> _logger;
        private LLMValidationRules? _modelRules;

        public EnhancedLLMAnalysisService(
            MultiProviderLLMService multiProvider,
            ILogger<EnhancedLLMAnalysisService> logger)
        {
            _multiProvider = multiProvider;
            _logger = logger;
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
        /// Analyse un texte pour détecter des anomalies avec performance optimisée
        /// </summary>
        public async Task<List<LLMAnomaly>> AnalyzeTextAsync(string text, int paragraphIndex = 0)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return new List<LLMAnomaly>();
            }

            try
            {
                var prompt = BuildOptimizedAnalysisPrompt(text);
                var response = await _multiProvider.GenerateAsync(prompt);
                
                return ParseAnalysisResponse(response, text, paragraphIndex);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur lors de l'analyse LLM du texte: {Text}", 
                    text.Substring(0, Math.Min(text.Length, 100)));
                return new List<LLMAnomaly>();
            }
        }

        /// <summary>
        /// Analyse un texte avec les règles du modèle si disponibles - VERSION ULTRA-RAPIDE
        /// </summary>
        public async Task<List<LLMAnomaly>> AnalyzeWithModelRulesAsync(string text, int paragraphIndex = 0)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return new List<LLMAnomaly>();
            }

            var allAnomalies = new List<LLMAnomaly>();

            try
            {
                // 1. Analyse standard ultra-rapide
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
        /// Analyse un texte avec des règles de validation spécifiques - OPTIMISÉ
        /// </summary>
        private async Task<List<LLMAnomaly>> AnalyzeWithSpecificRulesAsync(string text, LLMValidationRules rules, int paragraphIndex)
        {
            var allAnomalies = new List<LLMAnomaly>();

            // Traitement en parallèle limité pour éviter de surcharger l'API
            var semaphore = new SemaphoreSlim(3, 3); // Max 3 requêtes simultanées
            var tasks = rules.ValidationPatterns.Select(async validationPattern =>
            {
                await semaphore.WaitAsync();
                try
                {
                    var prompt = validationPattern.ValidationPrompt.Replace("{INPUT_TEXT}", text);
                    var response = await _multiProvider.GenerateAsync(prompt);
                    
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
                    
                    return filteredAnomalies;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Erreur lors de l'analyse avec le pattern {PatternType}", 
                        validationPattern.Type);
                    return new List<LLMAnomaly>();
                }
                finally
                {
                    semaphore.Release();
                }
            });

            var results = await Task.WhenAll(tasks);
            
            foreach (var result in results)
            {
                allAnomalies.AddRange(result);
            }

            return allAnomalies;
        }

        /// <summary>
        /// Analyse multiple paragraphes en parallèle - ULTRA-OPTIMISÉ
        /// </summary>
        public async Task<List<LLMAnomaly>> AnalyzeParagraphsAsync(Dictionary<int, string> paragraphs)
        {
            var allAnomalies = new List<LLMAnomaly>();

            // Traitement en batch pour optimiser les performances
            const int batchSize = 5;
            var semaphore = new SemaphoreSlim(batchSize, batchSize);

            var tasks = paragraphs.Select(async kvp =>
            {
                await semaphore.WaitAsync();
                try
                {
                    var anomalies = await AnalyzeWithModelRulesAsync(kvp.Value, kvp.Key);
                    return anomalies;
                }
                finally
                {
                    semaphore.Release();
                }
            });

            var results = await Task.WhenAll(tasks);
            
            foreach (var result in results)
            {
                allAnomalies.AddRange(result);
            }

            return allAnomalies;
        }

        /// <summary>
        /// Construit un prompt d'analyse optimisé pour la vitesse
        /// </summary>
        private string BuildOptimizedAnalysisPrompt(string text)
        {
            return $@"ANALYSE COMPLÈTE de ce texte français :

{text}

TROUVE TOUS LES PROBLÈMES :
1. ERREURS D'ORTHOGRAPHE (mots inexistants, fautes de frappe)
2. ERREURS DE GRAMMAIRE 
3. ESPACES MULTIPLES OU INUTILES
4. PROBLÈMES DE STYLE
5. USAGE INCORRECT DES CROCHETS []
6. RÉPÉTITIONS
7. MOTS MAL FORMÉS ou INVENTAIRES

Pour CHAQUE erreur :
ANOMALIE_START
TYPE: Style|Repetition|Clarity|AdvancedGrammar|ExtraSpaces|SpecialCharacters
DESCRIPTION: [description précise du problème]
ORIGINAL: [texte erroné exact]
SUGGESTION: [correction suggérée]
EXPLICATION: [bref]
CONFIANCE: [0-100]
ANOMALIE_END

Si OK: AUCUNE_ANOMALIE
RAPIDE!";
        }

        /// <summary>
        /// Parse la réponse du LLM pour extraire les anomalies - OPTIMISÉ
        /// </summary>
        private List<LLMAnomaly> ParseAnalysisResponse(string response, string originalText, int paragraphIndex)
        {
            var anomalies = new List<LLMAnomaly>();

            if (string.IsNullOrWhiteSpace(response) || response.Contains("AUCUNE_ANOMALIE"))
            {
                return anomalies;
            }

            // Regex optimisée pour extraire les anomalies
            var anomalyPattern = @"ANOMALIE_START\s*TYPE:\s*(?<type>[^\n]+)\s*DESCRIPTION:\s*(?<desc>[^\n]+)\s*ORIGINAL:\s*(?<orig>[^\n]+)\s*SUGGESTION:\s*(?<sugg>[^\n]+)\s*EXPLICATION:\s*(?<expl>[^\n]+)\s*CONFIANCE:\s*(?<conf>\d+)\s*ANOMALIE_END";
            var matches = Regex.Matches(response, anomalyPattern, RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.Compiled);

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
                            ParagraphText = originalText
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
        /// Test de connectivité avec le provider configuré
        /// </summary>
        public async Task<bool> TestConnectionAsync()
        {
            try
            {
                return await _multiProvider.TestConnectionAsync();
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Appel direct au LLM (pour compatibilité)
        /// </summary>
        public async Task<string> CallOllamaDirectAsync(string prompt)
        {
            return await _multiProvider.GenerateAsync(prompt);
        }

        /// <summary>
        /// Obtient les informations du provider actuel
        /// </summary>
        public ProviderInfo GetCurrentProviderInfo()
        {
            return _multiProvider.GetCurrentProviderInfo();
        }

        /// <summary>
        /// Change de provider LLM
        /// </summary>
        public async Task<bool> SwitchProviderAsync(LLMProvider newProvider)
        {
            var result = await _multiProvider.SwitchProviderAsync(newProvider);
            
            if (result)
            {
                var providerInfo = GetCurrentProviderInfo();
                _logger.LogInformation("Provider LLM changé vers {Provider} - {Description}", 
                    providerInfo.Name, providerInfo.Description);
            }
            
            return result;
        }

        /// <summary>
        /// Obtient des statistiques de performance
        /// </summary>
        public async Task<PerformanceStats> GetPerformanceStatsAsync()
        {
            var providerInfo = GetCurrentProviderInfo();
            var isConnected = await TestConnectionAsync();

            return new PerformanceStats
            {
                CurrentProvider = providerInfo.Provider,
                ProviderName = providerInfo.Name,
                IsConnected = isConnected,
                ExpectedResponseTime = providerInfo.ExpectedResponseTime,
                IsFree = providerInfo.IsFree,
                CostEstimate = providerInfo.CostEstimate,
                RecommendationScore = providerInfo.RecommendationScore
            };
        }
    }

    /// <summary>
    /// Statistiques de performance du LLM
    /// </summary>
    public class PerformanceStats
    {
        public LLMProvider CurrentProvider { get; set; }
        public string ProviderName { get; set; } = string.Empty;
        public bool IsConnected { get; set; }
        public string ExpectedResponseTime { get; set; } = string.Empty;
        public bool IsFree { get; set; }
        public string CostEstimate { get; set; } = string.Empty;
        public int RecommendationScore { get; set; }
    }
}