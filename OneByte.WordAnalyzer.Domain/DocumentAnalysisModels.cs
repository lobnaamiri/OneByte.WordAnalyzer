using Newtonsoft.Json;

namespace OneByte.WordAnalyzer.Domain
{
    public class DocumentAnalysisRules
    {
        public Defaults Defaults { get; set; } = new();
        public AllowedValues Allowed { get; set; } = new();
        public List<TextRule> TextRules { get; set; } = new();
        public bool ForceDefaults { get; set; } = true;
    }

    public class Defaults
    {
        public string? FontName { get; set; }
        public int? FontSizePt { get; set; }
        public double? LineSpacing { get; set; }
    }

    public class AllowedValues
    {
        public List<string> Fonts { get; set; } = new();
        public List<int> SizesPt { get; set; } = new();
        public List<double> LineSpacings { get; set; } = new();
    }

    public class TextRule
    {
        public MatchCriteria Match { get; set; } = new();
        public TextRuleProperties Properties { get; set; } = new();
    }

    public class MatchCriteria
    {
        public new string? Equals { get; set; }
        public string? Regex { get; set; }
        public MatchFlags? Flags { get; set; }
    }

    public class MatchFlags
    {
        public bool IgnoreCase { get; set; } = true;
        public bool NormalizeWs { get; set; } = true;
    }

    public class TextRuleProperties
    {
        public string? FontName { get; set; }
        public int? FontSizePt { get; set; }
        public bool? Bold { get; set; }
        public bool? Underline { get; set; }
        public string? Align { get; set; }
        public string? Template { get; set; }
        public bool? Uppercase { get; set; }
        public bool? PageBreakBefore { get; set; }
        public string? ExactText { get; set; }
        public bool? PreserveWs { get; set; }
    }

    public class DocumentAnalysis
    {
        public string File { get; set; } = string.Empty;
        public List<Anomaly> Anomalies { get; set; } = new();
        public AnalysisSummary Summary { get; set; } = new();
    }

    public class Anomaly
    {
        public string Type { get; set; } = string.Empty;
        public int? Paragraph { get; set; }
        public int? Run { get; set; }
        public string Message { get; set; } = string.Empty;
        public string? Suggestion { get; set; }
        public object? Value { get; set; }
        public object? Expected { get; set; }
        public object? Allowed { get; set; }
        public double? ValuePt { get; set; }
        public List<int>? AllowedPt { get; set; }
        public string? ExpectedText { get; set; }
        
        /// <summary>
        /// Texte complet du paragraphe concerné par l'anomalie
        /// </summary>
        public string? ParagraphText { get; set; }
        
        /// <summary>
        /// Texte du run spécifique concerné par l'anomalie (si applicable)
        /// </summary>
        public string? RunText { get; set; }
        
        /// <summary>
        /// Contexte textuel autour de l'anomalie (paragraphes voisins)
        /// </summary>
        public string? TextContext { get; set; }
    }

    public class AnalysisSummary
    {
        public int Total { get; set; }
        public Dictionary<string, int> ByType { get; set; } = new();
    }

    public class CorrectionSummary
    {
        public int TotalCorrections { get; set; }
        public List<string> CorrectionTypes { get; set; } = new();
        public string Message { get; set; } = string.Empty;
    }

    public class ProcessingResult
    {
        public DocumentAnalysisRules Rules { get; set; } = new();
        public object? LlmRules { get; set; }
        public AnalysisSummary AnalysisSummary { get; set; } = new();
        public DocumentAnalysis? Analysis { get; set; }
        public string? Report { get; set; }
        public string? Corrected { get; set; }
        public object? LlmSuggestions { get; set; }
        public string? AnomaliesJson { get; set; }
    }
}
