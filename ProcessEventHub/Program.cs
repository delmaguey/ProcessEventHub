using System;
using System.Linq;
using Microsoft.Azure.Cosmos;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

var host = new HostBuilder()
    .ConfigureFunctionsWorkerDefaults()
    .ConfigureAppConfiguration((context, configuration) =>
    {
        if (context.HostingEnvironment.IsDevelopment())
        {
            configuration.AddUserSecrets<Program>();
        }
    })
    .ConfigureServices((context, services) =>
    {
        string cosmosConnectionString = context.Configuration["CosmosDbConnectionString"]
            ?? throw new InvalidOperationException("Set CosmosDbConnectionString in User Secrets or application settings.");
        services.AddSingleton(new CosmosClient(cosmosConnectionString, new CosmosClientOptions
        {
            // The SDK transparently retries throttled (429) requests before surfacing an error.
            MaxRetryAttemptsOnRateLimitedRequests = 5,
            MaxRetryWaitTimeOnRateLimitedRequests = TimeSpan.FromSeconds(30),
            RequestTimeout = TimeSpan.FromSeconds(30)
        }));
        services.AddApplicationInsightsTelemetryWorkerService();
        services.ConfigureFunctionsApplicationInsights();
        // The App Insights provider defaults to Warning+; remove that rule so Information logs are sent.
        services.Configure<LoggerFilterOptions>(options =>
        {
            var rule = options.Rules.FirstOrDefault(r =>
                r.ProviderName == "Microsoft.Extensions.Logging.ApplicationInsights.ApplicationInsightsLoggerProvider");
            if (rule is not null)
                options.Rules.Remove(rule);
        });
    })
    .Build();

host.Run();
