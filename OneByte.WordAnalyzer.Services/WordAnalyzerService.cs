using OneByte.WordAnalyzer.Domain;
using Newtonsoft.Json;

namespace OneByte.WordAnalyzer.Services
{
    public class WordAnalyzerService
    {
        private readonly ModelReader _modelReader;
        private readonly DocumentAnalyzer _documentAnalyzer;
        // ReportWriter supprimé - Génération de rapport désactivée

        public WordAnalyzerService(DocumentAnalyzer documentAnalyzer)
        {
            _modelReader = new ModelReader();
            _documentAnalyzer = documentAnalyzer;
        }


        public async Task<ProcessingResult> ProcessDocumentAsync(string inputFilePath, string? modelFilePath = null)
        {
            var result = new ProcessingResult();

            try
            {
                // 1. Extraire les règles depuis le fichier modèle (OBLIGATOIRE)
                if (string.IsNullOrEmpty(modelFilePath) || !File.Exists(modelFilePath))
                {
                    throw new ArgumentException("Le fichier modèle est obligatoire pour définir les règles d'analyse.", nameof(modelFilePath));
                }
                
                DocumentAnalysisRules rules = _modelReader.ExtractRules(modelFilePath);

                result.Rules = rules;

                // 2. Analyser le document
                var analysis = await _documentAnalyzer.AnalyzeDocumentAsync(inputFilePath, rules);
                result.AnalysisSummary = analysis.Summary;
                result.Analysis = analysis; // Ajouter l'analyse complète

                // 3. Génération de rapport désactivée
                // La génération de fichier Word de correction a été supprimée
                result.Report = null;

                // 4. Export JSON également désactivé
                // Pas de génération de fichiers temporaires
                result.AnomaliesJson = null;

                return result;
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"Erreur lors du traitement du document : {ex.Message}", ex);
            }
        }


        public DocumentAnalysisRules ExtractRulesFromModel(string modelPath)
        {
            return _modelReader.ExtractRules(modelPath);
        }

        public DocumentAnalysis AnalyzeDocument(string inputPath, DocumentAnalysisRules rules)
        {
            // Pour la compatibilité, utiliser la méthode synchrone
            return _documentAnalyzer.AnalyzeDocumentAsync(inputPath, rules).GetAwaiter().GetResult();
        }

        public async Task<DocumentAnalysis> AnalyzeDocumentAsync(string inputPath, DocumentAnalysisRules rules)
        {
            return await _documentAnalyzer.AnalyzeDocumentAsync(inputPath, rules);
        }

    }
}
