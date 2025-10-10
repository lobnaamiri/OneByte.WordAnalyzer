using Microsoft.Extensions.Logging;
using OneByte.WordAnalyzer.Domain;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace OneByte.WordAnalyzer.Services
{
    /// <summary>
    /// Service qui génère automatiquement des règles d'analyse à partir d'un document modèle
    /// </summary>
    public class ModelRuleGeneratorService
    {
        private readonly DocumentAnalyzer _documentAnalyzer;
        private readonly LLMAnalysisService _llmService;
        private readonly ILogger<ModelRuleGeneratorService> _logger;

        public ModelRuleGeneratorService(
            DocumentAnalyzer documentAnalyzer,
            LLMAnalysisService llmService,
            ILogger<ModelRuleGeneratorService> logger)
        {
            _documentAnalyzer = documentAnalyzer;
            _llmService = llmService;
            _logger = logger;
        }

        /// <summary>
        /// Génère des règles à partir d'un document modèle de référence
        /// </summary>
        public async Task<GeneratedModelRules> GenerateRulesFromModelAsync(string modelDocumentPath)
        {
            try
            {
                _logger.LogInformation("Génération de règles à partir du modèle: {ModelPath}", modelDocumentPath);

                // 1. Analyser le document modèle pour extraire sa structure
                var modelAnalysis = await AnalyzeModelDocumentAsync(modelDocumentPath);

                // 2. Générer les règles de formatage automatiquement
                var formattingRules = await GenerateFormattingRulesAsync(modelAnalysis);

                // 3. Générer les règles LLM pour la vérification textuelle
                var llmRules = await GenerateLLMRulesAsync(modelAnalysis);

                var result = new GeneratedModelRules
                {
                    ModelDocumentPath = modelDocumentPath,
                    DocumentAnalysisRules = formattingRules,
                    LLMValidationRules = llmRules,
                    GeneratedAt = DateTime.UtcNow
                };

                _logger.LogInformation("Règles générées avec succès. Règles de formatage: {FormattingCount}, Règles LLM: {LLMCount}", 
                    formattingRules.TextRules.Count, llmRules.ValidationPatterns.Count);

                return result;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur lors de la génération des règles à partir du modèle: {ModelPath}", modelDocumentPath);
                throw;
            }
        }

        /// <summary>
        /// Analyse le document modèle pour extraire sa structure et ses caractéristiques
        /// </summary>
        private async Task<ModelDocumentAnalysis> AnalyzeModelDocumentAsync(string modelPath)
        {
            // Analyser le document avec l'analyseur existant
            var rules = new DocumentAnalysisRules(); // Règles vides pour l'analyse initiale
            var analysisResult = await _documentAnalyzer.AnalyzeDocumentAsync(modelPath, rules);

            // Extraire les caractéristiques du modèle
            var analysis = new ModelDocumentAnalysis
            {
                OriginalAnalysis = analysisResult,
                ExtractedPatterns = await ExtractTextPatternsAsync(modelPath),
                FormattingCharacteristics = ExtractFormattingCharacteristics(analysisResult),
                SpacingPatterns = await ExtractSpacingPatternsAsync(modelPath)
            };

            return analysis;
        }

        /// <summary>
        /// Génère les règles de formatage basées sur l'analyse du modèle
        /// </summary>
        private async Task<DocumentAnalysisRules> GenerateFormattingRulesAsync(ModelDocumentAnalysis modelAnalysis)
        {
            var rules = new DocumentAnalysisRules();

            // Extraire les valeurs par défaut du modèle
            if (modelAnalysis.FormattingCharacteristics.DefaultFont != null)
            {
                rules.Defaults.FontName = modelAnalysis.FormattingCharacteristics.DefaultFont;
            }

            if (modelAnalysis.FormattingCharacteristics.DefaultFontSize.HasValue)
            {
                rules.Defaults.FontSizePt = modelAnalysis.FormattingCharacteristics.DefaultFontSize.Value;
            }

            if (modelAnalysis.FormattingCharacteristics.DefaultLineSpacing.HasValue)
            {
                rules.Defaults.LineSpacing = modelAnalysis.FormattingCharacteristics.DefaultLineSpacing.Value;
            }

            // Générer des règles pour les patterns de texte identifiés
            foreach (var pattern in modelAnalysis.ExtractedPatterns)
            {
                var textRule = new TextRule
                {
                    Match = new MatchCriteria
                    {
                        Regex = pattern.RegexPattern,
                        Flags = new MatchFlags
                        {
                            IgnoreCase = pattern.CaseInsensitive,
                            NormalizeWs = pattern.NormalizeWhitespace
                        }
                    },
                    Properties = new TextRuleProperties
                    {
                        FontName = pattern.ExpectedFont,
                        FontSizePt = pattern.ExpectedFontSize,
                        Bold = pattern.ExpectedBold,
                        Underline = pattern.ExpectedUnderline,
                        Align = pattern.ExpectedAlignment
                    }
                };

                rules.TextRules.Add(textRule);
            }

            return rules;
        }

        /// <summary>
        /// Génère les règles LLM pour la validation textuelle
        /// </summary>
        private async Task<LLMValidationRules> GenerateLLMRulesAsync(ModelDocumentAnalysis modelAnalysis)
        {
            var llmRules = new LLMValidationRules();

            // Générer des règles de validation d'espacement
            if (modelAnalysis.SpacingPatterns.Any())
            {
                llmRules.ValidationPatterns.Add(new LLMValidationPattern
                {
                    Type = LLMAnomalyType.ExtraSpaces,
                    Description = "Vérification des espaces multiples et inutiles",
                    ValidationPrompt = GenerateSpacingValidationPrompt(modelAnalysis.SpacingPatterns),
                    Severity = ValidationSeverity.Medium
                });
            }

            // Générer des règles de validation d'interligne
            if (modelAnalysis.FormattingCharacteristics.DefaultLineSpacing.HasValue)
            {
                llmRules.ValidationPatterns.Add(new LLMValidationPattern
                {
                    Type = LLMAnomalyType.LineSpacing,
                    Description = "Vérification de la cohérence d'interligne",
                    ValidationPrompt = GenerateLineSpacingValidationPrompt(modelAnalysis.FormattingCharacteristics.DefaultLineSpacing.Value),
                    Severity = ValidationSeverity.High
                });
            }

            // Générer des règles pour les caractères spéciaux (crochets, etc.)
            var specialCharPatterns = modelAnalysis.ExtractedPatterns.Where(p => p.ContainsSpecialCharacters).ToList();
            if (specialCharPatterns.Any())
            {
                llmRules.ValidationPatterns.Add(new LLMValidationPattern
                {
                    Type = LLMAnomalyType.SpecialCharacters,
                    Description = "Vérification de l'utilisation correcte des caractères spéciaux",
                    ValidationPrompt = GenerateSpecialCharactersValidationPrompt(specialCharPatterns),
                    Severity = ValidationSeverity.Medium
                });
            }

            return llmRules;
        }

        /// <summary>
        /// Extrait les patterns de texte du document modèle
        /// </summary>
        private async Task<List<TextPattern>> ExtractTextPatternsAsync(string modelPath)
        {
            var patterns = new List<TextPattern>();

            // Utiliser le LLM pour identifier les patterns dans le document
            var extractionPrompt = @"Analyse ce document et identifie les patterns de formatage récurrents.
Pour chaque pattern identifié, note :
- Le type de texte (titre, sous-titre, paragraphe normal, etc.)
- Le formatage attendu (police, taille, gras, alignement, etc.)
- Les règles d'espacement
- L'utilisation de caractères spéciaux comme les crochets []

Réponds au format:
PATTERN_START
TYPE: [type du texte]
REGEX: [expression régulière pour matcher ce type]
FONT: [police attendue]
SIZE: [taille attendue]
BOLD: [true/false]
UNDERLINE: [true/false]
ALIGN: [alignement]
SPECIAL_CHARS: [true/false si contient des caractères spéciaux]
PATTERN_END";

            // Lire le contenu du document pour l'analyse
            var documentText = await ReadDocumentTextAsync(modelPath);
            var response = await _llmService.AnalyzeTextAsync($"{extractionPrompt}\n\nDOCUMENT:\n{documentText}");

            // Parser la réponse pour extraire les patterns
            patterns = ParsePatternsFromLLMResponse(response.FirstOrDefault()?.SuggestedText ?? "");

            return patterns;
        }

        /// <summary>
        /// Extrait les caractéristiques de formatage du document
        /// </summary>
        private FormattingCharacteristics ExtractFormattingCharacteristics(DocumentAnalysis analysis)
        {
            var characteristics = new FormattingCharacteristics();

            // Analyser les anomalies pour déduire les caractéristiques du modèle
            var fontAnomalies = analysis.Anomalies.Where(a => a.Type == "font").ToList();
            var sizeAnomalies = analysis.Anomalies.Where(a => a.Type == "size").ToList();
            var lineSpacingAnomalies = analysis.Anomalies.Where(a => a.Type == "lineSpacing").ToList();

            // Si pas d'anomalies, les valeurs actuelles sont probablement les bonnes
            if (!fontAnomalies.Any())
            {
                // Déduire la police par défaut
                characteristics.DefaultFont = "Calibri"; // Valeur par défaut, pourrait être extraite autrement
            }

            return characteristics;
        }

        /// <summary>
        /// Extrait les patterns d'espacement du document
        /// </summary>
        private async Task<List<SpacingPattern>> ExtractSpacingPatternsAsync(string modelPath)
        {
            var patterns = new List<SpacingPattern>();

            var spacingPrompt = @"Analyse l'espacement dans ce document et identifie les patterns d'espacement.
Cherche particulièrement :
- Les espaces multiples inutiles
- L'espacement avant et après la ponctuation
- Les retours à la ligne et leur cohérence
- L'utilisation d'espaces autour des crochets [] et autres caractères spéciaux

Pour chaque pattern identifié :
SPACING_PATTERN_START
TYPE: [MultipleSpaces|PunctuationSpacing|LineBreaks|SpecialCharSpacing]
DESCRIPTION: [description du pattern]
CORRECT_EXAMPLE: [exemple correct]
INCORRECT_EXAMPLE: [exemple incorrect]
SPACING_PATTERN_END";

            var documentText = await ReadDocumentTextAsync(modelPath);
            var response = await _llmService.AnalyzeTextAsync($"{spacingPrompt}\n\nDOCUMENT:\n{documentText}");

            // Parser la réponse pour extraire les patterns d'espacement
            patterns = ParseSpacingPatternsFromLLMResponse(response.FirstOrDefault()?.SuggestedText ?? "");

            return patterns;
        }

        /// <summary>
        /// Génère un prompt de validation pour l'espacement
        /// </summary>
        private string GenerateSpacingValidationPrompt(List<SpacingPattern> patterns)
        {
            var rules = string.Join("\n", patterns.Select(p => $"- {p.Description}: Correct='{p.CorrectExample}', Incorrect='{p.IncorrectExample}'"));

            return $@"Vérifie l'espacement dans ce texte selon ces règles :
{rules}

Pour chaque problème d'espacement trouvé :
ANOMALIE_START
TYPE: ExtraSpaces
DESCRIPTION: [description du problème]
ORIGINAL: [texte avec problème d'espacement]
SUGGESTION: [texte corrigé]
EXPLICATION: [pourquoi c'est incorrect]
CONFIANCE: [0-100]
ANOMALIE_END

Texte à analyser :";
        }

        /// <summary>
        /// Génère un prompt de validation pour l'interligne
        /// </summary>
        private string GenerateLineSpacingValidationPrompt(double expectedLineSpacing)
        {
            return $@"Vérifie la cohérence d'interligne dans ce texte. L'interligne attendu est {expectedLineSpacing}.
Cherche les incohérences dans l'espacement entre les paragraphes et les lignes.

Pour chaque problème d'interligne :
ANOMALIE_START
TYPE: LineSpacing
DESCRIPTION: [description du problème d'interligne]
ORIGINAL: [section avec problème d'interligne]
SUGGESTION: [correction suggérée]
EXPLICATION: [pourquoi l'interligne est incorrect]
CONFIANCE: [0-100]
ANOMALIE_END

Texte à analyser :";
        }

        /// <summary>
        /// Génère un prompt de validation pour les caractères spéciaux
        /// </summary>
        private string GenerateSpecialCharactersValidationPrompt(List<TextPattern> patterns)
        {
            var examples = string.Join("\n", patterns.Select(p => $"- Pattern: {p.RegexPattern}"));

            return $@"Vérifie l'utilisation correcte des caractères spéciaux (crochets [], parenthèses, etc.) selon ces patterns :
{examples}

Cherche particulièrement :
- L'espacement incorrect autour des crochets []
- L'utilisation incohérente des caractères spéciaux
- Les erreurs de formatage liées aux caractères spéciaux

Pour chaque problème :
ANOMALIE_START
TYPE: SpecialCharacters
DESCRIPTION: [description du problème]
ORIGINAL: [texte avec caractères mal utilisés]
SUGGESTION: [correction suggérée]
EXPLICATION: [pourquoi c'est incorrect]
CONFIANCE: [0-100]
ANOMALIE_END

Texte à analyser :";
        }

        /// <summary>
        /// Lit le contenu textuel d'un document
        /// </summary>
        private async Task<string> ReadDocumentTextAsync(string documentPath)
        {
            // Cette méthode devrait utiliser la même logique que DocumentAnalyzer
            // pour extraire le texte du document Word
            // Pour l'instant, placeholder
            return await Task.FromResult("Document content placeholder");
        }

        /// <summary>
        /// Parse les patterns extraits de la réponse LLM
        /// </summary>
        private List<TextPattern> ParsePatternsFromLLMResponse(string response)
        {
            var patterns = new List<TextPattern>();

            var patternRegex = @"PATTERN_START\s*TYPE:\s*(?<type>[^\n]+)\s*REGEX:\s*(?<regex>[^\n]+)\s*FONT:\s*(?<font>[^\n]+)\s*SIZE:\s*(?<size>[^\n]+)\s*BOLD:\s*(?<bold>[^\n]+)\s*UNDERLINE:\s*(?<underline>[^\n]+)\s*ALIGN:\s*(?<align>[^\n]+)\s*SPECIAL_CHARS:\s*(?<special>[^\n]+)\s*PATTERN_END";
            var matches = Regex.Matches(response, patternRegex, RegexOptions.IgnoreCase | RegexOptions.Multiline);

            foreach (Match match in matches)
            {
                try
                {
                    var pattern = new TextPattern
                    {
                        Type = match.Groups["type"].Value.Trim(),
                        RegexPattern = match.Groups["regex"].Value.Trim(),
                        ExpectedFont = match.Groups["font"].Value.Trim(),
                        ExpectedFontSize = int.TryParse(match.Groups["size"].Value.Trim(), out var size) ? size : null,
                        ExpectedBold = bool.TryParse(match.Groups["bold"].Value.Trim(), out var bold) ? bold : null,
                        ExpectedUnderline = bool.TryParse(match.Groups["underline"].Value.Trim(), out var underline) ? underline : null,
                        ExpectedAlignment = match.Groups["align"].Value.Trim(),
                        ContainsSpecialCharacters = bool.TryParse(match.Groups["special"].Value.Trim(), out var special) && special
                    };

                    patterns.Add(pattern);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Erreur lors du parsing d'un pattern: {Match}", match.Value);
                }
            }

            return patterns;
        }

        /// <summary>
        /// Parse les patterns d'espacement de la réponse LLM
        /// </summary>
        private List<SpacingPattern> ParseSpacingPatternsFromLLMResponse(string response)
        {
            var patterns = new List<SpacingPattern>();

            var spacingRegex = @"SPACING_PATTERN_START\s*TYPE:\s*(?<type>[^\n]+)\s*DESCRIPTION:\s*(?<desc>[^\n]+)\s*CORRECT_EXAMPLE:\s*(?<correct>[^\n]+)\s*INCORRECT_EXAMPLE:\s*(?<incorrect>[^\n]+)\s*SPACING_PATTERN_END";
            var matches = Regex.Matches(response, spacingRegex, RegexOptions.IgnoreCase | RegexOptions.Multiline);

            foreach (Match match in matches)
            {
                try
                {
                    var pattern = new SpacingPattern
                    {
                        Type = match.Groups["type"].Value.Trim(),
                        Description = match.Groups["desc"].Value.Trim(),
                        CorrectExample = match.Groups["correct"].Value.Trim(),
                        IncorrectExample = match.Groups["incorrect"].Value.Trim()
                    };

                    patterns.Add(pattern);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Erreur lors du parsing d'un pattern d'espacement: {Match}", match.Value);
                }
            }

            return patterns;
        }
    }

    #region Models pour la génération de règles

    public class GeneratedModelRules
    {
        public string ModelDocumentPath { get; set; } = string.Empty;
        public DocumentAnalysisRules DocumentAnalysisRules { get; set; } = new();
        public LLMValidationRules LLMValidationRules { get; set; } = new();
        public DateTime GeneratedAt { get; set; }
    }

    public class ModelDocumentAnalysis
    {
        public DocumentAnalysis OriginalAnalysis { get; set; } = new();
        public List<TextPattern> ExtractedPatterns { get; set; } = new();
        public FormattingCharacteristics FormattingCharacteristics { get; set; } = new();
        public List<SpacingPattern> SpacingPatterns { get; set; } = new();
    }

    public class TextPattern
    {
        public string Type { get; set; } = string.Empty;
        public string RegexPattern { get; set; } = string.Empty;
        public string? ExpectedFont { get; set; }
        public int? ExpectedFontSize { get; set; }
        public bool? ExpectedBold { get; set; }
        public bool? ExpectedUnderline { get; set; }
        public string? ExpectedAlignment { get; set; }
        public bool ContainsSpecialCharacters { get; set; }
        public bool CaseInsensitive { get; set; } = true;
        public bool NormalizeWhitespace { get; set; } = true;
    }

    public class FormattingCharacteristics
    {
        public string? DefaultFont { get; set; }
        public int? DefaultFontSize { get; set; }
        public double? DefaultLineSpacing { get; set; }
        public List<string> UsedFonts { get; set; } = new();
        public List<int> UsedFontSizes { get; set; } = new();
        public List<double> UsedLineSpacings { get; set; } = new();
    }

    public class SpacingPattern
    {
        public string Type { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string CorrectExample { get; set; } = string.Empty;
        public string IncorrectExample { get; set; } = string.Empty;
    }

    public class LLMValidationRules
    {
        public List<LLMValidationPattern> ValidationPatterns { get; set; } = new();
    }

    public class LLMValidationPattern
    {
        public LLMAnomalyType Type { get; set; }
        public string Description { get; set; } = string.Empty;
        public string ValidationPrompt { get; set; } = string.Empty;
        public ValidationSeverity Severity { get; set; }
    }

    #endregion
}
