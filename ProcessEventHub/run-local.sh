#!/usr/bin/env bash
set -euo pipefail

project_dir="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
project_file="$project_dir/ProcessEventHub.csproj"

if ! command -v jq >/dev/null 2>&1; then
    printf 'jq is required to read User Secrets. Install jq and try again.\n' >&2
    exit 1
fi

if ! command -v func >/dev/null 2>&1; then
    printf 'Azure Functions Core Tools (func) is required to start the local host.\n' >&2
    exit 1
fi

secrets_json="$(
    dotnet user-secrets list --json --project "$project_file" |
        sed '/^\/\/BEGIN$/d; /^\/\/END$/d'
)"

get_secret() {
    jq -er --arg key "$1" '.[$key] | select(type == "string" and length > 0)' <<<"$secrets_json"
}

for setting in FUNCTIONS_WORKER_RUNTIME AzureWebJobsStorage hubconnection CosmosDbConnectionString; do
    if ! get_secret "$setting" >/dev/null; then
        printf 'Missing User Secret: %s. See README.md for setup instructions.\n' "$setting" >&2
        exit 1
    fi
done

FUNCTIONS_WORKER_RUNTIME="$(get_secret FUNCTIONS_WORKER_RUNTIME)"
if [[ "$FUNCTIONS_WORKER_RUNTIME" != "dotnet-isolated" ]]; then
    printf 'FUNCTIONS_WORKER_RUNTIME must be set to "dotnet-isolated".\n' >&2
    exit 1
fi

export FUNCTIONS_WORKER_RUNTIME
export AzureWebJobsStorage="$(get_secret AzureWebJobsStorage)"
export hubconnection="$(get_secret hubconnection)"
export CosmosDbConnectionString="$(get_secret CosmosDbConnectionString)"

cd "$project_dir"
exec func start
