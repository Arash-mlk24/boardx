using Microsoft.AspNetCore.DataProtection;

namespace BoardX.Services;

public class EncryptionService(IDataProtectionProvider dataProtectionProvider)
{
    private readonly IDataProtector _protector = dataProtectionProvider.CreateProtector("BoardX.SystemSettings");

    public string Encrypt(string plainText)
    {
        if (string.IsNullOrEmpty(plainText))
            return plainText;
        return _protector.Protect(plainText);
    }

    public string Decrypt(string cipherText)
    {
        if (string.IsNullOrEmpty(cipherText))
            return cipherText;
        try
        {
            return _protector.Unprotect(cipherText);
        }
        catch
        {
            // If decryption fails (e.g. key changed), return empty or original string? 
            // Better to return empty to force re-entry.
            return string.Empty;
        }
    }
}
