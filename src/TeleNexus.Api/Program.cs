using Microsoft.EntityFrameworkCore;
using TeleNexus.Infrastructure.Persistence;
using TeleNexus.Application.CellTowers;
using TeleNexus.Infrastructure.Repositories;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();

var connectionString =
    builder.Configuration.GetConnectionString("TeleNexus")
    ?? throw new InvalidOperationException(
        "Database connection string is missing.");

builder.Services.AddDbContext<TeleNexusDbContext>(options =>
    options.UseNpgsql(connectionString));

builder.Services.AddScoped<ICellTowerRepository,
    CellTowerRepository>();

builder.Services.AddScoped<CellTowerService>();
var app = builder.Build();


if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapControllers();

app.Run();