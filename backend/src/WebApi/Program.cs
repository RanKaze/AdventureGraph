using System.Text.Json;
using WebApi.Controllers;
using WebApi.Services;
using WebApi.Services.Project;
using WebApi.Services.Character;
using WebApi.Services.Graph;
using WebApi.Models;

var builder = WebApplication.CreateBuilder(args);

var dataDir = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
    "AdventureGraph");
Directory.CreateDirectory(dataDir);

var uploadsDir = Path.Combine(dataDir, "uploads", "characters");
Directory.CreateDirectory(uploadsDir);

var projectsDir = Path.Combine(dataDir, "projects");
Directory.CreateDirectory(projectsDir);

var charactersDir = Path.Combine(dataDir, "characters");
Directory.CreateDirectory(charactersDir);

var configsDir = Path.Combine(dataDir, "configs");
Directory.CreateDirectory(configsDir);

var graphsDir = Path.Combine(dataDir, "graphs");
Directory.CreateDirectory(graphsDir);

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter(System.Text.Json.JsonNamingPolicy.CamelCase));
    });

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

builder.Services.AddSingleton<LLMClient>();
builder.Services.AddSingleton<ToolService>();
builder.Services.AddSingleton<ChatSessionStore>();
builder.Services.AddSingleton(new AvatarService(uploadsDir));
builder.Services.AddScoped<GraphNodeService>(_ => new GraphNodeService(graphsDir));
builder.Services.AddScoped<ProjectService>(_ => new ProjectService(projectsDir));
builder.Services.AddScoped<CharacterService>(_ => new CharacterService(charactersDir, new AvatarService(uploadsDir)));
builder.Services.AddScoped<ProjectChatService>();
builder.Services.AddScoped<CharacterChatService>();
builder.Services.AddScoped(_ => new ConfigsController(configsDir));

var app = builder.Build();

app.UseCors();
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(uploadsDir),
    RequestPath = "/uploads/characters"
});
app.MapControllers();

Console.WriteLine("[AdventureGraph Backend] Running on http://localhost:19784");
app.Run("http://localhost:19784");
