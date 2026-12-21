using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Text;
using Cognivox.Domain.Errors;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cognivox.Adapters.Ami;

/// <summary>Mantém a conexão AMI aberta, reconecta e casa cada resposta com sua ação pelo ActionID.</summary>
public sealed class AmiClient(
    IOptions<AmiOptions> options, AmiEventHandler eventHandler, ILogger<AmiClient> logger) : BackgroundService
{
    private static readonly TimeSpan ReconnectDelay = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan ResponseTimeout = TimeSpan.FromSeconds(10);
    private readonly ConcurrentDictionary<string, TaskCompletionSource<AmiMessage>> _pendingActions = new();
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private volatile NetworkStream? _stream;

    /// <summary>Envia a ação e espera a resposta. Lança CallControlException se o Asterisk recusar.</summary>
    public async Task<AmiMessage> SendAsync(AmiMessage action, CancellationToken cancellationToken)
    {
        var stream = _stream ?? throw new CallControlException("Sem conexão com o AMI");
        var actionId = Guid.NewGuid().ToString("N");
        var pendingResponse = new TaskCompletionSource<AmiMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pendingActions[actionId] = pendingResponse;

        try
        {
            await WriteAsync(stream, action.With("ActionID", actionId), cancellationToken);
            var response = await pendingResponse.Task.WaitAsync(ResponseTimeout, cancellationToken);
            return response["Response"] == "Error"
                ? throw new CallControlException($"AMI recusou a ação: {response["Message"]}")
                : response;
        }
        catch (Exception exception) when (exception is TimeoutException or IOException or ObjectDisposedException)
        {
            throw new CallControlException($"Falha na comunicação com o AMI: {exception.Message}");
        }
        finally
        {
            _pendingActions.TryRemove(actionId, out _);
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunConnectionAsync(stoppingToken);
                logger.LogWarning("Conexão AMI encerrada pelo Asterisk");
            }
            catch (Exception exception) when (exception is SocketException or IOException or CallControlException)
            {
                logger.LogWarning("Conexão AMI falhou: {Message}", exception.Message);
            }

            await Task.Delay(ReconnectDelay, stoppingToken);
        }
    }

    private async Task RunConnectionAsync(CancellationToken cancellationToken)
    {
        using var tcpClient = new TcpClient();
        await tcpClient.ConnectAsync(options.Value.Host, options.Value.Port, cancellationToken);
        var stream = tcpClient.GetStream();
        using var reader = new StreamReader(stream, Encoding.UTF8);
        await reader.ReadLineAsync(cancellationToken); // Saudação "Asterisk Call Manager/x.y.z"

        eventHandler.Reset();
        _stream = stream;
        try
        {
            var readLoop = ReadMessagesAsync(reader, cancellationToken);
            await LoginAsync(cancellationToken);
            await readLoop;
        }
        finally
        {
            _stream = null;
            FailPendingActions();
        }
    }

    private async Task LoginAsync(CancellationToken cancellationToken)
    {
        var login = AmiMessage.ForAction("Login")
            .With("Username", options.Value.Username)
            .With("Secret", options.Value.Secret)
            .With("Events", "on");
        await SendAsync(login, cancellationToken);
        logger.LogInformation("AMI conectado em {Host}:{Port}", options.Value.Host, options.Value.Port);
    }

    private async Task ReadMessagesAsync(TextReader reader, CancellationToken cancellationToken)
    {
        while (await AmiMessage.ReadAsync(reader, cancellationToken) is { } message)
        {
            if (message["Event"] is not null)
                eventHandler.Handle(message);
            else if (message["ActionID"] is { } actionId && _pendingActions.TryGetValue(actionId, out var pendingResponse))
                pendingResponse.TrySetResult(message);
        }
    }

    private async Task WriteAsync(NetworkStream stream, AmiMessage message, CancellationToken cancellationToken)
    {
        await _writeLock.WaitAsync(cancellationToken);
        try
        {
            await stream.WriteAsync(Encoding.UTF8.GetBytes(message.Serialize()), cancellationToken);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    private void FailPendingActions()
    {
        foreach (var pendingResponse in _pendingActions.Values)
            pendingResponse.TrySetException(new CallControlException("Conexão AMI perdida"));
    }
}
