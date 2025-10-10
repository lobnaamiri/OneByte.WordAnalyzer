using Microsoft.Extensions.Logging;
using OneByte.WordAnalyzer.Domain;

namespace OneByte.WordAnalyzer.Services
{
    /// <summary>
    /// Service d'orchestration complet qui combine toutes les analyses :
    /// - Analyse intelligente basée sur le modèle
    /// - Détection de contenu manquant
    /// - Validation structurelle
    /// - Génération de rapports détaillés
    /// </summary>
    public class ComprehensiveDocumentAnalysisService
    {
        private readonly SmartDocumentAnalysisService _smartAnalysisService;
        private readonly MissingContentDetectorService _missingContentDetector;
        private readonly IntelligentModelAnalyzerService _intelligentAnalyzer;
        private readonly LLMCacheService _cacheService;
        private readonly ILogger<ComprehensiveDocumentAnalysisService> _logger;

        public ComprehensiveDocumentAnalysisService(
            SmartDocumentAnalysisService smartAnalysisService,
            MissingContentDetectorService missingContentDetector,
            IntelligentModelAnalyzerService intelligentAnalyzer,
            LLMCacheService cacheService,
            ILogger<ComprehensiveDocumentAnalysisService> logger)
        {
            _smartAnalysisService = smartAnalysisService;
            _missingContentDetector = missingContentDetector;
            _intelligentAnalyzer = intelligentAnalyzer;
            _cacheService = cacheService;
            _logger = logger;
        }

        /// <summary>
        /// Analyse complète et exhaustive d'un document par rapport à un modèle
        /// </summary>
        public async Task<ComprehensiveAnalysisResult> PerformComprehensiveAnalysisAsync(
            string modelDocumentPath, 
            string inputDocumentPath,
            ComprehensiveAnalysisOptions options = null)
        {
            options ??= new ComprehensiveAnalysisOptions();
            
            _logger.LogInformation("Début d'analyse complète - Modèle: {Model}, Input: {Input}, Options: {@Options}", 
                modelDocumentPath, inputDocumentPath, options);

            var result = new ComprehensiveAnalysisResult
            {
                ModelDocumentPath = modelDocumentPath,
                InputDocumentPath = inputDocumentPath,
                AnalysisStartTime = DateTime.UtcNow,
                Options = options
            };

            try
            {
                // 1. Analyse intelligente standard
                if (options.IncludeStandardAnalysis)
                {
                    _logger.LogInformation("Phase 1 : Analyse intelligente standard...");
                    var smartAnalysis = options.UseQuickAnalysis 
                        ? await _smartAnalysisService.PerformQuickSmartAnalysisAsync(modelDocumentPath, inputDocumentPath)
                        : await _smartAnalysisService.PerformSmartAnalysisAsync(modelDocumentPath, inputDocumentPath);
                    
                    result.StandardAnalysisResult = smartAnalysis;
                    result.StandardAnalysisTime = smartAnalysis.TotalAnalysisTime;
                }

                // 2. Détection spécialisée de contenu manquant
                if (options.IncludeMissingContentDetection)
                {
                    _logger.LogInformation("Phase 2 : Détection de contenu manquant...");
                    var startTime = DateTime.UtcNow;
                    
                    var missingContentResult = await _smartAnalysisService.DetectMissingContentOnlyAsync(modelDocumentPath, inputDocumentPath);
                    
                    result.MissingContentResult = missingContentResult;
                    result.MissingContentAnalysisTime = missingContentResult.TotalAnalysisTime;
                }

                // 3. Analyse comparative structurelle
                if (options.IncludeStructuralComparison)
                {
                    _logger.LogInformation("Phase 3 : Comparaison structurelle...");
                    var startTime = DateTime.UtcNow;
                    
                    var comparisonResult = await _smartAnalysisService.CompareDocumentsAsync(modelDocumentPath, inputDocumentPath);
                    
                    result.StructuralComparisonResult = comparisonResult;
                    result.StructuralComparisonTime = DateTime.UtcNow - startTime;
                }

                // 4. Fusion et consolidation des résultats
                _logger.LogInformation("Phase 4 : Consolidation des résultats...");
                await ConsolidateResultsAsync(result);

                // 5. Génération des rapports
                if (options.GenerateDetailedReport)
                {
                    _logger.LogInformation("Phase 5 : Génération du rapport détaillé...");
                    result.ComprehensiveReport = GenerateComprehensiveReport(result);
                }

                result.TotalAnalysisTime = DateTime.UtcNow - result.AnalysisStartTime;

                _logger.LogInformation("Analyse complète terminée - {TotalAnomalies} anomalies, {MissingContent} contenus manquants en {TotalTime}ms",
                    result.TotalAnomaliesCount, result.TotalMissingContentCount, result.TotalAnalysisTime.TotalMilliseconds);

                return result;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur lors de l'analyse complète");
                result.HasErrors = true;
                result.ErrorMessage = ex.Message;
                return result;
            }
        }

        /// <summary>
        /// Analyse focalisée uniquement sur la détection de contenu manquant
        /// </summary>
        public async Task<MissingContentResult> AnalyzeMissingContentOnlyAsync(string modelDocumentPath, string inputDocumentPath)
        {
            _logger.LogInformation("Analyse focalisée sur le contenu manquant uniquement");
            
            return await _smartAnalysisService.DetectMissingContentOnlyAsync(modelDocumentPath, inputDocumentPath);
        }

        /// <summary>
        /// Validation rapide pour identifier les problèmes critiques
        /// </summary>
        public async Task<QuickValidationResult> PerformQuickValidationAsync(string modelDocumentPath, string inputDocumentPath)
        {
            _logger.LogInformation("Validation rapide - focus sur les problèmes critiques");

            try
            {
                var result = new QuickValidationResult
                {
                    ModelDocumentPath = modelDocumentPath,
                    InputDocumentPath = inputDocumentPath,
                    AnalysisStartTime = DateTime.UtcNow
                };

                // 1. Détection rapide de contenu manquant critique
                var modelText = await ExtractTextFromDocumentAsync(modelDocumentPath);
                var inputText = await ExtractTextFromDocumentAsync(inputDocumentPath);
                
                var quickMissing = await _missingContentDetector.QuickMissingParagraphDetectionAsync(modelText, inputText);
                result.CriticalMissingContent = quickMissing.Where(a => a.ModelRuleSeverity == ValidationSeverity.Critical).ToList();

                // 2. Analyse rapide standard
                var quickAnalysis = await _smartAnalysisService.PerformQuickSmartAnalysisAsync(modelDocumentPath, inputDocumentPath);
                result.CriticalAnomalies = quickAnalysis.DetectedAnomalies
                    .Where(a => a.ModelRuleSeverity == ValidationSeverity.Critical)
                    .ToList();

                result.TotalAnalysisTime = DateTime.UtcNow - result.AnalysisStartTime;

                // Classification des résultats
                result.IsDocumentValid = !result.CriticalMissingContent.Any() && !result.CriticalAnomalies.Any();
                result.ValidationScore = CalculateValidationScore(result);

                return result;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur lors de la validation rapide");
                throw;
            }
        }

        #region Private Methods

        /// <summary>
        /// Consolide tous les résultats d'analyse dans un résultat unifié
        /// </summary>
        private async Task ConsolidateResultsAsync(ComprehensiveAnalysisResult result)
        {
            var allAnomalies = new List<LLMAnomaly>();
            var allMissingContent = new List<LLMAnomaly>();

            // Consolidation des anomalies standard
            if (result.StandardAnalysisResult != null)
            {
                allAnomalies.AddRange(result.StandardAnalysisResult.DetectedAnomalies);
            }

            // Consolidation du contenu manquant
            if (result.MissingContentResult != null)
            {
                allMissingContent.AddRange(result.MissingContentResult.MissingContentAnomalies);
            }

            // Suppression des doublons basée sur le message et le texte original
            result.ConsolidatedAnomalies = DeduplicateAnomalies(allAnomalies);
            result.ConsolidatedMissingContent = DeduplicateAnomalies(allMissingContent);

            // Calcul des métriques globales
            result.OverallQualityScore = CalculateOverallQualityScore(result);
            result.CompletenessScore = CalculateCompletenessScore(result);
        }

        /// <summary>
        /// Supprime les anomalies en double
        /// </summary>
        private List<LLMAnomaly> DeduplicateAnomalies(List<LLMAnomaly> anomalies)
        {
            return anomalies
                .GroupBy(a => new { a.Message, a.OriginalText, a.LLMAnomalyType })
                .Select(g => g.OrderByDescending(a => a.ConfidenceScore).First())
                .ToList();
        }

        /// <summary>
        /// Calcule un score de qualité global (0-100)
        /// </summary>
        private int CalculateOverallQualityScore(ComprehensiveAnalysisResult result)
        {
            var totalAnomalies = result.ConsolidatedAnomalies.Count;
            var criticalCount = result.ConsolidatedAnomalies.Count(a => a.ModelRuleSeverity == ValidationSeverity.Critical);
            var highCount = result.ConsolidatedAnomalies.Count(a => a.ModelRuleSeverity == ValidationSeverity.High);
            var mediumCount = result.ConsolidatedAnomalies.Count(a => a.ModelRuleSeverity == ValidationSeverity.Medium);

            if (totalAnomalies == 0) return 100;

            var penalty = criticalCount * 25 + highCount * 15 + mediumCount * 8;
            return Math.Max(0, 100 - penalty);
        }

        /// <summary>
        /// Calcule un score de complétude (0-100)
        /// </summary>
        private int CalculateCompletenessScore(ComprehensiveAnalysisResult result)
        {
            if (result.MissingContentResult == null) return 100;
            return result.MissingContentResult.CompletenessScore;
        }

        /// <summary>
        /// Calcule le score de validation rapide
        /// </summary>
        private int CalculateValidationScore(QuickValidationResult result)
        {
            var criticalIssues = result.CriticalMissingContent.Count + result.CriticalAnomalies.Count;
            if (criticalIssues == 0) return 100;
            
            var penalty = criticalIssues * 30;
            return Math.Max(0, 100 - penalty);
        }

        /// <summary>
        /// Extrait le texte d'un document (méthode simplifiée)
        /// </summary>
        private async Task<string> ExtractTextFromDocumentAsync(string documentPath)
        {
            try
            {
                // Utilisation simplifiée - À adapter selon votre implémentation
                if (File.Exists(documentPath))
                {
                    return await File.ReadAllTextAsync(documentPath);
                }
                return $"Document: {documentPath}";
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Impossible d'extraire le texte de {DocumentPath}", documentPath);
                return $"Document: {documentPath}";
            }
        }

        /// <summary>
        /// Génère un rapport complet consolidé
        /// </summary>
        private string GenerateComprehensiveReport(ComprehensiveAnalysisResult result)
        {
            var report = $@"# RAPPORT D'ANALYSE COMPLÈTE ET EXHAUSTIVE

## 📄 Informations générales
- **Document modèle** : {Path.GetFileName(result.ModelDocumentPath)}
- **Document analysé** : {Path.GetFileName(result.InputDocumentPath)}
- **Date d'analyse** : {result.AnalysisStartTime:yyyy-MM-dd HH:mm:ss}
- **Durée totale** : {result.TotalAnalysisTime.TotalSeconds:F1}s

## 📊 Résumé exécutif
- **Score de qualité global** : {result.OverallQualityScore}/100 {GetScoreIcon(result.OverallQualityScore)}
- **Score de complétude** : {result.CompletenessScore}/100 {GetScoreIcon(result.CompletenessScore)}
- **Total anomalies** : {result.TotalAnomaliesCount}
- **Contenu manquant** : {result.TotalMissingContentCount}

";

            // Section contenu manquant critique
            if (result.MissingContentResult?.HasCriticalIssues == true)
            {
                report += "## 🔴 CONTENU CRITIQUE MANQUANT\n\n";
                foreach (var critical in result.MissingContentResult.CriticalMissing)
                {
                    report += $"- **{critical.Message}**\n";
                    report += $"  - Action : {critical.SuggestedText}\n";
                    report += $"  - Confiance : {critical.ConfidenceScore}%\n\n";
                }
            }

            // Section anomalies par priorité
            if (result.ConsolidatedAnomalies.Any())
            {
                var criticalAnomalies = result.ConsolidatedAnomalies.Where(a => a.ModelRuleSeverity == ValidationSeverity.Critical).ToList();
                var highAnomalies = result.ConsolidatedAnomalies.Where(a => a.ModelRuleSeverity == ValidationSeverity.High).ToList();
                
                if (criticalAnomalies.Any())
                {
                    report += "## 🔴 ANOMALIES CRITIQUES\n\n";
                    foreach (var anomaly in criticalAnomalies)
                    {
                        report += $"- **{anomaly.Message}**\n";
                        report += $"  - Correction suggérée : {TruncateText(anomaly.SuggestedText, 120)}\n\n";
                    }
                }

                if (highAnomalies.Any())
                {
                    report += "## 🟠 ANOMALIES HAUTE PRIORITÉ\n\n";
                    foreach (var anomaly in highAnomalies)
                    {
                        report += $"- {anomaly.Message}\n";
                    }
                    report += "\n";
                }
            }

            // Section recommandations
            report += "## 💡 RECOMMANDATIONS\n\n";
            report += GenerateRecommendations(result);

            return report;
        }

        private string GenerateRecommendations(ComprehensiveAnalysisResult result)
        {
            var recommendations = new List<string>();

            if (result.MissingContentResult?.HasCriticalIssues == true)
            {
                recommendations.Add("🔴 **Priorité 1** : Ajouter le contenu critique manquant identifié");
            }

            var criticalAnomalies = result.ConsolidatedAnomalies.Count(a => a.ModelRuleSeverity == ValidationSeverity.Critical);
            if (criticalAnomalies > 0)
            {
                recommendations.Add($"🔴 **Priorité 1** : Corriger les {criticalAnomalies} anomalies critiques");
            }

            if (result.OverallQualityScore < 70)
            {
                recommendations.Add("🟡 **Recommandé** : Révision complète du document requise");
            }
            else if (result.OverallQualityScore < 90)
            {
                recommendations.Add("🟢 **Suggéré** : Quelques améliorations mineures recommandées");
            }

            if (!recommendations.Any())
            {
                recommendations.Add("✅ **Excellent** : Le document respecte bien le modèle de référence");
            }

            return string.Join("\n", recommendations.Select(r => $"- {r}"));
        }

        private string GetScoreIcon(int score)
        {
            return score switch
            {
                >= 90 => "🟢",
                >= 70 => "🟡", 
                >= 50 => "🟠",
                _ => "🔴"
            };
        }

        private string TruncateText(string text, int maxLength)
        {
            if (string.IsNullOrEmpty(text) || text.Length <= maxLength)
                return text;
            return text.Substring(0, maxLength - 3) + "...";
        }

        #endregion
    }

    #region Result Classes

    public class ComprehensiveAnalysisResult
    {
        public string ModelDocumentPath { get; set; } = string.Empty;
        public string InputDocumentPath { get; set; } = string.Empty;
        public DateTime AnalysisStartTime { get; set; }
        public TimeSpan TotalAnalysisTime { get; set; }
        public ComprehensiveAnalysisOptions Options { get; set; } = new();

        public SmartAnalysisResult? StandardAnalysisResult { get; set; }
        public MissingContentResult? MissingContentResult { get; set; }
        public DocumentComparisonResult? StructuralComparisonResult { get; set; }

        public TimeSpan StandardAnalysisTime { get; set; }
        public TimeSpan MissingContentAnalysisTime { get; set; }
        public TimeSpan StructuralComparisonTime { get; set; }

        public List<LLMAnomaly> ConsolidatedAnomalies { get; set; } = new();
        public List<LLMAnomaly> ConsolidatedMissingContent { get; set; } = new();

        public int OverallQualityScore { get; set; }
        public int CompletenessScore { get; set; }
        
        public string ComprehensiveReport { get; set; } = string.Empty;
        
        public bool HasErrors { get; set; }
        public string ErrorMessage { get; set; } = string.Empty;

        // Propriétés calculées
        public int TotalAnomaliesCount => ConsolidatedAnomalies.Count;
        public int TotalMissingContentCount => ConsolidatedMissingContent.Count;
        public bool HasCriticalIssues => ConsolidatedAnomalies.Any(a => a.ModelRuleSeverity == ValidationSeverity.Critical) ||
                                         ConsolidatedMissingContent.Any(a => a.ModelRuleSeverity == ValidationSeverity.Critical);
    }

    public class ComprehensiveAnalysisOptions
    {
        public bool IncludeStandardAnalysis { get; set; } = true;
        public bool IncludeMissingContentDetection { get; set; } = true;
        public bool IncludeStructuralComparison { get; set; } = true;
        public bool GenerateDetailedReport { get; set; } = true;
        public bool UseQuickAnalysis { get; set; } = false;
        public bool FocusOnCriticalIssues { get; set; } = false;
    }

    public class QuickValidationResult
    {
        public string ModelDocumentPath { get; set; } = string.Empty;
        public string InputDocumentPath { get; set; } = string.Empty;
        public DateTime AnalysisStartTime { get; set; }
        public TimeSpan TotalAnalysisTime { get; set; }

        public List<LLMAnomaly> CriticalAnomalies { get; set; } = new();
        public List<LLMAnomaly> CriticalMissingContent { get; set; } = new();

        public bool IsDocumentValid { get; set; }
        public int ValidationScore { get; set; }

        public int TotalCriticalIssues => CriticalAnomalies.Count + CriticalMissingContent.Count;
    }

    #endregion
}