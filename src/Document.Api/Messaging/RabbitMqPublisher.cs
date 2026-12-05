using System.Text;
using System.Text.Json;
using RabbitMQ.Client;

namespace Document.Api.Messaging;

public sealed class RabbitMqPublisher : IAsyncDisposable
{
    private const string ExchangeName = "document.events";
    private const string QueueName = "notification.events";

    private readonly ConnectionFactory _factory;
    private readonly SemaphoreSlim _lock = new(1, 1);

    private IConnection? _connection;
    private IChannel? _channel;

    public RabbitMqPublisher(IConfiguration configuration)
    {
        _factory = new ConnectionFactory
        {
            HostName = configuration["RabbitMq:Host"]
                ?? "rabbitmq",

            UserName = configuration["RabbitMq:Username"]
                ?? throw new InvalidOperationException(
                    "Missing RabbitMQ username."),

            Password = configuration["RabbitMq:Password"]
                ?? throw new InvalidOperationException(
                    "Missing RabbitMQ password."),

            AutomaticRecoveryEnabled = true
        };
    }

    public async Task PublishAsync<T>(T eventData)
    {
        await _lock.WaitAsync();

        try
        {
            // Kết nối RabbitMQ khi cần
            if (_connection == null || !_connection.IsOpen)
            {
                if (_channel != null)
                {
                    await _channel.DisposeAsync();
                    _channel = null;
                }

                if (_connection != null)
                {
                    await _connection.DisposeAsync();
                }

                _connection = await _factory.CreateConnectionAsync();
            }

            if (_channel == null || !_channel.IsOpen)
            {
                if (_channel != null)
                {
                    await _channel.DisposeAsync();
                }

                _channel = await _connection.CreateChannelAsync();

                // Tạo exchange để phát sự kiện
                await _channel.ExchangeDeclareAsync(
                    exchange: ExchangeName,
                    type: ExchangeType.Fanout,
                    durable: true);

                // Tạo hàng đợi cho Notification Service
                await _channel.QueueDeclareAsync(
                    queue: QueueName,
                    durable: true,
                    exclusive: false,
                    autoDelete: false,
                    arguments: null);

                // Liên kết hàng đợi với exchange
                await _channel.QueueBindAsync(
                    queue: QueueName,
                    exchange: ExchangeName,
                    routingKey: "");
            }

            // Đóng gói sự kiện dưới dạng JSON
            var message = new
            {
                EventType = typeof(T).Name,
                Data = eventData
            };

            var json = JsonSerializer.Serialize(message);
            var body = Encoding.UTF8.GetBytes(json);

            var properties = new BasicProperties
            {
                ContentType = "application/json",
                DeliveryMode = DeliveryModes.Persistent
            };

            // Gửi sự kiện tới RabbitMQ
            await _channel.BasicPublishAsync(
                exchange: ExchangeName,
                routingKey: "",
                mandatory: true,
                basicProperties: properties,
                body: body);
        }
        finally
        {
            _lock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _lock.WaitAsync();

        try
        {
            if (_channel != null)
            {
                await _channel.DisposeAsync();
            }

            if (_connection != null)
            {
                await _connection.DisposeAsync();
            }
        }
        finally
        {
            _lock.Release();
            _lock.Dispose();
        }
    }
}
