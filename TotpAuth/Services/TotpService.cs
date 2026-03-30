using Microsoft.AspNetCore.DataProtection;
using OtpNet;
using QRCoder;

namespace TotpAuth.Services;

public class TotpService : ITotpService
{
    private readonly IDataProtector _protector;
    private const string Issuer = "TotpAuthDemo";

    public TotpService(IDataProtectionProvider protectionProvider)
    {
        _protector = protectionProvider.CreateProtector("TotpAuth.TotpSecret");
    }

    public TotpSetupInfo GenerateSetupInfo(string userEmail)
    {
        // Generate a random 20-byte secret key
        var secretKey = KeyGeneration.GenerateRandomKey(20);
        var base32Secret = Base32Encoding.ToString(secretKey);

        // Build the otpauth:// URI
        var otpUri = new OtpUri(
            OtpType.Totp,
            base32Secret,
            userEmail,
            issuer: Issuer);

        var otpUriString = otpUri.ToString();

        // Generate QR code as base64 PNG
        using var qrGenerator = new QRCodeGenerator();
        using var qrCodeData = qrGenerator.CreateQrCode(otpUriString, QRCodeGenerator.ECCLevel.Q);
        using var qrCode = new PngByteQRCode(qrCodeData);
        var pngBytes = qrCode.GetGraphic(20);
        var qrCodeDataUri = $"data:image/png;base64,{Convert.ToBase64String(pngBytes)}";

        return new TotpSetupInfo(base32Secret, qrCodeDataUri);
    }

    public bool VerifyCode(string base32Secret, string code)
    {
        var secretKey = Base32Encoding.ToBytes(base32Secret);
        var totp = new Totp(secretKey);
        return totp.VerifyTotp(code, out _, VerificationWindow.RfcSpecifiedNetworkDelay);
    }

    public string EncryptSecret(string plainSecret)
    {
        return _protector.Protect(plainSecret);
    }

    public string DecryptSecret(string encryptedSecret)
    {
        return _protector.Unprotect(encryptedSecret);
    }
}
