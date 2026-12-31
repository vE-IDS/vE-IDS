using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace vEIDS.Api.Data;

[Table("sessions")]
public sealed class Session
{
    [Key, Column("hash")] public required string Hash { get; set; }
    [Column("user_id")] public int UserId { get; set; }
    [Column("expires")] public DateTimeOffset Expires { get; set; }

    public User User { get; set; } = null!;
}
