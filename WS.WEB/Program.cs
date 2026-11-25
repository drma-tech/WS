using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.JSInterop;
using MudBlazor.Services;
using Polly;
using Polly.Extensions.Http;
using System.Globalization;
using Toolbelt.Blazor.Extensions.DependencyInjection;
using WS.WEB.Api.Core;
using WS.WEB.Modules.Features.Core;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
var userDomain = new Uri(builder.HostEnvironment.BaseAddress).Host;

//var ignoredErrors = new[]
//{
//    "failed to fetch",
//};

builder.UseSentry(options =>
{
    options.Dsn = "https://8ab8efd6c3c6bb26d8d7bdb5a557a911@o4510938040041472.ingest.us.sentry.io/4510942895276032";
    options.DiagnosticLevel = SentryLevel.Warning;
    options.Environment = builder.HostEnvironment.Environment.ToLowerInvariant();

    options.TracePropagationTargets = []; //Disable tracing because it breaks communication with external APIs.

    options.SetBeforeSend(evt =>
    {
        const string error = "error";

        evt.Release = $"ws-blazor@{AppStateStatic.Version ?? error}";

        evt.SetTag("custom.version", AppStateStatic.Version ?? error);
        evt.SetTag("custom.domain", userDomain);
        evt.SetTag("custom.platform", AppStateStatic.GetSavedPlatform()?.ToString() ?? error);
        evt.SetTag("custom.isAuthenticated", AppStateStatic.IsAuthenticated.ToString() ?? error);

        evt.SetExtra("browser_name", AppStateStatic.BrowserName ?? error);
        evt.SetExtra("browser_version", AppStateStatic.BrowserVersion ?? error);
        evt.SetExtra("operation_system", AppStateStatic.OperatingSystem ?? error);

        return evt;
    });
});

builder.Logging.SetMinimumLevel(LogLevel.Warning);

if (builder.RootComponents.Empty())
{
    builder.RootComponents.Add<WS.WEB.App>("#app");
    builder.RootComponents.Add<HeadOutlet>("head::after");
}

ConfigureServices(builder.Services, builder.HostEnvironment.BaseAddress, builder.Configuration);

var app = builder.Build();

var nav = app.Services.GetService<NavigationManager>();
var js = app.Services.GetRequiredService<IJSRuntime>();

await ConfigureCulture(nav, js);

AppStateStatic.Version = await AppStateStatic.GetAppVersion(js, CancellationToken.None);
AppStateStatic.BrowserName = await js.Utils().GetBrowserName(CancellationToken.None);
AppStateStatic.BrowserVersion = await js.Utils().GetBrowserVersion(CancellationToken.None);
AppStateStatic.OperatingSystem = await js.Utils().GetOperatingSystem(CancellationToken.None);

await js.Utils().SetStorage("app-version", AppStateStatic.Version, JavascriptContext.Default.String, CancellationToken.None);
await AppStateStatic.GetPlatform(js, CancellationToken.None);
// TODO: Implement purpose- and jurisdiction-specific SDK controls before initialization where required. Do not assume analytics, crash diagnostics, or feedback universally require a generic consent prompt. Inventory each SDK's actual data, purposes, recipients, and collection timing, then document the lawful basis and required notice/consent/objection controls. Apple: follow App Review Guideline 5.1.1(ii), including its legitimate-interest route where GDPR or similar law permits and all conditions are met; use ATT only for cross-company tracking/IDFA. Google Play: Data Safety is disclosure; add prominent disclosure and affirmative consent only for collection covered by the unexpected personal/sensitive data rule. Huawei mainland China: obtain the required privacy-statement agreement before collection of covered personal information, based on actual app/SDK behavior; avoid duplicating an enabled AppGallery-hosted prompt. Xiaomi GetApps: obtain consent before collecting personally identifiable information actually in scope of its developer agreement. Amazon/Microsoft disclosures do not replace applicable legal requirements or OS permissions. Web/PWA: apply jurisdiction-specific cookie/storage/advertising consent or opt-out requirements.
await js.Services().InitGoogleAnalytics(AppStateStatic.Version, CancellationToken.None);
await js.Services().InitUserJot(CancellationToken.None);

await app.RunAsync();

static void ConfigureServices(IServiceCollection collection, string baseAddress, IConfiguration configuration)
{
    ConfigurePrerendering();

    collection.AddMudServices(config =>
    {
        config.SnackbarConfiguration.PreventDuplicates = false;
        config.SnackbarConfiguration.VisibleStateDuration = 10000;
    });

    collection.AddPWAUpdater();
    collection.AddScoped<AppVersionHandler>();

    var isLocal = baseAddress.Contains("localhost", StringComparison.OrdinalIgnoreCase) || baseAddress.Contains("127.0.0.1", StringComparison.OrdinalIgnoreCase);
    Uri? webUri = null;
    Uri? apiUri = null;

    if (isLocal)
    {
        webUri = new Uri(baseAddress);
        apiUri = new Uri(configuration["ApiBaseAddress"] ?? throw new InvestigationException("BaseUrl not defined"));
    }
    else
    {
        var builder = new UriBuilder(baseAddress);

        webUri = builder.Uri;
        apiUri = new Uri(webUri, "api/");
    }

    //Local (json files and other assets, not the API)
    collection.AddHttpClient("Local", c => { c.BaseAddress = webUri; });

    //Anonymous
    collection.AddHttpClient("Anonymous", (service, options) => { options.BaseAddress = apiUri; options.Timeout = TimeSpan.FromSeconds(30); })
        .AddHttpMessageHandler<AppVersionHandler>()
        .AddPolicyHandler(request => request.Method == HttpMethod.Get ? GetRetryPolicy() : Policy.NoOpAsync().AsAsyncPolicy<HttpResponseMessage>());

    ConfigureApi(collection);
}

static void ConfigurePrerendering()
{
    const string loading = "prerendering";

    AppStateStatic.Version = loading;
    AppStateStatic.BrowserName = loading;
    AppStateStatic.BrowserVersion = loading;
    AppStateStatic.OperatingSystem = loading;
}

static void ConfigureApi(IServiceCollection collection)
{
    collection.AddScoped<IndexNowApi>();
}

static async Task ConfigureCulture(NavigationManager? nav, IJSRuntime js)
{
    //app language

    var uri = new Uri(nav!.Uri);

    var appLanguage = await ExtensionMethodsWeb.GetRouteLanguage(js, uri.AbsolutePath);

    if (appLanguage.NotEmpty())
    {
        CultureInfo cultureInfo;

        try
        {
            cultureInfo = new CultureInfo(appLanguage);
        }
        catch (Exception)
        {
            cultureInfo = CultureInfo.CurrentCulture;
        }

        CultureInfo.DefaultThreadCurrentCulture = cultureInfo;
        CultureInfo.DefaultThreadCurrentUICulture = cultureInfo;
    }
}

//https://github.com/App-vNext/Polly/wiki/Polly-and-HttpClientFactory
static IAsyncPolicy<HttpResponseMessage> GetRetryPolicy()
{
    return HttpPolicyExtensions
        .HandleTransientHttpError() // 408,5xx
        .WaitAndRetryAsync([TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2)]);
}
