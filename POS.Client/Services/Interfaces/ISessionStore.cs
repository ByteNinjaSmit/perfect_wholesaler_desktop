namespace POS.Client.Services.Interfaces;

/// <summary>Where the signed-in tokens are kept between runs of the app.</summary>
public interface ISessionStore
{
    (string? AccessToken, string? RefreshToken, string Username) Load();
    void Save(string accessToken, string refreshToken, string username);
    void Clear();
}
