using System.Diagnostics;
using Cognivox.Domain.Constants;

namespace Cognivox.Application;

/// <summary>
/// Calcula pelo relógio quantos quadros estão vencidos. Evita o desvio acumulado
/// dos timers, que no Windows têm resolução próxima de 15 ms.
/// </summary>
public sealed class FramePacer
{
    private const int MaxCatchUpFrames = 5;
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(5);

    public static async Task RunAsync(Func<Task> sendFrame, CancellationToken cancellationToken)
    {
        var clock = Stopwatch.StartNew();
        long accountedFrames = 0;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var elapsedFrames = clock.ElapsedMilliseconds / TelephonyAudio.FrameDurationMs;
            var dueFrames = Math.Min(elapsedFrames - accountedFrames, MaxCatchUpFrames);
            accountedFrames = elapsedFrames;

            for (var frameIndex = 0; frameIndex < dueFrames; frameIndex++)
                await sendFrame();

            await Task.Delay(PollInterval, cancellationToken);
        }
    }
}
