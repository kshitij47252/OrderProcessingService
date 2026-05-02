namespace OrderProcessingService.Services;

public interface IMessageBroker
{
    Task PublishAsync<T>(string exchange, string routingKey, T message);
}
