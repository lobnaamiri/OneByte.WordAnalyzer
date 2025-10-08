namespace OneByte.WordAnalyzer.Domain
{
    /// <summary>
    /// Configuration pour le service LLM
    /// </summary>
    public class LLMConfiguration
    {
        /// <summary>
        /// URL de base pour l'API Ollama (par défaut: http://localhost:11434)
        /// </summary>
        public string BaseUrl { get; set; } = "http://localhost:11434";

        /// <summary>
        /// Nom du modèle à utiliser
        /// </summary>
        public string ModelName { get; set; } = "llama3.2:3b";

        /// <summary>
        /// Température pour la génération (0.0 - 2.0)
        /// </summary>
        public float Temperature { get; set; } = 0.3f;

        /// <summary>
        /// Nombre maximum de tokens à générer
        /// </summary>
        public int MaxTokens { get; set; } = 500;

        /// <summary>
        /// Timeout pour les requêtes en secondes
        /// </summary>
        public int TimeoutSeconds { get; set; } = 60;

        /// <summary>
        /// Indique si le service LLM est activé
        /// </summary>
        public bool IsEnabled { get; set; } = true;
    }
}
