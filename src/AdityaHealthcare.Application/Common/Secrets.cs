using System.Security.Cryptography;
using System.Text;

namespace AdityaHealthcare.Application.Common;

public static class Secrets
{
    private const string ReferenceAlphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    public static string NewToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

    public static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    /// <summary>Short code people can read out over the phone. Look-alike characters are left out.</summary>
    public static string NewReference() => "AH-" + RandomNumberGenerator.GetString(ReferenceAlphabet, 8);
}
