using EnergyGate.Core.BusinessLogic.Extensions;
using EnergyGate.WebApi;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration
    .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.Local.json"), optional: true)
    .AddEnvironmentVariables()
    .AddCommandLine(args);
if (builder.Configuration.GetValue<bool?>("AppOptions:Development") == false)
{
    foreach (var section in new[] { "DbConnectionOptions:Production", "ArchiveDbOptions:Production" })
    {
        foreach (var key in new[] { "Server", "User", "Password", "Database" })
        {
            if (string.IsNullOrWhiteSpace(builder.Configuration[$"{section}:{key}"]))
                throw new InvalidOperationException($"Не задан параметр {section}:{key}.");
        }
    }
}
builder.WebHost.UseUrls(builder.Configuration["Urls"] ?? "http://127.0.0.1:5080");
builder.Services.AddEnergyGateCoreServices(builder.Configuration);
var enableSwagger = builder.Environment.IsDevelopment()
    && builder.Configuration.GetValue<bool>("AppOptions:Development");
if (enableSwagger)
{
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen(options =>
    {
        options.TagActionsBy(action => [action.RelativePath?.Split('/').ElementAtOrDefault(1) ?? "EnergyGate"]);
    });
}

var app = builder.Build();
if (enableSwagger)
{
    app.UseSwagger();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("./v1/swagger.json", "EnergyGate API v1"));
}
app.MapEnergyGateApi();
await app.RunAsync();
