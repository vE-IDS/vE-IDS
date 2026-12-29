namespace VeIds.Api.Data;

public sealed class User
{
    public int Id { get; set; }
    public required string Cid { get; set; }
    public required string FirstName { get; set; }
    public required string LastName { get; set; }
    public required string Email { get; set; }
    public int Rating { get; set; }
}
