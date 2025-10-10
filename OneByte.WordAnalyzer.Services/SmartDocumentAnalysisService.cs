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
    private readonly IntelligentRulesCacheService _cacheService;
        private readonly MissingContentDetectorService _missingContentDetector;
        private readonly IntelligentRulesCacheService _intelligentCache;
        private readonly RulesInspectorService _rulesInspector;
        private readonly ILogger<SmartDocumentAnalysisService> _logger;

        public SmartDocumentAnalysisService(
            IntelligentModelAnalyzerService intelligentAnalyzer,
            DocumentAnalyzer documentAnalyzer,
        IntelligentRulesCacheService cacheService,
            MissingContentDetectorService missingContentDetector,
            IntelligentRulesCacheService intelligentCache,
            RulesInspectorService rulesInspector,
            ILogger<SmartDocumentAnalysisService> logger)
        {
            _intelligentAnalyzer = intelligentAnalyzer;
            _documentAnalyzer = documentAnalyzer;
            _cacheService = cacheService;
            _missingContentDetector = missingContentDetector;
            _intelligentCache = intelligentCache;
            _rulesInspector = rulesInspector;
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

                // 2. Vérifier le cache optimisé pour les règles du modèle
                IntelligentModelRules intelligentRules;
                var cachedRules = await _intelligentCache.GetCachedRulesAsync(modelText);
                
                if (cachedRules != null)
                {
                    _logger.LogInformation("Règles intelligentes récupérées depuis le cache optimisé ✨");
                    intelligentRules = cachedRules;
                    
                    // Afficher un résumé des règles en cache pour debug
                    _rulesInspector.LogRulesSummary(intelligentRules);
                }
                else
                {
                    // 3. Analyse intelligente du modèle et génération des règles avec Groq
                    _logger.LogInformation("Génération intelligente des règles à partir du modèle avec Groq...");
                    intelligentRules = await _intelligentAnalyzer.AnalyzeModelAndGenerateRulesAsync(modelText);
                    
                    // Mettre en cache optimisé (mémoire + disque)
                    await _intelligentCache.CacheRulesAsync(modelText, intelligentRules);
                    
                    // Afficher un rapport détaillé des règles générées pour debug
                    _rulesInspector.LogRulesSummary(intelligentRules);
                    
                    _logger.LogInformation("✅ Règles générées et mises en cache avec succès !");
                }

                result.GeneratedRules = intelligentRules;
                result.RuleGenerationTime = DateTime.UtcNow - result.AnalysisStartTime;

                // 4. Application des règles intelligentes au document d'entrée
                _logger.LogInformation("Application des règles intelligentes au document d'entrée...");
                var detectedAnomalies = await _intelligentAnalyzer.AnalyzeDocumentWithIntelligentRulesAsync(inputText, intelligentRules);

                // 5. Détection de contenu manquant par comparaison avec le modèle
                _logger.LogInformation("Détection des contenus manquants par rapport au modèle...");
                var missingContentAnomalies = await _missingContentDetector.DetectMissingContentAsync(modelText, inputText);
                
                // Fusionner toutes les anomalies détectées
                var allAnomalies = new List<LLMAnomaly>();
                allAnomalies.AddRange(detectedAnomalies);
                allAnomalies.AddRange(missingContentAnomalies);

                result.DetectedAnomalies = allAnomalies;
                result.MissingContentCount = missingContentAnomalies.Count;
                result.TotalAnalysisTime = DateTime.UtcNow - result.AnalysisStartTime;

                // 6. Génération du rapport détaillé
                result.DetailedReport = GenerateDetailedReport(intelligentRules, allAnomalies, missingContentAnomalies.Count);

                _logger.LogInformation("Analyse intelligente terminée - {TotalAnomalies} anomalies détectées ({RegularCount} standard, {MissingCount} contenu manquant) en {TotalTime}ms", 
                    allAnomalies.Count, detectedAnomalies.Count, missingContentAnomalies.Count, result.TotalAnalysisTime.TotalMilliseconds);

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
                
                // Détection rapide de contenu manquant
                var quickMissingContent = await _missingContentDetector.QuickMissingParagraphDetectionAsync(modelText, inputText);
                
                // Fusionner les anomalies rapides
                var allQuickAnomalies = new List<LLMAnomaly>();
                allQuickAnomalies.AddRange(quickAnomalies);
                allQuickAnomalies.AddRange(quickMissingContent);

                result.DetectedAnomalies = allQuickAnomalies;
                result.MissingContentCount = quickMissingContent.Count;
                result.TotalAnalysisTime = DateTime.UtcNow - result.AnalysisStartTime;
                result.QuickRulesSummary = $"Analyse rapide avec {quickRules.Count} règles critiques + détection contenu manquant";

                return result;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur lors de l'analyse rapide intelligente");
                throw;
            }
        }

        /// <summary>
        /// Détection spécialisée pour identifier uniquement le contenu manquant
        /// </summary>
        public async Task<MissingContentResult> DetectMissingContentOnlyAsync(string modelDocumentPath, string inputDocumentPath)
        {
            _logger.LogInformation("Détection spécialisée du contenu manquant - Modèle: {Model}, Input: {Input}", 
                modelDocumentPath, inputDocumentPath);

            try
            {
                var result = new MissingContentResult
                {
                    ModelDocumentPath = modelDocumentPath,
                    InputDocumentPath = inputDocumentPath,
                    AnalysisStartTime = DateTime.UtcNow
                };

                // Extraire le texte des documents
                var modelText = await ExtractTextFromDocumentAsync(modelDocumentPath);
                var inputText = await ExtractTextFromDocumentAsync(inputDocumentPath);

                // Détection complète du contenu manquant
                var missingContentAnomalies = await _missingContentDetector.DetectMissingContentAsync(modelText, inputText);
                
                result.MissingContentAnomalies = missingContentAnomalies;
                result.TotalAnalysisTime = DateTime.UtcNow - result.AnalysisStartTime;
                
                // Classification du contenu manquant par sévérité
                result.CriticalMissing = missingContentAnomalies.Where(a => a.ModelRuleSeverity == ValidationSeverity.Critical).ToList();
                result.HighPriorityMissing = missingContentAnomalies.Where(a => a.ModelRuleSeverity == ValidationSeverity.High).ToList();
                result.MediumPriorityMissing = missingContentAnomalies.Where(a => a.ModelRuleSeverity == ValidationSeverity.Medium).ToList();
                
                // Génération du rapport spécialisé
                result.MissingContentReport = GenerateMissingContentReport(result);

                _logger.LogInformation("Détection terminée - {TotalMissing} éléments manquants détectés ({Critical} critiques, {High} priorité haute) en {TotalTime}ms", 
                    missingContentAnomalies.Count, result.CriticalMissing.Count, result.HighPriorityMissing.Count, result.TotalAnalysisTime.TotalMilliseconds);

                return result;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur lors de la détection de contenu manquant");
                throw;
            }
        }

        /// <summary>
        /// Inspecte les règles générées par Groq pour un modèle donné
        /// </summary>
        public async Task<RulesInspectionReport> InspectModelRulesAsync(string modelDocumentPath)
        {
            _logger.LogInformation("Inspection des règles pour modèle: {Model}", modelDocumentPath);

            try
            {
                var modelText = await ExtractTextFromDocumentAsync(modelDocumentPath);
                
                // Vérifier si les règles sont en cache
                var cachedRules = await _intelligentCache.GetCachedRulesAsync(modelText);
                
                IntelligentModelRules rules;
                if (cachedRules != null)
                {
                    _logger.LogInformation("Inspection des règles depuis le cache");
                    rules = cachedRules;
                }
                else
                {
                    _logger.LogInformation("Génération des règles pour inspection...");
                    rules = await _intelligentAnalyzer.AnalyzeModelAndGenerateRulesAsync(modelText);
                    await _intelligentCache.CacheRulesAsync(modelText, rules);
                }
                
                return _rulesInspector.InspectRules(rules);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur lors de l'inspection des règles");
                throw;
            }
        }

        /// <summary>
        /// Exporte les règles générées au format JSON
        /// </summary>
        public async Task<string> ExportModelRulesToJsonAsync(string modelDocumentPath, string? outputPath = null)
        {
            var modelText = await ExtractTextFromDocumentAsync(modelDocumentPath);
            var rules = await _intelligentCache.GetCachedRulesAsync(modelText);
            
            if (rules == null)
            {
                rules = await _intelligentAnalyzer.AnalyzeModelAndGenerateRulesAsync(modelText);
                await _intelligentCache.CacheRulesAsync(modelText, rules);
            }
            
            outputPath ??= Path.Combine(Path.GetTempPath(), $"rules_{DateTime.Now:yyyyMMdd_HHmmss}.json");
            await _rulesInspector.ExportRulesToJsonAsync(rules, outputPath);
            
            return outputPath;
        }

        /// <summary>
        /// Obtient les statistiques de cache
        /// </summary>
        public async Task<CacheStatistics> GetCacheStatisticsAsync()
        {
            return await _intelligentCache.GetCacheStatisticsAsync();
        }

        /// <summary>
        /// Invalide le cache pour un modèle spécifique
        /// </summary>
        public async Task InvalidateModelCacheAsync(string modelDocumentPath)
        {
            var modelText = await ExtractTextFromDocumentAsync(modelDocumentPath);
            await _intelligentCache.InvalidateCacheAsync(modelText);
            _logger.LogInformation("Cache invalidé pour modèle: {Model}", modelDocumentPath);
        }

        /// <summary>
        /// Nettoie le cache ancien
        /// </summary>
        public async Task CleanupCacheAsync()
        {
            await _intelligentCache.CleanupOldCacheEntriesAsync();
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

        private string GenerateDetailedReport(IntelligentModelRules rules, List<LLMAnomaly> anomalies, int missingContentCount = 0)
        {
            var regularAnomalies = anomalies.Count - missingContentCount;
            
            var report = $@"# RAPPORT D'ANALYSE INTELLIGENTE

## Modèle analysé
- Type de document : {rules.StructureAnalysis.DocumentType}
- Sections obligatoires : {rules.StructureAnalysis.MandatorySections.Count}
- Règles générées : {rules.AnomalyDetectionRules.Count}

## Résumé des anomalies
- **Total détecté** : {anomalies.Count}
- **Anomalies standard** : {regularAnomalies}
- **Contenu manquant** : {missingContentCount}

## Détail des anomalies par type

";

            var groupedAnomalies = anomalies.GroupBy(a => a.LLMAnomalyType);
            
            foreach (var group in groupedAnomalies)
            {
                var isContentMissing = group.Key == LLMAnomalyType.MissingParagraph || group.Key == LLMAnomalyType.IncompleteStructure;
                var groupTitle = isContentMissing ? $"\u26A0\uFE0F {group.Key}" : group.Key.ToString();
                
                report += $"### {groupTitle} ({group.Count()} anomalies)\n";
                
                foreach (var anomaly in group)
                {
                    var severity = GetSeverityIcon(anomaly.ModelRuleSeverity.Value);
                    report += $"- {severity} **{anomaly.Message}**\n";
                    
                    if (!string.IsNullOrEmpty(anomaly.OriginalText))
                        report += $"  - Original: `{TruncateText(anomaly.OriginalText, 100)}`\n";
                    
                    if (!string.IsNullOrEmpty(anomaly.SuggestedText))
                        report += $"  - Suggestion: `{TruncateText(anomaly.SuggestedText, 100)}`\n";
                    
                    report += $"  - Confiance: {anomaly.ConfidenceScore}%";
                    
                    if (!string.IsNullOrEmpty(anomaly.Explanation))
                        report += $"\n  - Explication: {anomaly.Explanation}";
                    
                    report += "\n\n";
                }
            }

            return report;
        }
        
        private string GetSeverityIcon(ValidationSeverity severity)
        {
            return severity switch
            {
                ValidationSeverity.Critical => "\uD83D\uDD34", // 🔴
                ValidationSeverity.High => "\uD83D\uDFE0", // 🟠
                ValidationSeverity.Medium => "\uD83D\uDFE1", // 🟡
                ValidationSeverity.Low => "\uD83D\uDD35", // 🔵
                _ => "\u26AA" // ⚪
            };
        }
        
        private string TruncateText(string text, int maxLength)
        {
            if (string.IsNullOrEmpty(text) || text.Length <= maxLength)
                return text;
            return text.Substring(0, maxLength - 3) + "...";
        }
        
        private string GenerateMissingContentReport(MissingContentResult result)
        {
            var report = $@"# RAPPORT DE CONTENU MANQUANT

## Résumé
- **Total manquant** : {result.MissingContentAnomalies.Count} éléments
- **Critique** 🔴 : {result.CriticalMissing.Count}
- **Haute priorité** 🟠 : {result.HighPriorityMissing.Count}
- **Priorité moyenne** 🟡 : {result.MediumPriorityMissing.Count}
- **Durée d'analyse** : {result.TotalAnalysisTime.TotalMilliseconds:F0}ms

";

            if (result.CriticalMissing.Any())
            {
                report += "## 🔴 CONTENU CRITIQUE MANQUANT\n\n";
                foreach (var anomaly in result.CriticalMissing)
                {
                    report += $"### {anomaly.Message}\n";
                    report += $"- **Contenu attendu** : `{TruncateText(anomaly.OriginalText, 150)}`\n";
                    report += $"- **Action requise** : {anomaly.SuggestedText}\n";
                    if (!string.IsNullOrEmpty(anomaly.Explanation))
                        report += $"- **Explication** : {anomaly.Explanation}\n";
                    report += $"- **Confiance** : {anomaly.ConfidenceScore}%\n\n";
                }
            }

            if (result.HighPriorityMissing.Any())
            {
                report += "## 🟠 CONTENU HAUTE PRIORITÉ MANQUANT\n\n";
                foreach (var anomaly in result.HighPriorityMissing)
                {
                    report += $"- **{anomaly.Message}**\n";
                    report += $"  - Suggéré : {TruncateText(anomaly.SuggestedText, 100)}\n";
                    report += $"  - Confiance : {anomaly.ConfidenceScore}%\n\n";
                }
            }

            if (result.MediumPriorityMissing.Any())
            {
                report += "## 🟡 CONTENU PRIORITÉ MOYENNE MANQUANT\n\n";
                foreach (var anomaly in result.MediumPriorityMissing)
                {
                    report += $"- {anomaly.Message} (Confiance: {anomaly.ConfidenceScore}%)\n";
                }
                report += "\n";
            }

            if (!result.MissingContentAnomalies.Any())
            {
                report += "## ✅ AUCUN CONTENU MANQUANT DÉTECTÉ\n\nTous les éléments attendus du modèle sont présents dans le document d'entrée.\n";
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

    }

    //region Result Classes

    public class MissingContentResult
    {
        public string ModelDocumentPath { get; set; } = string.Empty;
        public string InputDocumentPath { get; set; } = string.Empty;
        public DateTime AnalysisStartTime { get; set; }
        public TimeSpan TotalAnalysisTime { get; set; }
        
        public List<LLMAnomaly> MissingContentAnomalies { get; set; } = new();
        public List<LLMAnomaly> CriticalMissing { get; set; } = new();
        public List<LLMAnomaly> HighPriorityMissing { get; set; } = new();
        public List<LLMAnomaly> MediumPriorityMissing { get; set; } = new();
        
        public string MissingContentReport { get; set; } = string.Empty;
        
        /// <summary>
        /// Indique si l'analyse a détecté des éléments critiques manquants
        /// </summary>
        public bool HasCriticalIssues => CriticalMissing.Any();
        
        /// <summary>
        /// Score de complétude (0-100%) basé sur le contenu manquant
        /// </summary>
        public int CompletenessScore 
        {
            get
            {
                if (!MissingContentAnomalies.Any()) return 100;
                
                var penalty = CriticalMissing.Count * 30 + HighPriorityMissing.Count * 15 + MediumPriorityMissing.Count * 5;
                return Math.Max(0, 100 - penalty);
            }
        }
    }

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
        public int MissingContentCount { get; set; }
        public string DetailedReport { get; set; } = string.Empty;
        public string? QuickRulesSummary { get; set; }
        
        /// <summary>
        /// Nombre d'anomalies standard (hors contenu manquant)
        /// </summary>
        public int StandardAnomaliesCount => DetectedAnomalies.Count - MissingContentCount;
        
        /// <summary>
        /// Indique si du contenu critique est manquant
        /// </summary>
        public bool HasCriticalMissingContent => DetectedAnomalies.Any(a => 
            (a.LLMAnomalyType == LLMAnomalyType.MissingParagraph || a.LLMAnomalyType == LLMAnomalyType.IncompleteStructure) &&
            a.ModelRuleSeverity == ValidationSeverity.Critical);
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

}