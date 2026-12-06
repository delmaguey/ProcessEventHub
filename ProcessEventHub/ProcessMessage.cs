using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Azure.Messaging.EventHubs;
using Microsoft.Azure.Cosmos;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using Container = Microsoft.Azure.Cosmos.Container;

namespace ProcessEventHub
{
    public sealed class ProcessMessage
    {
        private static readonly string _database_name = "logdb";
        private static readonly string _container_name = "weblogs";

        private readonly Container _container;
        private readonly ILogger<ProcessMessage> _logger;

        public ProcessMessage(CosmosClient cosmosClient, ILogger<ProcessMessage> logger)
        {
            _container = cosmosClient.GetContainer(_database_name, _container_name);
            _logger = logger;
        }

        [Function("ProcessMessage")]
        public async Task Run([EventHubTrigger("loghub", Connection = "hubconnection")] EventData[] events)
        {
            _logger.LogInformation("Received batch of {EventCount} event(s)", events.Length);
            var exceptions = new List<Exception>();
            int created = 0;
            int skipped = 0;

            foreach (EventData eventData in events)
            {
                try
                {
                    _logger.LogDebug("Processing event sequence {SequenceNumber}, offset {Offset}", eventData.SequenceNumber, eventData.Offset);
                    using JsonDocument records = JsonDocument.Parse(eventData.EventBody.ToString());
                    foreach (JsonElement obj in records.RootElement.GetProperty("records").EnumerateArray())
                    {
                        JsonElement properties = obj.GetProperty("properties");
                        Weblog weblog = new Weblog
                        {
                            id = Guid.NewGuid().ToString(),
                            CIp = properties.GetProperty("CIp").ToString(),
                            ScStatus = properties.GetProperty("ScStatus").ToString(),
                            CsMethod = properties.GetProperty("CsMethod").ToString(),
                            CsUriStem = properties.GetProperty("CsUriStem").ToString()
                        };

                        if (await TryStoreAsync(weblog, eventData))
                        {
                            created++;
                            _logger.LogInformation("Created weblog {Id}: {Method} {Uri} -> {Status}",
                                weblog.id, weblog.CsMethod, weblog.CsUriStem, weblog.ScStatus);
                        }
                        else
                        {
                            skipped++;
                        }
                    }

                    await Task.Yield();
                }
                catch (Exception e)
                {
                    _logger.LogError(e, "Failed to process event sequence {SequenceNumber}", eventData.SequenceNumber);
                    exceptions.Add(e);
                }
            }

            _logger.LogInformation("Batch complete: {Created} item(s) created, {Skipped} item(s) skipped, {Failed} event(s) failed of {EventCount}",
                created, skipped, exceptions.Count, events.Length);

            if (exceptions.Count > 1)
                throw new AggregateException(exceptions);

            if (exceptions.Count == 1)
                throw exceptions.Single();
        }

        /// <summary>
        /// Stores a weblog in Cosmos DB. Returns true if stored, false if the item was permanently
        /// rejected and skipped. Transient failures are rethrown so the Event Hubs trigger retries the event.
        /// </summary>
        private async Task<bool> TryStoreAsync(Weblog weblog, EventData eventData)
        {
            try
            {
                await _container.CreateItemAsync(weblog, new PartitionKey(weblog.CIp));
                return true;
            }
            catch (CosmosException e) when (e.StatusCode == HttpStatusCode.Conflict)
            {
                // Item with this id already exists (e.g. written by an earlier attempt): nothing to do.
                _logger.LogWarning("Weblog {Id} already exists in Cosmos DB, skipping", weblog.id);
                return false;
            }
            catch (CosmosException e) when (IsPermanent(e.StatusCode))
            {
                // Retrying will never succeed (bad data, oversized item, auth/config problem on the item).
                _logger.LogError(e, "Cosmos DB permanently rejected weblog {Id} from event sequence {SequenceNumber} (status {StatusCode}); skipping",
                    weblog.id, eventData.SequenceNumber, e.StatusCode);
                return false;
            }
            catch (CosmosException e)
            {
                // 408, 429 (after SDK retries), 449, 500, 503, ...: let the trigger retry the event.
                _logger.LogError(e, "Transient Cosmos DB failure (status {StatusCode}, retry after {RetryAfter}) for weblog {Id}; event will be retried",
                    e.StatusCode, e.RetryAfter, weblog.id);
                throw;
            }
            catch (HttpRequestException e)
            {
                _logger.LogError(e, "Network error talking to Cosmos DB for weblog {Id}; event will be retried", weblog.id);
                throw;
            }
        }

        private static bool IsPermanent(HttpStatusCode status) =>
            status == HttpStatusCode.BadRequest ||
            status == HttpStatusCode.RequestEntityTooLarge;
    }
}
