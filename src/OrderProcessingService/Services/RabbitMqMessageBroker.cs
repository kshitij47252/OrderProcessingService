using System.Text;
using System.Text.Json;
using RabbitMQ.Client;

namespace OrderProcessingService.Services;

public class RabbitMqMessageBroker : IMessageBroker, IDisposable
{
    private readonly IConnection _connection;
    private readonly IModel _channel;
    private readonly ILogger<RabbitMqMessageBroker> _logger;

    public RabbitMqMessageBroker(IConfiguration configuration, ILogger<RabbitMqMessageBroker> logger)
    {
        _logger = logger;

        var factory = new ConnectionFactory
        {
            HostName = configuration["RabbitMQ:Host"] ?? "localhost",
            Port = int.Parse(configuration["RabbitMQ:Port"] ?? "5672"),
            UserName = configuration["RabbitMQ:Username"] ?? "guest",
            Password = configuration["RabbitMQ:Password"] ?? "guest",
            AutomaticRecoveryEnabled = true,
            NetworkRecoveryInterval = TimeSpan.FromSeconds(10)
        };

        // Retry connection with backoff
        var retries = 0;
        const int maxRetries = 10;
        while (true)
        {
            try
            {
                _connection = factory.CreateConnection();
                break;
            }
            catch (Exception ex)
            {
                retries++;
                if (retries >= maxRetries)
                {
                    _logger.LogError(ex, "Failed to connect to RabbitMQ after {Retries} attempts", retries);
                    throw;
                }
                _logger.LogWarning("RabbitMQ not ready, retrying in 3s... (attempt {Attempt}/{Max})", retries, maxRetries);
                Thread.Sleep(3000);
            }
        }

        _channel = _connection.CreateModel();

        // Declare exchange for order events
        _channel.ExchangeDeclare(
            exchange: "order_events",
            type: ExchangeType.Topic,
            durable: true
        );

        // Declare and bind queue for order created events
        _channel.QueueDeclare(
            queue: "order_created",
            durable: true,
            exclusive: false,
            autoDelete: false
        );

        _channel.QueueBind(
            queue: "order_created",
            exchange: "order_events",
            routingKey: "order.created"
        );
    }

    public Task PublishAsync<T>(string exchange, string routingKey, T message)
    {
        var json = JsonSerializer.Serialize(message);
        var body = Encoding.UTF8.GetBytes(json);

        var properties = _channel.CreateBasicProperties();
        properties.Persistent = true;
        properties.ContentType = "application/json";
        properties.Timestamp = new AmqpTimestamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds());

        _channel.BasicPublish(
            exchange: exchange,
            routingKey: routingKey,
            basicProperties: properties,
            body: body
        );

        _logger.LogInformation("Published message to {Exchange}/{RoutingKey}", exchange, routingKey);

        return Task.CompletedTask;
    }

    public void Dispose()
    {
        _channel?.Dispose();
        _connection?.Dispose();
    }
}
