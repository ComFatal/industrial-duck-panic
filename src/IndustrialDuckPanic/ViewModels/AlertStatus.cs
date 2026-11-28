using IndustrialDuckPanic.Core.Discord;

namespace IndustrialDuckPanic.ViewModels;

/// <summary>
/// Send state of a button the pilot presses (PANIC, I'M OK). The button shows it, so the pilot knows whether
/// Discord really got the message.
/// </summary>
public sealed class ActionStatus(string name) : ObservableObject
{
    private SendState _state;
    public SendState State { get => _state; private set { if (Set(ref _state, value)) { RaiseTexts(); Raise(nameof(IsSending)); Raise(nameof(IsFailed)); } } }

    private void RaiseTexts() { Raise(nameof(Text)); Raise(nameof(ButtonText)); }

    /// <summary>Text for a button that shows its own state: its name while idle.</summary>
    public string ButtonText => Text ?? name;

    private DateTime _sentAt;
    private string? _reason;
    /// <summary>Why the last send failed (null unless <see cref="State"/> is Failed).</summary>
    public string? Reason { get => _reason; private set => Set(ref _reason, value); }

    public bool IsSending => State == SendState.Sending;
    public bool IsFailed => State == SendState.Failed;

    public string? Text => State switch
    {
        SendState.Sending => $"SENDING {name} TO DISCORD…",
        SendState.Sent => $"{name} SENT AT {_sentAt:HH:mm:ss}",
        SendState.Failed => $"{name} NOT SENT · RETRY",
        _ => null,
    };

    public void SetSending() { Reason = null; State = SendState.Sending; }

    public void SetSent(DateTime at) { _sentAt = at; Reason = null; State = SendState.Sent; RaiseTexts(); }

    public void SetFailed(string reason) { Reason = reason; State = SendState.Failed; }

    public void Reset() { Reason = null; State = SendState.Idle; }
}

/// <summary>An automatic alert (tackle, ship loss) that Discord did not receive. Stays on screen until retried or dismissed.</summary>
public sealed record AlertFailure(AlertKind Kind, MessageContext Context, string Reason, DateTime At)
{
    public string Title => Kind switch
    {
        AlertKind.Tackled => "TACKLE ALERT NOT SENT",
        AlertKind.Destroyed => "SHIP LOSS NOT SENT",
        AlertKind.Panic => "PANIC NOT SENT",
        AlertKind.ImOk => "I'M OK NOT SENT",
        _ => "MESSAGE NOT SENT",
    };

    public string Detail => $"{At:HH:mm:ss} · {Reason}";
}

/// <summary>Why alerts can't reach Discord right now. Shown as a banner on the main screen.</summary>
public sealed record AlertsBanner(string Title, string Text, bool OfferLoadConfig);
