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

// Configuration LLM optimisée pour la vitesse
var llmConfig = new LLMConfiguration
{
    BaseUrl = "http://localhost:11434",
    ModelName = "llama3.2:3b",
    Temperature = 0.1f, // Plus déterministe = plus rapide
    MaxTokens = 150, // Réponses courtes
    TimeoutSeconds = 45, // Timeout réduit
    IsEnabled = true
};

// Bind depuis appsettings si disponible, sinon utilise la config optimisée
builder.Configuration.GetSection("LLMConfiguration").Bind(llmConfig);
builder.Services.AddSingleton(llmConfig);

// Services HTTP pour Ollama avec timeout optimisé
builder.Services.AddHttpClient<LLMAnalysisService>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(45);
});

// Add our custom services avec cache et optimisation
builder.Services.AddScoped<LLMCacheService>();
builder.Services.AddScoped<LLMAnalysisService>();
builder.Services.AddScoped<FastLLMAnalysisService>();
builder.Services.AddScoped<ModelRuleGeneratorService>();
builder.Services.AddScoped<IntelligentModelAnalyzerService>();
builder.Services.AddScoped<SmartDocumentAnalysisService>();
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
