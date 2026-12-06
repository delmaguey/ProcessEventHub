#!/usr/bin/env bash
# Provisions the Azure resources used by ProcessEventHub:
#   - Event Hubs namespace (Standard tier) + event hub "loghub"
#   - Cosmos DB account (NoSQL) + database "logdb" + container "weblogs" (partition key /CIp)
#
# Usage:
#   ./provision-azure.sh                     # create resources, print next steps
#   ./provision-azure.sh --set-user-secrets  # also store connection strings in .NET User Secrets
#
# Override defaults with environment variables, e.g.:
#   SUFFIX=dev1 LOCATION=westeurope ./provision-azure.sh
set -euo pipefail

project_dir="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"

# ---- Configuration (names of the namespace and account must be globally unique) ----
LOCATION="${LOCATION:-eastus}"
SUFFIX="${SUFFIX:-$(printf '%s' "${USER:-user}" | tr -dc 'a-z0-9' | cut -c1-8)$RANDOM}"
RESOURCE_GROUP="${RESOURCE_GROUP:-rg-processeventhub}"
EVENTHUB_NAMESPACE="${EVENTHUB_NAMESPACE:-evhns-processeventhub-$SUFFIX}"
EVENTHUB_NAME="${EVENTHUB_NAME:-loghub}"        # must match the trigger in ProcessMessage.cs
EVENTHUB_PARTITIONS="${EVENTHUB_PARTITIONS:-2}"
EVENTHUB_RETENTION_HOURS="${EVENTHUB_RETENTION_HOURS:-24}"  # Standard tier allows up to 168 (7 days)
EVENTHUB_THROUGHPUT_UNITS="${EVENTHUB_THROUGHPUT_UNITS:-1}"
COSMOS_ACCOUNT="${COSMOS_ACCOUNT:-cosmos-processeventhub-$SUFFIX}"
COSMOS_DATABASE="${COSMOS_DATABASE:-logdb}"      # must match ProcessMessage.cs
COSMOS_CONTAINER="${COSMOS_CONTAINER:-weblogs}"  # must match ProcessMessage.cs
COSMOS_PARTITION_KEY="${COSMOS_PARTITION_KEY:-/CIp}"  # code uses PartitionKey(weblog.CIp)
COSMOS_THROUGHPUT="${COSMOS_THROUGHPUT:-400}"    # RU/s, provisioned on the container

set_user_secrets=false
for arg in "$@"; do
    case "$arg" in
        --set-user-secrets) set_user_secrets=true ;;
        -h|--help) sed -n '2,12p' "${BASH_SOURCE[0]}"; exit 0 ;;
        *) printf 'Unknown argument: %s\n' "$arg" >&2; exit 1 ;;
    esac
done

if ! command -v az >/dev/null 2>&1; then
    printf 'Azure CLI (az) is required. Install it and run "az login".\n' >&2
    exit 1
fi

if ! az account show >/dev/null 2>&1; then
    printf 'Not logged in. Run "az login" first.\n' >&2
    exit 1
fi

log() { printf '==> %s\n' "$*"; }

log "Subscription: $(az account show --query '[name,id]' -o tsv | paste -sd ' ' -)"
log "Resource group: $RESOURCE_GROUP ($LOCATION)"
az group create --name "$RESOURCE_GROUP" --location "$LOCATION" --output none

# ---- Event Hubs (Standard tier) ----
log "Event Hubs namespace: $EVENTHUB_NAMESPACE (Standard)"
az eventhubs namespace create \
    --resource-group "$RESOURCE_GROUP" \
    --name "$EVENTHUB_NAMESPACE" \
    --location "$LOCATION" \
    --sku Standard \
    --capacity "$EVENTHUB_THROUGHPUT_UNITS" \
    --min-tls 1.2 \
    --output none

log "Event hub: $EVENTHUB_NAME"
az eventhubs eventhub create \
    --resource-group "$RESOURCE_GROUP" \
    --namespace-name "$EVENTHUB_NAMESPACE" \
    --name "$EVENTHUB_NAME" \
    --partition-count "$EVENTHUB_PARTITIONS" \
    --retention-time-in-hours "$EVENTHUB_RETENTION_HOURS" \
    --cleanup-policy Delete \
    --output none

# Least privilege: the function only needs to listen on this hub.
log "Listen-only authorization rule on $EVENTHUB_NAME"
az eventhubs eventhub authorization-rule create \
    --resource-group "$RESOURCE_GROUP" \
    --namespace-name "$EVENTHUB_NAMESPACE" \
    --eventhub-name "$EVENTHUB_NAME" \
    --name listen \
    --rights Listen \
    --output none

# ---- Cosmos DB ----
log "Cosmos DB account: $COSMOS_ACCOUNT (this can take several minutes)"
az cosmosdb create \
    --resource-group "$RESOURCE_GROUP" \
    --name "$COSMOS_ACCOUNT" \
    --locations regionName="$LOCATION" failoverPriority=0 isZoneRedundant=False \
    --default-consistency-level Session \
    --kind GlobalDocumentDB \
    --minimal-tls-version Tls12 \
    --output none

log "Cosmos DB database: $COSMOS_DATABASE"
az cosmosdb sql database create \
    --resource-group "$RESOURCE_GROUP" \
    --account-name "$COSMOS_ACCOUNT" \
    --name "$COSMOS_DATABASE" \
    --output none

log "Cosmos DB container: $COSMOS_CONTAINER (partition key $COSMOS_PARTITION_KEY, $COSMOS_THROUGHPUT RU/s)"
az cosmosdb sql container create \
    --resource-group "$RESOURCE_GROUP" \
    --account-name "$COSMOS_ACCOUNT" \
    --database-name "$COSMOS_DATABASE" \
    --name "$COSMOS_CONTAINER" \
    --partition-key-path "$COSMOS_PARTITION_KEY" \
    --throughput "$COSMOS_THROUGHPUT" \
    --output none

# ---- Connection strings (kept out of stdout unless explicitly requested) ----
hub_conn="$(az eventhubs eventhub authorization-rule keys list \
    --resource-group "$RESOURCE_GROUP" \
    --namespace-name "$EVENTHUB_NAMESPACE" \
    --eventhub-name "$EVENTHUB_NAME" \
    --name listen \
    --query primaryConnectionString -o tsv)"

cosmos_conn="$(az cosmosdb keys list \
    --resource-group "$RESOURCE_GROUP" \
    --name "$COSMOS_ACCOUNT" \
    --type connection-strings \
    --query "connectionStrings[?description=='Primary SQL Connection String'].connectionString | [0]" -o tsv)"

if $set_user_secrets; then
    log "Storing connection strings in User Secrets"
    project_file="$project_dir/ProcessEventHub.csproj"
    dotnet user-secrets set "hubconnection" "$hub_conn" --project "$project_file" >/dev/null
    dotnet user-secrets set "CosmosDbConnectionString" "$cosmos_conn" --project "$project_file" >/dev/null
    dotnet user-secrets set "AzureWebJobsStorage" "UseDevelopmentStorage=true" --project "$project_file" >/dev/null
    dotnet user-secrets set "FUNCTIONS_WORKER_RUNTIME" "dotnet-isolated" --project "$project_file" >/dev/null
fi

cat <<DONE

Done.
  Resource group:      $RESOURCE_GROUP
  Event Hubs:          $EVENTHUB_NAMESPACE / $EVENTHUB_NAME (Standard)
  Cosmos DB:           $COSMOS_ACCOUNT / $COSMOS_DATABASE / $COSMOS_CONTAINER

Next steps:
  - Local: re-run with --set-user-secrets (or follow README.md), then ./run-local.sh
  - Azure: set the "hubconnection" and "CosmosDbConnectionString" app settings on the
    function app. Fetch them with:
      az eventhubs eventhub authorization-rule keys list -g $RESOURCE_GROUP \\
        --namespace-name $EVENTHUB_NAMESPACE --eventhub-name $EVENTHUB_NAME \\
        --name listen --query primaryConnectionString -o tsv
      az cosmosdb keys list -g $RESOURCE_GROUP -n $COSMOS_ACCOUNT --type connection-strings
  - Tear down everything with: az group delete --name $RESOURCE_GROUP
DONE
