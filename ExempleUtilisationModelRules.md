# Utilisation du système de génération de règles à partir d'un document modèle

Ce système permet de générer automatiquement des règles de vérification (interligne, espaces inutiles, écriture, crochets []) à partir d'un document modèle de référence.

## Comment ça fonctionne

1. **Document modèle** : Vous fournissez un document Word parfaitement formaté qui sert de référence
2. **Génération automatique** : Le système analyse ce document avec l'IA pour extraire les règles de formatage
3. **Application** : Ces règles sont ensuite appliquées pour vérifier d'autres documents

## Étapes d'utilisation

### 1. Préparer votre document modèle

Créez un document Word qui respecte parfaitement vos standards :
- Interligne correct et cohérent
- Espacement approprié (pas d'espaces multiples)
- Usage correct des crochets [] et autres caractères spéciaux
- Formatage cohérent (polices, tailles, styles)

### 2. Générer les règles

```csharp
// Configuration
var llmConfig = new LLMConfiguration
{
    BaseUrl = "http://localhost:11434",
    ModelName = "llama3.2:3b",
    IsEnabled = true
};

// Services
var httpClient = new HttpClient();
var logger = // votre logger
var llmService = new LLMAnalysisService(httpClient, llmConfig, logger);
var documentAnalyzer = new DocumentAnalyzer();
var modelRuleGenerator = new ModelRuleGeneratorService(documentAnalyzer, llmService, logger);

// Générer les règles à partir du modèle
var modelPath = @"C:\chemin\vers\votre\document_modele.docx";
var generatedRules = await modelRuleGenerator.GenerateRulesFromModelAsync(modelPath);

// Configurer le service LLM avec ces règles
llmService.SetModelRules(generatedRules.LLMValidationRules);
```

### 3. Analyser des documents avec les règles générées

```csharp
// Analyser un texte avec les règles du modèle
var texteAVerifier = "Votre  texte avec des   espaces multiples et [mauvais espacement]ici.";
var anomalies = await llmService.AnalyzeWithModelRulesAsync(texteAVerifier, 1);

// Traiter les résultats
foreach (var anomaly in anomalies)
{
    Console.WriteLine($"Type: {anomaly.LLMAnomalyType}");
    Console.WriteLine($"Problème: {anomaly.Message}");
    Console.WriteLine($"Texte original: {anomaly.OriginalText}");
    Console.WriteLine($"Correction suggérée: {anomaly.SuggestedText}");
    
    if (anomaly.IsFromModelRule)
    {
        Console.WriteLine($"Règle appliquée: {anomaly.ModelRuleDescription}");
        Console.WriteLine($"Sévérité: {anomaly.ModelRuleSeverity}");
    }
}
```

## Types de vérifications supportées

### 1. Espaces multiples et inutiles (`ExtraSpaces`)
- Détection des espaces multiples entre les mots
- Espaces en début ou fin de ligne
- Espacement incorrect après la ponctuation

### 2. Interligne (`LineSpacing`)
- Cohérence de l'interligne par rapport au modèle
- Détection des variations d'espacement entre paragraphes

### 3. Caractères spéciaux (`SpecialCharacters`)
- Usage correct des crochets []
- Espacement autour des caractères spéciaux
- Cohérence avec les patterns du modèle

### 4. Formatage général (`ModelFormatting`)
- Respect des règles de formatage du modèle
- Police, taille, styles cohérents

### 5. Retours à la ligne (`ModelLineBreaks`)
- Cohérence des retours à la ligne
- Structure des paragraphes

## Exemple complet d'intégration

```csharp
public class DocumentValidationService
{
    private readonly ModelRuleGeneratorService _ruleGenerator;
    private readonly LLMAnalysisService _llmService;
    
    public async Task<List<LLMAnomaly>> ValidateDocumentAsync(string documentPath, string modelPath)
    {
        // 1. Générer les règles à partir du modèle
        var rules = await _ruleGenerator.GenerateRulesFromModelAsync(modelPath);
        
        // 2. Configurer le service LLM
        _llmService.SetModelRules(rules.LLMValidationRules);
        
        // 3. Extraire le texte du document à vérifier
        var documentText = await ExtractTextFromDocument(documentPath);
        
        // 4. Analyser avec les règles du modèle
        var anomalies = await _llmService.AnalyzeWithModelRulesAsync(documentText);
        
        return anomalies;
    }
}
```

## Configuration avancée

### Personnaliser les règles générées

Vous pouvez modifier les règles générées avant de les appliquer :

```csharp
var rules = await modelRuleGenerator.GenerateRulesFromModelAsync(modelPath);

// Personnaliser la sévérité
foreach (var pattern in rules.LLMValidationRules.ValidationPatterns)
{
    if (pattern.Type == LLMAnomalyType.ExtraSpaces)
    {
        pattern.Severity = ValidationSeverity.High; // Plus strict pour les espaces
    }
}

llmService.SetModelRules(rules.LLMValidationRules);
```

### Combiner avec l'analyse standard

Le système combine automatiquement :
- L'analyse standard du LLM (grammaire, style, clarté)
- Les règles spécifiques extraites du modèle

## Prérequis

1. **Ollama** installé et fonctionnel avec un modèle LLM (ex: llama3.2:3b)
2. **Document modèle** au format .docx parfaitement formaté
3. **Dépendances** : Services DocumentAnalyzer et LLMAnalysisService configurés

## Test de fonctionnement

Exécutez le test d'intégration pour vérifier que tout fonctionne :

```csharp
await TestLLMIntegration.RunTestAsync();
```

Ce test vérifie :
- La connectivité avec Ollama
- La génération de règles
- L'analyse avec les règles du modèle
- La détection d'anomalies spécifiques