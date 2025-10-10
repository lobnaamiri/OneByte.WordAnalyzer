using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Caching.Memory;
using OneByte.WordAnalyzer.Domain;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;

namespace OneByte.WordAnalyzer.Services
{
    /// <summary>
    /// Service de cache spécialisé et optimisé pour les règles intelligentes générées par Groq
    /// Évite la régénération coûteuse des règles pour des modèles identiques
    /// </summary>
    public class IntelligentRulesCacheService
    {
        private readonly IMemoryCache _memoryCache;
        private readonly ILogger<IntelligentRulesCacheService> _logger;
        
        // Configuration du cache
        private readonly TimeSpan _defaultCacheDuration = TimeSpan.FromHours(24);
        private readonly string _cacheDirectory;
        private readonly int _maxCacheEntries = 100;

        public IntelligentRulesCacheService(
            IMemoryCache memoryCache,
            ILogger<IntelligentRulesCacheService> logger)
        {
            _memoryCache = memoryCache;
            _logger = logger;
            _cacheDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), 
                "OneByte.WordAnalyzer", "RulesCache");
            
            EnsureCacheDirectoryExists();
        }

        /// <summary>
        /// Récupère les règles depuis le cache (mémoire puis disque) ou retourne null
        /// </summary>
        public async Task<IntelligentModelRules?> GetCachedRulesAsync(string modelText)
        {
            var modelHash = GenerateModelHash(modelText);
            var cacheKey = $"intelligent_rules_{modelHash}";

            try
            {
                // 1. Vérifier le cache mémoire (ultra-rapide)
                if (_memoryCache.TryGetValue(cacheKey, out IntelligentModelRules? memoryRules))
                {
                    _logger.LogInformation("Règles récupérées depuis le cache MÉMOIRE pour modèle {ModelHash}", modelHash[..8]);
                    return memoryRules;
                }

                // 2. Vérifier le cache disque (persistant)
                var diskRules = await LoadFromDiskCacheAsync(modelHash);
                if (diskRules != null)
                {
                    // Remettre en cache mémoire pour la prochaine fois
                    var cacheOptions = new MemoryCacheEntryOptions
                    {
                        AbsoluteExpirationRelativeToNow = _defaultCacheDuration,
                        Priority = CacheItemPriority.High,
                        SlidingExpiration = TimeSpan.FromHours(2)
                    };
                    
                    _memoryCache.Set(cacheKey, diskRules, cacheOptions);
                    
                    _logger.LogInformation("Règles récupérées depuis le cache DISQUE et remises en mémoire pour modèle {ModelHash}", modelHash[..8]);
                    return diskRules;
                }

                _logger.LogInformation("Aucune règle en cache pour modèle {ModelHash} - génération nécessaire", modelHash[..8]);
                return null;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Erreur lors de la récupération du cache pour modèle {ModelHash}", modelHash[..8]);
                return null;
            }
        }

        /// <summary>
        /// Met en cache les règles (mémoire ET disque pour persistance)
        /// </summary>
        public async Task CacheRulesAsync(string modelText, IntelligentModelRules rules)
        {
            var modelHash = GenerateModelHash(modelText);
            var cacheKey = $"intelligent_rules_{modelHash}";

            try
            {
                // 1. Cache mémoire (rapide)
                var cacheOptions = new MemoryCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = _defaultCacheDuration,
                    Priority = CacheItemPriority.High,
                    SlidingExpiration = TimeSpan.FromHours(2),
                    Size = EstimateRulesSize(rules)
                };

                _memoryCache.Set(cacheKey, rules, cacheOptions);

                // 2. Cache disque (persistant)
                await SaveToDiskCacheAsync(modelHash, rules);

                _logger.LogInformation("Règles mises en cache (mémoire + disque) pour modèle {ModelHash} - {RuleCount} règles", 
                    modelHash[..8], rules.AnomalyDetectionRules.Count);

                // 3. Nettoyage automatique si trop d'entrées
                await CleanupOldCacheEntriesAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur lors de la mise en cache pour modèle {ModelHash}", modelHash[..8]);
            }
        }

        /// <summary>
        /// Vérifie si les règles sont en cache (sans les récupérer)
        /// </summary>
        public async Task<bool> AreRulesCachedAsync(string modelText)
        {
            var modelHash = GenerateModelHash(modelText);
            var cacheKey = $"intelligent_rules_{modelHash}";

            // Vérifier cache mémoire
            if (_memoryCache.TryGetValue(cacheKey, out _))
            {
                return true;
            }

            // Vérifier cache disque
            var diskCacheFile = GetDiskCacheFilePath(modelHash);
            return File.Exists(diskCacheFile);
        }

        /// <summary>
        /// Invalide le cache pour un modèle spécifique
        /// </summary>
        public async Task InvalidateCacheAsync(string modelText)
        {
            var modelHash = GenerateModelHash(modelText);
            var cacheKey = $"intelligent_rules_{modelHash}";

            try
            {
                // Supprimer du cache mémoire
                _memoryCache.Remove(cacheKey);

                // Supprimer du cache disque
                var diskCacheFile = GetDiskCacheFilePath(modelHash);
                if (File.Exists(diskCacheFile))
                {
                    File.Delete(diskCacheFile);
                }

                _logger.LogInformation("Cache invalidé pour modèle {ModelHash}", modelHash[..8]);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Erreur lors de l'invalidation du cache pour modèle {ModelHash}", modelHash[..8]);
            }
        }

        /// <summary>
        /// Obtient des statistiques sur le cache
        /// </summary>
        public async Task<CacheStatistics> GetCacheStatisticsAsync()
        {
            var stats = new CacheStatistics
            {
                GeneratedAt = DateTime.UtcNow
            };

            try
            {
                // Statistiques du cache disque
                if (Directory.Exists(_cacheDirectory))
                {
                    var cacheFiles = Directory.GetFiles(_cacheDirectory, "*.json");
                    stats.DiskCacheEntries = cacheFiles.Length;
                    stats.DiskCacheSize = cacheFiles.Sum(f => new FileInfo(f).Length);
                    
                    // Analyser les fichiers de cache
                    foreach (var file in cacheFiles)
                    {
                        try
                        {
                            var creationTime = File.GetCreationTime(file);
                            var lastAccess = File.GetLastAccessTime(file);
                            
                            stats.CacheEntries.Add(new CacheEntryInfo
                            {
                                ModelHash = Path.GetFileNameWithoutExtension(file),
                                CreatedAt = creationTime,
                                LastAccessedAt = lastAccess,
                                FileSizeBytes = new FileInfo(file).Length
                            });
                        }
                        catch (Exception ex)
                        {
                            _logger.LogWarning(ex, "Erreur analyse fichier cache {File}", file);
                        }
                    }
                }

                stats.OldestCacheEntry = stats.CacheEntries.Any() 
                    ? stats.CacheEntries.Min(e => e.CreatedAt) 
                    : (DateTime?)null;
                
                stats.NewestCacheEntry = stats.CacheEntries.Any() 
                    ? stats.CacheEntries.Max(e => e.CreatedAt) 
                    : (DateTime?)null;

                _logger.LogInformation("Statistiques cache: {DiskEntries} entrées disque, {DiskSize} bytes", 
                    stats.DiskCacheEntries, stats.DiskCacheSize);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur lors de la génération des statistiques de cache");
            }

            return stats;
        }

        /// <summary>
        /// Nettoie les entrées de cache anciennes
        /// </summary>
        public async Task CleanupOldCacheEntriesAsync()
        {
            try
            {
                if (!Directory.Exists(_cacheDirectory))
                    return;

                var cacheFiles = Directory.GetFiles(_cacheDirectory, "*.json");
                
                if (cacheFiles.Length <= _maxCacheEntries)
                    return;

                // Trier par date d'accès (les plus anciens d'abord)
                var fileInfos = cacheFiles.Select(f => new FileInfo(f))
                                         .OrderBy(f => f.LastAccessTime)
                                         .ToArray();

                var filesToDelete = fileInfos.Take(fileInfos.Length - _maxCacheEntries);
                var deletedCount = 0;

                foreach (var fileInfo in filesToDelete)
                {
                    try
                    {
                        fileInfo.Delete();
                        deletedCount++;
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Impossible de supprimer le fichier cache {File}", fileInfo.FullName);
                    }
                }

                if (deletedCount > 0)
                {
                    _logger.LogInformation("Nettoyage cache: {DeletedCount} entrées anciennes supprimées", deletedCount);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur lors du nettoyage du cache");
            }
        }

        /// <summary>
        /// Vide complètement le cache (mémoire + disque)
        /// </summary>
        public async Task ClearAllCacheAsync()
        {
            try
            {
                // Vider le cache mémoire (partiellement - on peut pas tout vider)
                // Note: IMemoryCache n'a pas de méthode Clear(), on se contente d'un avertissement
                _logger.LogWarning("Cache mémoire : redémarrage de l'application recommandé pour un nettoyage complet");

                // Vider le cache disque
                if (Directory.Exists(_cacheDirectory))
                {
                    var cacheFiles = Directory.GetFiles(_cacheDirectory, "*.json");
                    var deletedCount = 0;

                    foreach (var file in cacheFiles)
                    {
                        try
                        {
                            File.Delete(file);
                            deletedCount++;
                        }
                        catch (Exception ex)
                        {
                            _logger.LogWarning(ex, "Impossible de supprimer {File}", file);
                        }
                    }

                    _logger.LogInformation("Cache disque vidé : {DeletedCount} entrées supprimées", deletedCount);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur lors du vidage du cache");
            }
        }

        #region Private Methods

        private string GenerateModelHash(string modelText)
        {
            // Normaliser le texte avant le hachage (pour éviter des différences dues aux espaces/retours à la ligne)
            var normalizedText = NormalizeTextForHashing(modelText);
            
            using var sha256 = SHA256.Create();
            var hashBytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(normalizedText));
            return Convert.ToBase64String(hashBytes).Replace('/', '_').Replace('+', '-')[..22]; // URL-safe
        }

        private string NormalizeTextForHashing(string text)
        {
            // Normalisation pour le cache : supprime les variations mineures d'espacement
            return text.Trim()
                      .Replace("\r\n", "\n")
                      .Replace("\r", "\n")
                      .Replace("\t", " ");
        }

        private async Task<IntelligentModelRules?> LoadFromDiskCacheAsync(string modelHash)
        {
            var filePath = GetDiskCacheFilePath(modelHash);
            
            if (!File.Exists(filePath))
                return null;

            try
            {
                // Vérifier l'âge du fichier
                var fileInfo = new FileInfo(filePath);
                if (DateTime.UtcNow - fileInfo.CreationTimeUtc > _defaultCacheDuration)
                {
                    _logger.LogInformation("Cache disque expiré pour {ModelHash}, suppression", modelHash[..8]);
                    File.Delete(filePath);
                    return null;
                }

                // Mettre à jour la date d'accès
                File.SetLastAccessTime(filePath, DateTime.Now);

                var json = await File.ReadAllTextAsync(filePath);
                var rules = JsonSerializer.Deserialize<IntelligentModelRules>(json, GetJsonSerializerOptions());
                
                return rules;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Erreur lecture cache disque pour {ModelHash}", modelHash[..8]);
                
                // Supprimer le fichier corrompu
                try { File.Delete(filePath); } catch { }
                
                return null;
            }
        }

        private async Task SaveToDiskCacheAsync(string modelHash, IntelligentModelRules rules)
        {
            var filePath = GetDiskCacheFilePath(modelHash);
            
            try
            {
                var json = JsonSerializer.Serialize(rules, GetJsonSerializerOptions());
                await File.WriteAllTextAsync(filePath, json);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Erreur sauvegarde cache disque pour {ModelHash}", modelHash[..8]);
            }
        }

        private string GetDiskCacheFilePath(string modelHash)
        {
            return Path.Combine(_cacheDirectory, $"{modelHash}.json");
        }

        private void EnsureCacheDirectoryExists()
        {
            try
            {
                if (!Directory.Exists(_cacheDirectory))
                {
                    Directory.CreateDirectory(_cacheDirectory);
                    _logger.LogInformation("Répertoire de cache créé: {CacheDirectory}", _cacheDirectory);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Impossible de créer le répertoire de cache {CacheDirectory}", _cacheDirectory);
            }
        }

        private long EstimateRulesSize(IntelligentModelRules rules)
        {
            // Estimation approximative de la taille mémoire des règles
            var baseSize = 1000; // Taille de base de l'objet
            var rulesSize = rules.AnomalyDetectionRules.Count * 500; // ~500 bytes par règle
            var textSize = rules.ModelText?.Length ?? 0;
            
            return baseSize + rulesSize + textSize;
        }

        private JsonSerializerOptions GetJsonSerializerOptions()
        {
            return new JsonSerializerOptions
            {
                WriteIndented = true,
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            };
        }

        #endregion
    }

    #region Supporting Models

    public class CacheStatistics
    {
        public DateTime GeneratedAt { get; set; }
        public int DiskCacheEntries { get; set; }
        public long DiskCacheSize { get; set; }
        public DateTime? OldestCacheEntry { get; set; }
        public DateTime? NewestCacheEntry { get; set; }
        public List<CacheEntryInfo> CacheEntries { get; set; } = new();
        
        public string FormattedDiskSize => FormatBytes(DiskCacheSize);
        
        private string FormatBytes(long bytes)
        {
            if (bytes < 1024) return $"{bytes} B";
            if (bytes < 1024 * 1024) return $"{bytes / 1024:F1} KB";
            return $"{bytes / (1024 * 1024):F1} MB";
        }
    }

    public class CacheEntryInfo
    {
        public string ModelHash { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public DateTime LastAccessedAt { get; set; }
        public long FileSizeBytes { get; set; }
        public TimeSpan Age => DateTime.UtcNow - CreatedAt;
        public bool IsRecent => Age < TimeSpan.FromHours(24);
    }

    #endregion
}