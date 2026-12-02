using ChoppBook.Application.Common;
using ChoppBook.Domain.Common;
using ChoppBook.Domain.Entities;
using ChoppBook.Infrastructure.Persistence;
using ChoppBook.Infrastructure.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace ChoppBook.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<JwtOptions>().Bind(configuration.GetSection(JwtOptions.SectionName))
            .Validate(o => o.Secret.Length >= 32, "Jwt:Secret deve ter pelo menos 32 caracteres.")
            .ValidateOnStart();
        services.Configure<AppOptions>(configuration.GetSection(AppOptions.SectionName));
        services.Configure<SmtpOptions>(configuration.GetSection(SmtpOptions.SectionName));
        services.Configure<StorageOptions>(configuration.GetSection(StorageOptions.SectionName));
        services.Configure<BookCatalogOptions>(configuration.GetSection(BookCatalogOptions.SectionName));

        // PostgreSQL é o banco oficial. "Sqlite" existe apenas para desenvolvimento rápido sem Docker
        // (o esquema é criado com EnsureCreated, sem migrações).
        var connectionString = configuration.GetConnectionString("Default");
        if (IsSqlite(configuration))
            services.AddDbContext<AppDbContext>(options => options.UseSqlite(connectionString));
        else
            services.AddDbContext<AppDbContext>(options => options.UseNpgsql(ToNpgsqlConnectionString(connectionString)));
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());

        var dataProtection = services.AddDataProtection().SetApplicationName("ChoppBook");
        var keysPath = configuration["Storage:KeysPath"];
        if (!string.IsNullOrWhiteSpace(keysPath))
            dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keysPath));

        services.AddIdentityCore<User>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
                options.Lockout.AllowedForNewUsers = true;
            })
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders();

        services.AddSingleton<ITokenService, JwtTokenService>();
        services.AddSingleton<IRandomSource, CryptoRandomSource>();
        services.AddSingleton<IFileStorage, LocalFileStorage>();
        services.AddScoped<IEmailSender, EmailSender>();
        services.AddScoped<DbSeeder>();
        services.AddHttpClient<IBookCatalogClient, BookCatalogClient>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(8);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("ChoppBook/1.0");
        });

        return services;
    }

    /// <summary>
    /// Aceita também o formato URL (postgres://usuario:senha@host:porta/banco), usado por provedores
    /// como o Render, e converte para o formato chave=valor do Npgsql.
    /// </summary>
    public static string? ToNpgsqlConnectionString(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) ||
            !(value.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) ||
              value.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase)))
            return value;

        var uri = new Uri(value);
        var userInfo = uri.UserInfo.Split(':', 2);
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.IsDefaultPort || uri.Port <= 0 ? 5432 : uri.Port,
            Database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/')),
            Username = Uri.UnescapeDataString(userInfo[0]),
            Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : null
        };

        foreach (var pair in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=', 2);
            if (parts.Length == 2 && parts[0].Equals("sslmode", StringComparison.OrdinalIgnoreCase) &&
                Enum.TryParse<SslMode>(parts[1], ignoreCase: true, out var sslMode))
                builder.SslMode = sslMode;
        }

        return builder.ConnectionString;
    }

    public static bool IsSqlite(IConfiguration configuration) =>
        string.Equals(configuration["Database:Provider"], "Sqlite", StringComparison.OrdinalIgnoreCase);
}
