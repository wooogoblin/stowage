using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Stowage.Core;
using Stowage.Service;
using Stowage.Service.Cli;
using Stowage.Service.Configuration;
using Stowage.Service.Controllers;
using Stowage.Service.Security;
using Stowage.Service.Workers;

if(args.Length > 0 && args[0] == "plan") {
    return await PlanCommand.RunAsync(args);
}

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddEnvironmentVariables("STOWAGE_");
builder.Host.UseDefaultServiceProvider((context, options) => {
    options.ValidateScopes = options.ValidateOnBuild = context.HostingEnvironment.IsDevelopment()
        || context.HostingEnvironment.IsEnvironment("Testing");
});
ConfigureServices(builder);

WebApplication app = builder.Build();
ConfigureMiddleware(app);

InstanceLock instanceLock;
try {
    instanceLock = InstanceLock.Acquire(app.Services.GetRequiredService<IOptions<StowageOptions>>().Value.StateDir);
} catch(IOException ex) {
    await Console.Error.WriteLineAsync($"Не удалось занять каталог состояния, возможно, Stowage уже запущен: {ex.Message}");
    return 1;
}

using(instanceLock) {
    await app.RunAsync();
    return 0;
}

void ConfigureServices(WebApplicationBuilder webBuilder) {
    webBuilder.Services.AddStowageCore();
    webBuilder.Services.AddStowageInfrastructure(webBuilder.Configuration);
    webBuilder.Services.AddHostedService<StowageWorker>();
    ConfigureSecurity(webBuilder.Services);
    webBuilder.Services
        .AddControllers(options => {
            options.Filters.Add<StowageExceptionFilter>();
            options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
        })
        .AddJsonOptions(options => {
            foreach(System.Text.Json.Serialization.JsonConverter converter in StowageJson.Options.Converters) {
                options.JsonSerializerOptions.Converters.Add(converter);
            }
        });
}

void ConfigureSecurity(IServiceCollection services) {
    services.AddSingleton<PasswordVerifier>();
    services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
        .AddCookie(options => {
            options.Cookie.Name = "stowage";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.ExpireTimeSpan = TimeSpan.FromDays(30);
            options.SlidingExpiration = true;
            options.Events.OnRedirectToLogin = context => {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            };
            options.Events.OnRedirectToAccessDenied = context => {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            };
        });
    services.AddDataProtection();
    services.AddOptions<KeyManagementOptions>().Configure<IOptions<StowageOptions>, ILoggerFactory>(
        (keys, stowage, loggerFactory) => keys.XmlRepository = new FileSystemXmlRepository(
            new DirectoryInfo(Path.Combine(stowage.Value.StateDir, "keys")),
            loggerFactory));
    services.AddAuthorization();
    services.AddRateLimiter(options => {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.AddPolicy(AuthController.LoginPolicy, context => RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
    });
}

void ConfigureMiddleware(WebApplication webApp) {
    webApp.UseMiddleware<SecurityHeadersMiddleware>();
    webApp.UseMiddleware<CsrfHeaderMiddleware>();
    webApp.UseDefaultFiles();
    webApp.UseStaticFiles();
    webApp.UseRouting();
    webApp.UseRateLimiter();
    webApp.UseAuthentication();
    webApp.UseAuthorization();
    webApp.MapControllers();
    webApp.MapFallbackToFile("{*path:regex(^(?!api(/|$)).*$)}", "index.html");
}

public partial class Program;
