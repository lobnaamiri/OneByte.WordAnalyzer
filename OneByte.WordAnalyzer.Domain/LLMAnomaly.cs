namespace OneByte.WordAnalyzer.Domain
{
    /// <summary>
    /// Représente une anomalie détectée par le modèle de langage (LLM)
    /// </summary>
    public class LLMAnomaly : Anomaly
    {
        /// <summary>
        /// Type spécifique d'anomalie LLM
        /// </summary>
        public LLMAnomalyType LLMAnomalyType { get; set; }

        /// <summary>
        /// Score de confiance de la détection (0-100)
        /// </summary>
        public int ConfidenceScore { get; set; }

        /// <summary>
        /// Explication détaillée du problème
        /// </summary>
        public string Explanation { get; set; } = string.Empty;

        /// <summary>
        /// Texte original analysé
        /// </summary>
        public string OriginalText { get; set; } = string.Empty;

        /// <summary>
        /// Texte suggéré en remplacement
        /// </summary>
        public string SuggestedText { get; set; } = string.Empty;

        /// <summary>
        /// Constructeur
        /// </summary>
        public LLMAnomaly()
        {
            Type = "LLM_Detected"; // Utilise le champ Type existant
        }

        /// <summary>
        /// Retourne une description formatée de l'anomalie LLM
        /// </summary>
        public override string ToString()
        {
            return $"[LLM-{LLMAnomalyType}] {Message} (Confiance: {ConfidenceScore}%)";
        }
    }
}
