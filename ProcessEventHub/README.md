# ProcessEventHub local development

Local development settings are kept in .NET User Secrets rather than
`local.settings.json`. Set the values from the `ProcessEventHub` project
directory, replacing the placeholders with your own connection strings:

```sh
dotnet user-secrets set "CosmosDbConnectionString" "<Cosmos DB connection string>"
dotnet user-secrets set "hubconnection" "<Event Hubs connection string>"
dotnet user-secrets set "AzureWebJobsStorage" "UseDevelopmentStorage=true"
dotnet user-secrets set "FUNCTIONS_WORKER_RUNTIME" "dotnet-isolated"
```

Run the local host through the shell launcher so the Functions host receives
the settings needed by the Event Hubs trigger:

```sh
./run-local.sh
```

The launcher reads User Secrets and passes them to the local Functions host
without writing them to `local.settings.json`. Install `jq` and Azure Functions
Core Tools, and configure the local storage emulator (or set another valid
`AzureWebJobsStorage` value) before starting the host.

In Azure, configure `CosmosDbConnectionString`, `hubconnection`, and
`AzureWebJobsStorage` as application settings or use an appropriate managed
identity configuration. User Secrets are for local development only.
