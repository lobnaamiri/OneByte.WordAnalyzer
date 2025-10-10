using Microsoft.Extensions.Logging;
using OneByte.WordAnalyzer.Domain;
using System.Text.Json;

namespace OneByte.WordAnalyzer.Services
{
    /// <summary>
    /// Service intelligent qui analyse un document modèle et génère automatiquement 
    /// des règles de validation dynamiques pour détecter toutes les anomalies
    /// </summary>
    public class IntelligentModelAnalyzerService
    {
        private readonly MultiProviderLLMService _multiProviderLLMService;
        private readonly ILogger<IntelligentModelAnalyzerService> _logger;

        public IntelligentModelAnalyzerService(MultiProviderLLMService multiProviderLLMService, ILogger<IntelligentModelAnalyzerService> logger)
        {
            _multiProviderLLMService = multiProviderLLMService;
            _logger = logger;
        }

        /// <summary>
        /// Analyse intelligemment le document modèle et génère des règles dynamiques
        /// </summary>
        public async Task<IntelligentModelRules> AnalyzeModelAndGenerateRulesAsync(string modelText)
        {
            _logger.LogInformation("Début d'analyse intelligente du modèle ({Length} caractères)", modelText.Length);

            try
            {
                // 1. Analyse structurelle du modèle
                var structureAnalysis = await AnalyzeModelStructureAsync(modelText);
                
                // 2. Extraction des patterns et règles
                var extractedRules = await ExtractValidationRulesAsync(modelText, structureAnalysis);
                
                // 3. Génération des règles de détection d'anomalies
                var anomalyRules = await GenerateAnomalyDetectionRulesAsync(modelText, structureAnalysis);

                var intelligentRules = new IntelligentModelRules
                {
                    ModelText = modelText,
                    StructureAnalysis = structureAnalysis,
                    ValidationRules = extractedRules,
                    AnomalyDetectionRules = anomalyRules,
                    GeneratedAt = DateTime.UtcNow
                };

                _logger.LogInformation("Analyse intelligente terminée. {RuleCount} règles générées", 
                    anomalyRules.Count);

                return intelligentRules;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur lors de l'analyse intelligente du modèle");
                throw;
            }
        }

        /// <summary>
        /// Analyse la structure du document modèle
        /// </summary>
        private async Task<ModelStructureAnalysis> AnalyzeModelStructureAsync(string modelText)
        {
            var structurePrompt = $@"ANALYSE STRUCTURELLE COMPLÈTE DE CE DOCUMENT MODÈLE :

{modelText}

Analyse et identifie TOUT dans ce document :

1. STRUCTURE GÉNÉRALE :
- Type de document
- Sections principales
- Ordre des sections

2. PARAGRAPHES OBLIGATOIRES :
- Liste tous les paragraphes/sections qui DOIVENT être présents
- Ordre chronologique
- Contenu attendu de chaque section

3. FORMATAGE DÉTECTÉ :
- Polices utilisées
- Tailles de police
- Styles (gras, souligné)
- Alignements
- Espacement
- Interligne

4. PATTERNS SPÉCIAUX :
- Usage des crochets []
- Champs variables [●], [250000], [sfax], etc.
- Ponctuation spécifique
- Espacement particulier

5. RÈGLES IMPLICITES :
- Comment les dates sont formatées
- Comment les montants sont présentés
- Structure des phrases types

RÉPONDS AU FORMAT JSON :
{{
  ""documentType"": ""[type du document]"",
  ""mandatoryStructure"": [
    {{
      ""order"": 1,
      ""sectionName"": ""[nom section]"",
      ""content"": ""[contenu attendu]"",
      ""isRequired"": true,
      ""keyIndicators"": [""[mots-clés qui identifient cette section]""]
    }}
  ],
  ""formattingRules"": {{
    ""defaultFont"": ""[police par défaut]"",
    ""defaultSize"": [taille],
    ""lineSpacing"": [interligne],
    ""specialFormatting"": [""[règles spéciales]""]
  }},
  ""specialPatterns"": [
    {{
      ""type"": ""[brackets/dates/amounts/etc]"",
      ""pattern"": ""[regex ou description]"",
      ""usage"": ""[comment c'est utilisé]""
    }}
  ]
}}

SOIS TRÈS DÉTAILLÉ ET PRÉCIS !";

            var response = await _multiProviderLLMService.GenerateAsync(structurePrompt);
            return ParseStructureAnalysis(response);
        }

        /// <summary>
        /// Extrait les règles de validation du modèle
        /// </summary>
        private async Task<List<ValidationRule>> ExtractValidationRulesAsync(string modelText, ModelStructureAnalysis structure)
        {
            var extractionPrompt = $@"À partir de cette analyse structurelle :
{JsonSerializer.Serialize(structure, new JsonSerializerOptions { WriteIndented = true })}

Et du document modèle original, génère des RÈGLES DE VALIDATION précises :

RÈGLES À GÉNÉRER :
1. Vérification de présence de CHAQUE section obligatoire
2. Vérification de l'ordre des sections
3. Validation du formatage (espaces, ponctuation)
4. Contrôle des patterns spéciaux (crochets, variables)
5. Vérification de l'interligne et du style

Pour CHAQUE règle, indique :
- Ce qui doit être vérifié
- Comment le détecter
- Quel message d'erreur donner si absent/incorrect

FORMAT :
RÈGLE_START
TYPE: [MissingParagraph|IncompleteStructure|ExtraSpaces|SpecialCharacters|etc]
NAME: [nom de la règle]
DESCRIPTION: [ce qui est vérifié]
DETECTION: [comment détecter le problème]
ERROR_MESSAGE: [message si problème détecté]
SEVERITY: [Low|Medium|High|Critical]
RÈGLE_END

Génère TOUTES les règles nécessaires pour valider complètement un document par rapport à ce modèle !";

            var response = await _multiProviderLLMService.GenerateAsync(extractionPrompt);
            return ParseValidationRules(response);
        }

        /// <summary>
        /// Génère les règles de détection d'anomalies
        /// </summary>
        private async Task<List<AnomalyDetectionRule>> GenerateAnomalyDetectionRulesAsync(string modelText, ModelStructureAnalysis structure)
        {
            var detectionPrompt = $@"GÉNÈRE DES RÈGLES DE DÉTECTION D'ANOMALIES INTELLIGENTES

Modèle de référence :
{modelText}

Structure analysée :
{JsonSerializer.Serialize(structure, new JsonSerializerOptions { WriteIndented = true })}

Crée des règles pour détecter AUTOMATIQUEMENT :

1. PARAGRAPHES MANQUANTS :
- Compare la structure attendue vs structure réelle
- Identifie les sections absentes
- Détecte l'ordre incorrect

2. PROBLÈMES DE FORMATAGE :
- Espaces multiples inappropriés
- Mauvais usage des crochets []
- Interligne incorrect
- Ponctuation mal espacée

3. CONTENU MANQUANT OU INCORRECT :
- Variables non remplies [●]
- Montants mal formatés
- Dates incorrectes

4. STRUCTURE INCOMPLÈTE :
- Sections dans le mauvais ordre
- Éléments obligatoires absents

Pour chaque type d'anomalie, génère un PROMPT SPÉCIALISÉ qui permettra au LLM de détecter ce problème spécifique.

FORMAT :
ANOMALY_RULE_START
TYPE: [MissingParagraph|ExtraSpaces|SpecialCharacters|etc]
NAME: [nom de la règle]
DETECTION_PROMPT: [prompt spécialisé pour détecter cette anomalie]
SEVERITY: [Low|Medium|High|Critical]
ANOMALY_RULE_END

Crée des règles TRÈS PRÉCISES et INTELLIGENTES !";

            var response = await _multiProviderLLMService.GenerateAsync(detectionPrompt);
            return ParseAnomalyDetectionRules(response);
        }

        /// <summary>
        /// Applique les règles intelligentes pour analyser un document
        /// </summary>
        public async Task<List<LLMAnomaly>> AnalyzeDocumentWithIntelligentRulesAsync(string inputText, IntelligentModelRules intelligentRules)
        {
            _logger.LogInformation("Analyse du document avec règles intelligentes ({RuleCount} règles)", 
                intelligentRules.AnomalyDetectionRules.Count);

            var allAnomalies = new List<LLMAnomaly>();

            foreach (var rule in intelligentRules.AnomalyDetectionRules)
            {
                try
                {
                    var prompt = rule.DetectionPrompt.Replace("{INPUT_TEXT}", inputText)
                                                   .Replace("{MODEL_TEXT}", intelligentRules.ModelText);

                    var response = await _multiProviderLLMService.GenerateAsync(prompt);
                    var anomalies = ParseIntelligentAnomalies(response, rule);
                    
                    allAnomalies.AddRange(anomalies);
                    
                    _logger.LogInformation("Règle '{RuleName}' appliquée - {AnomaliesFound} anomalies trouvées", 
                        rule.Name, anomalies.Count);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Erreur lors de l'application de la règle {RuleName}", rule.Name);
                }
            }

            _logger.LogInformation("Analyse intelligente terminée - {TotalAnomalies} anomalies détectées", 
                allAnomalies.Count);

            return allAnomalies;
        }

        #region Parsing Methods

        private ModelStructureAnalysis ParseStructureAnalysis(string response)
        {
            try
            {
                // Extraire le JSON de la réponse
                var jsonStart = response.IndexOf('{');
                var jsonEnd = response.LastIndexOf('}') + 1;
                
                if (jsonStart >= 0 && jsonEnd > jsonStart)
                {
                    var jsonString = response.Substring(jsonStart, jsonEnd - jsonStart);
                    var parsed = JsonSerializer.Deserialize<dynamic>(jsonString);
                    
                    // Conversion vers notre structure
                    return new ModelStructureAnalysis
                    {
                        DocumentType = parsed.GetProperty("documentType").GetString() ?? "Unknown",
                        MandatorySections = ParseMandatorySections(parsed.GetProperty("mandatoryStructure")),
                        FormattingRules = ParseFormattingRules(parsed.GetProperty("formattingRules")),
                        SpecialPatterns = ParseSpecialPatterns(parsed.GetProperty("specialPatterns"))
                    };
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Erreur lors du parsing de l'analyse structurelle, utilisation des valeurs par défaut");
            }

            // Valeurs par défaut en cas d'erreur
            return new ModelStructureAnalysis
            {
                DocumentType = "Document générique",
                MandatorySections = new List<MandatorySection>(),
                FormattingRules = new FormattingRules(),
                SpecialPatterns = new List<SpecialPattern>()
            };
        }

        private List<MandatorySection> ParseMandatorySections(JsonElement mandatoryStructure)
        {
            var sections = new List<MandatorySection>();
            
            if (mandatoryStructure.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in mandatoryStructure.EnumerateArray())
                {
                    sections.Add(new MandatorySection
                    {
                        Order = item.TryGetProperty("order", out var order) ? order.GetInt32() : 0,
                        SectionName = item.TryGetProperty("sectionName", out var name) ? name.GetString() ?? "" : "",
                        Content = item.TryGetProperty("content", out var content) ? content.GetString() ?? "" : "",
                        IsRequired = item.TryGetProperty("isRequired", out var required) ? required.GetBoolean() : true,
                        KeyIndicators = ParseKeyIndicators(item.GetProperty("keyIndicators"))
                    });
                }
            }
            
            return sections;
        }

        private List<string> ParseKeyIndicators(JsonElement keyIndicators)
        {
            var indicators = new List<string>();
            
            if (keyIndicators.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in keyIndicators.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.String)
                    {
                        indicators.Add(item.GetString() ?? "");
                    }
                }
            }
            
            return indicators;
        }

        private FormattingRules ParseFormattingRules(JsonElement formattingRules)
        {
            return new FormattingRules
            {
                DefaultFont = formattingRules.TryGetProperty("defaultFont", out var font) ? font.GetString() : "Calibri",
                DefaultSize = formattingRules.TryGetProperty("defaultSize", out var size) ? size.GetInt32() : 11,
                LineSpacing = formattingRules.TryGetProperty("lineSpacing", out var spacing) ? spacing.GetDouble() : 1.0,
                SpecialFormatting = ParseSpecialFormatting(formattingRules.GetProperty("specialFormatting"))
            };
        }

        private List<string> ParseSpecialFormatting(JsonElement specialFormatting)
        {
            var formatting = new List<string>();
            
            if (specialFormatting.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in specialFormatting.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.String)
                    {
                        formatting.Add(item.GetString() ?? "");
                    }
                }
            }
            
            return formatting;
        }

        private List<SpecialPattern> ParseSpecialPatterns(JsonElement specialPatterns)
        {
            var patterns = new List<SpecialPattern>();
            
            if (specialPatterns.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in specialPatterns.EnumerateArray())
                {
                    patterns.Add(new SpecialPattern
                    {
                        Type = item.TryGetProperty("type", out var type) ? type.GetString() ?? "" : "",
                        Pattern = item.TryGetProperty("pattern", out var pattern) ? pattern.GetString() ?? "" : "",
                        Usage = item.TryGetProperty("usage", out var usage) ? usage.GetString() ?? "" : ""
                    });
                }
            }
            
            return patterns;
        }

        private List<ValidationRule> ParseValidationRules(string response)
        {
            var rules = new List<ValidationRule>();
            var rulePattern = @"RÈGLE_START\s*TYPE:\s*(?<type>[^\n]+)\s*NAME:\s*(?<name>[^\n]+)\s*DESCRIPTION:\s*(?<desc>[^\n]+)\s*DETECTION:\s*(?<detection>[^\n]+)\s*ERROR_MESSAGE:\s*(?<error>[^\n]+)\s*SEVERITY:\s*(?<severity>[^\n]+)\s*RÈGLE_END";
            
            var matches = System.Text.RegularExpressions.Regex.Matches(response, rulePattern, System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Multiline);
            
            foreach (System.Text.RegularExpressions.Match match in matches)
            {
                rules.Add(new ValidationRule
                {
                    Type = match.Groups["type"].Value.Trim(),
                    Name = match.Groups["name"].Value.Trim(),
                    Description = match.Groups["desc"].Value.Trim(),
                    DetectionMethod = match.Groups["detection"].Value.Trim(),
                    ErrorMessage = match.Groups["error"].Value.Trim(),
                    Severity = ParseSeverity(match.Groups["severity"].Value.Trim())
                });
            }
            
            return rules;
        }

        private List<AnomalyDetectionRule> ParseAnomalyDetectionRules(string response)
        {
            var rules = new List<AnomalyDetectionRule>();
            var rulePattern = @"ANOMALY_RULE_START\s*TYPE:\s*(?<type>[^\n]+)\s*NAME:\s*(?<name>[^\n]+)\s*DETECTION_PROMPT:\s*(?<prompt>.*?)\s*SEVERITY:\s*(?<severity>[^\n]+)\s*ANOMALY_RULE_END";
            
            var matches = System.Text.RegularExpressions.Regex.Matches(response, rulePattern, System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Multiline | System.Text.RegularExpressions.RegexOptions.Singleline);
            
            foreach (System.Text.RegularExpressions.Match match in matches)
            {
                rules.Add(new AnomalyDetectionRule
                {
                    Type = ParseAnomalyType(match.Groups["type"].Value.Trim()),
                    Name = match.Groups["name"].Value.Trim(),
                    DetectionPrompt = match.Groups["prompt"].Value.Trim(),
                    Severity = ParseSeverity(match.Groups["severity"].Value.Trim())
                });
            }
            
            return rules;
        }

        private LLMAnomalyType ParseAnomalyType(string typeString)
        {
            if (Enum.TryParse<LLMAnomalyType>(typeString, true, out var type))
                return type;
                
            // Mapping par défaut
            var lower = typeString.ToLowerInvariant();
            if (lower.Contains("missing") || lower.Contains("manquant")) return LLMAnomalyType.MissingParagraph;
            if (lower.Contains("space") || lower.Contains("espace")) return LLMAnomalyType.ExtraSpaces;
            if (lower.Contains("bracket") || lower.Contains("crochet")) return LLMAnomalyType.SpecialCharacters;
            if (lower.Contains("structure")) return LLMAnomalyType.IncompleteStructure;
            
            return LLMAnomalyType.Style;
        }

        private ValidationSeverity ParseSeverity(string severityString)
        {
            if (Enum.TryParse<ValidationSeverity>(severityString, true, out var severity))
                return severity;
                
            return ValidationSeverity.Medium;
        }

        private List<LLMAnomaly> ParseIntelligentAnomalies(string response, AnomalyDetectionRule rule)
        {
            var anomalies = new List<LLMAnomaly>();
            
            // Pattern standard pour les anomalies
            var anomalyPattern = @"ANOMALIE_START\s*TYPE:\s*(?<type>[^\n]+)\s*DESCRIPTION:\s*(?<desc>[^\n]+)\s*ORIGINAL:\s*(?<orig>[^\n]+)\s*SUGGESTION:\s*(?<sugg>[^\n]+)\s*EXPLICATION:\s*(?<expl>[^\n]+)\s*CONFIANCE:\s*(?<conf>\d+)\s*ANOMALIE_END";
            var matches = System.Text.RegularExpressions.Regex.Matches(response, anomalyPattern, System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Multiline);

            foreach (System.Text.RegularExpressions.Match match in matches)
            {
                try
                {
                    var anomaly = new LLMAnomaly
                    {
                        LLMAnomalyType = rule.Type,
                        Message = match.Groups["desc"].Value.Trim(),
                        OriginalText = match.Groups["orig"].Value.Trim(),
                        SuggestedText = match.Groups["sugg"].Value.Trim(),
                        Explanation = match.Groups["expl"].Value.Trim(),
                        ConfidenceScore = int.Parse(match.Groups["conf"].Value.Trim()),
                        ModelRuleSeverity = rule.Severity,
                        ModelRuleDescription = rule.Name
                    };

                    anomalies.Add(anomaly);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Erreur lors du parsing d'une anomalie intelligente");
                }
            }

            return anomalies;
        }

        #endregion
    }

    #region Model Classes

    public class IntelligentModelRules
    {
        public string ModelText { get; set; } = string.Empty;
        public ModelStructureAnalysis StructureAnalysis { get; set; } = new();
        public List<ValidationRule> ValidationRules { get; set; } = new();
        public List<AnomalyDetectionRule> AnomalyDetectionRules { get; set; } = new();
        public DateTime GeneratedAt { get; set; }
    }

    public class ModelStructureAnalysis
    {
        public string DocumentType { get; set; } = string.Empty;
        public List<MandatorySection> MandatorySections { get; set; } = new();
        public FormattingRules FormattingRules { get; set; } = new();
        public List<SpecialPattern> SpecialPatterns { get; set; } = new();
    }

    public class MandatorySection
    {
        public int Order { get; set; }
        public string SectionName { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        public bool IsRequired { get; set; } = true;
        public List<string> KeyIndicators { get; set; } = new();
    }

    public class FormattingRules
    {
        public string? DefaultFont { get; set; }
        public int? DefaultSize { get; set; }
        public double? LineSpacing { get; set; }
        public List<string> SpecialFormatting { get; set; } = new();
    }

    public class SpecialPattern
    {
        public string Type { get; set; } = string.Empty;
        public string Pattern { get; set; } = string.Empty;
        public string Usage { get; set; } = string.Empty;
    }

    public class ValidationRule
    {
        public string Type { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string DetectionMethod { get; set; } = string.Empty;
        public string ErrorMessage { get; set; } = string.Empty;
        public ValidationSeverity Severity { get; set; }
    }

    public class AnomalyDetectionRule
    {
        public LLMAnomalyType Type { get; set; }
        public string Name { get; set; } = string.Empty;
        public string DetectionPrompt { get; set; } = string.Empty;
        public ValidationSeverity Severity { get; set; }
    }

    #endregion
}