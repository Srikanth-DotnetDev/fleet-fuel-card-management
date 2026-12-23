using System.Text.Json.Serialization;
using FleetFuelCardManagement.Api.ErrorHandling;
using FleetFuelCardManagement.Application.Abstractions;
using FleetFuelCardManagement.Application.Services;
using FleetFuelCardManagement.Infrastructure.Repositories;
using FleetFuelCardManagement.Infrastructure.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers().AddJsonOptions(options =>
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false)));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DomainExceptionHandler>();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Singletons: cards live in memory and must outlast a single request.
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IFuelCardRepository, InMemoryFuelCardRepository>();
builder.Services.AddSingleton<ICardEventPublisher, LoggingCardEventPublisher>();
builder.Services.AddSingleton<FuelCardApplicationService>();

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.Run();

public partial class Program { }
