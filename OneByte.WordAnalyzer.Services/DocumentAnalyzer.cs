using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using OneByte.WordAnalyzer.Domain;
using System.Text.RegularExpressions;

namespace OneByte.WordAnalyzer.Services
{
    public class DocumentAnalyzer
    {
        private static readonly Regex DoubleSpaceRe = new(@" {2,}", RegexOptions.Compiled);
        private static readonly Regex PresSecRe = new(@"\bLE\s+PRESIDENT\b.*\bLE\s+SECRETAIRE\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex MonsMadameRe = new(@"^\s*MONSIEUR/\s*MADAME.*SECR[ÉE]TAIRE", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        
        // Nouvelles règles de signature
        private static readonly Regex AcceptationPresidentRe = new(@"^\s*Bon pour acceptation de mes fonctions\s*De Président du Conseil d'Administration\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex AcceptationDirecteurRe = new(@"^\s*Bon pour acceptation de mes fonctions\s*de Directeur Général\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex PresSecDirRe = new(@"\bLE\s+PRESIDENT\b.*\bLE\s+SECRETAIRE\b.*\bLE\s+DIRECTEUR\s+GENERAL\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex LesAdministrateursRe = new(@"^\s*LES\s+ADMINISTRATEURS\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex SignatureLinesRe = new(@"^\s*(_{10,}|\[●\]|\s|\t)+\s*$", RegexOptions.Compiled);
        // Regex pour détecter [●] isolé (pas dans du texte normal)
        private static readonly Regex IsolatedBulletSymbolRe = new(@"^\s*\[●\]\s*$", RegexOptions.Compiled);

        public DocumentAnalyzer()
        {
        }

        public async Task<DocumentAnalysis> AnalyzeDocumentAsync(string inputPath, DocumentAnalysisRules rules)
        {
            var analysis = new DocumentAnalysis { File = inputPath };
            var anomalies = new List<Anomaly>();
            var paragraphTexts = new List<string>(); // Pour stocker le texte de chaque paragraphe
            var paragraphsForLLM = new Dictionary<int, string>(); // Pour l'analyse LLM

            var allowedFonts = rules.Allowed.Fonts.ToHashSet();
            var allowedSizes = rules.Allowed.SizesPt.ToHashSet();
            var allowedLineSpacings = rules.Allowed.LineSpacings.ToHashSet();

            var textRules = rules.TextRules ?? new List<TextRule>();
            var matchedRules = new bool[textRules.Count];

            using var document = WordprocessingDocument.Open(inputPath, false);
            var body = document.MainDocumentPart?.Document?.Body;
            if (body == null) return analysis;

            var paragraphs = body.Elements<Paragraph>().ToList();
            
            // Stocker d'abord tous les textes de paragraphes
            for (int i = 0; i < paragraphs.Count; i++)
            {
                var paraText = paragraphs[i].InnerText ?? string.Empty;
                paragraphTexts.Add(paraText);
                
                // Collecter les paragraphes significatifs pour l'analyse LLM
                if (!string.IsNullOrWhiteSpace(paraText) && paraText.Length > 10)
                {
                    paragraphsForLLM[i + 1] = paraText;
                }
            }
            
            for (int pIdx = 0; pIdx < paragraphs.Count; pIdx++)
            {
                var para = paragraphs[pIdx];
                var text = para.InnerText ?? string.Empty;
                var paragraphNumber = pIdx + 1;
                
                // IGNORER les paragraphes vides - ne pas les analyser
                if (string.IsNullOrWhiteSpace(text))
                {
                    System.Diagnostics.Debug.WriteLine($"PARAGRAPHE VIDE IGNORÉ: P{paragraphNumber}");
                    continue; // Passer au paragraphe suivant sans analyser celui-ci
                }

                // Détecter doubles espaces
                if (DoubleSpaceRe.IsMatch(text))
                {
                    anomalies.Add(CreateAnomalyWithParagraphContext(
                        "double_space", paragraphNumber, null,
                        "Doubles espaces détectés.", "Remplacer par un seul espace.", 
                        text));
                }


                // Vérifier l'interligne
                var lineSpacing = GetEffectiveLineSpacing(para);
                if (allowedLineSpacings.Count > 0)
                {
                    var roundedLs = lineSpacing.HasValue ? Math.Round(lineSpacing.Value, 2) : (double?)null;
                    if (!roundedLs.HasValue || !allowedLineSpacings.Any(als => Math.Abs(als - roundedLs.Value) < 0.01))
                    {
                        var anomaly = CreateAnomalyWithParagraphContext(
                            "line_spacing", paragraphNumber, null,
                            "Interligne non conforme.", $"Utiliser interligne {rules.Defaults.LineSpacing}.", 
                            text, roundedLs);
                        anomaly.Allowed = allowedLineSpacings.OrderBy(x => x).ToList();
                        anomalies.Add(anomaly);
                    }
                }

                // Vérifier les runs
                var runs = para.Elements<Run>().ToList();
                for (int rIdx = 0; rIdx < runs.Count; rIdx++)
                {
                    var run = runs[rIdx];
                    var runNumber = rIdx + 1;
                    
                    // IGNORER les runs vides - ne pas les analyser
                    var runText = run.InnerText ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(runText))
                    {
                        continue; // Passer au run suivant sans analyser celui-ci
                    }

                    // Vérifier la police
                    var fontName = GetFontName(run);
                    if (allowedFonts.Count > 0 && (string.IsNullOrEmpty(fontName) || !allowedFonts.Contains(fontName)))
                    {
                        var anomaly = CreateAnomalyWithRunContext(
                            "font_name", paragraphNumber, runNumber,
                            "Police non conforme.", $"Utiliser la police {rules.Defaults.FontName}.", 
                            text, runText, fontName);
                        anomaly.Allowed = allowedFonts.OrderBy(x => x).ToList();
                        anomalies.Add(anomaly);
                    }

                    // Vérifier la taille
                    var fontSize = GetFontSize(run);
                    var roundedSize = fontSize.HasValue ? (int)Math.Round(fontSize.Value) : (int?)null;
                    if (allowedSizes.Count > 0 && (!roundedSize.HasValue || !allowedSizes.Contains(roundedSize.Value)))
                    {
                        var anomaly = CreateAnomalyWithRunContext(
                            "font_size", paragraphNumber, runNumber,
                            "Taille de police non conforme.", $"Utiliser taille {rules.Defaults.FontSizePt} pt.", 
                            text, runText, fontSize);
                        anomaly.AllowedPt = allowedSizes.OrderBy(x => x).ToList();
                        anomalies.Add(anomaly);
                    }
                }


                // Bloc signatures
                var normalizedText = NormalizeText(text);
                if (PresSecRe.IsMatch(text))
                {
                if (!GetPageBreakBefore(para))
                {
                    anomalies.Add(CreateAnomalyWithParagraphContext(
                        "sign_block_pagebreak", paragraphNumber, null,
                        "Le bloc signatures doit commencer sur une nouvelle page.", "Insérer un saut de page avant ce paragraphe.", text));
                }
                }

                // Règle MONSIEUR/MADAME
                if (MonsMadameRe.IsMatch(normalizedText))
                {
                    var runs2 = para.Elements<Run>().ToList();
                    for (int rIdx = 0; rIdx < runs2.Count; rIdx++)
                    {
                        var run = runs2[rIdx];
                        if (GetUnderlineValue(run) == true)
                        {
                            anomalies.Add(CreateAnomalyWithParagraphContext(
                                "monsieur_madame_no_underline", paragraphNumber, rIdx + 1,
                                "Cette ligne ne doit pas être soulignée.", "Supprimer le soulignement.", text));
                        }
                    }
                }
                
                // Nouvelles règles de signature
                
                // Texte d'acceptation Président
                if (AcceptationPresidentRe.IsMatch(text))
                {
                    AnalyzeAcceptationText(anomalies, para, text, paragraphNumber, "président");
                }
                
                // Texte d'acceptation Directeur
                if (AcceptationDirecteurRe.IsMatch(text))
                {
                    AnalyzeAcceptationText(anomalies, para, text, paragraphNumber, "directeur");
                }
                
                // Ligne LE PRESIDENT ... LE SECRETAIRE ... LE DIRECTEUR GENERAL
                if (PresSecDirRe.IsMatch(text))
                {
                    AnalyzePresSecDirLine(anomalies, para, text, paragraphNumber);
                }
                
                // Ligne LES ADMINISTRATEURS
                if (LesAdministrateursRe.IsMatch(text))
                {
                    AnalyzeLesAdministrateurs(anomalies, para, text, paragraphNumber);
                }
                
                // Lignes de signature avec underscores OU [●] isolé (pas dans du texte normal)
                bool isSignatureLine = SignatureLinesRe.IsMatch(text) || IsolatedBulletSymbolRe.IsMatch(text);
                
                // DEBUG: Ajouter un log pour identifier les lignes de signature
                if (text.Contains("●") || text.Contains("___"))
                {
                    System.Diagnostics.Debug.WriteLine($"LIGNE SIGNATURE CANDIDATE: '{text}' - IsMatch: {isSignatureLine}");
                }
                
                if (isSignatureLine)
                {
                    System.Diagnostics.Debug.WriteLine($"APPLIQUANT RÈGLES SIGNATURE pour: '{text}'");
                    AnalyzeSignatureLines(anomalies, para, text, paragraphNumber);
                }

                // Vérifier les règles de texte depuis le modèle SEULEMENT si ce n'est PAS une ligne de signature
                if (!isSignatureLine)
                {
                    for (int trIdx = 0; trIdx < textRules.Count; trIdx++)
                    {
                        var textRule = textRules[trIdx];
                        if (MatchTextRule(text, textRule.Match))
                        {
                            // DEBUG: Identifier les règles de texte appliquées
                            if (text.Contains("●"))
                            {
                                System.Diagnostics.Debug.WriteLine($"RÈGLE DE TEXTE APPLIQUÉE à '{text}': {textRule.Match?.Equals ?? textRule.Match?.Regex}");
                            }
                            matchedRules[trIdx] = true;
                            AnalyzeTextRuleCompliance(anomalies, para, text, paragraphNumber, textRule);
                            break; // Une seule règle par texte
                        }
                    }
                }
                else if (text.Contains("●"))
                {
                    System.Diagnostics.Debug.WriteLine($"RÈGLES DE TEXTE IGNORÉES pour ligne signature: '{text}'");
                }
            }


            // Analyse LLM désactivée - utiliser SmartDocumentAnalysisService pour l'IA

            // Consolider les anomalies
            anomalies = ConsolidateAnomalies(anomalies);

            analysis.Anomalies = anomalies;
            analysis.Summary = new AnalysisSummary
            {
                Total = anomalies.Count,
                ByType = anomalies.GroupBy(a => a.Type).ToDictionary(g => g.Key, g => g.Count())
            };

            return analysis;
        }

        private void AnalyzeTextRuleCompliance(List<Anomaly> anomalies, Paragraph para, string text, int paragraphNumber, TextRule textRule)
        {
            var props = textRule.Properties;

            // Vérifier uppercase
            if (props.Uppercase == true && text.ToUpperInvariant() != text)
            {
                anomalies.Add(CreateAnomalyWithParagraphContext(
                    "text_rule_uppercase", paragraphNumber, null,
                    "Ce bloc doit être en MAJUSCULES comme dans le modèle.", "Convertir le paragraphe en MAJUSCULES.", text));
            }

            // Vérifier alignement
            if (!string.IsNullOrEmpty(props.Align))
            {
                var currentAlign = GetAlignment(para);
                if (currentAlign != props.Align)
                {
                    anomalies.Add(CreateAnomalyWithParagraphContext(
                        "text_rule_align", paragraphNumber, null,
                        $"Alignement attendu: {props.Align}.", $"Appliquer l'alignement {props.Align}.", text, currentAlign, props.Align));
                }
            }

            // Vérifier page break
            if (props.PageBreakBefore == true && !GetPageBreakBefore(para))
            {
                anomalies.Add(CreateAnomalyWithParagraphContext(
                    "text_rule_pagebreak", paragraphNumber, null,
                    "Ce paragraphe doit commencer sur une nouvelle page (modèle).", "Insérer un saut de page avant ce paragraphe.", text));
            }

            // Vérifier properties des runs
            var runs = para.Elements<Run>().ToList();
            for (int rIdx = 0; rIdx < runs.Count; rIdx++)
            {
                var run = runs[rIdx];
                var runNumber = rIdx + 1;

                if (!string.IsNullOrEmpty(props.FontName) && GetFontName(run) != props.FontName)
                {
                    anomalies.Add(CreateAnomalyWithParagraphContext(
                        "text_rule_font_name", paragraphNumber, runNumber,
                        $"Police attendue '{props.FontName}' pour cette ligne.", $"Changer la police en {props.FontName}.", text, GetFontName(run), props.FontName));
                }

                if (props.FontSizePt.HasValue)
                {
                    var fontSize = GetFontSize(run);
                    var currentSize = fontSize.HasValue ? (int)Math.Round(fontSize.Value) : (int?)null;
                    if (!currentSize.HasValue || currentSize != props.FontSizePt)
                    {
                        anomalies.Add(CreateAnomalyWithParagraphContext(
                            "text_rule_font_size", paragraphNumber, runNumber,
                            $"Taille attendue {props.FontSizePt} pt pour cette ligne.", $"Changer la taille en {props.FontSizePt} pt.", text, fontSize, props.FontSizePt));
                    }
                }

                if (props.Bold.HasValue)
                {
                    var isBold = GetBoldValue(run);
                    if (isBold != props.Bold)
                    {
                        var message = props.Bold.Value ? "Cette ligne doit être en gras (bold)." : "Cette ligne ne doit pas être en gras.";
                        var suggestion = props.Bold.Value ? "Appliquer le gras." : "Supprimer le gras.";
                        anomalies.Add(CreateAnomalyWithParagraphContext(
                            "text_rule_bold", paragraphNumber, runNumber,
                            message, suggestion, text, isBold, props.Bold));
                    }
                }

                if (props.Underline.HasValue)
                {
                    var isUnderline = GetUnderlineValue(run);
                    if (isUnderline != props.Underline)
                    {
                        var message = props.Underline.Value ? "Cette ligne doit être soulignée." : "Cette ligne ne doit pas être soulignée.";
                        var suggestion = props.Underline.Value ? "Ajouter le soulignement." : "Supprimer le soulignement.";
                        anomalies.Add(CreateAnomalyWithParagraphContext(
                            "text_rule_underline", paragraphNumber, runNumber,
                            message, suggestion, text, isUnderline, props.Underline));
                    }
                }
            }
        }

        private bool MatchTextRule(string text, MatchCriteria match)
        {
            if (match == null) return false;

            var flags = match.Flags ?? new MatchFlags();
            var testText = text ?? string.Empty;

            if (flags.NormalizeWs)
            {
                testText = Regex.Replace(testText.Replace("\u00A0", " "), @"\s+", " ").Trim();
            }

            if (!string.IsNullOrEmpty(match.Equals))
            {
                var equalsText = match.Equals;
                if (flags.NormalizeWs)
                {
                    equalsText = Regex.Replace(equalsText.Replace("\u00A0", " "), @"\s+", " ").Trim();
                }

                var comparison = flags.IgnoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
                return string.Compare(testText, equalsText, comparison) == 0;
            }

            if (!string.IsNullOrEmpty(match.Regex))
            {
                try
                {
                    var regexOptions = flags.IgnoreCase ? RegexOptions.IgnoreCase : RegexOptions.None;
                    return Regex.IsMatch(testText, match.Regex, regexOptions);
                }
                catch (ArgumentException)
                {
                    return false;
                }
            }

            return false;
        }

        private List<Anomaly> ConsolidateAnomalies(List<Anomaly> anomalies)
        {
            // Phase 1: Logique de consolidation pour éviter les doublons
            var textRuleFontKeys = new HashSet<(int?, int?)>();
            var textRuleSizeKeys = new HashSet<(int?, int?)>();

            // Identifier les clés avec des règles spécifiques
            foreach (var anomaly in anomalies)
            {
                var key = (anomaly.Paragraph, anomaly.Run);
                switch (anomaly.Type)
                {
                    case "text_rule_font_name":
                        textRuleFontKeys.Add(key);
                        break;
                    case "text_rule_font_size":
                        textRuleSizeKeys.Add(key);
                        break;
                }
            }

            // Phase 2: Filtrer les anomalies selon les priorités
            var filtered = new List<Anomaly>();
            var seenExact = new HashSet<string>();

            foreach (var anomaly in anomalies)
            {
                var key = (anomaly.Paragraph, anomaly.Run);
                
                // Signature pour détecter les doublons exacts
                var signature = $"{anomaly.Type}|{anomaly.Paragraph}|{anomaly.Run}|{anomaly.Message}";
                if (seenExact.Contains(signature))
                {
                    continue;
                }
                seenExact.Add(signature);

                // Règles de priorité - les règles de texte du modèle ont priorité sur les règles génériques
                switch (anomaly.Type)
                {
                    case "font_name":
                        if (textRuleFontKeys.Contains(key))
                            continue;
                        break;
                    case "font_size":
                        if (textRuleSizeKeys.Contains(key))
                            continue;
                        break;
                }

                filtered.Add(anomaly);
            }

            // Phase 3: Regrouper les anomalies par paragraphe et type pour éviter les doublons de même erreur
            return GroupAnomaliesByParagraphAndType(filtered);
        }

        /// <summary>
        /// Regroupe les anomalies de même type au niveau du paragraphe pour éviter les doublons.
        /// Si un paragraphe a plusieurs runs avec la même erreur, n'afficher qu'une seule anomalie.
        /// </summary>
        private List<Anomaly> GroupAnomaliesByParagraphAndType(List<Anomaly> anomalies)
        {
            var grouped = new List<Anomaly>();
            var seenParagraphTypes = new HashSet<string>();
            
            // Types d'anomalies qui doivent être regroupées par paragraphe
            var paragraphLevelTypes = new HashSet<string>
            {
                "font_name", "font_size", "text_rule_font_name", "text_rule_font_size", 
                "text_rule_bold", "text_rule_underline", "acceptation_président_font",
                "acceptation_président_size", "acceptation_directeur_font", "acceptation_directeur_size",
                "presecdir_font", "presecdir_size", "lesadmin_font", "lesadmin_size",
                "signaturelines_font", "signaturelines_size"
            };

            // Grouper d'abord par paragraphe et type
            var groupedByParagraph = anomalies
                .Where(a => paragraphLevelTypes.Contains(a.Type) && a.Paragraph.HasValue)
                .GroupBy(a => new { Paragraph = a.Paragraph.Value, Type = a.Type })
                .ToList();

            // Pour chaque groupe, créer une seule anomalie consolidée
            foreach (var group in groupedByParagraph)
            {
                var key = $"{group.Key.Paragraph}|{group.Key.Type}";
                if (seenParagraphTypes.Contains(key))
                    continue;
                    
                seenParagraphTypes.Add(key);
                
                var firstAnomaly = group.First();
                var runCount = group.Count();
                
                // Créer une anomalie consolidée au niveau du paragraphe (sans spécifier de run)
                var consolidatedAnomaly = new Anomaly
                {
                    Type = firstAnomaly.Type,
                    Paragraph = firstAnomaly.Paragraph,
                    Run = null, // Pas de run spécifique car c'est consolidé
                    Message = runCount > 1 
                        ? $"{firstAnomaly.Message} (détecté dans {runCount} éléments de ce paragraphe)"
                        : firstAnomaly.Message,
                    Suggestion = firstAnomaly.Suggestion,
                    Value = firstAnomaly.Value,
                    Expected = firstAnomaly.Expected,
                    ValuePt = firstAnomaly.ValuePt,
                    AllowedPt = firstAnomaly.AllowedPt,
                    ExpectedText = firstAnomaly.ExpectedText,
                    ParagraphText = firstAnomaly.ParagraphText,
                    RunText = runCount > 1 ? $"[{runCount} éléments concernés]" : firstAnomaly.RunText,
                    TextContext = firstAnomaly.TextContext,
                    Allowed = firstAnomaly.Allowed
                };
                
                grouped.Add(consolidatedAnomaly);
            }

            // Ajouter les autres types d'anomalies qui ne doivent pas être regroupées
            var otherAnomalies = anomalies.Where(a => !paragraphLevelTypes.Contains(a.Type)).ToList();
            grouped.AddRange(otherAnomalies);

            return grouped.OrderBy(a => a.Paragraph).ThenBy(a => a.Run).ToList();
        }

        // Méthodes utilitaires similaires à ModelReader
        private static double? GetEffectiveLineSpacing(Paragraph paragraph)
        {
            var paragraphProperties = paragraph.ParagraphProperties;
            var spacing = paragraphProperties?.SpacingBetweenLines;
            
            if (spacing?.Line != null && int.TryParse(spacing.Line.Value, out var lineValue))
            {
                return lineValue / 240.0;
            }
            return null;
        }

        private static string? GetFontName(Run run)
        {
            return run.RunProperties?.RunFonts?.Ascii?.Value;
        }

        private static double? GetFontSize(Run run)
        {
            var fontSize = run.RunProperties?.FontSize;
            if (fontSize?.Val != null && int.TryParse(fontSize.Val.Value, out var size))
            {
                return size / 2.0;
            }
            return null;
        }

        private static bool? GetBoldValue(Run run)
        {
            var bold = run.RunProperties?.Bold;
            if (bold != null)
            {
                return bold.Val?.Value != false;
            }
            return null;
        }

        private static bool? GetUnderlineValue(Run run)
        {
            var underline = run.RunProperties?.Underline;
            return underline != null && underline.Val != null;
        }

        private static string? GetAlignment(Paragraph paragraph)
        {
            var justification = paragraph.ParagraphProperties?.Justification;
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

        private static bool GetPageBreakBefore(Paragraph paragraph)
        {
            return paragraph.ParagraphProperties?.PageBreakBefore?.Val?.Value == true;
        }

        private static string NormalizeText(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            var normalized = text.Replace("\u00A0", " ").Trim();
            normalized = Regex.Replace(normalized, @"\s+", " ");
            return normalized.ToUpperInvariant();
        }

        private void AnalyzeAcceptationText(List<Anomaly> anomalies, Paragraph para, string text, int paragraphNumber, string type)
        {
            // Vérifier alignement justifié
            var alignment = GetAlignment(para);
            if (alignment != "justify")
            {
                anomalies.Add(CreateAnomalyWithParagraphContext(
                    $"acceptation_{type}_alignment", paragraphNumber, null,
                    "Le texte d'acceptation doit être justifié.", "Appliquer l'alignement justifié.", text));
            }
            
            // Vérifier police et taille pour tous les runs
            var runs = para.Elements<Run>().ToList();
            for (int rIdx = 0; rIdx < runs.Count; rIdx++)
            {
                var run = runs[rIdx];
                var runNumber = rIdx + 1;
                
                // Vérifier police Calibri
                var fontName = GetFontName(run);
                if (fontName != "Calibri")
                {
                    anomalies.Add(CreateAnomalyWithParagraphContext(
                        $"acceptation_{type}_font", paragraphNumber, runNumber,
                        "Police attendue: Calibri pour le texte d'acceptation.", "Changer la police en Calibri.", text, fontName));
                }
                
                // Vérifier taille 8pt
                var fontSize = GetFontSize(run);
                var roundedSize = fontSize.HasValue ? (int)Math.Round(fontSize.Value) : (int?)null;
                if (!roundedSize.HasValue || roundedSize != 8)
                {
                    anomalies.Add(CreateAnomalyWithParagraphContext(
                        $"acceptation_{type}_size", paragraphNumber, runNumber,
                        "Taille attendue: 8 pt pour le texte d'acceptation.", "Changer la taille en 8 pt.", text, fontSize));
                }
            }
        }
        
        private void AnalyzePresSecDirLine(List<Anomaly> anomalies, Paragraph para, string text, int paragraphNumber)
        {
            // Vérifier alignement justifié
            var alignment = GetAlignment(para);
            if (alignment != "justify")
            {
                anomalies.Add(CreateAnomalyWithParagraphContext(
                    "presecdir_alignment", paragraphNumber, null,
                    "La ligne LE PRESIDENT... doit être justifiée.", "Appliquer l'alignement justifié.", text));
            }
            
            // Vérifier MAJUSCULES
            if (text != text.ToUpperInvariant())
            {
                anomalies.Add(CreateAnomalyWithParagraphContext(
                    "presecdir_uppercase", paragraphNumber, null,
                    "La ligne LE PRESIDENT... doit être en MAJUSCULES.", "Convertir en MAJUSCULES.", text));
            }
            
            // Vérifier format pour tous les runs
            var runs = para.Elements<Run>().ToList();
            for (int rIdx = 0; rIdx < runs.Count; rIdx++)
            {
                var run = runs[rIdx];
                var runNumber = rIdx + 1;
                
                // Vérifier police Calibri
                var fontName = GetFontName(run);
                if (fontName != "Calibri")
                {
                    anomalies.Add(CreateAnomalyWithParagraphContext(
                        "presecdir_font", paragraphNumber, runNumber,
                        "Police attendue: Calibri pour LE PRESIDENT...", "Changer la police en Calibri.", text, fontName));
                }
                
                // Vérifier taille 11pt
                var fontSize = GetFontSize(run);
                var roundedSize = fontSize.HasValue ? (int)Math.Round(fontSize.Value) : (int?)null;
                if (!roundedSize.HasValue || roundedSize != 11)
                {
                    anomalies.Add(CreateAnomalyWithParagraphContext(
                        "presecdir_size", paragraphNumber, runNumber,
                        "Taille attendue: 11 pt pour LE PRESIDENT...", "Changer la taille en 11 pt.", text, fontSize));
                }
                
                // Vérifier soulignement
                if (GetUnderlineValue(run) != true)
                {
                    anomalies.Add(CreateAnomalyWithParagraphContext(
                        "presecdir_underline", paragraphNumber, runNumber,
                        "La ligne LE PRESIDENT... doit être soulignée.", "Ajouter le soulignement.", text));
                }
            }
        }
        
        private void AnalyzeLesAdministrateurs(List<Anomaly> anomalies, Paragraph para, string text, int paragraphNumber)
        {
            // Vérifier alignement centré
            var alignment = GetAlignment(para);
            if (alignment != "center")
            {
                anomalies.Add(CreateAnomalyWithParagraphContext(
                    "lesadmin_alignment", paragraphNumber, null,
                    "LES ADMINISTRATEURS doit être centré.", "Appliquer l'alignement centré.", text));
            }
            
            // Vérifier MAJUSCULES
            if (text != text.ToUpperInvariant())
            {
                anomalies.Add(CreateAnomalyWithParagraphContext(
                    "lesadmin_uppercase", paragraphNumber, null,
                    "LES ADMINISTRATEURS doit être en MAJUSCULES.", "Convertir en MAJUSCULES.", text));
            }
            
            // Vérifier format pour tous les runs
            var runs = para.Elements<Run>().ToList();
            for (int rIdx = 0; rIdx < runs.Count; rIdx++)
            {
                var run = runs[rIdx];
                var runNumber = rIdx + 1;
                
                // Vérifier police Calibri
                var fontName = GetFontName(run);
                if (fontName != "Calibri")
                {
                    anomalies.Add(CreateAnomalyWithParagraphContext(
                        "lesadmin_font", paragraphNumber, runNumber,
                        "Police attendue: Calibri pour LES ADMINISTRATEURS.", "Changer la police en Calibri.", text, fontName));
                }
                
                // Vérifier taille 11pt
                var fontSize = GetFontSize(run);
                var roundedSize = fontSize.HasValue ? (int)Math.Round(fontSize.Value) : (int?)null;
                if (!roundedSize.HasValue || roundedSize != 11)
                {
                    anomalies.Add(CreateAnomalyWithParagraphContext(
                        "lesadmin_size", paragraphNumber, runNumber,
                        "Taille attendue: 11 pt pour LES ADMINISTRATEURS.", "Changer la taille en 11 pt.", text, fontSize));
                }
                
                // Vérifier soulignement
                if (GetUnderlineValue(run) != true)
                {
                    anomalies.Add(CreateAnomalyWithParagraphContext(
                        "lesadmin_underline", paragraphNumber, runNumber,
                        "LES ADMINISTRATEURS doit être souligné.", "Ajouter le soulignement.", text));
                }
            }
        }
        
        private void AnalyzeSignatureLines(List<Anomaly> anomalies, Paragraph para, string text, int paragraphNumber)
        {
            // Vérifier alignement justifié
            var alignment = GetAlignment(para);
            if (alignment != "justify")
            {
                anomalies.Add(CreateAnomalyWithParagraphContext(
                    "signaturelines_alignment", paragraphNumber, null,
                    "Les lignes de signature doivent être justifiées.", "Appliquer l'alignement justifié.", text));
            }
            
            // Vérifier format pour tous les runs
            var runs = para.Elements<Run>().ToList();
            for (int rIdx = 0; rIdx < runs.Count; rIdx++)
            {
                var run = runs[rIdx];
                var runNumber = rIdx + 1;
                
                // Vérifier police Calibri
                var fontName = GetFontName(run);
                if (fontName != "Calibri")
                {
                    anomalies.Add(CreateAnomalyWithParagraphContext(
                        "signaturelines_font", paragraphNumber, runNumber,
                        "Police attendue: Calibri pour les lignes de signature.", "Changer la police en Calibri.", text, fontName));
                }
                
                // Vérifier taille 11pt
                var fontSize = GetFontSize(run);
                var roundedSize = fontSize.HasValue ? (int)Math.Round(fontSize.Value) : (int?)null;
                if (!roundedSize.HasValue || roundedSize != 11)
                {
                    anomalies.Add(CreateAnomalyWithParagraphContext(
                        "signaturelines_size", paragraphNumber, runNumber,
                        "Taille attendue: 11 pt pour les lignes de signature.", "Changer la taille en 11 pt.", text, fontSize));
                }
                
                // Vérifier gras - SUPPRIMÉ : Les lignes de signature ne doivent PAS être en gras
                // if (GetBoldValue(run) != true)
                // {
                //     anomalies.Add(CreateAnomalyWithParagraphContext(
                //         "signaturelines_bold", paragraphNumber, runNumber,
                //         "Les lignes de signature doivent être en gras.", "Appliquer le gras.", text));
                // }
            }
        }
        
        private static Anomaly CreateAnomalyWithParagraphContext(string type, int paragraphNumber, int? runNumber,
            string message, string? suggestion, string paragraphText, object? value = null, object? expected = null)
        {
            return new Anomaly
            {
                Type = type,
                Paragraph = paragraphNumber,
                Run = runNumber,
                Message = message,
                Suggestion = suggestion,
                Value = value,
                Expected = expected,
                ParagraphText = paragraphText
            };
        }
        
        // Nouvelle méthode pour créer une anomalie avec texte de run spécifique
        private static Anomaly CreateAnomalyWithRunContext(string type, int paragraphNumber, int runNumber,
            string message, string? suggestion, string paragraphText, string runText, object? value = null, object? expected = null)
        {
            return new Anomaly
            {
                Type = type,
                Paragraph = paragraphNumber,
                Run = runNumber,
                Message = message,
                Suggestion = suggestion,
                Value = value,
                Expected = expected,
                ParagraphText = paragraphText,
                RunText = runText
            };
        }
        
        // Nouvelle méthode pour créer une anomalie avec contexte des paragraphes voisins
        private static Anomaly CreateAnomalyWithNeighborContext(string type, int paragraphNumber, int? runNumber,
            string message, string? suggestion, string paragraphText, List<string> allParagraphs, object? value = null, object? expected = null)
        {
            string textContext = "";
            
            // Si le paragraphe actuel est vide ou très court, utiliser les voisins
            if (string.IsNullOrWhiteSpace(paragraphText) || paragraphText.Length < 5)
            {
                var contextParts = new List<string>();
                
                // Chercher le paragraphe précédent non vide
                for (int i = paragraphNumber - 2; i >= 0 && i >= paragraphNumber - 5; i--)
                {
                    if (i < allParagraphs.Count && !string.IsNullOrWhiteSpace(allParagraphs[i]) && allParagraphs[i].Length > 5)
                    {
                        var prevText = allParagraphs[i];
                        contextParts.Add($"...fin P{i + 1}: " + (prevText.Length > 30 ? prevText.Substring(prevText.Length - 30) : prevText));
                        break;
                    }
                }
                
                // Chercher le paragraphe suivant non vide
                for (int i = paragraphNumber; i < allParagraphs.Count && i < paragraphNumber + 5; i++)
                {
                    if (i < allParagraphs.Count && !string.IsNullOrWhiteSpace(allParagraphs[i]) && allParagraphs[i].Length > 5)
                    {
                        var nextText = allParagraphs[i];
                        contextParts.Add($"début P{i + 1}: " + (nextText.Length > 30 ? nextText.Substring(0, 30) + "..." : nextText));
                        break;
                    }
                }
                
                textContext = contextParts.Count > 0 ? string.Join(" | ", contextParts) : "[Paragraphe vide - aucun contexte disponible]";
            }
            
            return new Anomaly
            {
                Type = type,
                Paragraph = paragraphNumber,
                Run = runNumber,
                Message = message,
                Suggestion = suggestion,
                Value = value,
                Expected = expected,
                ParagraphText = paragraphText,
                TextContext = textContext
            };
        }
    }
}