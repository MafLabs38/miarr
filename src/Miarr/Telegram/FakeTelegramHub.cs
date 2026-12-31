using Miarr.Api;

namespace Miarr.Telegram;

/// <summary>In-memory state shared by all fake sessions: sent messages, attached session, injected texts.</summary>
public sealed class FakeTelegramHub
{
    private readonly object _gate = new();
    private readonly Dictionary<long, List<SentDto>> _sent = new();
    private readonly Dictionary<long, FakeTelegramSession> _attached = new();
    private readonly Dictionary<(long BotId, long ChatId), string> _lastIncoming = new();
    private readonly Dictionary<(long Owner, long ChatId), List<ChatMessage>> _history = new();
    private readonly TimeProvider _time;
    private int _nextMessageId = 1;

    public FakeTelegramHub(TimeProvider time)
    {
        _time = time;
    }

    public DateTimeOffset Now => _time.GetUtcNow();

    /// <summary>The group (3001) is shared by all the accounts; the other chats belong to one account.</summary>
    private static (long, long) HistoryKey(long botId, long chatId) => (chatId == 3001 ? 0 : botId, chatId);

    public void RecordHistory(long botId, long chatId, ChatMessage message)
    {
        lock (_gate)
        {
            var key = HistoryKey(botId, chatId);
            if (!_history.TryGetValue(key, out var list))
            {
                list = [];
                _history[key] = list;
            }

            list.Add(message);
        }
    }

    public IReadOnlyList<ChatMessage> History(long botId, long chatId, int limit)
    {
        lock (_gate)
        {
            return _history.TryGetValue(HistoryKey(botId, chatId), out var list) ? list.TakeLast(limit).ToList() : [];
        }
    }

    public IReadOnlyList<SentDto> Sent(long botId)
    {
        lock (_gate)
        {
            return _sent.TryGetValue(botId, out var list) ? list.ToList() : [];
        }
    }

    public void RecordSent(long botId, SentDto sent)
    {
        lock (_gate)
        {
            if (!_sent.TryGetValue(botId, out var list))
            {
                list = [];
                _sent[botId] = list;
            }

            list.Add(sent);
        }
    }

    public void Attach(long botId, FakeTelegramSession session)
    {
        lock (_gate)
        {
            _attached[botId] = session;
        }
    }

    public void Detach(long botId, FakeTelegramSession session)
    {
        lock (_gate)
        {
            if (_attached.GetValueOrDefault(botId) == session)
            {
                _attached.Remove(botId);
            }
        }
    }

    /// <summary>Telegram's service chat, where an account receives its login codes.</summary>
    public void RecordLoginCode(long botId) =>
        RecordHistory(botId, 777000, new ChatMessage(NextMessageId(), 777000, "Telegram", "Login code: 12345. Do not give this code to anyone.", false, false, Now));

    /// <summary>Remembers the text as the last received message of the chat and notifies the attached session.</summary>
    public async Task InjectAsync(long botId, long chatId, long senderId, string text)
    {
        FakeTelegramSession? session;
        lock (_gate)
        {
            _lastIncoming[(botId, chatId)] = text;
            RecordHistory(botId, chatId, new ChatMessage(NextMessageId(), senderId, $"Humain {senderId}", text, false, false, _time.GetUtcNow()));
            _attached.TryGetValue(botId, out session);
        }

        if (session is null)
        {
            return;
        }

        var message = new IncomingMessage(
            chatId,
            senderId,
            NextMessageId(),
            text,
            senderId == session.SelfId,
            _time.GetUtcNow());
        if (session.OnMessage is { } onMessage)
        {
            await onMessage(message);
        }
    }

    /// <summary>The last text injected in the chat, if any.</summary>
    public string? LastIncoming(long botId, long chatId)
    {
        lock (_gate)
        {
            return _lastIncoming.TryGetValue((botId, chatId), out var text) ? text : null;
        }
    }

    /// <summary>One sequence for received and sent messages: an id is never used twice.</summary>
    internal int NextMessageId()
    {
        lock (_gate)
        {
            return _nextMessageId++;
        }
    }
}
