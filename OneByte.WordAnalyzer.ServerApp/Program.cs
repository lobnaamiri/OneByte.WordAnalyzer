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

// Configuration LLM
var llmConfig = new LLMConfiguration();
builder.Configuration.GetSection("LLMConfiguration").Bind(llmConfig);
builder.Services.AddSingleton(llmConfig);

// Services HTTP pour Ollama
builder.Services.AddHttpClient<LLMAnalysisService>();

// Add our custom services
builder.Services.AddScoped<LLMAnalysisService>();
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
