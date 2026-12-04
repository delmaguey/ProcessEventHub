using System;
using Microsoft.Azure.Cosmos;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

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
        services.AddSingleton(new CosmosClient(cosmosConnectionString));
        services.AddApplicationInsightsTelemetryWorkerService();
        services.ConfigureFunctionsApplicationInsights();
    })
    .Build();

host.Run();
