namespace Outbox.Api.Models;

// Alıcının eyni mesaj ID-sini ikinci dəfə emal etməməsi üçün marker.
public sealed class InboxMessage
{
    public Guid MessageId { get; set; }
    public DateTime ProcessedAtUtc { get; set; }
}
