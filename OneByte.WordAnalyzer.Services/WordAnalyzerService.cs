using OneByte.WordAnalyzer.Domain;
using Newtonsoft.Json;

namespace OneByte.WordAnalyzer.Services
{
    public class WordAnalyzerService
    {
        private readonly ModelReader _modelReader;
        private readonly DocumentAnalyzer _documentAnalyzer;
        private readonly ReportWriter _reportWriter;

        public WordAnalyzerService(DocumentAnalyzer documentAnalyzer)
        {
            _modelReader = new ModelReader();
            _documentAnalyzer = documentAnalyzer;
            _reportWriter = new ReportWriter();
        }

        // Constructeur de compatibilité (déprécié)
        [Obsolete("Utiliser le constructeur avec injection de dépendances")]
        public WordAnalyzerService()
        {
            _modelReader = new ModelReader();
            _documentAnalyzer = new DocumentAnalyzer();
            _reportWriter = new ReportWriter();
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

                // 3. Générer le rapport
                var outputDir = Path.GetDirectoryName(inputFilePath) ?? Path.GetTempPath();
                var reportPath = Path.Combine(outputDir, $"rapport_corrections_{DateTime.Now:yyyyMMdd_HHmmss}.docx");

                _reportWriter.WriteReport(analysis, rules, reportPath);
                result.Report = reportPath;

                // 4. Exporter les anomalies en JSON
                var anomaliesJsonPath = Path.Combine(outputDir, $"anomalies_{DateTime.Now:yyyyMMdd_HHmmss}.json");
                var jsonContent = JsonConvert.SerializeObject(analysis, Formatting.Indented);
                await File.WriteAllTextAsync(anomaliesJsonPath, jsonContent);
                result.AnomaliesJson = anomaliesJsonPath;

                return result;
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"Erreur lors du traitement du document : {ex.Message}", ex);
            }
        }

        public async Task<(byte[] ReportBytes, ProcessingResult Result)> ProcessDocumentAndGetReportWithResultAsync(Stream inputStream, Stream? modelStream = null)
        {
            // Créer des fichiers temporaires
            var tempInputPath = Path.GetTempFileName();
            var tempModelPath = modelStream != null ? Path.GetTempFileName() : null;

            try
            {
                // Copier les streams vers des fichiers temporaires
                using (var fileStream = File.Create(tempInputPath))
                {
                    await inputStream.CopyToAsync(fileStream);
                }

                if (modelStream != null && tempModelPath != null)
                {
                    using (var fileStream = File.Create(tempModelPath))
                    {
                        await modelStream.CopyToAsync(fileStream);
                    }
                }

                // Traiter le document
                var result = await ProcessDocumentAsync(tempInputPath, tempModelPath);

                // Lire le rapport généré
                if (!string.IsNullOrEmpty(result.Report) && File.Exists(result.Report))
                {
                    var reportBytes = await File.ReadAllBytesAsync(result.Report);
                    
                    // Nettoyer le fichier de rapport temporaire
                    File.Delete(result.Report);
                    
                    return (reportBytes, result);
                }

                throw new InvalidOperationException("Le rapport n'a pas pu être généré.");
            }
            finally
            {
                // Nettoyer les fichiers temporaires
                if (File.Exists(tempInputPath))
                    File.Delete(tempInputPath);
                
                if (tempModelPath != null && File.Exists(tempModelPath))
                    File.Delete(tempModelPath);
            }
        }

        public async Task<byte[]> ProcessDocumentAndGetReportAsync(Stream inputStream, Stream? modelStream = null)
        {
            var (reportBytes, _) = await ProcessDocumentAndGetReportWithResultAsync(inputStream, modelStream);
            return reportBytes;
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

        // Méthode GetDefaultRules() supprimée - Le fichier modèle est maintenant obligatoire

        public async Task<byte[]> GetReportBytesAsync(string reportPath)
        {
            if (string.IsNullOrEmpty(reportPath) || !File.Exists(reportPath))
            {
                throw new FileNotFoundException("Le fichier de rapport n'existe pas.");
            }

            return await File.ReadAllBytesAsync(reportPath);
        }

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
