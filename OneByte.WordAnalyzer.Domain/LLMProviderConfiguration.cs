using System.ComponentModel.DataAnnotations;

namespace OneByte.WordAnalyzer.Domain
{
    /// <summary>
    /// Configuration pour les différents providers LLM
    /// </summary>
    public class LLMProviderConfiguration
    {
        /// <summary>
        /// Provider actif (Local, Groq, OpenAI, Claude, Gemini)
        /// </summary>
        [Required]
        public LLMProvider ActiveProvider { get; set; } = LLMProvider.Local;

        /// <summary>
        /// Configuration pour Ollama local
        /// </summary>
        public OllamaConfiguration Ollama { get; set; } = new();

        /// <summary>
        /// Configuration pour Groq (Gratuit - Ultra rapide)
        /// </summary>
        public GroqConfiguration Groq { get; set; } = new();

        /// <summary>
        /// Configuration pour OpenAI
        /// </summary>
        public OpenAIConfiguration OpenAI { get; set; } = new();

        /// <summary>
        /// Configuration pour Anthropic Claude
        /// </summary>
        public ClaudeConfiguration Claude { get; set; } = new();

        /// <summary>
        /// Configuration pour Google Gemini
        /// </summary>
        public GeminiConfiguration Gemini { get; set; } = new();

        /// <summary>
        /// Timeout global en secondes
        /// </summary>
        public int TimeoutSeconds { get; set; } = 30; // Plus rapide pour les services en ligne

        /// <summary>
        /// Température globale (peut être override par provider)
        /// </summary>
        public float GlobalTemperature { get; set; } = 0.1f;

        /// <summary>
        /// Tokens maximum par requête
        /// </summary>
        public int MaxTokens { get; set; } = 150;
    }

    /// <summary>
    /// Types de providers LLM supportés
    /// </summary>
    public enum LLMProvider
    {
        Local = 0,    // Ollama sur la machine locale
        Groq = 1,     // Groq (gratuit, ultra-rapide)
        OpenAI = 2,   // OpenAI GPT (payant, excellent)
        Claude = 3,   // Anthropic Claude (payant, excellent)
        Gemini = 4    // Google Gemini (gratuit + payant)
    }

    /// <summary>
    /// Configuration Ollama (existante)
    /// </summary>
    public class OllamaConfiguration
    {
        public string BaseUrl { get; set; } = "http://localhost:11434";
        public string ModelName { get; set; } = "llama3.2:3b";
        public float Temperature { get; set; } = 0.1f;
        public int MaxTokens { get; set; } = 150;
        public bool IsEnabled { get; set; } = true;
    }

    /// <summary>
    /// Configuration Groq - GRATUIT et ultra-rapide !
    /// </summary>
    public class GroqConfiguration
    {
        public string ApiKey { get; set; } = string.Empty;
        public string BaseUrl { get; set; } = "https://api.groq.com/openai/v1";
        
        /// <summary>
        /// Modèles Groq recommandés (gratuits)
        /// </summary>
        public string ModelName { get; set; } = "llama-3.1-70b-versatile"; // Le plus intelligent
        
        public float Temperature { get; set; } = 0.1f;
        public int MaxTokens { get; set; } = 150;
        public bool IsEnabled { get; set; } = true;
        
        /// <summary>
        /// Modèles disponibles sur Groq
        /// </summary>
        public static readonly Dictionary<string, string> AvailableModels = new()
        {
            { "llama-3.1-70b-versatile", "Llama 3.1 70B (Le plus intelligent)" },
            { "llama-3.1-8b-instant", "Llama 3.1 8B (Ultra-rapide)" },
            { "mixtral-8x7b-32768", "Mixtral 8x7B (Excellent équilibre)" },
            { "gemma2-9b-it", "Gemma 2 9B (Rapide et précis)" }
        };
    }

    /// <summary>
    /// Configuration OpenAI
    /// </summary>
    public class OpenAIConfiguration
    {
        public string ApiKey { get; set; } = string.Empty;
        public string BaseUrl { get; set; } = "https://api.openai.com/v1";
        public string ModelName { get; set; } = "gpt-4o-mini"; // Plus économique
        public float Temperature { get; set; } = 0.1f;
        public int MaxTokens { get; set; } = 150;
        public bool IsEnabled { get; set; } = false;
        
        public static readonly Dictionary<string, string> AvailableModels = new()
        {
            { "gpt-4o", "GPT-4o (Le plus intelligent - cher)" },
            { "gpt-4o-mini", "GPT-4o Mini (Intelligent - économique)" },
            { "gpt-3.5-turbo", "GPT-3.5 Turbo (Rapide - pas cher)" }
        };
    }

    /// <summary>
    /// Configuration Anthropic Claude
    /// </summary>
    public class ClaudeConfiguration
    {
        public string ApiKey { get; set; } = string.Empty;
        public string BaseUrl { get; set; } = "https://api.anthropic.com/v1";
        public string ModelName { get; set; } = "claude-3-haiku-20240307"; // Plus économique
        public float Temperature { get; set; } = 0.1f;
        public int MaxTokens { get; set; } = 150;
        public bool IsEnabled { get; set; } = false;
        
        public static readonly Dictionary<string, string> AvailableModels = new()
        {
            { "claude-3-5-sonnet-20241022", "Claude 3.5 Sonnet (Le meilleur - cher)" },
            { "claude-3-opus-20240229", "Claude 3 Opus (Excellent - cher)" },
            { "claude-3-haiku-20240307", "Claude 3 Haiku (Rapide - économique)" }
        };
    }

    /// <summary>
    /// Configuration Google Gemini
    /// </summary>
    public class GeminiConfiguration
    {
        public string ApiKey { get; set; } = string.Empty;
        public string BaseUrl { get; set; } = "https://generativelanguage.googleapis.com/v1";
        public string ModelName { get; set; } = "gemini-1.5-flash"; // Gratuit jusqu'à 15 req/min
        public float Temperature { get; set; } = 0.1f;
        public int MaxTokens { get; set; } = 150;
        public bool IsEnabled { get; set; } = false;
        
        public static readonly Dictionary<string, string> AvailableModels = new()
        {
            { "gemini-1.5-pro", "Gemini 1.5 Pro (Le plus intelligent)" },
            { "gemini-1.5-flash", "Gemini 1.5 Flash (Rapide - gratuit limité)" },
            { "gemini-1.0-pro", "Gemini 1.0 Pro (Équilibré)" }
        };
    }

    /// <summary>
    /// Statistiques et informations sur les providers
    /// </summary>
    public class ProviderInfo
    {
        public LLMProvider Provider { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public bool IsFree { get; set; }
        public string ExpectedResponseTime { get; set; } = string.Empty;
        public string CostEstimate { get; set; } = string.Empty;
        public int RecommendationScore { get; set; } // 1-5

        public static readonly List<ProviderInfo> AllProviders = new()
        {
            new()
            {
                Provider = LLMProvider.Groq,
                Name = "Groq",
                Description = "🚀 GRATUIT et ultra-rapide ! Parfait pour votre usage",
                IsFree = true,
                ExpectedResponseTime = "0.5-2 secondes",
                CostEstimate = "Gratuit (6000 tokens/min)",
                RecommendationScore = 5
            },
            new()
            {
                Provider = LLMProvider.Gemini,
                Name = "Google Gemini",
                Description = "Gratuit limité, bon équilibre",
                IsFree = true,
                ExpectedResponseTime = "3-6 secondes",
                CostEstimate = "Gratuit (15 req/min) puis payant",
                RecommendationScore = 4
            },
            new()
            {
                Provider = LLMProvider.OpenAI,
                Name = "OpenAI GPT",
                Description = "Le plus intelligent mais payant",
                IsFree = false,
                ExpectedResponseTime = "1-3 secondes",
                CostEstimate = "$0.01-0.03 per 1K tokens",
                RecommendationScore = 4
            },
            new()
            {
                Provider = LLMProvider.Claude,
                Name = "Anthropic Claude",
                Description = "Excellent pour l'analyse de texte",
                IsFree = false,
                ExpectedResponseTime = "2-4 secondes",
                CostEstimate = "$0.015-0.075 per 1K tokens",
                RecommendationScore = 4
            },
            new()
            {
                Provider = LLMProvider.Local,
                Name = "Ollama Local",
                Description = "Sur votre machine, privé mais lent",
                IsFree = true,
                ExpectedResponseTime = "20-35 secondes",
                CostEstimate = "Gratuit (consomme CPU/RAM)",
                RecommendationScore = 2
            }
        };
    }
}