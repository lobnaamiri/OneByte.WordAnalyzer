using System.Text.Json.Serialization;

namespace OneByte.WordAnalyzer.Domain
{
    /// <summary>
    /// Règles intelligentes générées depuis un document modèle
    /// </summary>
    public class IntelligentModelRules
    {
        public string ModelText { get; set; } = string.Empty;
        public ModelStructureAnalysis StructureAnalysis { get; set; } = new();
        public List<ValidationRule> ValidationRules { get; set; } = new();
        public List<AnomalyDetectionRule> AnomalyDetectionRules { get; set; } = new();
        public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;
    }

    /// <summary>
    /// Analyse de la structure d'un document modèle
    /// </summary>
    public class ModelStructureAnalysis
    {
        public string DocumentType { get; set; } = string.Empty;
        public List<MandatorySection> MandatorySections { get; set; } = new();
        public FormattingRules? FormattingRules { get; set; }
        public List<SpecialPattern> SpecialPatterns { get; set; } = new();
    }

    /// <summary>
    /// Section obligatoire identifiée dans le modèle
    /// </summary>
    public class MandatorySection
    {
        public int Order { get; set; }
        public string SectionName { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        public bool IsRequired { get; set; } = true;
        public List<string> KeyIndicators { get; set; } = new();
    }

    /// <summary>
    /// Règles de formatage détectées dans le modèle
    /// </summary>
    public class FormattingRules
    {
        public string DefaultFont { get; set; } = string.Empty;
        public int DefaultSize { get; set; }
        public double LineSpacing { get; set; }
        public List<string> SpecialFormatting { get; set; } = new();
    }

    /// <summary>
    /// Pattern spécial détecté dans le modèle (crochets, champs variables, etc.)
    /// </summary>
    public class SpecialPattern
    {
        public string Type { get; set; } = string.Empty;
        public string Pattern { get; set; } = string.Empty;
        public string Usage { get; set; } = string.Empty;
    }

    /// <summary>
    /// Règle de validation générique
    /// </summary>
    public class ValidationRule
    {
        public LLMAnomalyType Type { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Detection { get; set; } = string.Empty;
        public string ErrorMessage { get; set; } = string.Empty;
        public ValidationSeverity Severity { get; set; } = ValidationSeverity.Medium;
    }

    /// <summary>
    /// Règle de détection d'anomalies générée intelligemment
    /// </summary>
    public class AnomalyDetectionRule
    {
        public LLMAnomalyType Type { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string DetectionPrompt { get; set; } = string.Empty;
        public ValidationSeverity Severity { get; set; } = ValidationSeverity.Medium;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    /// <summary>
    /// Règles de validation LLM (pour compatibilité)
    /// </summary>
    public class LLMValidationRules
    {
        public string ModelHash { get; set; } = string.Empty;
        public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;
        public List<LLMValidationPattern> ValidationPatterns { get; set; } = new();
    }

    /// <summary>
    /// Pattern de validation LLM
    /// </summary>
    public class LLMValidationPattern
    {
        public LLMAnomalyType Type { get; set; }
        public string ValidationPrompt { get; set; } = string.Empty;
        public ValidationSeverity Severity { get; set; } = ValidationSeverity.Medium;
        public string Description { get; set; } = string.Empty;
    }

    // Note: ValidationSeverity est déjà défini dans LLMAnomaly.cs
}