# OneByte.WordAnalyzer

Analyseur de documents Word (.docx) avec interface Blazor Server pour la validation et correction de documents selon des modèles prédéfinis.

## Architecture

- **OneByte.WordAnalyzer.Domain**: Modèles de données et entités
- **OneByte.WordAnalyzer.Services**: Services d'analyse et traitement des documents
- **OneByte.WordAnalyzer.ServerApp**: Interface web Blazor Server

## Fonctionnalités

- ✅ Analyse de documents Word (.docx)
- ✅ Validation contre des modèles de référence
- ✅ Détection d'anomalies de mise en forme
- ✅ Génération de rapports détaillés
- ✅ Interface utilisateur moderne avec MudBlazor
- ✅ Support des règles personnalisées extraites du modèle

## Technologies

- .NET 9.0
- Blazor Server
- MudBlazor
- DocumentFormat.OpenXml
- C# 12

## Installation

1. Cloner le dépôt
```bash
git clone <url-du-depot>
cd OneByte.WordAnalyzer
```

2. Restaurer les packages
```bash
dotnet restore
```

3. Compiler le projet
```bash
dotnet build
```

4. Lancer l'application
```bash
dotnet run --project OneByte.WordAnalyzer.ServerApp
```

L'application sera disponible sur `https://localhost:5001`

## Utilisation

1. Accéder à l'interface web
2. Charger un fichier modèle (.docx)
3. Charger le document à analyser (.docx)
4. Lancer l'analyse
5. Consulter le rapport d'anomalies

## Structure du projet

```
OneByte.WordAnalyzer/
├── OneByte.WordAnalyzer.Domain/          # Modèles de données
├── OneByte.WordAnalyzer.Services/        # Services d'analyse
├── OneByte.WordAnalyzer.ServerApp/       # Interface Blazor
├── OneByte.WordAnalyzer.sln              # Solution Visual Studio
└── README.md
```

## Licence

[Licence à définir]