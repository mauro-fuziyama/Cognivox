using Cognivox.Domain.Constants;
using Cognivox.Domain.Entities;

namespace Cognivox.Application;

/// <summary>
/// Guarda o áudio que o modelo gera mais rápido que o tempo real, entrega quadros de 20 ms
/// e sabe quanto de cada item já foi tocado, para o barge-in.
/// </summary>
public sealed class PlaybackBuffer
{
    private readonly Lock _lock = new();
    private readonly LinkedList<AudioSegment> _segments = new();
    private readonly HashSet<string> _interruptedItemIds = [];
    private string? _playingItemId;
    private int _playedBytes;

    public bool IsDrained
    {
        get { lock (_lock) return _segments.Count == 0; }
    }

    public void Enqueue(string itemId, byte[] muLawAudio)
    {
        lock (_lock)
        {
            var isLateAudio = _interruptedItemIds.Contains(itemId);
            if (!isLateAudio && muLawAudio.Length > 0)
                _segments.AddLast(new AudioSegment(itemId, muLawAudio));
        }
    }

    /// <summary>Devolve sempre um quadro completo; o que faltar é silêncio.</summary>
    public byte[] DequeueFrame()
    {
        var frame = new byte[TelephonyAudio.MuLawFrameBytes];
        Array.Fill(frame, TelephonyAudio.MuLawSilence);

        lock (_lock)
        {
            var filledBytes = 0;
            while (filledBytes < frame.Length && _segments.First is { } segmentNode)
                filledBytes += CopyFromSegment(segmentNode, frame.AsSpan(filledBytes));
        }

        return frame;
    }

    /// <summary>Descarta o áudio pendente e informa o que precisa ser truncado no modelo.</summary>
    public IReadOnlyList<PlaybackInterruption> Interrupt()
    {
        lock (_lock)
        {
            var interruptions = _segments
                .Select(segment => segment.ItemId)
                .Distinct()
                .Select(itemId => new PlaybackInterruption(itemId, GetPlayedMs(itemId)))
                .ToList();

            _interruptedItemIds.UnionWith(interruptions.Select(interruption => interruption.ItemId));
            if (_playingItemId is not null)
                _interruptedItemIds.Add(_playingItemId);

            _segments.Clear();
            return interruptions;
        }
    }

    private int CopyFromSegment(LinkedListNode<AudioSegment> segmentNode, Span<byte> destination)
    {
        var segment = segmentNode.Value;
        TrackPlayingItem(segment.ItemId);

        var copiedBytes = Math.Min(destination.Length, segment.Remaining.Length);
        segment.Remaining.Span[..copiedBytes].CopyTo(destination);
        segment.Remaining = segment.Remaining[copiedBytes..];
        _playedBytes += copiedBytes;

        if (segment.Remaining.IsEmpty)
            _segments.Remove(segmentNode);

        return copiedBytes;
    }

    private void TrackPlayingItem(string itemId)
    {
        if (_playingItemId == itemId)
            return;

        _playingItemId = itemId;
        _playedBytes = 0;
    }

    private int GetPlayedMs(string itemId) =>
        itemId == _playingItemId ? _playedBytes / TelephonyAudio.BytesPerMillisecond : 0;

    private sealed class AudioSegment(string itemId, ReadOnlyMemory<byte> audio)
    {
        public string ItemId { get; } = itemId;

        public ReadOnlyMemory<byte> Remaining { get; set; } = audio;
    }
}
