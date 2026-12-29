namespace VeIds.Api.Data;

public sealed class Session
{
    public required string Hash { get; set; }
    public int UserId { get; set; }
    public DateTimeOffset Expires { get; set; }

    public User User { get; set; } = null!;
}
