using Microsoft.Extensions.Logging;
using OneByte.WordAnalyzer.Domain;
using System.Text.RegularExpressions;

namespace OneByte.WordAnalyzer.Services
{
    /// <summary>
    /// Service spécialisé pour détecter les paragraphes, sections et contenus manquants
    /// par comparaison structurelle entre un modèle et un document d'entrée
    /// </summary>
    public class MissingContentDetectorService
    {
        private readonly MultiProviderLLMService _llmService;
        private readonly ILogger<MissingContentDetectorService> _logger;

        public MissingContentDetectorService(
            MultiProviderLLMService llmService,
            ILogger<MissingContentDetectorService> logger)
        {
            _llmService = llmService;
            _logger = logger;
        }

        /// <summary>
        /// Détecte tous les contenus manquants par comparaison intelligente
        /// </summary>
        public async Task<List<LLMAnomaly>> DetectMissingContentAsync(string modelText, string inputText)
        {
            _logger.LogInformation("Début de détection des contenus manquants...");
            
            var allAnomalies = new List<LLMAnomaly>();

            try
            {
                // 1. Analyse structurelle pour identifier les sections attendues
                var modelStructure = await AnalyzeModelStructureAsync(modelText);
                var inputStructure = await AnalyzeInputStructureAsync(inputText);

                // 2. Comparaison directe LLM pour détecter les manques
                var directComparisonAnomalies = await PerformDirectComparisonAsync(modelText, inputText);
                allAnomalies.AddRange(directComparisonAnomalies);

                // 3. Détection par patterns structurels
                var structuralAnomalies = await DetectStructuralMissingContentAsync(modelStructure, inputStructure, modelText, inputText);
                allAnomalies.AddRange(structuralAnomalies);

                // 4. Vérification des sections critiques
                var criticalAnomalies = await DetectMissingCriticalSectionsAsync(modelText, inputText);
                allAnomalies.AddRange(criticalAnomalies);

                _logger.LogInformation("Détection terminée - {AnomaliesCount} contenus manquants détectés", allAnomalies.Count);
                
                return allAnomalies;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur lors de la détection des contenus manquants");
                return allAnomalies;
            }
        }

        /// <summary>
        /// Comparaison directe et intelligente via LLM
        /// </summary>
        private async Task<List<LLMAnomaly>> PerformDirectComparisonAsync(string modelText, string inputText)
        {
            var comparisonPrompt = $@"COMPARAISON STRUCTURELLE PRÉCISE

DOCUMENT MODÈLE (ce qui DOIT être présent) :
{modelText}

DOCUMENT À VÉRIFIER :
{inputText}

MISSION : Trouve TOUS les éléments manquants dans le document à vérifier par rapport au modèle.

Cherche spécifiquement :
1. PARAGRAPHES ENTIERS absents
2. PHRASES importantes manquantes  
3. SECTIONS obligatoires non présentes
4. ÉLÉMENTS STRUCTURELS manquants (titres, sous-sections, etc.)
5. CONTENU ATTENDU absent

Pour CHAQUE élément manquant :
ANOMALIE_START
TYPE: MissingParagraph
DESCRIPTION: [Ce qui manque exactement]
ORIGINAL: [Texte manquant du modèle] 
SUGGESTION: [Où/comment l'ajouter]
EXPLICATION: [Pourquoi c'est important]
CONFIANCE: [80-95]
POSITION: [Où ça devrait être dans le document]
ANOMALIE_END

Si RIEN ne manque : AUCUN_MANQUE

SOIS TRÈS PRÉCIS et identifie TOUT ce qui manque !";

            var response = await _llmService.GenerateAsync(comparisonPrompt);
            return ParseMissingContentResponse(response);
        }

        /// <summary>
        /// Analyse la structure du modèle pour identifier les éléments clés
        /// </summary>
        private async Task<ModelStructure> AnalyzeModelStructureAsync(string modelText)
        {
            var structurePrompt = $@"ANALYSE STRUCTURELLE DU MODÈLE

Texte du modèle :
{modelText}

Identifie et liste TOUS les éléments structurels importants :

1. TITRES et SOUS-TITRES
2. PARAGRAPHES OBLIGATOIRES 
3. SECTIONS CRITIQUES
4. ÉLÉMENTS RÉPÉTITIFS
5. PATTERNS IMPORTANTS

Pour chaque élément identifié :
ELEMENT_START
TYPE: [Title|Paragraph|Section|Pattern]
CONTENT: [Contenu exact ou résumé]
IMPORTANCE: [Critical|High|Medium]
ORDER: [Position dans le document]
KEYWORDS: [Mots-clés pour identifier cet élément]
ELEMENT_END

Identifie TOUT ce qui semble obligatoire !";

            var response = await _llmService.GenerateAsync(structurePrompt);
            return ParseModelStructure(response);
        }

        /// <summary>
        /// Analyse la structure du document d'entrée
        /// </summary>
        private async Task<InputStructure> AnalyzeInputStructureAsync(string inputText)
        {
            var inputPrompt = $@"ANALYSE STRUCTURELLE DU DOCUMENT D'ENTRÉE

Texte d'entrée :
{inputText}

Liste TOUS les éléments présents :

1. TITRES et SOUS-TITRES présents
2. PARAGRAPHES existants
3. SECTIONS identifiées
4. CONTENU PRINCIPAL

Pour chaque élément trouvé :
PRESENT_START  
TYPE: [Title|Paragraph|Section]
CONTENT: [Contenu exact ou résumé]
ORDER: [Position dans le document]
KEYWORDS: [Mots-clés caractéristiques]
PRESENT_END

Liste TOUT ce qui est présent !";

            var response = await _llmService.GenerateAsync(inputPrompt);
            return ParseInputStructure(response);
        }

        /// <summary>
        /// Détection par comparaison de structures
        /// </summary>
        private async Task<List<LLMAnomaly>> DetectStructuralMissingContentAsync(
            ModelStructure modelStructure, 
            InputStructure inputStructure, 
            string modelText, 
            string inputText)
        {
            var anomalies = new List<LLMAnomaly>();

            // Comparer les éléments critiques
            foreach (var modelElement in modelStructure.Elements.Where(e => e.Importance == "Critical"))
            {
                bool foundInInput = inputStructure.Elements.Any(inputElement =>
                    HasSimilarContent(modelElement.Keywords, inputElement.Keywords) ||
                    ContainsSimilarContent(modelElement.Content, inputElement.Content));

                if (!foundInInput)
                {
                    anomalies.Add(new LLMAnomaly
                    {
                        LLMAnomalyType = LLMAnomalyType.MissingParagraph,
                        Message = $"Élément critique manquant : {modelElement.Type}",
                        OriginalText = modelElement.Content,
                        SuggestedText = $"Ajouter : {modelElement.Content}",
                        Explanation = $"Cet élément {modelElement.Type} est critique et doit être présent",
                        ConfidenceScore = 90,
                        ModelRuleSeverity = ValidationSeverity.Critical,
                        ModelRuleDescription = "Élément obligatoire du modèle manquant"
                    });
                }
            }

            return anomalies;
        }

        /// <summary>
        /// Détection des sections critiques manquantes
        /// </summary>
        private async Task<List<LLMAnomaly>> DetectMissingCriticalSectionsAsync(string modelText, string inputText)
        {
            var criticalPrompt = $@"DÉTECTION DE SECTIONS CRITIQUES MANQUANTES

MODÈLE DE RÉFÉRENCE :
{modelText}

DOCUMENT À VÉRIFIER :
{inputText}

FOCUS : Identifie uniquement les SECTIONS CRITIQUES et PARAGRAPHES OBLIGATOIRES qui manquent.

Ne cherche que :
1. Sections qui semblent OBLIGATOIRES (titres, intros, conclusions importantes)
2. Paragraphes avec du contenu CRITIQUE  
3. Éléments STRUCTURELS essentiels

Pour chaque section critique manquante :
CRITIQUE_MANQUANTE_START
SECTION: [Nom/type de la section]
CONTENU: [Ce qui devrait être présent]
RAISON: [Pourquoi c'est critique]
POSITION_SUGGEREE: [Où l'ajouter]
CRITIQUE_MANQUANTE_END

Sois SÉLECTIF - ne signale que ce qui est vraiment CRITIQUE !";

            var response = await _llmService.GenerateAsync(criticalPrompt);
            return ParseCriticalMissingSections(response);
        }

        /// <summary>
        /// Détection rapide et ciblée pour les paragraphes manquants
        /// </summary>
        public async Task<List<LLMAnomaly>> QuickMissingParagraphDetectionAsync(string modelText, string inputText)
        {
            var quickPrompt = $@"DÉTECTION RAPIDE - PARAGRAPHES MANQUANTS

MODÈLE :
{modelText}

INPUT :
{inputText}

QUESTION SIMPLE : Quels paragraphes du MODÈLE sont complètement ABSENTS de l'INPUT ?

Pour chaque paragraphe manquant :
MANQUANT: [Premier mots du paragraphe manquant]|[Raison importante]

Si rien ne manque : RIEN

RAPIDE ET PRÉCIS !";

            var response = await _llmService.GenerateAsync(quickPrompt);
            return ParseQuickMissingParagraphs(response);
        }

        #region Parsing Methods

        /// <summary>
        /// Parse la réponse de comparaison de contenu manquant
        /// </summary>
        private List<LLMAnomaly> ParseMissingContentResponse(string response)
        {
            var anomalies = new List<LLMAnomaly>();

            if (response.Contains("AUCUN_MANQUE"))
            {
                return anomalies;
            }

            var anomalyPattern = @"ANOMALIE_START\s*TYPE:\s*(?<type>[^\n]+)\s*DESCRIPTION:\s*(?<desc>[^\n]+)\s*ORIGINAL:\s*(?<orig>[^\n]+)\s*SUGGESTION:\s*(?<sugg>[^\n]+)\s*EXPLICATION:\s*(?<expl>[^\n]+)\s*CONFIANCE:\s*(?<conf>\d+)\s*POSITION:\s*(?<pos>[^\n]+)\s*ANOMALIE_END";
            var matches = Regex.Matches(response, anomalyPattern, RegexOptions.IgnoreCase | RegexOptions.Multiline);

            foreach (Match match in matches)
            {
                try
                {
                    anomalies.Add(new LLMAnomaly
                    {
                        LLMAnomalyType = LLMAnomalyType.MissingParagraph,
                        Message = match.Groups["desc"].Value.Trim(),
                        OriginalText = match.Groups["orig"].Value.Trim(),
                        SuggestedText = match.Groups["sugg"].Value.Trim(),
                        Explanation = match.Groups["expl"].Value.Trim(),
                        ConfidenceScore = int.Parse(match.Groups["conf"].Value.Trim()),
                        ModelRuleSeverity = ValidationSeverity.High,
                        ModelRuleDescription = "Contenu manquant détecté par comparaison de modèle"
                    });
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Erreur parsing anomalie manquante: {Match}", match.Value);
                }
            }

            return anomalies;
        }

        /// <summary>
        /// Parse les sections critiques manquantes
        /// </summary>
        private List<LLMAnomaly> ParseCriticalMissingSections(string response)
        {
            var anomalies = new List<LLMAnomaly>();

            var criticalPattern = @"CRITIQUE_MANQUANTE_START\s*SECTION:\s*(?<section>[^\n]+)\s*CONTENU:\s*(?<content>[^\n]+)\s*RAISON:\s*(?<raison>[^\n]+)\s*POSITION_SUGGEREE:\s*(?<position>[^\n]+)\s*CRITIQUE_MANQUANTE_END";
            var matches = Regex.Matches(response, criticalPattern, RegexOptions.IgnoreCase | RegexOptions.Multiline);

            foreach (Match match in matches)
            {
                try
                {
                    anomalies.Add(new LLMAnomaly
                    {
                        LLMAnomalyType = LLMAnomalyType.MissingParagraph,
                        Message = $"Section critique manquante : {match.Groups["section"].Value.Trim()}",
                        OriginalText = match.Groups["content"].Value.Trim(),
                        SuggestedText = $"Ajouter à {match.Groups["position"].Value.Trim()} : {match.Groups["content"].Value.Trim()}",
                        Explanation = match.Groups["raison"].Value.Trim(),
                        ConfidenceScore = 95,
                        ModelRuleSeverity = ValidationSeverity.Critical,
                        ModelRuleDescription = "Section critique obligatoire manquante"
                    });
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Erreur parsing section critique: {Match}", match.Value);
                }
            }

            return anomalies;
        }

        /// <summary>
        /// Parse la détection rapide des paragraphes manquants
        /// </summary>
        private List<LLMAnomaly> ParseQuickMissingParagraphs(string response)
        {
            var anomalies = new List<LLMAnomaly>();

            if (response.Contains("RIEN"))
            {
                return anomalies;
            }

            var lines = response.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            
            foreach (var line in lines)
            {
                if (line.StartsWith("MANQUANT:"))
                {
                    var parts = line.Substring(9).Split('|');
                    if (parts.Length >= 2)
                    {
                        anomalies.Add(new LLMAnomaly
                        {
                            LLMAnomalyType = LLMAnomalyType.MissingParagraph,
                            Message = $"Paragraphe manquant : {parts[0].Trim()}",
                            OriginalText = parts[0].Trim(),
                            SuggestedText = $"Ajouter le paragraphe : {parts[0].Trim()}",
                            Explanation = parts[1].Trim(),
                            ConfidenceScore = 85,
                            ModelRuleSeverity = ValidationSeverity.High,
                            ModelRuleDescription = "Paragraphe du modèle absent de l'input"
                        });
                    }
                }
            }

            return anomalies;
        }

        private ModelStructure ParseModelStructure(string response)
        {
            var structure = new ModelStructure();
            
            var elementPattern = @"ELEMENT_START\s*TYPE:\s*(?<type>[^\n]+)\s*CONTENT:\s*(?<content>[^\n]+)\s*IMPORTANCE:\s*(?<importance>[^\n]+)\s*ORDER:\s*(?<order>[^\n]+)\s*KEYWORDS:\s*(?<keywords>[^\n]+)\s*ELEMENT_END";
            var matches = Regex.Matches(response, elementPattern, RegexOptions.IgnoreCase | RegexOptions.Multiline);

            foreach (Match match in matches)
            {
                structure.Elements.Add(new StructuralElement
                {
                    Type = match.Groups["type"].Value.Trim(),
                    Content = match.Groups["content"].Value.Trim(),
                    Importance = match.Groups["importance"].Value.Trim(),
                    Order = match.Groups["order"].Value.Trim(),
                    Keywords = match.Groups["keywords"].Value.Trim().Split(',', StringSplitOptions.RemoveEmptyEntries).Select(k => k.Trim()).ToList()
                });
            }

            return structure;
        }

        private InputStructure ParseInputStructure(string response)
        {
            var structure = new InputStructure();
            
            var presentPattern = @"PRESENT_START\s*TYPE:\s*(?<type>[^\n]+)\s*CONTENT:\s*(?<content>[^\n]+)\s*ORDER:\s*(?<order>[^\n]+)\s*KEYWORDS:\s*(?<keywords>[^\n]+)\s*PRESENT_END";
            var matches = Regex.Matches(response, presentPattern, RegexOptions.IgnoreCase | RegexOptions.Multiline);

            foreach (Match match in matches)
            {
                structure.Elements.Add(new StructuralElement
                {
                    Type = match.Groups["type"].Value.Trim(),
                    Content = match.Groups["content"].Value.Trim(),
                    Order = match.Groups["order"].Value.Trim(),
                    Keywords = match.Groups["keywords"].Value.Trim().Split(',', StringSplitOptions.RemoveEmptyEntries).Select(k => k.Trim()).ToList()
                });
            }

            return structure;
        }

        private bool HasSimilarContent(List<string> keywords1, List<string> keywords2)
        {
            if (!keywords1.Any() || !keywords2.Any()) return false;
            
            var intersection = keywords1.Select(k => k.ToLowerInvariant())
                                     .Intersect(keywords2.Select(k => k.ToLowerInvariant()))
                                     .Count();
            
            return intersection >= Math.Min(keywords1.Count, keywords2.Count) * 0.3;
        }

        private bool ContainsSimilarContent(string content1, string content2)
        {
            if (string.IsNullOrEmpty(content1) || string.IsNullOrEmpty(content2)) return false;
            
            var words1 = content1.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var words2 = content2.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            
            var intersection = words1.Intersect(words2).Count();
            return intersection >= Math.Min(words1.Length, words2.Length) * 0.5;
        }

        #endregion
    }

    #region Supporting Models

    public class ModelStructure
    {
        public List<StructuralElement> Elements { get; set; } = new();
    }

    public class InputStructure
    {
        public List<StructuralElement> Elements { get; set; } = new();
    }

    public class StructuralElement
    {
        public string Type { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        public string Importance { get; set; } = string.Empty;
        public string Order { get; set; } = string.Empty;
        public List<string> Keywords { get; set; } = new();
    }

    #endregion
}