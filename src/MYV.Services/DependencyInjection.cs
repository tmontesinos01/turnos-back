using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MYV.Services.Agenda;
using MYV.Services.Appointments;
using MYV.Services.Auth;
using MYV.Services.Availability;
using MYV.Services.Catalog;
using MYV.Services.Common;

namespace MYV.Services;

public static class DependencyInjection
{
    public static IServiceCollection AddServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<ClinicOptions>(configuration.GetSection(ClinicOptions.SectionName));
        services.AddSingleton<ITimeZoneService, TimeZoneService>();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<JwtTokenGenerator>();

        services.AddScoped<AuthService>();
        services.AddScoped<CatalogService>();
        services.AddScoped<AvailabilitySlotProvider>();
        services.AddScoped<AvailabilityService>();
        services.AddScoped<AppointmentRequestService>();
        services.AddScoped<AppointmentAdminService>();
        services.AddScoped<PendingExpirationService>();
        services.AddScoped<AgendaAdminService>();

        return services;
    }
}
