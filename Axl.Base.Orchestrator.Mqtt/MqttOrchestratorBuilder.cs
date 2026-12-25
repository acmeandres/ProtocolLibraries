using System;
using System.Collections.Generic;
using Axl.Base.Common.Builders;
using Axl.Base.Common.Factories;
using Axl.Base.Interfaces;
using Axl.Base.Models;
using Axl.Base.Orchestrator.Mqtt.Ports;
using Axl.Base.Orchestrator.Mqtt.Services;

namespace Axl.Base.Orchestrator.Mqtt
{
    /// <summary>
    /// Fluent builder for constructing and configuring the <see cref="MqttMessageOrchestrator"/>.
    /// Handles MQTT broker client setup, topic routing handlers, and logging.
    /// </summary>
    public class MqttOrchestratorBuilder
    {
        private IMqttService _mqttService;
        private MqttClientConfig _clientConfig;
        private readonly List<IMqttTopicHandler> _handlers = new List<IMqttTopicHandler>();
        private ILog _log;

        public static MqttOrchestratorBuilder Create() => new MqttOrchestratorBuilder();

        public MqttOrchestratorBuilder WithClient(IMqttService mqttService)
        {
            _mqttService = mqttService;
            return this;
        }

        public MqttOrchestratorBuilder WithConfiguration(MqttClientConfig config)
        {
            _clientConfig = config;
            return this;
        }

        public MqttOrchestratorBuilder ConfigureBroker(Action<MqttClientBuilder> configure)
        {
            var builder = MqttClientBuilder.Create();
            configure?.Invoke(builder);
            _clientConfig = builder.BuildConfiguration();
            return this;
        }

        public MqttOrchestratorBuilder RegisterHandler(IMqttTopicHandler handler)
        {
            if (handler != null)
            {
                _handlers.Add(handler);
            }
            return this;
        }

        public MqttOrchestratorBuilder RegisterHandlers(IEnumerable<IMqttTopicHandler> handlers)
        {
            if (handlers != null)
            {
                foreach (var handler in handlers)
                {
                    if (handler != null) _handlers.Add(handler);
                }
            }
            return this;
        }

        public MqttOrchestratorBuilder WithLogger(ILog log)
        {
            _log = log;
            return this;
        }

        public MqttMessageOrchestrator Build()
        {
            var service = _mqttService;
            if (service == null)
            {
                if (_clientConfig == null)
                {
                    throw new InvalidOperationException("Either an IMqttService or a MqttClientConfig must be provided to build the orchestrator.");
                }
                service = MqttServiceFactory.Create(_clientConfig);
            }

            return new MqttMessageOrchestrator(service, _handlers, _log);
        }
    }
}
