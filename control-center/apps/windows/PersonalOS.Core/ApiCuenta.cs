namespace PersonalOS.Core;

public sealed partial class ApiClient
{
    /// <summary>Cambia la contraseña propia (la primera vez que se entra con <c>admin</c> el servidor lo exige).</summary>
    public Task CambiarContrasenaAsync(string actual, string nueva, CancellationToken ct = default) =>
        DataAsync(HttpMethod.Post, "/api/v1/auth/cuenta", body: new Dictionary<string, object?>
        {
            ["actual"] = actual,
            ["nueva"] = nueva,
        }, ct: ct);
}
