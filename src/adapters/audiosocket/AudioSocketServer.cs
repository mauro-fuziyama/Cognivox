using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using Cognivox.Domain.Interfaces;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cognivox.Adapters.AudioSocket;

public sealed class AudioSocketOptions
{
    public const string SectionName = "AudioSocket";

    /// <summary>O protocolo não tem autenticação nem criptografia: use só em rede confiável.</summary>
    public string ListenAddress { get; set; } = "127.0.0.1";
    public int Port { get; set; } = 9092;
}

/// <summary>Aceita uma conexão TCP por chamada.</summary>
public sealed class AudioSocketServer(
    IOptions<AudioSocketOptions> options, ICallHandler callHandler, ILogger<AudioSocketServer> logger) : BackgroundService
{
    private static readonly TimeSpan HandshakeTimeout = TimeSpan.FromSeconds(5);
    private readonly ConcurrentDictionary<Guid, Task> _activeConnections = new();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var listener = new TcpListener(IPAddress.Parse(options.Value.ListenAddress), options.Value.Port);
        listener.Start();
        logger.LogInformation("AudioSocket ouvindo em {Endpoint}", listener.LocalEndpoint);

        try
        {
            while (!stoppingToken.IsCancellationRequested)
                TrackConnection(ServeAsync(await listener.AcceptTcpClientAsync(stoppingToken), stoppingToken));
        }
        finally
        {
            // Ao parar o serviço, cada operação ainda precisa receber o fim do atendimento.
            await Task.WhenAll(_activeConnections.Values);
        }
    }

    private void TrackConnection(Task connection)
    {
        var connectionId = Guid.NewGuid();
        _activeConnections[connectionId] = connection;
        connection.ContinueWith(
            _ => _activeConnections.TryRemove(connectionId, out Task? _), TaskScheduler.Default);
    }

    private async Task ServeAsync(TcpClient tcpClient, CancellationToken stoppingToken)
    {
        using (tcpClient)
        {
            try
            {
                tcpClient.NoDelay = true;
                await HandleConnectionAsync(tcpClient.GetStream(), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                logger.LogDebug("Conexão AudioSocket cancelada");
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Falha ao atender conexão AudioSocket");
            }
        }
    }

    private async Task HandleConnectionAsync(NetworkStream stream, CancellationToken stoppingToken)
    {
        var audioChannel = await AcceptWithTimeoutAsync(stream, stoppingToken);
        if (audioChannel is null)
        {
            logger.LogWarning("Conexão AudioSocket sem UUID válido");
            return;
        }

        await callHandler.HandleAsync(audioChannel, stoppingToken);
    }

    private static async Task<AudioSocketChannel?> AcceptWithTimeoutAsync(
        NetworkStream stream, CancellationToken stoppingToken)
    {
        using var handshake = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        handshake.CancelAfter(HandshakeTimeout);
        return await AudioSocketChannel.AcceptAsync(stream, handshake.Token);
    }
}
