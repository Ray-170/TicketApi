using System.ComponentModel.DataAnnotations;

namespace TicketApi.Models;

public class Ticket
{
    [Key]
    public int Id { get; set; }

    [Required]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string Description { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public TicketStatus Status { get; set; } = TicketStatus.Open;
}

public enum TicketStatus
{
    Open,
    InProgress,
    Resolved,
    Closed
}