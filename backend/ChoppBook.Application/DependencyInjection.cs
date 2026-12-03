using ChoppBook.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace ChoppBook.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<AuthService>();
        services.AddScoped<UserService>();
        services.AddScoped<ClubSettingsService>();
        services.AddScoped<BookService>();
        services.AddScoped<SelectionService>();
        services.AddScoped<NominationService>();
        services.AddScoped<VotingService>();
        services.AddScoped<ResultService>();
        services.AddScoped<BookReviewService>();
        services.AddScoped<ClubOverviewService>();
        return services;
    }
}
