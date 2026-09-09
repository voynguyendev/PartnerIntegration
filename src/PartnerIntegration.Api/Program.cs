using PartnerIntegration.Api.Extensions;
using PartnerIntegration.Api.Middleware;
using PartnerIntegration.Application.Extensions;
using PartnerIntegration.Infrastructure.Extensions;

var builder = WebApplication.CreateBuilder(args);

// ── Service Registration ──────────────────────────────────────────────────────
builder.Services
    .AddApplication()                                    // Validators, UseCases
    .AddInfrastructure(builder.Configuration)            // HttpClient+Polly, RabbitMQ
    .AddApiServices(builder.Configuration);              // JWT, Swagger, Controllers

builder.Services.AddExceptionHandler<GlobalExceptionHandlerMiddleware>();
builder.Services.AddProblemDetails();

// ── Build App ─────────────────────────────────────────────────────────────────
var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Partner Integration BFF v1");
        c.RoutePrefix = "swagger";
    });
}

app.UseExceptionHandler();
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

// Required for WebApplicationFactory in integration tests
public partial class Program { }
