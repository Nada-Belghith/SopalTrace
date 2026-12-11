namespace SopalTrace.Api.Authentification;

/// <summary>
/// Protocole réellement utilisé derrière « Negotiate ». Kestrel l'annonce (« Kerberos » ou « NTLM ») ; IIS annonce
/// toujours « Negotiate » : il est alors lu dans le ticket de la requête, qu'IIS a déjà vérifié.
/// </summary>
internal static class ProtocoleWindows
{
    private const string Negotiate = "Negotiate ";

    private static readonly byte[] SignatureNtlm = "NTLMSSP\0"u8.ToArray();
    /// <summary>OID Kerberos 5 (1.2.840.113554.1.2.2) et sa variante Microsoft (1.2.840.48018.1.2.2), tels qu'encodés dans SPNEGO.</summary>
    private static readonly byte[][] OidsKerberos =
    {
        new byte[] { 0x06, 0x09, 0x2A, 0x86, 0x48, 0x86, 0xF7, 0x12, 0x01, 0x02, 0x02 },
        new byte[] { 0x06, 0x09, 0x2A, 0x86, 0x48, 0x82, 0xF7, 0x12, 0x01, 0x02, 0x02 }
    };

    /// <summary>« Kerberos », « NTLM », ou null si rien ne le prouve (refusé quand Kerberos est exigé).</summary>
    public static string? Determiner(string? annonce, string? autorisation) =>
        string.Equals(annonce, "Kerberos", StringComparison.OrdinalIgnoreCase) ? "Kerberos"
        : string.Equals(annonce, "NTLM", StringComparison.OrdinalIgnoreCase) ? "NTLM"
        : DansLeTicket(autorisation);

    public static bool EstNtlm(string? autorisation) => DansLeTicket(autorisation) == "NTLM";

    private static string? DansLeTicket(string? autorisation)
    {
        if (string.IsNullOrEmpty(autorisation)) return null;
        if (autorisation.StartsWith("NTLM ", StringComparison.OrdinalIgnoreCase)) return "NTLM";
        if (!autorisation.StartsWith(Negotiate, StringComparison.OrdinalIgnoreCase)) return null;

        byte[] ticket;
        try { ticket = Convert.FromBase64String(autorisation[Negotiate.Length..].Trim()); }
        catch (FormatException) { return null; }

        // NTLM d'abord : un ticket SPNEGO peut citer Kerberos parmi ses choix tout en transportant un message NTLM.
        if (ticket.AsSpan().IndexOf(SignatureNtlm) >= 0) return "NTLM";
        return OidsKerberos.Any(oid => ticket.AsSpan().IndexOf(oid) >= 0) ? "Kerberos" : null;
    }
}
