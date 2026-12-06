# ProcessEventHub

## Provision Azure resources

`provision-azure.sh` creates the Azure resources the function needs, using the
Azure CLI:

- an Event Hubs namespace (Standard tier) with the `loghub` event hub and a
  listen-only access rule
- a Cosmos DB (NoSQL) account with the `logdb` database and the `weblogs`
  container (partition key `/CIp`, 400 RU/s)

Prerequisites: install the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli)
and sign in with `az login`.

```sh
./provision-azure.sh                      # create the resources
./provision-azure.sh --set-user-secrets   # also store the connection strings in User Secrets
```

Namespace and account names must be globally unique, so the script appends a
suffix. Override the defaults with environment variables:

```sh
SUFFIX=dev1 LOCATION=westeurope ./provision-azure.sh
```

Supported variables: `LOCATION`, `SUFFIX`, `RESOURCE_GROUP`,
`EVENTHUB_NAMESPACE`, `EVENTHUB_NAME`, `EVENTHUB_PARTITIONS`,
`EVENTHUB_RETENTION_HOURS`, `EVENTHUB_THROUGHPUT_UNITS`, `COSMOS_ACCOUNT`,
`COSMOS_DATABASE`, `COSMOS_CONTAINER`, `COSMOS_PARTITION_KEY`,
`COSMOS_THROUGHPUT`. The hub, database, container and partition key names must
match the values in `ProcessMessage.cs`, so change them only together with the
code.

With `--set-user-secrets`, the script sets `hubconnection`,
`CosmosDbConnectionString`, `AzureWebJobsStorage` (to
`UseDevelopmentStorage=true`, replacing any existing value) and
`FUNCTIONS_WORKER_RUNTIME`, so you can skip the manual steps below. The script
does not create a storage account or function app.

The Standard Event Hubs namespace and the provisioned Cosmos DB container are
billed while they exist. To remove everything:

```sh
az group delete --name rg-processeventhub
```

## Local development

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
