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

// Configuration LLM depuis appsettings.json
var llmProviderConfig = new LLMProviderConfiguration();
builder.Configuration.GetSection("LLMProviderConfiguration").Bind(llmProviderConfig);
builder.Services.AddSingleton(llmProviderConfig);


// Add HTTP client for API calls
builder.Services.AddHttpClient<MultiProviderLLMService>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(60);
});

// Add our custom services - Services utilisés uniquement
builder.Services.AddScoped<MultiProviderLLMService>();
builder.Services.AddScoped<IntelligentModelAnalyzerService>();
builder.Services.AddScoped<MissingContentDetectorService>();
builder.Services.AddScoped<IntelligentRulesCacheService>();
builder.Services.AddScoped<RulesInspectorService>();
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
