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
            var exceptions = new List<Exception>();

            foreach (EventData eventData in events)
            {
                try
                {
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
                        _logger.LogInformation("Item created");
                    }

                    await Task.Yield();
                }
                catch (Exception e)
                {
                    exceptions.Add(e);
                }
            }

            if (exceptions.Count > 1)
                throw new AggregateException(exceptions);

            if (exceptions.Count == 1)
                throw exceptions.Single();
        }
    }
}
