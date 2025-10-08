using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using OneByte.WordAnalyzer.Domain;
using System.Text.RegularExpressions;

namespace OneByte.WordAnalyzer.Services
{
    public class ModelReader
    {
        private static readonly Regex ColonUpperRe = new(@"^[^\S\r\n]*[A-ZÉÈÀÙÂÊÎÔÛÄËÏÖÜ0-9][A-Z0-9ÉÈÀÙÂÊÎÔÛÄËÏÖÜ \-']*:\s*$", RegexOptions.Compiled);
        private static readonly Regex PresSecRe = new(@"\bLE\s+PRESIDENT\b.*\bLE\s+SECRETAIRE\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex DecisionRe = new(@"^(PREMI[EÈ]RE|DEUXI[EÈ]ME|TROISI[EÈ]ME|QUATRI[EÈ]ME|CINQUI[EÈ]ME)\s+DECISION\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public DocumentAnalysisRules ExtractRules(string modelPath)
        {
            var rules = new DocumentAnalysisRules();
            var fonts = new Dictionary<string, int>();
            var sizes = new Dictionary<int, int>();
            var lineSpacings = new Dictionary<double, int>();
            var textRules = new List<TextRule>();
            var textRulesSeen = new HashSet<string>();

            using var document = WordprocessingDocument.Open(modelPath, false);
            var body = document.MainDocumentPart?.Document?.Body;
            if (body == null) return rules;

            var paragraphs = body.Elements<Paragraph>().ToList();
            
            for (int pIdx = 0; pIdx < paragraphs.Count; pIdx++)
            {
                var paragraph = paragraphs[pIdx];
                var paragraphNumber = pIdx + 1;
                var text = GetParagraphText(paragraph);

                // Analyser l'interligne
                var lineSpacing = GetEffectiveLineSpacing(paragraph);
                if (lineSpacing.HasValue)
                {
                    var roundedLs = Math.Round(lineSpacing.Value, 2);
                    lineSpacings[roundedLs] = lineSpacings.GetValueOrDefault(roundedLs) + 1;
                }

                // Analyser les runs pour polices et tailles
                foreach (var run in paragraph.Elements<Run>())
                {
                    var fontName = GetFontName(run);
                    if (!string.IsNullOrEmpty(fontName))
                    {
                        fonts[fontName] = fonts.GetValueOrDefault(fontName) + 1;
                    }

                    var fontSize = GetFontSize(run);
                    if (fontSize.HasValue)
                    {
                        var roundedSize = (int)Math.Round(fontSize.Value);
                        sizes[roundedSize] = sizes.GetValueOrDefault(roundedSize) + 1;
                    }
                }

                // Détection spécifique des décisions (PREMIÈRE DECISION, etc.)
                if (DecisionRe.IsMatch(text))
                {
                    var normalizedText = NormalizeText(text);
                    var decisionRule = CreateDecisionRule(paragraph, text, normalizedText, paragraphNumber);
                    textRules.Add(decisionRule);
                }
                // Détection de titres de type "... :" en MAJUSCULES
                else if (ColonUpperRe.IsMatch(text))
                {
                    var normalizedText = NormalizeText(text);
                    var textRule = CreateTextRule(paragraph, text, normalizedText, isColonUpperTitle: true);
                    textRules.Add(textRule);
                }

            
                // Bloc signatures
                if (PresSecRe.IsMatch(text))
                {
                    var signatureRule = CreateSignatureRule(paragraph, text);
                    textRules.Add(signatureRule);
                }
            }

            // Construire les règles finales
            rules.Defaults = new Defaults
            {
                FontName = GetMostCommon(fonts),
                FontSizePt = GetMostCommonValue(sizes),
                LineSpacing = GetMostCommonValue(lineSpacings)
            };

            rules.Allowed = new AllowedValues
            {
                Fonts = fonts.Keys.OrderBy(f => f).ToList(),
                SizesPt = sizes.Keys.OrderBy(s => s).ToList(),
                LineSpacings = lineSpacings.Keys.OrderBy(ls => ls).ToList()
            };

            rules.TextRules = textRules;
            rules.ForceDefaults = true;

            return rules;
        }

        private static string GetParagraphText(Paragraph paragraph)
        {
            return paragraph.InnerText ?? string.Empty;
        }

        private static double? GetEffectiveLineSpacing(Paragraph paragraph)
        {
            var paragraphProperties = paragraph.ParagraphProperties;
            var spacing = paragraphProperties?.SpacingBetweenLines;
            
            if (spacing?.Line != null)
            {
                if (int.TryParse(spacing.Line.Value, out var lineValue))
                {
                    return lineValue / 240.0; // Conversion des unités Word
                }
            }

            return null;
        }

        private static string? GetFontName(Run run)
        {
            var runProperties = run.RunProperties;
            var runFonts = runProperties?.RunFonts;
            return runFonts?.Ascii?.Value;
        }

        private static double? GetFontSize(Run run)
        {
            var runProperties = run.RunProperties;
            var fontSize = runProperties?.FontSize;
            if (fontSize?.Val != null && int.TryParse(fontSize.Val.Value, out var size))
            {
                return size / 2.0; // Conversion demi-points vers points
            }
            return null;
        }

        private static string NormalizeText(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            var normalized = text.Replace("\u00A0", " ").Trim();
            normalized = Regex.Replace(normalized, @"\s+", " ");
            return normalized.ToUpperInvariant();
        }

        private static string NormalizeWhitespace(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            var normalized = text.Replace("\u00A0", " ").Trim();
            return Regex.Replace(normalized, @"\s+", " ");
        }

        private static TextRule CreateTextRule(Paragraph paragraph, string originalText, string normalizedText, bool isColonUpperTitle)
        {
            var runs = paragraph.Elements<Run>().ToList();
            var runFonts = new Dictionary<string, int>();
            var runSizes = new Dictionary<int, int>();
            var boldValues = new List<bool?>();
            var underlineValues = new List<bool?>();

            foreach (var run in runs)
            {
                var fontName = GetFontName(run);
                if (!string.IsNullOrEmpty(fontName))
                {
                    runFonts[fontName] = runFonts.GetValueOrDefault(fontName) + 1;
                }

                var fontSize = GetFontSize(run);
                if (fontSize.HasValue)
                {
                    var roundedSize = (int)Math.Round(fontSize.Value);
                    runSizes[roundedSize] = runSizes.GetValueOrDefault(roundedSize) + 1;
                }

                boldValues.Add(GetBoldValue(run));
                underlineValues.Add(GetUnderlineValue(run));
            }

            return new TextRule
            {
                Match = new MatchCriteria
                {
                    Equals = normalizedText
                },
                Properties = new TextRuleProperties
                {
                    FontName = GetMostCommon(runFonts),
                    FontSizePt = GetMostCommonValue(runSizes),
                    Bold = GetBooleanMajority(boldValues),
                    Underline = GetBooleanMajority(underlineValues),
                    Align = GetAlignment(paragraph),
                    Template = originalText,
                    Uppercase = IsUppercaseBlock(originalText),
                    PageBreakBefore = GetPageBreakBefore(paragraph)
                }
            };
        }

        private static TextRule CreateDecisionRule(Paragraph paragraph, string originalText, string normalizedText, int paragraphNumber)
        {
            var runs = paragraph.Elements<Run>().ToList();
            var runFonts = new Dictionary<string, int>();
            var runSizes = new Dictionary<int, int>();
            var boldValues = new List<bool?>();
            var underlineValues = new List<bool?>();

            foreach (var run in runs)
            {
                var fontName = GetFontName(run);
                if (!string.IsNullOrEmpty(fontName))
                {
                    runFonts[fontName] = runFonts.GetValueOrDefault(fontName) + 1;
                }

                var fontSize = GetFontSize(run);
                if (fontSize.HasValue)
                {
                    var roundedSize = (int)Math.Round(fontSize.Value);
                    runSizes[roundedSize] = runSizes.GetValueOrDefault(roundedSize) + 1;
                }

                boldValues.Add(GetBoldValue(run));
                underlineValues.Add(GetUnderlineValue(run));
            }

            return new TextRule
            {
                Match = new MatchCriteria
                {
                    Regex = @"^(PREMI[EÈ]RE|DEUXI[EÈ]ME|TROISI[EÈ]ME|QUATRI[EÈ]ME|CINQUI[EÈ]ME)\s+DECISION\b",
                    Flags = new MatchFlags { IgnoreCase = true, NormalizeWs = true }
                },
                Properties = new TextRuleProperties
                {
                    FontName = GetMostCommon(runFonts),
                    FontSizePt = GetMostCommonValue(runSizes),
                    Bold = GetBooleanMajority(boldValues),
                    Underline = GetBooleanMajority(underlineValues),
                    Align = GetAlignment(paragraph),
                    Template = originalText,
                    Uppercase = IsUppercaseBlock(originalText),
                    PageBreakBefore = GetPageBreakBefore(paragraph)
                    // Position structurelle pour comparaison future avec le document d'entrée
                    // TODO: Ajouter des propriétés pour stocker la position structurelle (paragraphNumber, etc.)
                }
            };
        }

        private static TextRule CreateSignatureRule(Paragraph paragraph, string text)
        {
            return new TextRule
            {
                Match = new MatchCriteria
                {
                    Regex = @"LE\s+PRESIDENT.*LE\s+SECRETAIRE",
                    Flags = new MatchFlags { IgnoreCase = true, NormalizeWs = true }
                },
                Properties = new TextRuleProperties
                {
                    Align = GetAlignment(paragraph),
                    ExactText = text,
                    PreserveWs = true
                }
            };
        }

        private static bool? GetBoldValue(Run run)
        {
            var runProperties = run.RunProperties;
            var bold = runProperties?.Bold;
            if (bold != null)
            {
                return bold.Val?.Value != false;
            }
            return null;
        }

        private static bool? GetUnderlineValue(Run run)
        {
            var runProperties = run.RunProperties;
            var underline = runProperties?.Underline;
            return underline != null && underline.Val != null;
        }

        private static string? GetAlignment(Paragraph paragraph)
        {
            var paragraphProperties = paragraph.ParagraphProperties;
            var justification = paragraphProperties?.Justification;
            
            if (justification?.Val != null)
            {
                var value = justification.Val.Value;
                if (value == JustificationValues.Left) return "left";
                if (value == JustificationValues.Center) return "center";
                if (value == JustificationValues.Right) return "right";
                if (value == JustificationValues.Both) return "justify";
            }
            
            return null;
        }

        private static bool IsUppercaseBlock(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            var s = NormalizeWhitespace(text);
            var hasAlpha = s.Any(char.IsLetter);
            return hasAlpha && s.ToUpperInvariant() == s;
        }

        private static bool GetPageBreakBefore(Paragraph paragraph)
        {
            var paragraphProperties = paragraph.ParagraphProperties;
            return paragraphProperties?.PageBreakBefore?.Val?.Value == true;
        }

        private static bool? GetBooleanMajority(List<bool?> values)
        {
            var trueCount = values.Count(v => v == true);
            var falseCount = values.Count(v => v == false);

            if (trueCount > falseCount && trueCount > 0) return true;
            if (falseCount > trueCount && falseCount > 0) return false;
            return null;
        }

        private static T? GetMostCommon<T>(Dictionary<T, int> counter) where T : class
        {
            return counter.Count > 0 ? counter.OrderByDescending(kvp => kvp.Value).First().Key : null;
        }

        private static T? GetMostCommonValue<T>(Dictionary<T, int> counter) where T : struct
        {
            return counter.Count > 0 ? counter.OrderByDescending(kvp => kvp.Value).First().Key : null;
        }
    }
}
