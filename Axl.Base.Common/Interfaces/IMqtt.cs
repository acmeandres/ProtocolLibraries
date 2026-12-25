using System;
using System.Threading.Tasks;
using Axl.Base.Models;

namespace Axl.Base.Interfaces
{
    public interface IMqtt : IDisposable
    {
        event EventHandler<MqttData> DataReceived;
        event EventHandler Connected;
        event EventHandler Disconnected;
        bool IsConnected { get; }
        MqttQos Qos { get; set; }
        bool UseCompression { get; set; }
        Task ConnectAsync(System.Threading.CancellationToken cancellationToken = default);
        Task SubscribeAsync(string[] topics, System.Threading.CancellationToken cancellationToken = default);
        Task PublishAsync(string topic, string payload, System.Threading.CancellationToken cancellationToken = default);
        Task PublishAsync<T>(string topic, T payload, System.Threading.CancellationToken cancellationToken = default);
        Task DisconnectAsync(System.Threading.CancellationToken cancellationToken = default);
    }
}
