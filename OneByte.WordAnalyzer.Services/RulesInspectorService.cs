using Microsoft.Extensions.Logging;
using OneByte.WordAnalyzer.Domain;
using System.Text.Json;

namespace OneByte.WordAnalyzer.Services
{
    /// <summary>
    /// Service pour inspecter et visualiser les règles générées dynamiquement par Groq
    /// </summary>
    public class RulesInspectorService
    {
        private readonly ILogger<RulesInspectorService> _logger;

        public RulesInspectorService(ILogger<RulesInspectorService> logger)
        {
            _logger = logger;
        }

        /// <summary>
        /// Génère un rapport détaillé des règles créées depuis le modèle
        /// </summary>
        public RulesInspectionReport InspectRules(IntelligentModelRules rules)
        {
            _logger.LogInformation("Inspection des règles générées par Groq");

            var report = new RulesInspectionReport
            {
                InspectionDate = DateTime.UtcNow,
                ModelHash = GetModelHash(rules.ModelText),
                RulesGeneratedAt = rules.GeneratedAt,
                TotalRulesCount = rules.AnomalyDetectionRules.Count
            };

            // 1. Analyse de la structure détectée
            report.StructureAnalysisReport = AnalyzeDetectedStructure(rules.StructureAnalysis);

            // 2. Classification des règles par type
            report.RulesByType = ClassifyRulesByType(rules.AnomalyDetectionRules);

            // 3. Règles par sévérité
            report.RulesBySeverity = ClassifyRulesBySeverity(rules.AnomalyDetectionRules);

            // 4. Détail des règles importantes
            report.CriticalRulesDetails = GetCriticalRulesDetails(rules.AnomalyDetectionRules);

            // 5. Analyse des patterns spéciaux
            report.SpecialPatternsReport = AnalyzeSpecialPatterns(rules.StructureAnalysis);

            // 6. Génération du rapport texte
            report.DetailedTextReport = GenerateDetailedTextReport(report, rules);

            _logger.LogInformation("Inspection terminée - {TotalRules} règles analysées", report.TotalRulesCount);

            return report;
        }

        /// <summary>
        /// Affiche un résumé des règles dans les logs pour debug
        /// </summary>
        public void LogRulesSummary(IntelligentModelRules rules)
        {
            _logger.LogInformation("=== RÈGLES GÉNÉRÉES PAR GROQ ===");
            _logger.LogInformation("Document type: {DocumentType}", rules.StructureAnalysis?.DocumentType ?? "Non défini");
            _logger.LogInformation("Sections obligatoires: {SectionCount}", rules.StructureAnalysis?.MandatorySections?.Count ?? 0);
            _logger.LogInformation("Règles d'anomalies: {RuleCount}", rules.AnomalyDetectionRules.Count);

            if (rules.AnomalyDetectionRules.Any())
            {
                _logger.LogInformation("--- DÉTAIL DES RÈGLES ---");
                foreach (var rule in rules.AnomalyDetectionRules.Take(10)) // Top 10 pour éviter de polluer les logs
                {
                    _logger.LogInformation("â¢ {RuleName} ({Type}) - Sévérité: {Severity}", 
                        rule.Name, rule.Type, rule.Severity);
                    // _logger.LogInformation("  Description: {Description}", rule.Description ?? "Aucune description");
                }

                if (rules.AnomalyDetectionRules.Count > 10)
                {
                    _logger.LogInformation("... et {Additional} autres règles", rules.AnomalyDetectionRules.Count - 10);
                }
            }

            // Patterns spéciaux détectés
            if (rules.StructureAnalysis?.SpecialPatterns?.Any() == true)
            {
                _logger.LogInformation("--- PATTERNS SPÉCIAUX DÉTECTÉS ---");
                foreach (var pattern in rules.StructureAnalysis.SpecialPatterns)
                {
                    _logger.LogInformation("• {PatternType}: {Pattern} - {Usage}", 
                        pattern.Type, pattern.Pattern, pattern.Usage);
                }
            }
        }

        /// <summary>
        /// Compare deux ensembles de règles pour voir les différences
        /// </summary>
        public RulesComparisonReport CompareRules(IntelligentModelRules oldRules, IntelligentModelRules newRules)
        {
            var comparison = new RulesComparisonReport
            {
                ComparisonDate = DateTime.UtcNow,
                OldRulesCount = oldRules.AnomalyDetectionRules.Count,
                NewRulesCount = newRules.AnomalyDetectionRules.Count
            };

            // Règles ajoutées
            comparison.AddedRules = newRules.AnomalyDetectionRules
                .Where(newRule => !oldRules.AnomalyDetectionRules.Any(oldRule => 
                    oldRule.Name.Equals(newRule.Name, StringComparison.OrdinalIgnoreCase)))
                .ToList();

            // Règles supprimées
            comparison.RemovedRules = oldRules.AnomalyDetectionRules
                .Where(oldRule => !newRules.AnomalyDetectionRules.Any(newRule => 
                    newRule.Name.Equals(oldRule.Name, StringComparison.OrdinalIgnoreCase)))
                .ToList();

            // Règles modifiées (même nom mais détection différente)
            comparison.ModifiedRules = newRules.AnomalyDetectionRules
                .Where(newRule => oldRules.AnomalyDetectionRules.Any(oldRule => 
                    oldRule.Name.Equals(newRule.Name, StringComparison.OrdinalIgnoreCase) && 
                    !oldRule.DetectionPrompt.Equals(newRule.DetectionPrompt)))
                .ToList();

            comparison.HasChanges = comparison.AddedRules.Any() || comparison.RemovedRules.Any() || comparison.ModifiedRules.Any();

            _logger.LogInformation("Comparaison règles: {Added} ajoutées, {Removed} supprimées, {Modified} modifiées",
                comparison.AddedRules.Count, comparison.RemovedRules.Count, comparison.ModifiedRules.Count);

            return comparison;
        }

        /// <summary>
        /// Exporte les règles au format JSON pour inspection externe
        /// </summary>
        public async Task ExportRulesToJsonAsync(IntelligentModelRules rules, string filePath)
        {
            var exportData = new
            {
                ExportDate = DateTime.UtcNow,
                ModelHash = GetModelHash(rules.ModelText),
                DocumentType = rules.StructureAnalysis?.DocumentType,
                StructureAnalysis = rules.StructureAnalysis,
                ValidationRules = rules.ValidationRules,
                AnomalyDetectionRules = rules.AnomalyDetectionRules.Select(r => new
                {
                    r.Name,
                    // Description = r.Description ?? "Aucune description",
                    Type = r.Type.ToString(),
                    Severity = r.Severity.ToString(),
                    r.DetectionPrompt
                }),
                Statistics = new
                {
                    TotalRules = rules.AnomalyDetectionRules.Count,
                    RulesBySeverity = rules.AnomalyDetectionRules.GroupBy(r => r.Severity)
                        .ToDictionary(g => g.Key.ToString(), g => g.Count()),
                    RulesByType = rules.AnomalyDetectionRules.GroupBy(r => r.Type)
                        .ToDictionary(g => g.Key.ToString(), g => g.Count())
                }
            };

            var json = JsonSerializer.Serialize(exportData, new JsonSerializerOptions 
            { 
                WriteIndented = true,
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            });

            await File.WriteAllTextAsync(filePath, json);
            _logger.LogInformation("Règles exportées vers: {FilePath}", filePath);
        }

        #region Private Methods

        private string AnalyzeDetectedStructure(ModelStructureAnalysis? structure)
        {
            if (structure == null) return "Structure non analysée";

            var report = $@"STRUCTURE DÉTECTÉE PAR GROQ:
• Type de document: {structure.DocumentType}
• Sections obligatoires: {structure.MandatorySections?.Count ?? 0}
• Règles de formatage: {(structure.FormattingRules != null ? "Détectées" : "Non détectées")}
• Patterns spéciaux: {structure.SpecialPatterns?.Count ?? 0}

SECTIONS OBLIGATOIRES:";

            if (structure.MandatorySections?.Any() == true)
            {
                foreach (var section in structure.MandatorySections)
                {
                    report += $"\n  {section.Order}. {section.SectionName}";
                    if (section.IsRequired) report += " (OBLIGATOIRE)";
                }
            }
            else
            {
                report += "\n  Aucune section obligatoire détectée";
            }

            return report;
        }

        private Dictionary<string, int> ClassifyRulesByType(List<AnomalyDetectionRule> rules)
        {
            return rules.GroupBy(r => r.Type.ToString())
                       .ToDictionary(g => g.Key, g => g.Count());
        }

        private Dictionary<string, int> ClassifyRulesBySeverity(List<AnomalyDetectionRule> rules)
        {
            return rules.GroupBy(r => r.Severity.ToString())
                       .ToDictionary(g => g.Key, g => g.Count());
        }

        private List<RuleDetail> GetCriticalRulesDetails(List<AnomalyDetectionRule> rules)
        {
            return rules.Where(r => r.Severity == ValidationSeverity.Critical)
                       .Select(r => new RuleDetail
                       {
                           Name = r.Name,
                           Description = "Règle générée par Groq", // r.Description ?? "Aucune description",
                           Type = r.Type.ToString(),
                           DetectionMethod = r.DetectionPrompt.Length > 200 
                               ? r.DetectionPrompt.Substring(0, 200) + "..." 
                               : r.DetectionPrompt
                       })
                       .ToList();
        }

        private string AnalyzeSpecialPatterns(ModelStructureAnalysis? structure)
        {
            if (structure?.SpecialPatterns?.Any() != true)
                return "Aucun pattern spécial détecté";

            var report = "PATTERNS SPÉCIAUX DÉTECTÉS PAR GROQ:\n";
            
            foreach (var pattern in structure.SpecialPatterns)
            {
                report += $"• {pattern.Type}: {pattern.Pattern}\n";
                report += $"  Usage: {pattern.Usage}\n";
            }

            return report;
        }

        private string GenerateDetailedTextReport(RulesInspectionReport report, IntelligentModelRules rules)
        {
            return $@"# RAPPORT D'INSPECTION DES RÈGLES GROQ

## 📊 Résumé
- **Date d'inspection**: {report.InspectionDate:yyyy-MM-dd HH:mm:ss}
- **Règles générées le**: {report.RulesGeneratedAt:yyyy-MM-dd HH:mm:ss}
- **Total des règles**: {report.TotalRulesCount}

## 🏗️ Structure détectée
{report.StructureAnalysisReport}

## 📋 Classification des règles

### Par type:
{string.Join("\n", report.RulesByType.Select(kvp => $"• {kvp.Key}: {kvp.Value} règles"))}

### Par sévérité:
{string.Join("\n", report.RulesBySeverity.Select(kvp => $"• {kvp.Key}: {kvp.Value} règles"))}

## 🔴 Règles critiques
{(report.CriticalRulesDetails.Any() 
    ? string.Join("\n", report.CriticalRulesDetails.Select(r => $"• **{r.Name}**: {r.Description}"))
    : "Aucune règle critique détectée")}

## 🔍 Patterns spéciaux
{report.SpecialPatternsReport}

---
*Rapport généré automatiquement par RulesInspectorService*";
        }

        private string GetModelHash(string modelText)
        {
            using var sha256 = System.Security.Cryptography.SHA256.Create();
            var hashBytes = sha256.ComputeHash(System.Text.Encoding.UTF8.GetBytes(modelText));
            return Convert.ToBase64String(hashBytes)[..16];
        }

        #endregion
    }

    #region Supporting Models

    public class RulesInspectionReport
    {
        public DateTime InspectionDate { get; set; }
        public string ModelHash { get; set; } = string.Empty;
        public DateTime RulesGeneratedAt { get; set; }
        public int TotalRulesCount { get; set; }
        
        public string StructureAnalysisReport { get; set; } = string.Empty;
        public Dictionary<string, int> RulesByType { get; set; } = new();
        public Dictionary<string, int> RulesBySeverity { get; set; } = new();
        public List<RuleDetail> CriticalRulesDetails { get; set; } = new();
        public string SpecialPatternsReport { get; set; } = string.Empty;
        public string DetailedTextReport { get; set; } = string.Empty;
    }

    public class RuleDetail
    {
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public string DetectionMethod { get; set; } = string.Empty;
    }

    public class RulesComparisonReport
    {
        public DateTime ComparisonDate { get; set; }
        public int OldRulesCount { get; set; }
        public int NewRulesCount { get; set; }
        public List<AnomalyDetectionRule> AddedRules { get; set; } = new();
        public List<AnomalyDetectionRule> RemovedRules { get; set; } = new();
        public List<AnomalyDetectionRule> ModifiedRules { get; set; } = new();
        public bool HasChanges { get; set; }
    }

    #endregion
}