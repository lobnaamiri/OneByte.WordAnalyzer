namespace OneByte.WordAnalyzer.Domain
{
    /// <summary>
    /// Types d'anomalies détectées par le modèle de langage (LLM)
    /// </summary>
    public enum LLMAnomalyType
    {
        /// <summary>
        /// Problèmes de cohérence dans le texte
        /// </summary>
        Coherence = 1,

        /// <summary>
        /// Problèmes de style d'écriture
        /// </summary>
        Style = 2,

        /// <summary>
        /// Incohérences terminologiques
        /// </summary>
        Terminology = 3,

        /// <summary>
        /// Problèmes de ton ou de registre de langue
        /// </summary>
        Tone = 4,

        /// <summary>
        /// Répétitions ou redondances
        /// </summary>
        Repetition = 5,

        /// <summary>
        /// Problèmes de clarté ou d'ambiguïté
        /// </summary>
        Clarity = 6,

        /// <summary>
        /// Problèmes de structure ou d'organisation
        /// </summary>
        Structure = 7,

        /// <summary>
        /// Erreurs grammaticales complexes
        /// </summary>
        AdvancedGrammar = 8,

        /// <summary>
        /// Problèmes de logique ou de raisonnement
        /// </summary>
        Logic = 9,

        /// <summary>
        /// Suggestions d'amélioration générale
        /// </summary>
        Improvement = 10,

        /// <summary>
        /// Problèmes d'espaces inutiles ou multiples
        /// </summary>
        ExtraSpaces = 11,

        /// <summary>
        /// Problèmes d'interligne détectés par rapport au modèle
        /// </summary>
        LineSpacing = 12,

        /// <summary>
        /// Problèmes de ponctuation et espacement
        /// </summary>
        PunctuationSpacing = 13,

        /// <summary>
        /// Utilisation incorrecte des crochets [] ou autres caractères spéciaux
        /// </summary>
        SpecialCharacters = 14,

        /// <summary>
        /// Problèmes de formatage détectés par rapport au modèle de référence
        /// </summary>
        ModelFormatting = 15,

        /// <summary>
        /// Incohérences dans les retours à la ligne par rapport au modèle
        /// </summary>
        ModelLineBreaks = 16,

        /// <summary>
        /// Paragraphe manquant par rapport au modèle de référence
        /// </summary>
        MissingParagraph = 17,

        /// <summary>
        /// Structure du document incomplète par rapport au modèle
        /// </summary>
        IncompleteStructure = 18
    }
}
