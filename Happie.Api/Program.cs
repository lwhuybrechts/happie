using Azure.Data.Tables;
using Azure.Identity;
using Azure.Extensions.AspNetCore.Configuration.Secrets;
using Azure.Security.KeyVault.Secrets;
using Happie.Api.Authorization;
using Happie.Api.Handlers;
using Happie.Api.Infrastructure;
using Happie.Api.Infrastructure.Mappers;
using Happie.Api.Infrastructure.Repositories;
using Happie.Api.Middleware;
using Happie.Api.Options;
using Happie.Api.Services;
using Happie.Shared.Resources;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using HappieSentryOptions = Happie.Api.Options.SentryOptions;

var builder = FunctionsApplication.CreateBuilder(args);

// ConfigureFunctionsWebApplication activates the ASP.NET Core integration (UseAspNetCoreIntegration):
// requests flow through a real ASP.NET Core pipeline with HttpContext, and the functions bind
// to HttpRequest and IActionResult.
builder.ConfigureFunctionsWebApplication();

// FunctionsApplicationBuilder implements IHostApplicationBuilder, which exposes
// Configuration as an IConfigurationManager (which also implements IConfigurationBuilder).
// This is the correct way to add Key Vault as a configuration source in the
// FunctionsApplication.CreateBuilder pattern.
// In Azure, DefaultAzureCredential resolves via Managed Identity.
// Locally, authenticate via `az login`.
var keyVaultUri = builder.Configuration["KeyVaultUri"];
if (!string.IsNullOrWhiteSpace(keyVaultUri))
{
    var credential = new DefaultAzureCredential();
    var secretClient = new SecretClient(new Uri(keyVaultUri), credential);
    builder.Configuration.AddAzureKeyVault(secretClient, new KeyVaultSecretManager());
}

builder.Services
    .AddApplicationInsightsTelemetryWorkerService()
    .ConfigureFunctionsApplicationInsights();

// Register TableServiceClient and the ITableStorageClient wrapper.
// The connection string is resolved from Key Vault at runtime.
builder.Services.AddSingleton(x =>
{
    var config = x.GetRequiredService<IConfiguration>();
    return new TableServiceClient(config["TableStorageConnectionString"]);
});
builder.Services.AddSingleton<ITableStorageClient, TableStorageClient>();

// Register all mappers as singletons.
builder.Services.AddSingleton<IHouseholdMapper, HouseholdMapper>();
builder.Services.AddSingleton<IHousemateMapper, HousemateMapper>();
builder.Services.AddSingleton<IAttendanceRecordMapper, AttendanceRecordMapper>();
builder.Services.AddSingleton<IDishRecordMapper, DishRecordMapper>();
builder.Services.AddSingleton<ICommentMapper, CommentMapper>();
builder.Services.AddSingleton<IDayHistoryEntryMapper, DayHistoryEntryMapper>();
builder.Services.AddSingleton<IPushSubscriptionMapper, PushSubscriptionMapper>();
builder.Services.AddSingleton<ISavedDishMapper, SavedDishMapper>();
builder.Services.AddSingleton<IDayPlanDishLinkMapper, DayPlanDishLinkMapper>();
builder.Services.AddSingleton<IRecipeSummaryMapper, RecipeSummaryMapper>();
builder.Services.AddSingleton<IIngredientMapper, IngredientMapper>();
builder.Services.AddSingleton<ICookingInstructionMapper, CookingInstructionMapper>();
builder.Services.AddSingleton<IIngredientCheckMapper, IngredientCheckMapper>();
builder.Services.AddSingleton<IPublicDishFamilyMapper, PublicDishFamilyMapper>();
builder.Services.AddSingleton<IPublicDishVariantMapper, PublicDishVariantMapper>();
builder.Services.AddSingleton<INotificationPreferencesMapper, NotificationPreferencesMapper>();

// Register all repositories as singletons.
builder.Services.AddSingleton<IHouseholdRepository, HouseholdRepository>();
builder.Services.AddSingleton<IHousemateRepository, HousemateRepository>();
builder.Services.AddSingleton<IAttendanceRepository, AttendanceRepository>();
builder.Services.AddSingleton<IDishRepository, DishRepository>();
builder.Services.AddSingleton<ICommentRepository, CommentRepository>();
builder.Services.AddSingleton<IDayHistoryRepository, DayHistoryRepository>();
builder.Services.AddSingleton<IPushSubscriptionRepository, PushSubscriptionRepository>();
builder.Services.AddSingleton<ISavedDishRepository, SavedDishRepository>();
builder.Services.AddSingleton<IDayPlanDishLinkRepository, DayPlanDishLinkRepository>();
builder.Services.AddSingleton<IRecipeSummaryRepository, RecipeSummaryRepository>();
builder.Services.AddSingleton<IIngredientRepository, IngredientRepository>();
builder.Services.AddSingleton<ICookingInstructionRepository, CookingInstructionRepository>();
builder.Services.AddSingleton<IIngredientCheckRepository, IngredientCheckRepository>();
builder.Services.AddSingleton<IPublicDishFamilyRepository, PublicDishFamilyRepository>();
builder.Services.AddSingleton<IPublicDishVariantRepository, PublicDishVariantRepository>();
builder.Services.AddSingleton<INotificationPreferencesRepository, NotificationPreferencesRepository>();

// Register SentryOptions with startup validation. The DSN is optional.
builder.Services.AddSentryOptions();

// Register authentication handlers.
builder.Services.AddSingleton<ILoginHandler, LoginHandler>();

// Register housemate handlers.
builder.Services.AddSingleton<IHousemateHandler, HousemateHandler>();
// Register guest handlers.
builder.Services.AddSingleton<IGuestHandler, GuestHandler>();

// Register day handlers.
builder.Services.AddSingleton<IDayHandler, DayHandler>();

// Register the dish content loader.
builder.Services.AddSingleton<IDishContentLoader, DishContentLoader>();

// Register the public dish index updater.
builder.Services.AddSingleton<IPublicDishIndexUpdater, PublicDishIndexUpdater>();

// Register the saved dish record converter.
builder.Services.AddSingleton<ISavedDishRecordConverter, SavedDishRecordConverter>();

// Register saved dish handlers.
builder.Services.AddSingleton<ISavedDishHandler, SavedDishHandler>();

// Register public dish handlers.
builder.Services.AddSingleton<IPublicDishHandler, PublicDishHandler>();

// Register recipe handlers.
builder.Services.AddSingleton<IRecipeHandler, RecipeHandler>();

// Register statistics handlers.
builder.Services.AddSingleton<IDishStatisticsHandler, DishStatisticsHandler>();
builder.Services.AddSingleton<IHousemateStatisticsHandler, HousemateStatisticsHandler>();

// Register the shared string resolver for server-side history and nudge translation resolution.
builder.Services.AddSingleton<SharedStringResolver>();

// Register push notification services.
builder.Services.AddVapidOptions();

builder.Services.AddSingleton<IPushNotificationService, PushNotificationService>();
builder.Services.AddSingleton<IPushDispatcher, PushDispatcher>();
builder.Services.AddSingleton<IPushHandler, PushHandler>();
builder.Services.AddSingleton<INotificationPreferencesHandler, NotificationPreferencesHandler>();

// Register Sentry as an ILogger provider; DSN is read directly from the Sentry:Dsn configuration key at startup.
// All ILogger.Log* calls and unhandled exceptions flow to Sentry automatically.
builder.Logging.AddSentry(x =>
{
    // An empty DSN disables Sentry. A null DSN makes the Sentry SDK throw at startup.
    x.Dsn = builder.Configuration[$"{HappieSentryOptions.SectionName}:{nameof(HappieSentryOptions.Dsn)}"] ?? string.Empty;
    x.MinimumBreadcrumbLevel = LogLevel.Information;
    x.MinimumEventLevel = LogLevel.Warning;
});

// Register JwtOptions (JwtSigningKey from Key Vault, validated at startup), ASP.NET Core JWT
// bearer authentication, and the authorization policies (default policy and AllowGuests).
builder.Services.AddFunctionsAuthorization();

// Register the authentication and authorization middleware.
builder.UseMiddleware<FunctionsAuthorizationMiddleware>();

builder.Build().Run();
