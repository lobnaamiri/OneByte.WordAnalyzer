using Microsoft.Extensions.Logging;
using OneByte.WordAnalyzer.Domain;
using System.Collections.Concurrent;

namespace OneByte.WordAnalyzer.Services
{
    /// <summary>
    /// Service d'analyse LLM optimisé pour la vitesse avec traitement par batch
    /// </summary>
    public class FastLLMAnalysisService
    {
        private readonly LLMAnalysisService _llmService;
        private readonly ILogger<FastLLMAnalysisService> _logger;

        public FastLLMAnalysisService(LLMAnalysisService llmService, ILogger<FastLLMAnalysisService> logger)
        {
            _llmService = llmService;
            _logger = logger;
        }

        /// <summary>
        /// Analyse rapide d'un document en divisant le texte en chunks optimaux
        /// </summary>
        public async Task<List<LLMAnomaly>> FastAnalyzeDocumentAsync(string fullText, int maxChunkSize = 300)
        {
            _logger.LogInformation("Début d'analyse rapide du document ({Length} caractères)", fullText.Length);
            
            var chunks = SplitTextIntoOptimalChunks(fullText, maxChunkSize);
            var allAnomalies = new ConcurrentBag<LLMAnomaly>();

            _logger.LogInformation("Document divisé en {ChunkCount} chunks pour traitement parallèle", chunks.Count);

            // Traitement parallèle des chunks (limité pour éviter de surcharger Ollama)
            var semaphore = new SemaphoreSlim(2, 2); // Max 2 requêtes simultanées
            var tasks = chunks.Select(async (chunk, index) =>
            {
                await semaphore.WaitAsync();
                try
                {
                    var anomalies = await _llmService.AnalyzeWithModelRulesAsync(chunk.Text, index);
                    
                    // Ajuster les positions des anomalies
                    foreach (var anomaly in anomalies)
                    {
                        anomaly.Paragraph = chunk.StartParagraph + (anomaly.Paragraph ?? 0);
                        allAnomalies.Add(anomaly);
                    }
                    
                    _logger.LogInformation("Chunk {Index}/{Total} analysé - {AnomaliesCount} anomalies trouvées", 
                        index + 1, chunks.Count, anomalies.Count);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Erreur lors de l'analyse du chunk {Index}", index);
                }
                finally
                {
                    semaphore.Release();
                }
            });

            await Task.WhenAll(tasks);

            var result = allAnomalies.ToList();
            _logger.LogInformation("Analyse rapide terminée - {TotalAnomalies} anomalies totales trouvées", result.Count);

            return result;
        }

        /// <summary>
        /// Divise le texte en chunks optimaux pour l'analyse LLM
        /// </summary>
        private List<TextChunk> SplitTextIntoOptimalChunks(string text, int maxChunkSize)
        {
            var chunks = new List<TextChunk>();
            var paragraphs = text.Split(new[] { "\r\n\r\n", "\n\n" }, StringSplitOptions.RemoveEmptyEntries);
            
            var currentChunk = "";
            var currentParagraphIndex = 0;
            var chunkStartParagraph = 0;

            foreach (var paragraph in paragraphs)
            {
                // Si ajouter ce paragraphe dépasse la taille max, finaliser le chunk actuel
                if (currentChunk.Length + paragraph.Length > maxChunkSize && !string.IsNullOrEmpty(currentChunk))
                {
                    chunks.Add(new TextChunk
                    {
                        Text = currentChunk.Trim(),
                        StartParagraph = chunkStartParagraph,
                        EndParagraph = currentParagraphIndex - 1
                    });

                    currentChunk = paragraph;
                    chunkStartParagraph = currentParagraphIndex;
                }
                else
                {
                    if (!string.IsNullOrEmpty(currentChunk))
                    {
                        currentChunk += "\r\n\r\n";
                    }
                    currentChunk += paragraph;
                }

                currentParagraphIndex++;
            }

            // Ajouter le dernier chunk
            if (!string.IsNullOrEmpty(currentChunk))
            {
                chunks.Add(new TextChunk
                {
                    Text = currentChunk.Trim(),
                    StartParagraph = chunkStartParagraph,
                    EndParagraph = currentParagraphIndex - 1
                });
            }

            return chunks;
        }

        /// <summary>
        /// Analyse ultra-rapide pour déteection des problèmes majeurs uniquement
        /// </summary>
        public async Task<List<LLMAnomaly>> QuickScanAsync(string text)
        {
            _logger.LogInformation("Scan rapide du texte ({Length} caractères)", text.Length);

            // Prompt ultra-simplifié pour scan rapide
            var quickPrompt = $@"SCAN RAPIDE:
                                {text}

                                TROUVE SEULEMENT: espaces multiples, erreurs graves.
                                FORMAT COURT:
                                ERREUR: [type]|[original]|[fix]

                                RAPIDE!";

            try
            {
                var response = await _llmService.CallOllamaDirectAsync(quickPrompt);
                return ParseQuickScanResponse(response, text);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur lors du scan rapide");
                return new List<LLMAnomaly>();
            }
        }

        /// <summary>
        /// Parse la réponse du scan rapide
        /// </summary>
        private List<LLMAnomaly> ParseQuickScanResponse(string response, string originalText)
        {
            var anomalies = new List<LLMAnomaly>();

            var lines = response.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            
            foreach (var line in lines)
            {
                if (line.StartsWith("ERREUR:"))
                {
                    var parts = line.Substring(7).Split('|');
                    if (parts.Length >= 3)
                    {
                        var anomaly = new LLMAnomaly
                        {
                            LLMAnomalyType = DetermineAnomalyType(parts[0].Trim()),
                            Message = $"Problème détecté: {parts[0].Trim()}",
                            OriginalText = parts[1].Trim(),
                            SuggestedText = parts[2].Trim(),
                            ConfidenceScore = 80, // Score par défaut pour scan rapide
                            Explanation = "Détecté lors du scan rapide"
                        };

                        anomalies.Add(anomaly);
                    }
                }
            }

            return anomalies;
        }

        /// <summary>
        /// Détermine le type d'anomalie à partir d'une description
        /// </summary>
        private LLMAnomalyType DetermineAnomalyType(string description)
        {
            var lower = description.ToLowerInvariant();
            
            if (lower.Contains("espace")) return LLMAnomalyType.ExtraSpaces;
            if (lower.Contains("crochet")) return LLMAnomalyType.SpecialCharacters;
            if (lower.Contains("grammaire")) return LLMAnomalyType.AdvancedGrammar;
            if (lower.Contains("répétition")) return LLMAnomalyType.Repetition;
            
            return LLMAnomalyType.Style;
        }
    }

    /// <summary>
    /// Représente un chunk de texte pour le traitement par batch
    /// </summary>
    public class TextChunk
    {
        public string Text { get; set; } = string.Empty;
        public int StartParagraph { get; set; }
        public int EndParagraph { get; set; }
    }
}