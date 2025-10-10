using OneByte.WordAnalyzer.ServerApp.Components;
using OneByte.WordAnalyzer.Services;
using OneByte.WordAnalyzer.Domain;
using MudBlazor.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// Add MudBlazor services
builder.Services.AddMudServices();

// Ajouter le cache mémoire pour optimiser les performances LLM
builder.Services.AddMemoryCache();

// Configuration multi-provider LLM optimisée (Groq recommandé !)
var llmProviderConfig = new LLMProviderConfiguration
{
    ActiveProvider = LLMProvider.Groq, // Changez vers Groq pour des performances ultra-rapides
    TimeoutSeconds = 30, // Plus rapide pour les services en ligne
    GlobalTemperature = 0.1f,
    MaxTokens = 2000, // Plus de tokens pour les règles complètes
    
    // Configuration Groq (GRATUIT et ultra-rapide)
    Groq = new GroqConfiguration
    {
        ApiKey = "", // À remplir avec votre clé Groq gratuite
        ModelName = "llama-3.1-70b-versatile",
        IsEnabled = true
    },
    
    // Fallback vers Ollama local
    Ollama = new OllamaConfiguration
    {
        BaseUrl = "http://localhost:11434",
        ModelName = "llama3.2:3b",
        IsEnabled = true
    }
};

// Bind depuis appsettings si disponible
builder.Configuration.GetSection("LLMProviderConfiguration").Bind(llmProviderConfig);
builder.Services.AddSingleton(llmProviderConfig);

// Ajouter une configuration LLM compatible pour les anciens services
var compatibleLlmConfig = new LLMConfiguration
{
    BaseUrl = llmProviderConfig.Ollama.BaseUrl,
    ModelName = llmProviderConfig.Ollama.ModelName,
    Temperature = llmProviderConfig.Ollama.Temperature,
    MaxTokens = llmProviderConfig.Ollama.MaxTokens,
    TimeoutSeconds = llmProviderConfig.TimeoutSeconds,
    IsEnabled = llmProviderConfig.Ollama.IsEnabled
};
builder.Services.AddSingleton(compatibleLlmConfig);

// Services HTTP pour Ollama avec timeout optimisé
builder.Services.AddHttpClient<LLMAnalysisService>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(45);
});

// Add our custom services avec cache et multi-provider optimisé
builder.Services.AddScoped<LLMCacheService>();
builder.Services.AddScoped<MultiProviderLLMService>();
builder.Services.AddScoped<EnhancedLLMAnalysisService>();
builder.Services.AddScoped<LLMAnalysisService>(); // Pour compatibilité
builder.Services.AddScoped<FastLLMAnalysisService>();
builder.Services.AddScoped<ModelRuleGeneratorService>();
builder.Services.AddScoped<IntelligentModelAnalyzerService>();
builder.Services.AddScoped<MissingContentDetectorService>();
builder.Services.AddScoped<IntelligentRulesCacheService>();
builder.Services.AddScoped<RulesInspectorService>();
builder.Services.AddScoped<SmartDocumentAnalysisService>();
builder.Services.AddScoped<ComprehensiveDocumentAnalysisService>();
builder.Services.AddScoped<DocumentAnalyzer>();
builder.Services.AddScoped<WordAnalyzerService>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();


app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
