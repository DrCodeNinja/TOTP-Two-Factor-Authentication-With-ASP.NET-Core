namespace TotpAuth.Services;

public record TotpSetupInfo(string Base32Secret, string QrCodeDataUri);

public interface ITotpService
{
    TotpSetupInfo GenerateSetupInfo(string userEmail);
    bool VerifyCode(string base32Secret, string code);
    string EncryptSecret(string plainSecret);
    string DecryptSecret(string encryptedSecret);
}
