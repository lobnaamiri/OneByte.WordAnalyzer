using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using OneByte.WordAnalyzer.Domain;

namespace OneByte.WordAnalyzer.Services
{
    public class ReportWriter
    {
        public void WriteReport(DocumentAnalysis analysis, DocumentAnalysisRules rules, string outputPath, 
            CorrectionSummary? correctionSummary = null, object? llmRules = null, object? llmSuggestions = null)
        {
            using var document = WordprocessingDocument.Create(outputPath, WordprocessingDocumentType.Document);
            
            // Ajouter la partie principale du document
            var mainPart = document.AddMainDocumentPart();
            mainPart.Document = new Document();
            var body = mainPart.Document.AppendChild(new Body());

            // Titre du rapport
            AddTitle(body, "RAPPORT DE CORRECTIONS - ANALYSE DU DOCUMENT");
            
            // Informations générales
            AddHeading(body, "INFORMATIONS GÉNÉRALES");
            AddParagraph(body, $"Document analysé : {Path.GetFileName(analysis.File)}");
            AddParagraph(body, $"Date d'analyse : {DateTime.Now:dd/MM/yyyy HH:mm}");
            AddParagraph(body, $"Nombre total d'anomalies : {analysis.Summary.Total}");

            // Résumé par type
            if (analysis.Summary.ByType.Count > 0)
            {
                AddHeading(body, "RÉSUMÉ DES ANOMALIES PAR TYPE");
                foreach (var typeCount in analysis.Summary.ByType.OrderBy(kvp => kvp.Key))
                {
                    var typeName = FormatAnomalyTypeName(typeCount.Key);
                    AddParagraph(body, $"• {typeName} : {typeCount.Value} occurrence(s)");
                }
            }

            // Règles utilisées
            AddHeading(body, "RÈGLES DE MISE EN FORME");
            if (rules.Defaults.FontName != null)
                AddParagraph(body, $"Police par défaut : {rules.Defaults.FontName}");
            if (rules.Defaults.FontSizePt != null)
                AddParagraph(body, $"Taille par défaut : {rules.Defaults.FontSizePt} pt");
            if (rules.Defaults.LineSpacing != null)
                AddParagraph(body, $"Interligne par défaut : {rules.Defaults.LineSpacing}");

            if (rules.Allowed.Fonts.Count > 0)
                AddParagraph(body, $"Polices autorisées : {string.Join(", ", rules.Allowed.Fonts)}");
            if (rules.Allowed.SizesPt.Count > 0)
                AddParagraph(body, $"Tailles autorisées : {string.Join(", ", rules.Allowed.SizesPt)} pt");

            // Anomalies détaillées
            if (analysis.Anomalies.Count > 0)
            {
                AddHeading(body, "ANOMALIES DÉTECTÉES");
                
                var groupedAnomalies = analysis.Anomalies
                    .GroupBy(a => a.Type)
                    .OrderBy(g => g.Key);

                foreach (var group in groupedAnomalies)
                {
                    var typeName = FormatAnomalyTypeName(group.Key);
                    AddSubHeading(body, $"{typeName} ({group.Count()} occurrence(s))");

                    foreach (var anomaly in group.OrderBy(a => a.Paragraph).ThenBy(a => a.Run))
                    {
                        var location = "";
                        if (anomaly.Paragraph.HasValue)
                        {
                            location = $"Paragraphe {anomaly.Paragraph}";
                            if (anomaly.Run.HasValue)
                                location += $", Run {anomaly.Run}";
                        }

                        AddParagraph(body, $"• {location}: {anomaly.Message}");
                        
                        if (!string.IsNullOrEmpty(anomaly.Suggestion))
                            AddParagraph(body, $"  → Suggestion : {anomaly.Suggestion}", italic: true);

                        if (anomaly.Value != null)
                            AddParagraph(body, $"  → Valeur actuelle : {anomaly.Value}", italic: true);
                        
                        if (anomaly.Expected != null)
                            AddParagraph(body, $"  → Valeur attendue : {anomaly.Expected}", italic: true);
                    }
                }
            }
            else
            {
                AddHeading(body, "RÉSULTAT");
                AddParagraph(body, "✓ Aucune anomalie détectée. Le document est conforme aux règles définies.", bold: true);
            }

            // Résumé des corrections appliquées
            if (correctionSummary != null)
            {
                AddHeading(body, "CORRECTIONS APPLIQUÉES");
                AddParagraph(body, $"Nombre de corrections : {correctionSummary.TotalCorrections}");
                if (correctionSummary.CorrectionTypes.Count > 0)
                {
                    AddParagraph(body, "Types de corrections :");
                    foreach (var correctionType in correctionSummary.CorrectionTypes)
                    {
                        AddParagraph(body, $"• {correctionType}");
                    }
                }
                if (!string.IsNullOrEmpty(correctionSummary.Message))
                {
                    AddParagraph(body, correctionSummary.Message, italic: true);
                }
            }

            // Suggestions LLM (si disponibles)
            if (llmSuggestions != null)
            {
                AddHeading(body, "SUGGESTIONS AVANCÉES (LLM)");
                AddParagraph(body, llmSuggestions.ToString() ?? "Aucune suggestion disponible");
            }

            // Footer
            AddParagraph(body, "");
            AddParagraph(body, "--- Fin du rapport ---", italic: true);
            AddParagraph(body, $"Généré par WordAnalyzer le {DateTime.Now:dd/MM/yyyy à HH:mm}", italic: true);

            mainPart.Document.Save();
        }

        private static void AddTitle(Body body, string text)
        {
            var paragraph = body.AppendChild(new Paragraph());
            var run = paragraph.AppendChild(new Run());
            
            run.AppendChild(new RunProperties(
                new Bold(),
                new FontSize { Val = "32" }, // 16pt * 2
                new RunFonts { Ascii = "Calibri" }
            ));
            
            run.AppendChild(new Text(text));
            
            paragraph.ParagraphProperties = new ParagraphProperties(
                new Justification { Val = JustificationValues.Center },
                new SpacingBetweenLines { After = "480" }
            );
        }

        private static void AddHeading(Body body, string text)
        {
            var paragraph = body.AppendChild(new Paragraph());
            var run = paragraph.AppendChild(new Run());
            
            run.AppendChild(new RunProperties(
                new Bold(),
                new Underline { Val = UnderlineValues.Single },
                new FontSize { Val = "24" }, // 12pt * 2
                new RunFonts { Ascii = "Calibri" }
            ));
            
            run.AppendChild(new Text(text));
            
            paragraph.ParagraphProperties = new ParagraphProperties(
                new SpacingBetweenLines { Before = "240", After = "120" }
            );
        }

        private static void AddSubHeading(Body body, string text)
        {
            var paragraph = body.AppendChild(new Paragraph());
            var run = paragraph.AppendChild(new Run());
            
            run.AppendChild(new RunProperties(
                new Bold(),
                new FontSize { Val = "22" }, // 11pt * 2
                new RunFonts { Ascii = "Calibri" }
            ));
            
            run.AppendChild(new Text(text));
            
            paragraph.ParagraphProperties = new ParagraphProperties(
                new SpacingBetweenLines { Before = "120", After = "60" }
            );
        }

        private static void AddParagraph(Body body, string text, bool bold = false, bool italic = false)
        {
            var paragraph = body.AppendChild(new Paragraph());
            var run = paragraph.AppendChild(new Run());
            
            var runProperties = new RunProperties(
                new FontSize { Val = "22" }, // 11pt * 2
                new RunFonts { Ascii = "Calibri" }
            );
            
            if (bold)
                runProperties.AppendChild(new Bold());
            
            if (italic)
                runProperties.AppendChild(new Italic());
            
            run.AppendChild(runProperties);
            run.AppendChild(new Text(text));
            
            paragraph.ParagraphProperties = new ParagraphProperties(
                new SpacingBetweenLines { After = "60" }
            );
        }

        private static string FormatAnomalyTypeName(string type)
        {
            return type switch
            {
                "double_space" => "Doubles espaces",
                "trailing_space" => "Espaces en fin de ligne",
                "font_name" => "Police non conforme",
                "font_size" => "Taille de police non conforme",
                "line_spacing" => "Interligne non conforme",
                "decision_pagebreak" => "Saut de page manquant (décision)",
                "decision_uppercase" => "Majuscules manquantes (décision)",
                "decision_bold" => "Gras manquant (décision)",
                "decision_underline" => "Soulignement manquant (décision)",
                "decision_font" => "Police incorrecte (décision)",
                "decision_size" => "Taille incorrecte (décision)",
                "decision_alignment" => "Alignement incorrect (décision)",
                "sign_block_pagebreak" => "Saut de page manquant (signatures)",
                "monsieur_madame_no_underline" => "Soulignement interdit (Monsieur/Madame)",
                "text_rule_uppercase" => "Majuscules requises (règle modèle)",
                "text_rule_align" => "Alignement incorrect (règle modèle)",
                "text_rule_pagebreak" => "Saut de page manquant (règle modèle)",
                "text_rule_font_name" => "Police incorrecte (règle modèle)",
                "text_rule_font_size" => "Taille incorrecte (règle modèle)",
                "text_rule_bold" => "Gras incorrect (règle modèle)",
                "text_rule_underline" => "Soulignement incorrect (règle modèle)",
                "missing_paragraph" => "Paragraphe manquant",
                _ => type
            };
        }
    }
}
