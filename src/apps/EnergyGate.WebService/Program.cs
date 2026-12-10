using EnergyGate.Core.BusinessLogic.Extensions;
using EnergyGate.WebApi;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls(builder.Configuration["Urls"] ?? "http://127.0.0.1:5080");
builder.Services.AddEnergyGateCoreServices(builder.Configuration);

var app = builder.Build();
app.MapEnergyGateApi();
await app.RunAsync();
