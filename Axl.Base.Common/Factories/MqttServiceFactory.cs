using System;
using Axl.Base.Interfaces;
using Axl.Base.Models;

namespace Axl.Base.Common.Factories
{
    /// <summary>
    /// Factory for creating concrete <see cref="IMqttService"/> instances (MQTTnet vs M2Mqtt).
    /// </summary>
    public static class MqttServiceFactory
    {
        private static Func<MqttClientConfig, IMqttService> _customFactory;

        /// <summary>
        /// Registers a custom or modern MQTT provider (e.g. from Axl.Base.MqttNet).
        /// </summary>
        public static void RegisterProvider(Func<MqttClientConfig, IMqttService> factory)
        {
            _customFactory = factory;
        }

        /// <summary>
        /// Creates an <see cref="IMqttService"/> instance based on the provided configuration.
        /// </summary>
        public static IMqttService Create(MqttClientConfig config)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));

            if (_customFactory != null)
            {
                return _customFactory(config);
            }

            // Fallback 1: Intentar cargar Axl.Base.MqttNet dinámicamente si está referenciado
            try
            {
                var mqttNetType = Type.GetType("Axl.Base.MqttNet.Services.MqttNetService, Axl.Base.MqttNet");
                if (mqttNetType != null)
                {
                    return (IMqttService)Activator.CreateInstance(
                        mqttNetType,
                        config.Host,
                        config.Port,
                        config.ClientId,
                        config.UseTls,
                        config.Username,
                        config.GetPassword(),
                        config.LwtTopic,
                        config.LwtPayload,
                        config.LwtRetain,
                        (int)config.LwtQos
                    );
                }
            }
            catch
            {
                // Fallback continua
            }

            // Fallback 2: Intentar cargar Axl.Base.Mqtt (M2Mqtt)
            try
            {
                var m2MqttType = Type.GetType("Axl.Base.Mqtt.Services.MqttService, Axl.Base.Mqtt");
                if (m2MqttType != null)
                {
                    return (IMqttService)Activator.CreateInstance(
                        m2MqttType,
                        config.Host,
                        config.Port,
                        config.ClientId,
                        config.UseTls,
                        config.Username,
                        config.GetPassword(),
                        config.LwtTopic,
                        config.LwtPayload,
                        config.LwtRetain
                    );
                }
            }
            catch
            {
                // Fallback falló
            }

            throw new NotSupportedException("No MQTT implementation found. Reference Axl.Base.MqttNet or call MqttServiceFactory.RegisterProvider.");
        }
    }
}
