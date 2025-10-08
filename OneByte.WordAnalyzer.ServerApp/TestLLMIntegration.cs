using OneByte.WordAnalyzer.Domain;
using OneByte.WordAnalyzer.Services;
using Microsoft.Extensions.Logging;

/// <summary>
/// Test de l'intégration LLM
/// </summary>
public class TestLLMIntegration
{
    public static async Task RunTestAsync()
    {
        Console.WriteLine("=== Test de l'intégration LLM ===");
        
        // Configuration du LLM
        var llmConfig = new LLMConfiguration
        {
            BaseUrl = "http://localhost:11434",
            ModelName = "llama3.2:3b",
            Temperature = 0.3f,
            MaxTokens = 500,
            TimeoutSeconds = 60,
            IsEnabled = true
        };

        // Logger de test
        var logger = LoggerFactory.Create(builder => builder.AddConsole())
            .CreateLogger<LLMAnalysisService>();

        // Client HTTP
        var httpClient = new HttpClient();

        try
        {
            // Test de connectivité
            var llmService = new LLMAnalysisService(httpClient, llmConfig, logger);
            
            Console.WriteLine("Test de connectivité...");
            var isConnected = await llmService.TestConnectionAsync();
            if (!isConnected)
            {
                Console.WriteLine("❌ Impossible de se connecter à Ollama");
                return;
            }
            Console.WriteLine("✅ Connecté à Ollama");

            // Test d'analyse de texte
            Console.WriteLine("\nTest d'analyse de texte...");
            var testText = "Le document il est bien mais il manque des elements importants. Il faut que on fait des corrections pour ameliorer la qualité et aussi pour que ce soit plus clair.";
            
            var anomalies = await llmService.AnalyzeTextAsync(testText, 1);
            
            Console.WriteLine($"Anomalies détectées : {anomalies.Count}");
            
            foreach (var anomaly in anomalies)
            {
                Console.WriteLine($"  - Type: {anomaly.LLMAnomalyType}");
                Console.WriteLine($"    Message: {anomaly.Message}");
                Console.WriteLine($"    Texte original: {anomaly.OriginalText}");
                Console.WriteLine($"    Suggestion: {anomaly.SuggestedText}");
                Console.WriteLine($"    Confiance: {anomaly.ConfidenceScore}%");
                Console.WriteLine($"    Explication: {anomaly.Explanation}");
                Console.WriteLine();
            }

            if (anomalies.Count == 0)
            {
                Console.WriteLine("⚠️ Aucune anomalie détectée par le LLM");
            }
            else
            {
                Console.WriteLine($"✅ {anomalies.Count} anomalie(s) détectée(s) par le LLM");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"❌ Erreur lors du test: {ex.Message}");
            Console.WriteLine($"Détails: {ex}");
        }
        finally
        {
            httpClient.Dispose();
        }
    }
}