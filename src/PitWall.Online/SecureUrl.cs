namespace PitWall.Online;

/// <summary>
/// Endereço que o app aceita de uma resposta do servidor (os anexos da release): só HTTPS; HTTP só no próprio PC
/// (servidores de teste, <c>tools/FakeUpdateServer</c>).
/// </summary>
internal static class SecureUrl
{
    public static bool IsSecure(Uri uri) =>
        uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback);
}
