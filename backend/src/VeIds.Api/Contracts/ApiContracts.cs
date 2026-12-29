namespace VeIds.Api.Contracts;

public sealed record ErrorResponse(string Error);

public sealed record UserDto(
    int Id,
    string Cid,
    string FirstName,
    string LastName,
    string Email,
    int Rating);

public sealed record SessionResponse(
    UserDto? User,
    bool Configured);
