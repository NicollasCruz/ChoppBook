using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using ChoppBook.Api.Infrastructure;
using ChoppBook.Application;
using ChoppBook.Application.Common;
using ChoppBook.Infrastructure;
using ChoppBook.Infrastructure.Persistence;
using ChoppBook.Infrastructure.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

// Hospedagem no Render: usa a URL pública do serviço quando App:FrontendUrl não foi definido explicitamente.
var renderUrl = Environment.GetEnvironmentVariable("RENDER_EXTERNAL_URL");
if (!string.IsNullOrWhiteSpace(renderUrl) && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("App__FrontendUrl")))
    config.AddInMemoryCollection(new Dictionary<string, string?> { ["App:FrontendUrl"] = renderUrl });

// Desenvolvimento: sem Jwt:Secret configurado, gera uma chave temporária (os logins expiram ao reiniciar).
// Em produção a chave é obrigatória e a API não sobe sem ela.
var generatedDevJwtSecret = builder.Environment.IsDevelopment() && string.IsNullOrWhiteSpace(config["Jwt:Secret"]);
if (generatedDevJwtSecret)
    config.AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["Jwt:Secret"] = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(48))
    });

builder.Services.AddApplication();
builder.Services.AddInfrastructure(config);

builder.Services
    .AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
    .ConfigureApiBehaviorOptions(o =>
    {
        o.InvalidModelStateResponseFactory = context =>
        {
            var problem = new ValidationProblemDetails(context.ModelState)
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Dados inválidos. Verifique os campos informados."
            };
            problem.Extensions["code"] = "validation_error";
            return new BadRequestObjectResult(problem);
        };
    });

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddHealthChecks();

builder.Services.AddSignalR()
    .AddJsonProtocol(o => o.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddSingleton<ISelectionNotifier, SignalRSelectionNotifier>();

builder.Services.AddOpenApi(o => o.AddDocumentTransformer<BearerSecuritySchemeTransformer>());

// ---------------------------------------------------------------- Autenticação JWT
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtOptions>>((options, jwtOptions) =>
    {
        var jwt = jwtOptions.Value;
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Secret)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = JwtRegisteredClaimNames.Name,
            RoleClaimType = ClaimTypes.Role
        };
        options.Events = new JwtBearerEvents
        {
            // O SignalR envia o token pela query string ao abrir o WebSocket.
            OnMessageReceived = context =>
            {
                var token = context.Request.Query["access_token"];
                if (!string.IsNullOrEmpty(token) && context.HttpContext.Request.Path.StartsWithSegments("/hubs"))
                    context.Token = token;
                return Task.CompletedTask;
            },
            // Usuário desativado perde o acesso imediatamente; o perfil vem sempre do banco.
            OnTokenValidated = async context =>
            {
                var userId = context.Principal?.FindFirstValue(JwtRegisteredClaimNames.Sub);
                var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
                var user = Guid.TryParse(userId, out var id)
                    ? await db.Users.AsNoTracking().Where(u => u.Id == id)
                        .Select(u => new { u.IsActive, u.Role }).FirstOrDefaultAsync()
                    : null;

                if (user is null || !user.IsActive)
                {
                    context.Fail("Usuário inativo.");
                    return;
                }

                var identity = (ClaimsIdentity)context.Principal!.Identity!;
                foreach (var claim in identity.FindAll(ClaimTypes.Role).ToList()) identity.RemoveClaim(claim);
                identity.AddClaim(new Claim(ClaimTypes.Role, user.Role.ToString()));
            }
        };
    });
builder.Services.AddAuthorization();

// ---------------------------------------------------------------- Rate limiting (autenticação)
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("auth", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = config.GetValue("RateLimiting:AuthPermitLimit", 20),
            Window = TimeSpan.FromMinutes(1)
        }));
});

var allowedOrigins = config.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));

// Atrás do proxy reverso (nginx no Docker Compose), o IP real do cliente vem em X-Forwarded-For.
// Só confie nesses cabeçalhos quando a API não estiver exposta diretamente.
var trustForwardedHeaders = config.GetValue("ReverseProxy:TrustForwardedHeaders", false);
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.ForwardLimit = 1;
    o.KnownNetworks.Clear();
    o.KnownProxies.Clear();
});

var app = builder.Build();

// ---------------------------------------------------------------- Banco de dados
if (generatedDevJwtSecret)
    app.Logger.LogWarning("Jwt:Secret não configurado: usando uma chave temporária de desenvolvimento.");

if (config.GetValue("Database:MigrateOnStartup", true))
{
    if (string.IsNullOrWhiteSpace(config.GetConnectionString("Default")))
        throw new InvalidOperationException(
            "ConnectionStrings:Default não está configurada. Defina a variável de ambiente ConnectionStrings__Default " +
            "(ou use 'dotnet user-secrets set \"ConnectionStrings:Default\" \"...\"'). No Render, use o Blueprint (render.yaml), " +
            "que conecta o banco automaticamente.");

    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (ChoppBook.Infrastructure.DependencyInjection.IsSqlite(config))
        await SqliteSchemaUpdater.EnsureSchemaAsync(db);
    else
        await db.Database.MigrateAsync();

    if (config.GetValue("Seed:Enabled", false))
        await scope.ServiceProvider.GetRequiredService<DbSeeder>().SeedAsync(config["Seed:DemoPassword"]);
}

// ---------------------------------------------------------------- Pipeline
if (trustForwardedHeaders) app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();

app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers.XContentTypeOptions = "nosniff";
    headers.XFrameOptions = "DENY";
    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    await next();
});

var uploadsPath = Path.GetFullPath(app.Services.GetRequiredService<IOptions<StorageOptions>>().Value.UploadsPath);
Directory.CreateDirectory(uploadsPath);
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(uploadsPath),
    RequestPath = "/uploads"
});

// Implantação em serviço único: o build do Angular é copiado para wwwroot e servido pela própria API.
var spaIndex = app.Environment.WebRootFileProvider.GetFileInfo("index.html");
if (spaIndex.Exists)
{
    app.UseDefaultFiles(); // "/" → index.html
    app.UseStaticFiles(new StaticFileOptions
    {
        OnPrepareResponse = ctx =>
        {
            // Arquivos do Angular têm hash no nome; o index.html não pode ficar em cache.
            ctx.Context.Response.Headers.CacheControl = ctx.File.Name == "index.html"
                ? "no-cache"
                : "public, max-age=31536000, immutable";
        }
    });
}

// Roteamento explícito depois dos arquivos estáticos: sem isso o fallback do SPA seria escolhido
// antes e os arquivos .js/.css receberiam o index.html.
app.UseRouting();
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

if (config.GetValue("OpenApi:Enabled", true))
{
    app.MapOpenApi();
    app.MapScalarApiReference(o => o.WithTitle("ChoppBook API"));
}

app.MapControllers();
app.MapHub<SelectionHub>(SelectionHub.Path);
app.MapHealthChecks("/health");

// Rotas do SPA (ex.: /selections/123) caem no index.html; rotas de API desconhecidas continuam 404.
if (spaIndex.Exists)
    app.MapFallbackToFile("{*path:regex(^(?!(api|hubs|uploads|openapi|scalar)(/|$)).*$)}", "index.html",
        new StaticFileOptions { OnPrepareResponse = ctx => ctx.Context.Response.Headers.CacheControl = "no-cache" });

app.Run();

public partial class Program;
