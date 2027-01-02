using System.Text.RegularExpressions;

namespace Crm.Administration.Domain;

/// <summary>What a message may say about the date of an audit (SRS FR-SCH-03, FR-SCH-04 and section 3.13).</summary>
public enum DateRule
{
    /// <summary>Stays inside the consultancy, or goes to the auditor. It has no date field.</summary>
    Internal,

    /// <summary>Can reach a client whose date is secret, so it never names a date.</summary>
    NoDate,

    /// <summary>Is only sent for announced audits, so it may name the date.</summary>
    AnnouncedOnly,

    /// <summary>Is only sent for semi-announced audits, so it may name the range and never the day.</summary>
    WindowOnly,
}

/// <summary>The wording of the message for one event. The events are fixed; their wording and channels are not.</summary>
public sealed partial class MessageTemplate
{
    public const int KeyMaxLength = 40;
    public const int TextMaxLength = 100;
    public const int SubjectMaxLength = 200;
    public const int BodyMaxLength = 4000;

    public static readonly IReadOnlyList<string> AllChannels = ["In-app", "Email", "WhatsApp"];

    private static readonly string[] CommonFields = ["contact_name", "facility", "scheme", "audit_no", "sender_name"];

    private MessageTemplate()
    {
    }

    public MessageTemplate(string key, string eventName, string sentTo, DateRule dateRule, string[] channels, string line, int sortOrder)
    {
        Id = Guid.CreateVersion7();
        Key = key;
        EventName = eventName;
        SentTo = sentTo;
        DateRule = dateRule;
        Channels = [.. channels];
        Subject = $"{eventName}: {{{{audit_no}}}}";
        Body = $"Hello {{{{contact_name}}}},\n\n{line}\n\nThank you,\n{{{{sender_name}}}}";
        Enabled = true;
        SortOrder = sortOrder;
    }

    public Guid Id { get; private set; }

    /// <summary>What the program calls the event. Never changes.</summary>
    public string Key { get; private set; } = string.Empty;

    public string EventName { get; private set; } = string.Empty;

    public string SentTo { get; private set; } = string.Empty;

    public DateRule DateRule { get; private set; }

    public List<string> Channels { get; private set; } = [];

    public string Subject { get; private set; } = string.Empty;

    public string Body { get; private set; } = string.Empty;

    public bool Enabled { get; private set; }

    public int SortOrder { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    /// <summary>The fields this message may use. A date only appears where the rule allows it.</summary>
    public IReadOnlyList<string> Fields =>
    [
        .. CommonFields,
        DateRule == DateRule.Internal ? "link" : "secure_link",
        .. DateRule switch
        {
            DateRule.AnnouncedOnly => ["audit_date"],
            DateRule.WindowOnly => ["window_start", "window_end"],
            _ => Array.Empty<string>(),
        },
    ];

    /// <summary>The first field in the text that this message may not use. Null when the text is fine.</summary>
    public string? FindUnknownField(string text) =>
        FieldPattern().Matches(text).Select(m => m.Groups[1].Value.Trim()).FirstOrDefault(field => !Fields.Contains(field));

    public void Change(IEnumerable<string> channels, string subject, string body, bool enabled, DateTimeOffset now)
    {
        Channels = [.. AllChannels.Where(channels.Contains)];
        Subject = subject.Trim();
        Body = body.Trim();
        Switch(enabled, now);
    }

    public void Switch(bool enabled, DateTimeOffset now)
    {
        Enabled = enabled;
        UpdatedAt = now;
    }

    [GeneratedRegex(@"\{\{([^{}]*)\}\}", RegexOptions.CultureInvariant)]
    private static partial Regex FieldPattern();
}
