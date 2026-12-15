namespace Outbox.Api.Models;

// Demo alıcısında bildirişin yaratdığı müşahidə edilə bilən nəticə.
public sealed class NotificationReceipt
{
    public Guid MessageId { get; set; }
    public int OrderId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
