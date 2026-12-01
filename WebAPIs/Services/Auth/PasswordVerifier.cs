using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using WebAPIs.Models;

namespace WebAPIs.Services.Auth;

// * Checks a password against the value stored in APP_USER.password_hash
// ? Two formats exist:
// ?   1. Hashes made by ASP.NET Core's PasswordHasher (what dbo.usp_ChangePasswordHash expects).
// ?   2. Plain-text values kept only for the disposable local demo accounts.
// ! Never log or return the stored value or the submitted password.
public class PasswordVerifier
{
    // ? PasswordHasher V3 hashes are Base64 and start with the format marker byte 0x01
    private const byte IdentityV3FormatMarker = 0x01;
    private const int MinimumHashLength = 40;

    private readonly PasswordHasher<AppUser> _passwordHasher = new PasswordHasher<AppUser>();

    public bool Verify(string storedValue, string submittedPassword)
    {
        if (string.IsNullOrEmpty(storedValue) || string.IsNullOrEmpty(submittedPassword))
        {
            return false;
        }

        if (IsPasswordHasherHash(storedValue))
        {
            PasswordVerificationResult result = _passwordHasher.VerifyHashedPassword(new AppUser(), storedValue, submittedPassword);
            return result != PasswordVerificationResult.Failed;
        }

        // ! Plain-text demo value: compare in constant time so timing does not reveal partial matches
        byte[] storedBytes = Encoding.UTF8.GetBytes(storedValue);
        byte[] submittedBytes = Encoding.UTF8.GetBytes(submittedPassword);
        return CryptographicOperations.FixedTimeEquals(storedBytes, submittedBytes);
    }

    // * Produce a hash for dbo.usp_ChangePasswordHash and new accounts
    public string HashPassword(string password)
    {
        return _passwordHasher.HashPassword(new AppUser(), password);
    }

    private static bool IsPasswordHasherHash(string storedValue)
    {
        if (storedValue.Length < MinimumHashLength)
        {
            return false;
        }

        byte[] buffer = new byte[storedValue.Length];
        if (!Convert.TryFromBase64String(storedValue, buffer, out int bytesWritten))
        {
            return false;
        }

        return bytesWritten > 0 && buffer[0] == IdentityV3FormatMarker;
    }
}
