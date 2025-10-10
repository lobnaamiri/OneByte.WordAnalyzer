using Microsoft.Extensions.Logging;
using OneByte.WordAnalyzer.Domain;
using System.Text;
using System.Text.Json;

namespace OneByte.WordAnalyzer.Services
{
    /// <summary>
    /// Service multi-provider qui gère tous les LLM (Local, Groq, OpenAI, Claude, Gemini)
    /// </summary>
    public class MultiProviderLLMService
    {
        private readonly LLMProviderConfiguration _config;
        private readonly HttpClient _httpClient;
        private readonly ILogger<MultiProviderLLMService> _logger;
        private readonly LLMCacheService _cacheService;

        public MultiProviderLLMService(
            LLMProviderConfiguration config,
            HttpClient httpClient,
            ILogger<MultiProviderLLMService> logger,
            LLMCacheService cacheService)
        {
            _config = config;
            _httpClient = httpClient;
            _logger = logger;
            _cacheService = cacheService;
        }

        /// <summary>
        /// Génère une réponse LLM avec le provider configuré
        /// </summary>
        public async Task<string> GenerateAsync(string prompt)
        {
            // Vérifier le cache d'abord
            var cachedResponse = _cacheService.GetCachedAnalysis(prompt);
            if (cachedResponse != null && cachedResponse.Any())
            {
                _logger.LogInformation("Réponse récupérée depuis le cache pour le provider {Provider}", _config.ActiveProvider);
                return cachedResponse.First().SuggestedText;
            }

            try
            {
                var startTime = DateTime.UtcNow;
                string response;

                response = _config.ActiveProvider switch
                {
                    LLMProvider.Groq => await CallGroqAsync(prompt),
                    LLMProvider.OpenAI => await CallOpenAIAsync(prompt),
                    LLMProvider.Claude => await CallClaudeAsync(prompt),
                    LLMProvider.Gemini => await CallGeminiAsync(prompt),
                    LLMProvider.Local => await CallOllamaAsync(prompt),
                    _ => throw new NotSupportedException($"Provider {_config.ActiveProvider} non supporté")
                };

                var duration = DateTime.UtcNow - startTime;
                _logger.LogInformation("Réponse {Provider} générée en {Duration}ms", 
                    _config.ActiveProvider, duration.TotalMilliseconds);

                // Mettre en cache
                _cacheService.CacheAnalysis(prompt, new List<LLMAnomaly> 
                { 
                    new() { SuggestedText = response } 
                });

                return response;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur lors de l'appel au provider {Provider}", _config.ActiveProvider);
                
                // Fallback vers Ollama local si possible
                if (_config.ActiveProvider != LLMProvider.Local && _config.Ollama.IsEnabled)
                {
                    _logger.LogWarning("Basculement vers Ollama local...");
                    return await CallOllamaAsync(prompt);
                }
                
                throw;
            }
        }

        /// <summary>
        /// Test de connectivité avec le provider configuré
        /// </summary>
        public async Task<bool> TestConnectionAsync()
        {
            try
            {
                var testResponse = await GenerateAsync("Test");
                return !string.IsNullOrEmpty(testResponse);
            }
            catch
            {
                return false;
            }
        }

        #region Provider-Specific Methods

        /// <summary>
        /// Appel à Groq (GRATUIT et ultra-rapide ⚡)
        /// </summary>
        private async Task<string> CallGroqAsync(string prompt)
        {
            if (string.IsNullOrEmpty(_config.Groq.ApiKey))
            {
                throw new InvalidOperationException("Clé API Groq manquante. Obtenez-la gratuitement sur https://console.groq.com/");
            }

            var request = new
            {
                model = _config.Groq.ModelName,
                messages = new[]
                {
                    new { role = "user", content = prompt }
                },
                temperature = _config.Groq.Temperature,
                max_tokens = _config.Groq.MaxTokens,
                stream = false
            };

            _httpClient.DefaultRequestHeaders.Clear();
            _httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {_config.Groq.ApiKey}");
            _httpClient.DefaultRequestHeaders.Add("Content-Type", "application/json");

            var json = JsonSerializer.Serialize(request);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync($"{_config.Groq.BaseUrl}/chat/completions", content);
            response.EnsureSuccessStatusCode();

            var responseContent = await response.Content.ReadAsStringAsync();
            var groqResponse = JsonSerializer.Deserialize<GroqResponse>(responseContent);

            return groqResponse?.choices?.FirstOrDefault()?.message?.content ?? string.Empty;
        }

        /// <summary>
        /// Appel à OpenAI GPT
        /// </summary>
        private async Task<string> CallOpenAIAsync(string prompt)
        {
            if (string.IsNullOrEmpty(_config.OpenAI.ApiKey))
            {
                throw new InvalidOperationException("Clé API OpenAI manquante");
            }

            var request = new
            {
                model = _config.OpenAI.ModelName,
                messages = new[]
                {
                    new { role = "user", content = prompt }
                },
                temperature = _config.OpenAI.Temperature,
                max_tokens = _config.OpenAI.MaxTokens
            };

            _httpClient.DefaultRequestHeaders.Clear();
            _httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {_config.OpenAI.ApiKey}");

            var json = JsonSerializer.Serialize(request);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync($"{_config.OpenAI.BaseUrl}/chat/completions", content);
            response.EnsureSuccessStatusCode();

            var responseContent = await response.Content.ReadAsStringAsync();
            var openAIResponse = JsonSerializer.Deserialize<OpenAIResponse>(responseContent);

            return openAIResponse?.choices?.FirstOrDefault()?.message?.content ?? string.Empty;
        }

        /// <summary>
        /// Appel à Anthropic Claude
        /// </summary>
        private async Task<string> CallClaudeAsync(string prompt)
        {
            if (string.IsNullOrEmpty(_config.Claude.ApiKey))
            {
                throw new InvalidOperationException("Clé API Claude manquante");
            }

            var request = new
            {
                model = _config.Claude.ModelName,
                messages = new[]
                {
                    new { role = "user", content = prompt }
                },
                max_tokens = _config.Claude.MaxTokens,
                temperature = _config.Claude.Temperature
            };

            _httpClient.DefaultRequestHeaders.Clear();
            _httpClient.DefaultRequestHeaders.Add("x-api-key", _config.Claude.ApiKey);
            _httpClient.DefaultRequestHeaders.Add("anthropic-version", "2023-06-01");

            var json = JsonSerializer.Serialize(request);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync($"{_config.Claude.BaseUrl}/messages", content);
            response.EnsureSuccessStatusCode();

            var responseContent = await response.Content.ReadAsStringAsync();
            var claudeResponse = JsonSerializer.Deserialize<ClaudeResponse>(responseContent);

            return claudeResponse?.content?.FirstOrDefault()?.text ?? string.Empty;
        }

        /// <summary>
        /// Appel à Google Gemini
        /// </summary>
        private async Task<string> CallGeminiAsync(string prompt)
        {
            if (string.IsNullOrEmpty(_config.Gemini.ApiKey))
            {
                throw new InvalidOperationException("Clé API Gemini manquante");
            }

            var request = new
            {
                contents = new[]
                {
                    new
                    {
                        parts = new[]
                        {
                            new { text = prompt }
                        }
                    }
                },
                generationConfig = new
                {
                    temperature = _config.Gemini.Temperature,
                    maxOutputTokens = _config.Gemini.MaxTokens
                }
            };

            var json = JsonSerializer.Serialize(request);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var url = $"{_config.Gemini.BaseUrl}/models/{_config.Gemini.ModelName}:generateContent?key={_config.Gemini.ApiKey}";
            var response = await _httpClient.PostAsync(url, content);
            response.EnsureSuccessStatusCode();

            var responseContent = await response.Content.ReadAsStringAsync();
            var geminiResponse = JsonSerializer.Deserialize<GeminiResponse>(responseContent);

            return geminiResponse?.candidates?.FirstOrDefault()?.content?.parts?.FirstOrDefault()?.text ?? string.Empty;
        }

        /// <summary>
        /// Appel à Ollama local (existing logic)
        /// </summary>
        private async Task<string> CallOllamaAsync(string prompt)
        {
            var request = new OllamaGenerateRequest
            {
                Model = _config.Ollama.ModelName,
                Prompt = prompt,
                Stream = false,
                Options = new OllamaOptions
                {
                    Temperature = _config.Ollama.Temperature,
                    NumPredict = _config.Ollama.MaxTokens,
                    TopK = 5,
                    TopP = 0.3f
                }
            };

            var json = JsonSerializer.Serialize(request);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync($"{_config.Ollama.BaseUrl}/api/generate", content);
            response.EnsureSuccessStatusCode();

            var responseContent = await response.Content.ReadAsStringAsync();
            var ollamaResponse = JsonSerializer.Deserialize<OllamaGenerateResponse>(responseContent);

            return ollamaResponse?.Response ?? string.Empty;
        }

        #endregion

        /// <summary>
        /// Obtient les informations du provider actuel
        /// </summary>
        public ProviderInfo GetCurrentProviderInfo()
        {
            return ProviderInfo.AllProviders.First(p => p.Provider == _config.ActiveProvider);
        }

        /// <summary>
        /// Change de provider et teste la connectivité
        /// </summary>
        public async Task<bool> SwitchProviderAsync(LLMProvider newProvider)
        {
            var oldProvider = _config.ActiveProvider;
            _config.ActiveProvider = newProvider;

            try
            {
                var isConnected = await TestConnectionAsync();
                if (isConnected)
                {
                    _logger.LogInformation("Basculement réussi de {OldProvider} vers {NewProvider}", 
                        oldProvider, newProvider);
                    return true;
                }
                else
                {
                    _config.ActiveProvider = oldProvider; // Rollback
                    return false;
                }
            }
            catch
            {
                _config.ActiveProvider = oldProvider; // Rollback
                return false;
            }
        }
    }

    #region Response Models

    public class GroqResponse
    {
        public GroqChoice[]? choices { get; set; }
    }

    public class GroqChoice
    {
        public GroqMessage? message { get; set; }
    }

    public class GroqMessage
    {
        public string? content { get; set; }
    }

    public class OpenAIResponse
    {
        public OpenAIChoice[]? choices { get; set; }
    }

    public class OpenAIChoice
    {
        public OpenAIMessage? message { get; set; }
    }

    public class OpenAIMessage
    {
        public string? content { get; set; }
    }

    public class ClaudeResponse
    {
        public ClaudeContent[]? content { get; set; }
    }

    public class ClaudeContent
    {
        public string? text { get; set; }
    }

    public class GeminiResponse
    {
        public GeminiCandidate[]? candidates { get; set; }
    }

    public class GeminiCandidate
    {
        public GeminiContent? content { get; set; }
    }

    public class GeminiContent
    {
        public GeminiPart[]? parts { get; set; }
    }

    public class GeminiPart
    {
        public string? text { get; set; }
    }

    #endregion
}