namespace SopalTrace.Api.Authentification;

/// <summary>Cookie HttpOnly du jeton de rafraîchissement, commun à tous les modes de connexion.</summary>
public static class CookieRafraichissement
{
    public const string Nom = "refreshToken";

    public static void Ecrire(HttpRequest request, HttpResponse response, string refreshToken)
    {
        response.Cookies.Append(Nom, refreshToken, new CookieOptions
        {
            HttpOnly = true,
            Expires = DateTimeOffset.Now.AddDays(7),
            // Un navigateur ignore un cookie Secure reçu en HTTP (hors localhost) : sur un serveur de test en
            // http://<ip>, la session ne se renouvellerait plus. Secure dès que la requête est en HTTPS
            // (directement ou derrière nginx, via X-Forwarded-Proto).
            Secure = request.IsHttps,
            SameSite = SameSiteMode.Strict
        });
    }
}
