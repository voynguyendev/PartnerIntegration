using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using PartnerIntegration.Application.Models;
using PartnerIntegration.Application.UseCases;
using PartnerIntegration.Application.Validators;

namespace PartnerIntegration.Application.Extensions;

public static class ApplicationServiceExtensions
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IValidator<TransactionRequest>, TransactionRequestValidator>();
        services.AddScoped<ProcessTransactionUseCase>();
        return services;
    }
}
