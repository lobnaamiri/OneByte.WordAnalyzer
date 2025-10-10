using Microsoft.Extensions.Caching.Memory;
using OneByte.WordAnalyzer.Domain;
using System.Security.Cryptography;
using System.Text;

namespace OneByte.WordAnalyzer.Services
{
    /// <summary>
    /// Service de cache pour optimiser les performances du LLM
    /// </summary>
    public class LLMCacheService
    {
        private readonly IMemoryCache _cache;
        private readonly TimeSpan _cacheExpiry = TimeSpan.FromHours(24);

        public LLMCacheService(IMemoryCache cache)
        {
            _cache = cache;
        }

        /// <summary>
        /// Génère une clé de cache basée sur le texte et les paramètres
        /// </summary>
        private string GenerateCacheKey(string text, string prompt = "")
        {
            using var sha256 = SHA256.Create();
            var combined = $"{text}|{prompt}";
            var hashBytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(combined));
            return Convert.ToBase64String(hashBytes)[..16]; // Prendre les 16 premiers caractères
        }

        /// <summary>
        /// Tente de récupérer une analyse depuis le cache
        /// </summary>
        public List<LLMAnomaly>? GetCachedAnalysis(string text, string prompt = "")
        {
            var key = GenerateCacheKey(text, prompt);
            return _cache.Get<List<LLMAnomaly>>(key);
        }

        /// <summary>
        /// Met en cache une analyse
        /// </summary>
        public void CacheAnalysis(string text, List<LLMAnomaly> anomalies, string prompt = "")
        {
            var key = GenerateCacheKey(text, prompt);
            _cache.Set(key, anomalies, _cacheExpiry);
        }

        /// <summary>
        /// Vide le cache
        /// </summary>
        public void ClearCache()
        {
            if (_cache is MemoryCache memoryCache)
            {
                memoryCache.Compact(1.0);
            }
        }

        /// <summary>
        /// Vérifie si une analyse est en cache
        /// </summary>
        public bool HasCachedAnalysis(string text, string prompt = "")
        {
            var key = GenerateCacheKey(text, prompt);
            return _cache.TryGetValue(key, out _);
        }
    }
}