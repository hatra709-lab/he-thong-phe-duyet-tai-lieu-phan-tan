using System.Text.Json;
using Document.Contracts.Events;
using Npgsql;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Notification.Service;

public class Worker(
    ILogger<Worker> logger,
    IConfiguration configuration) : BackgroundService
{
    private const string QueueName = "notification.events";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Missing PostgreSQL connection string.");

        var factory = new ConnectionFactory
        {
            HostName = configuration["RabbitMq:Host"] ?? "rabbitmq",
            UserName = configuration["RabbitMq:Username"]
                ?? throw new InvalidOperationException("Missing RabbitMQ username."),
            Password = configuration["RabbitMq:Password"]
                ?? throw new InvalidOperationException("Missing RabbitMQ password."),
            AutomaticRecoveryEnabled = true
        };

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var connection = await factory.CreateConnectionAsync(stoppingToken);
                await using var channel = await connection.CreateChannelAsync(
                    cancellationToken: stoppingToken);

                await channel.QueueDeclareAsync(
                    queue: QueueName,
                    durable: true,
                    exclusive: false,
                    autoDelete: false,
                    arguments: null,
                    cancellationToken: stoppingToken);

                await channel.BasicQosAsync(
                    prefetchSize: 0,
                    prefetchCount: 1,
                    global: false,
                    cancellationToken: stoppingToken);

                var consumer = new AsyncEventingBasicConsumer(channel);

                consumer.ReceivedAsync += async (_, args) =>
                {
                    try
                    {
                        var (eventId, userId, documentId, message) = ReadNotification(args.Body);

                        await using var db = new NpgsqlConnection(connectionString);
                        await db.OpenAsync(stoppingToken);

                        await using var command = new NpgsqlCommand("""
                            INSERT INTO "Notifications"
                                ("EventId", "UserId", "DocumentId", "Message", "IsRead", "CreatedAt")
                            VALUES ($1, $2, $3, $4, FALSE, NOW())
                            ON CONFLICT ("EventId") DO NOTHING
                            """, db);

                        command.Parameters.Add(new NpgsqlParameter { Value = eventId });
                        command.Parameters.Add(new NpgsqlParameter { Value = userId });
                        command.Parameters.Add(new NpgsqlParameter { Value = documentId });
                        command.Parameters.Add(new NpgsqlParameter { Value = message });

                        var rowsInserted = await command.ExecuteNonQueryAsync(stoppingToken);
                        await channel.BasicAckAsync(
                            args.DeliveryTag, multiple: false, cancellationToken: stoppingToken);

                        if (rowsInserted == 1)
                        {
                            logger.LogInformation(
                                "Da luu thong bao cho user {UserId}, document {DocumentId}, event {EventId}",
                                userId, documentId, eventId);
                        }
                        else
                        {
                            logger.LogInformation(
                                "Bo qua su kien trung lap {EventId} cho document {DocumentId}",
                                eventId, documentId);
                        }
                    }
                    catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                    {
                        // Khi dung Worker, RabbitMQ se tra lai thong diep chua ACK.
                    }


                    catch (Exception ex) when (ex is FormatException or JsonException)
                    {
                    logger.LogWarning(ex, "Thong diep RabbitMQ sai dinh dang. Khong dua lai vao hang doi.");

                    await channel.BasicRejectAsync(
                        args.DeliveryTag,
                        requeue: false,
                        cancellationToken: stoppingToken);
                    }


                    catch (Exception ex)
                    {
                        logger.LogError(ex, "Khong xu ly duoc thong diep RabbitMQ");

                        // Cho 5 giay de tranh lap loi lien tuc neu PostgreSQL bi mat ket noi.
                        try
                        {
                            await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
                            await channel.BasicNackAsync(
                                args.DeliveryTag,
                                multiple: false,
                                requeue: true,
                                cancellationToken: stoppingToken);
                        }
                        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                        {
                            // Se tu dong duoc requeue khi ket noi dong.
                        }
                    }
                };

                await channel.BasicConsumeAsync(
                    queue: QueueName,
                    autoAck: false,
                    consumer: consumer,
                    cancellationToken: stoppingToken);

                logger.LogInformation("Dang lang nghe hang doi {QueueName}", QueueName);
                await Task.Delay(Timeout.Infinite, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Khong ket noi duoc RabbitMQ. Thu lai sau 5 giay.");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }

    private static (Guid EventId, int UserId, int DocumentId, string Message) ReadNotification(
        ReadOnlyMemory<byte> body)
    {
        using var json = JsonDocument.Parse(body);
        var eventType = json.RootElement.GetProperty("EventType").GetString();
        var data = json.RootElement.GetProperty("Data");

        var eventId = data.GetProperty("EventId").GetGuid();
        if (eventId == Guid.Empty)
        {
            throw new InvalidOperationException("Missing or invalid EventId.");
        }

        var (userId, documentId, message) = eventType switch
        {
            nameof(DocumentSubmittedEvent) => Submitted(
                data.Deserialize<DocumentSubmittedEvent>()
                ?? throw new InvalidOperationException("Missing submitted event data.")),

            nameof(DocumentApprovedEvent) => Approved(
                data.Deserialize<DocumentApprovedEvent>()
                ?? throw new InvalidOperationException("Missing approved event data.")),

            nameof(DocumentRejectedEvent) => Rejected(
                data.Deserialize<DocumentRejectedEvent>()
                ?? throw new InvalidOperationException("Missing rejected event data.")),

            _ => throw new InvalidOperationException($"Unknown event: {eventType}")
        };

        return (eventId, userId, documentId, message);
    }

    private static (int, int, string) Submitted(DocumentSubmittedEvent e) =>
        (e.ApproverId, e.DocumentId, $"Tai lieu '{e.Title}' dang cho ban phe duyet.");

    private static (int, int, string) Approved(DocumentApprovedEvent e) =>
        (e.CreatedById, e.DocumentId, $"Tai lieu '{e.Title}' da duoc phe duyet.");

    private static (int, int, string) Rejected(DocumentRejectedEvent e) =>
        (e.CreatedById, e.DocumentId,
            $"Tai lieu '{e.Title}' bi tu choi. Ly do: {e.Reason}");
}
