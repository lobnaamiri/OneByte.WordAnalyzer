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

        // Constructeur de compatibilité (déprécié)
        [Obsolete("Utiliser le constructeur avec injection de dépendances")]
        public WordAnalyzerService()
        {
            _modelReader = new ModelReader();
            _documentAnalyzer = new DocumentAnalyzer();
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

        // MÉTHODE SUPPRIMÉE - Génération de rapport désactivée
        // La génération de fichier Word de correction n'est plus supportée

        // MÉTHODE SUPPRIMÉE - Génération de rapport désactivée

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

        // Méthode GetDefaultRules() supprimée - Le fichier modèle est maintenant obligatoire

        // MÉTHODE SUPPRIMÉE - Génération de rapport désactivée

        public async Task<string> GetAnomaliesJsonAsync(string jsonPath)
        {
            if (string.IsNullOrEmpty(jsonPath) || !File.Exists(jsonPath))
            {
                throw new FileNotFoundException("Le fichier JSON des anomalies n'existe pas.");
            }

            return await File.ReadAllTextAsync(jsonPath);
        }

        public void CleanupTempFiles(ProcessingResult result)
        {
            try
            {
                if (!string.IsNullOrEmpty(result.Report) && File.Exists(result.Report))
                    File.Delete(result.Report);

                if (!string.IsNullOrEmpty(result.AnomaliesJson) && File.Exists(result.AnomaliesJson))
                    File.Delete(result.AnomaliesJson);

                if (!string.IsNullOrEmpty(result.Corrected) && File.Exists(result.Corrected))
                    File.Delete(result.Corrected);
            }
            catch
            {
                // Ignorer les erreurs de nettoyage
            }
        }
    }
}
