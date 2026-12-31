using System.Text.Json;
using vEIDS.Api.Config;
using vEIDS.Api.Data;

namespace vEIDS.Api.Auth;

public sealed class VatsimClient(HttpClient http, ApiOptions options)
{
    public const string CallbackPath = "/api/auth/callback/vatsim";
    private string RedirectUri => options.ApiOrigin + CallbackPath;

    public string LoginUrl(string state)
    {
        var query = QueryString.Create(new Dictionary<string, string?>
        {
            ["client_id"] = options.VatsimClientId,
            ["redirect_uri"] = RedirectUri,
            ["state"] = state,
            ["response_type"] = "code",
            ["scope"] = "full_name email vatsim_details country"
        });
        return $"{options.VatsimAuthUrl}/oauth/authorize{query}";
    }

    public async Task<User> GetProfile(string code)
    {
        using var form = new FormUrlEncodedContent(new Dictionary<string, string?>
        {
            ["client_id"] = options.VatsimClientId,
            ["client_secret"] = options.VatsimClientSecret,
            ["redirect_uri"] = RedirectUri,
            ["code"] = code,
            ["grant_type"] = "authorization_code"
        });
        using var response = await http.PostAsync(options.VatsimAuthUrl + "/oauth/token", form);
        response.EnsureSuccessStatusCode();
        var token = await response.Content.ReadFromJsonAsync<JsonElement>();
        var accessToken = token.GetProperty("access_token").GetString();
        if (string.IsNullOrEmpty(accessToken)) throw new InvalidOperationException("Missing access token");

        using var request = new HttpRequestMessage(HttpMethod.Get, options.VatsimAuthUrl + "/api/user");
        request.Headers.Authorization = new("Bearer", accessToken);
        using var profile = await http.SendAsync(request);
        profile.EnsureSuccessStatusCode();
        var body = await profile.Content.ReadFromJsonAsync<JsonElement>();
        return ReadUser(body.GetProperty("data"));
    }

    private static User ReadUser(JsonElement data)
    {
        var cid = data.GetProperty("cid").ToString();
        if (cid.Length == 0 || !cid.All(char.IsDigit)) throw new InvalidOperationException("Invalid CID");

        var personal = data.GetProperty("personal");
        string Field(string key) => personal.GetProperty(key).GetString() ?? "";
        return new()
        {
            Cid = cid,
            FirstName = Field("name_first"),
            LastName = Field("name_last"),
            Email = Field("email"),
            Rating = data.GetProperty("vatsim").GetProperty("rating").GetProperty("id").GetInt32()
        };
    }
}
