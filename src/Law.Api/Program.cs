using Law.Api.Middleware;
using Law.Api.Contracts;
using Law.Application;
using Law.Infrastructure;
using Law.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Строка подключения ConnectionStrings:DefaultConnection не настроена.");

builder.Services.AddApplication();
builder.Services.AddInfrastructure(connectionString,
    builder.Configuration["AI:Provider"] ?? "stub",
    builder.Configuration["AI:Nvidia:ApiKey"]);
builder.Services.AddControllers();
builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.InvalidModelStateResponseFactory = context =>
    {
        var message = context.ModelState.Values.SelectMany(value => value.Errors)
            .Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage) ? "Некорректный запрос." : error.ErrorMessage)
            .FirstOrDefault() ?? "Некорректный запрос.";
        return new BadRequestObjectResult(new ApiError(message, StatusCodes.Status400BadRequest));
    };
});
builder.Services.AddCors(options => options.AddPolicy("Frontend", policy =>
    policy.WithOrigins(builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
            ?? ["http://localhost:5173"])
        .AllowAnyHeader()
        .AllowAnyMethod()));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<RequestValidationExceptionHandler>();
builder.Services.AddSingleton(TimeProvider.System);

var app = builder.Build();

if (builder.Configuration.GetValue("Database:AutoMigrate", true))
{
    using var scope = app.Services.CreateScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await dbContext.Database.MigrateAsync();
}

app.UseExceptionHandler(handler => handler.Run(async context =>
{
    context.Response.StatusCode = StatusCodes.Status500InternalServerError;
    await context.Response.WriteAsJsonAsync(new ApiError("Внутренняя ошибка сервера.", 500));
}));
app.UseHttpsRedirection();
app.UseCors("Frontend");
app.UseStatusCodePages(async context =>
{
    var response = context.HttpContext.Response;
    await response.WriteAsJsonAsync(new ApiError(
        response.StatusCode == 404 ? "Ресурс не найден." : "Ошибка запроса.",
        response.StatusCode));
});

app.MapControllers();
app.MapGet("/health", () => Results.Ok());

app.Run();

public partial class Program { }
