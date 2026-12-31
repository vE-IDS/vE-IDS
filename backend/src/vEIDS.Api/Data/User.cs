using System.ComponentModel.DataAnnotations.Schema;

namespace vEIDS.Api.Data;

[Table("users")]
public sealed class User
{
    [Column("id")] public int Id { get; set; }
    [Column("cid")] public required string Cid { get; set; }
    [Column("first_name")] public required string FirstName { get; set; }
    [Column("last_name")] public required string LastName { get; set; }
    [Column("email")] public required string Email { get; set; }
    [Column("rating")] public int Rating { get; set; }
    [Column("createdAt")] public DateTime CreatedAt { get; set; }
    [Column("updatedAt")] public DateTime UpdatedAt { get; set; }
}
