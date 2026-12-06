using System;
using System.Collections.Generic;
using System.Linq;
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

                        await _container.CreateItemAsync(weblog, new PartitionKey(weblog.CIp));
                        created++;
                        _logger.LogInformation("Created weblog {Id}: {Method} {Uri} -> {Status}",
                            weblog.id, weblog.CsMethod, weblog.CsUriStem, weblog.ScStatus);
                    }

                    await Task.Yield();
                }
                catch (CosmosException e)
                {
                    _logger.LogError(e, "Cosmos DB error (status {StatusCode}) processing event sequence {SequenceNumber}", e.StatusCode, eventData.SequenceNumber);
                    exceptions.Add(e);
                }
                catch (Exception e)
                {
                    _logger.LogError(e, "Failed to process event sequence {SequenceNumber}", eventData.SequenceNumber);
                    exceptions.Add(e);
                }
            }

            _logger.LogInformation("Batch complete: {Created} item(s) created, {Failed} event(s) failed of {EventCount}",
                created, exceptions.Count, events.Length);

            if (exceptions.Count > 1)
                throw new AggregateException(exceptions);

            if (exceptions.Count == 1)
                throw exceptions.Single();
        }
    }
}
