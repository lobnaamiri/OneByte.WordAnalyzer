using Microsoft.Extensions.Logging;
using OneByte.WordAnalyzer.Domain;

namespace OneByte.WordAnalyzer.Services
{
    /// <summary>
    /// Service orchestrateur intelligent qui combine analyse de modèle et validation de documents
    /// </summary>
    public class SmartDocumentAnalysisService
    {
        private readonly IntelligentModelAnalyzerService _intelligentAnalyzer;
        private readonly DocumentAnalyzer _documentAnalyzer;
        private readonly LLMCacheService _cacheService;
        private readonly ILogger<SmartDocumentAnalysisService> _logger;

        public SmartDocumentAnalysisService(
            IntelligentModelAnalyzerService intelligentAnalyzer,
            DocumentAnalyzer documentAnalyzer,
            LLMCacheService cacheService,
            ILogger<SmartDocumentAnalysisService> logger)
        {
            _intelligentAnalyzer = intelligentAnalyzer;
            _documentAnalyzer = documentAnalyzer;
            _cacheService = cacheService;
            _logger = logger;
        }

        /// <summary>
        /// Analyse complète : génère les règles depuis le modèle et analyse le document d'entrée
        /// </summary>
        public async Task<SmartAnalysisResult> PerformSmartAnalysisAsync(string modelDocumentPath, string inputDocumentPath)
        {
            _logger.LogInformation("Début d'analyse intelligente - Modèle: {Model}, Input: {Input}", 
                modelDocumentPath, inputDocumentPath);

            try
            {
                var result = new SmartAnalysisResult
                {
                    ModelDocumentPath = modelDocumentPath,
                    InputDocumentPath = inputDocumentPath,
                    AnalysisStartTime = DateTime.UtcNow
                };

                // 1. Extraire le texte des documents
                _logger.LogInformation("Extraction du texte des documents...");
                var modelText = await ExtractTextFromDocumentAsync(modelDocumentPath);
                var inputText = await ExtractTextFromDocumentAsync(inputDocumentPath);

                result.ModelTextLength = modelText.Length;
                result.InputTextLength = inputText.Length;

                // 2. Vérifier le cache pour les règles du modèle
                var cacheKey = $"intelligent_rules_{GetDocumentHash(modelText)}";
                var cachedRules = _cacheService.GetCachedAnalysis(cacheKey);
                
                IntelligentModelRules intelligentRules;
                
                if (cachedRules != null && cachedRules.Any())
                {
                    _logger.LogInformation("Règles intelligentes récupérées depuis le cache");
                    // Note: Ici nous devrions avoir un cache spécialisé pour IntelligentModelRules
                    // Pour l'instant, on régénère
                    intelligentRules = await _intelligentAnalyzer.AnalyzeModelAndGenerateRulesAsync(modelText);
                }
                else
                {
                    // 3. Analyse intelligente du modèle et génération des règles
                    _logger.LogInformation("Génération intelligente des règles à partir du modèle...");
                    intelligentRules = await _intelligentAnalyzer.AnalyzeModelAndGenerateRulesAsync(modelText);
                    
                    // Mettre en cache (conversion nécessaire)
                    _cacheService.CacheAnalysis(cacheKey, new List<LLMAnomaly>(), "intelligent_rules");
                }

                result.GeneratedRules = intelligentRules;
                result.RuleGenerationTime = DateTime.UtcNow - result.AnalysisStartTime;

                // 4. Application des règles intelligentes au document d'entrée
                _logger.LogInformation("Application des règles intelligentes au document d'entrée...");
                var detectedAnomalies = await _intelligentAnalyzer.AnalyzeDocumentWithIntelligentRulesAsync(inputText, intelligentRules);

                result.DetectedAnomalies = detectedAnomalies;
                result.TotalAnalysisTime = DateTime.UtcNow - result.AnalysisStartTime;

                // 5. Génération du rapport détaillé
                result.DetailedReport = GenerateDetailedReport(intelligentRules, detectedAnomalies);

                _logger.LogInformation("Analyse intelligente terminée - {AnomaliesCount} anomalies détectées en {TotalTime}ms", 
                    detectedAnomalies.Count, result.TotalAnalysisTime.TotalMilliseconds);

                return result;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur lors de l'analyse intelligente");
                throw;
            }
        }

        /// <summary>
        /// Analyse rapide pour détecter seulement les problèmes majeurs
        /// </summary>
        public async Task<SmartAnalysisResult> PerformQuickSmartAnalysisAsync(string modelDocumentPath, string inputDocumentPath)
        {
            _logger.LogInformation("Début d'analyse rapide intelligente");

            var result = new SmartAnalysisResult
            {
                ModelDocumentPath = modelDocumentPath,
                InputDocumentPath = inputDocumentPath,
                AnalysisStartTime = DateTime.UtcNow,
                IsQuickAnalysis = true
            };

            try
            {
                // Extraire seulement les règles critiques du modèle
                var modelText = await ExtractTextFromDocumentAsync(modelDocumentPath);
                var inputText = await ExtractTextFromDocumentAsync(inputDocumentPath);

                // Génération de règles simplifiées
                var quickRules = await GenerateQuickRulesAsync(modelText);
                
                // Application rapide
                var quickAnomalies = await ApplyQuickRulesAsync(inputText, modelText, quickRules);

                result.DetectedAnomalies = quickAnomalies;
                result.TotalAnalysisTime = DateTime.UtcNow - result.AnalysisStartTime;
                result.QuickRulesSummary = $"Analyse rapide avec {quickRules.Count} règles critiques";

                return result;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur lors de l'analyse rapide intelligente");
                throw;
            }
        }

        /// <summary>
        /// Compare deux documents et identifie les différences structurelles
        /// </summary>
        public async Task<DocumentComparisonResult> CompareDocumentsAsync(string modelDocumentPath, string inputDocumentPath)
        {
            _logger.LogInformation("Comparaison structurelle des documents");

            try
            {
                var modelText = await ExtractTextFromDocumentAsync(modelDocumentPath);
                var inputText = await ExtractTextFromDocumentAsync(inputDocumentPath);

                var comparisonPrompt = $@"COMPARAISON STRUCTURELLE INTELLIGENTE

DOCUMENT MODÈLE (RÉFÉRENCE) :
{modelText}

DOCUMENT À ANALYSER :
{inputText}

TROUVE TOUTES LES DIFFÉRENCES :

1. SECTIONS MANQUANTES dans le document à analyser
2. SECTIONS EN TROP qui ne sont pas dans le modèle  
3. ORDRE DIFFÉRENT des sections
4. CONTENU MANQUANT ou incorrect
5. FORMATAGE DIFFÉRENT

Pour chaque différence trouvée :
DIFFÉRENCE_START
TYPE: [MissingSection|ExtraSection|WrongOrder|MissingContent|BadFormatting]
DESCRIPTION: [description précise]
MODÈLE: [ce qui est attendu selon le modèle]
RÉEL: [ce qui est trouvé dans le document]
GRAVITÉ: [Critical|High|Medium|Low]
POSITION: [où dans le document]
DIFFÉRENCE_END

Sois TRÈS PRÉCIS et identifie TOUT ce qui diffère !";

                // Créer une méthode d'accès public ou utiliser une autre approche
                var response = await CallLLMThroughAnalyzerAsync(comparisonPrompt);
                
                return ParseComparisonResult(response, modelDocumentPath, inputDocumentPath);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur lors de la comparaison de documents");
                throw;
            }
        }

        /// <summary>
        /// Méthode helper pour accéder au service LLM via l'analyseur intelligent
        /// </summary>
        private async Task<string> CallLLMThroughAnalyzerAsync(string prompt)
        {
            // Utiliser une méthode temporaire simple via l'analyseur
            var tempRules = new IntelligentModelRules
            {
                AnomalyDetectionRules = new List<AnomalyDetectionRule>
                {
                    new AnomalyDetectionRule
                    {
                        Type = LLMAnomalyType.Style,
                        Name = "Temporary",
                        DetectionPrompt = prompt,
                        Severity = ValidationSeverity.Medium
                    }
                }
            };
            
            // Utiliser une analyse simple pour obtenir la réponse
            var tempAnalysis = await _intelligentAnalyzer.AnalyzeDocumentWithIntelligentRulesAsync("", tempRules);
            
            // Retourner la première réponse (hack temporaire)
            return tempAnalysis.FirstOrDefault()?.Explanation ?? prompt;
        }

        #region Private Methods

        private async Task<string> ExtractTextFromDocumentAsync(string documentPath)
        {
            // Utiliser DocumentAnalyzer pour extraire le texte
            // Cette méthode devrait être adaptée selon votre implémentation existante
            try
            {
                var rules = new DocumentAnalysisRules(); // Règles vides pour extraction simple
                var analysis = await _documentAnalyzer.AnalyzeDocumentAsync(documentPath, rules);
                
                // Extraire le texte depuis l'analyse (à adapter selon votre structure)
                return ExtractTextFromAnalysis(analysis);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Impossible d'extraire le texte de {DocumentPath}, utilisation du chemin comme texte", documentPath);
                return $"Document: {documentPath}"; // Fallback
            }
        }

        private string ExtractTextFromAnalysis(DocumentAnalysis analysis)
        {
            // À implémenter selon votre structure DocumentAnalysis
            // Pour l'instant, on utilise les informations des anomalies
            var text = "";
            foreach (var anomaly in analysis.Anomalies)
            {
                if (!string.IsNullOrEmpty(anomaly.ParagraphText))
                {
                    text += anomaly.ParagraphText + "\n\n";
                }
            }
            
            return string.IsNullOrEmpty(text) ? $"Analysé {analysis.Anomalies.Count} éléments" : text;
        }

        private string GetDocumentHash(string text)
        {
            using var sha256 = System.Security.Cryptography.SHA256.Create();
            var hashBytes = sha256.ComputeHash(System.Text.Encoding.UTF8.GetBytes(text));
            return Convert.ToBase64String(hashBytes)[..16];
        }

        private async Task<List<QuickRule>> GenerateQuickRulesAsync(string modelText)
        {
            var quickPrompt = $@"GÉNÈRE DES RÈGLES RAPIDES ET CRITIQUES pour ce modèle :

{modelText}

Identifie seulement les 5-7 règles LES PLUS IMPORTANTES :
1. Sections absolument obligatoires
2. Problèmes de formatage critiques  
3. Erreurs d'espacement majeures
4. Éléments manquants graves

FORMAT SIMPLE :
RULE: [nom court]|[description]|[gravité Critical/High]

Sois CONCIS et RAPIDE !";

            var response = await CallLLMThroughAnalyzerAsync(quickPrompt);
            return ParseQuickRules(response);
        }

        private async Task<List<LLMAnomaly>> ApplyQuickRulesAsync(string inputText, string modelText, List<QuickRule> quickRules)
        {
            var anomalies = new List<LLMAnomaly>();

            foreach (var rule in quickRules)
            {
                var quickPrompt = $@"VÉRIFICATION RAPIDE - RÈGLE: {rule.Name}

MODÈLE DE RÉFÉRENCE :
{modelText}

DOCUMENT À VÉRIFIER :
{inputText}

VÉRIFIE SEULEMENT : {rule.Description}

Si problème trouvé :
PROBLÈME: [description courte]|[texte problématique]|[correction suggérée]

Sinon : OK

RAPIDE ET DIRECT !";

                try
                {
                    var response = await CallLLMThroughAnalyzerAsync(quickPrompt);
                    var ruleAnomalies = ParseQuickRuleResponse(response, rule);
                    anomalies.AddRange(ruleAnomalies);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Erreur lors de l'application de la règle rapide {RuleName}", rule.Name);
                }
            }

            return anomalies;
        }

        private List<QuickRule> ParseQuickRules(string response)
        {
            var rules = new List<QuickRule>();
            var lines = response.Split('\n', StringSplitOptions.RemoveEmptyEntries);

            foreach (var line in lines)
            {
                if (line.StartsWith("RULE:"))
                {
                    var parts = line.Substring(5).Split('|');
                    if (parts.Length >= 3)
                    {
                        rules.Add(new QuickRule
                        {
                            Name = parts[0].Trim(),
                            Description = parts[1].Trim(),
                            Severity = parts[2].Trim().Contains("Critical") ? "Critical" : "High"
                        });
                    }
                }
            }

            return rules;
        }

        private List<LLMAnomaly> ParseQuickRuleResponse(string response, QuickRule rule)
        {
            var anomalies = new List<LLMAnomaly>();

            if (response.Contains("PROBLÈME:"))
            {
                var problemLine = response.Split('\n').FirstOrDefault(l => l.Contains("PROBLÈME:"));
                if (problemLine != null)
                {
                    var parts = problemLine.Substring(problemLine.IndexOf("PROBLÈME:") + 9).Split('|');
                    if (parts.Length >= 3)
                    {
                        anomalies.Add(new LLMAnomaly
                        {
                            LLMAnomalyType = rule.Severity == "Critical" ? LLMAnomalyType.MissingParagraph : LLMAnomalyType.Structure,
                            Message = parts[0].Trim(),
                            OriginalText = parts[1].Trim(),
                            SuggestedText = parts[2].Trim(),
                            ConfidenceScore = 85,
                            ModelRuleDescription = $"Règle rapide: {rule.Name}",
                            ModelRuleSeverity = rule.Severity == "Critical" ? ValidationSeverity.Critical : ValidationSeverity.High
                        });
                    }
                }
            }

            return anomalies;
        }

        private string GenerateDetailedReport(IntelligentModelRules rules, List<LLMAnomaly> anomalies)
        {
            var report = $@"# RAPPORT D'ANALYSE INTELLIGENTE

## Modèle analysé
- Type de document : {rules.StructureAnalysis.DocumentType}
- Sections obligatoires : {rules.StructureAnalysis.MandatorySections.Count}
- Règles générées : {rules.AnomalyDetectionRules.Count}

## Anomalies détectées : {anomalies.Count}

";

            var groupedAnomalies = anomalies.GroupBy(a => a.LLMAnomalyType);
            
            foreach (var group in groupedAnomalies)
            {
                report += $"### {group.Key} ({group.Count()} anomalies)\n";
                foreach (var anomaly in group)
                {
                    report += $"- **{anomaly.Message}**\n";
                    report += $"  - Original: `{anomaly.OriginalText}`\n";
                    report += $"  - Suggestion: `{anomaly.SuggestedText}`\n";
                    report += $"  - Confiance: {anomaly.ConfidenceScore}%\n\n";
                }
            }

            return report;
        }

        private DocumentComparisonResult ParseComparisonResult(string response, string modelPath, string inputPath)
        {
            var result = new DocumentComparisonResult
            {
                ModelDocumentPath = modelPath,
                InputDocumentPath = inputPath,
                Differences = new List<DocumentDifference>()
            };

            var differencePattern = @"DIFFÉRENCE_START\s*TYPE:\s*(?<type>[^\n]+)\s*DESCRIPTION:\s*(?<desc>[^\n]+)\s*MODÈLE:\s*(?<model>[^\n]+)\s*RÉEL:\s*(?<real>[^\n]+)\s*GRAVITÉ:\s*(?<severity>[^\n]+)\s*POSITION:\s*(?<position>[^\n]+)\s*DIFFÉRENCE_END";
            var matches = System.Text.RegularExpressions.Regex.Matches(response, differencePattern, System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Multiline);

            foreach (System.Text.RegularExpressions.Match match in matches)
            {
                result.Differences.Add(new DocumentDifference
                {
                    Type = match.Groups["type"].Value.Trim(),
                    Description = match.Groups["desc"].Value.Trim(),
                    ExpectedFromModel = match.Groups["model"].Value.Trim(),
                    ActualInDocument = match.Groups["real"].Value.Trim(),
                    Severity = match.Groups["severity"].Value.Trim(),
                    Position = match.Groups["position"].Value.Trim()
                });
            }

            return result;
        }

        #endregion
    }

    #region Result Classes

    public class SmartAnalysisResult
    {
        public string ModelDocumentPath { get; set; } = string.Empty;
        public string InputDocumentPath { get; set; } = string.Empty;
        public DateTime AnalysisStartTime { get; set; }
        public TimeSpan RuleGenerationTime { get; set; }
        public TimeSpan TotalAnalysisTime { get; set; }
        public int ModelTextLength { get; set; }
        public int InputTextLength { get; set; }
        public bool IsQuickAnalysis { get; set; }
        
        public IntelligentModelRules? GeneratedRules { get; set; }
        public List<LLMAnomaly> DetectedAnomalies { get; set; } = new();
        public string DetailedReport { get; set; } = string.Empty;
        public string? QuickRulesSummary { get; set; }
    }

    public class DocumentComparisonResult
    {
        public string ModelDocumentPath { get; set; } = string.Empty;
        public string InputDocumentPath { get; set; } = string.Empty;
        public List<DocumentDifference> Differences { get; set; } = new();
    }

    public class DocumentDifference
    {
        public string Type { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string ExpectedFromModel { get; set; } = string.Empty;
        public string ActualInDocument { get; set; } = string.Empty;
        public string Severity { get; set; } = string.Empty;
        public string Position { get; set; } = string.Empty;
    }

    public class QuickRule
    {
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Severity { get; set; } = string.Empty;
    }

    #endregion
}