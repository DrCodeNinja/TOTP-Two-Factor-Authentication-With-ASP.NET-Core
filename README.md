# TOTP Two-Factor Authentication with ASP.NET Core

A simple, educational ASP.NET Core MVC application that demonstrates how to implement **Time-Based One-Time Password (TOTP)** two-factor authentication from scratch.

Built for developers who want to understand how TOTP 2FA works under the hood — from secret key generation and QR code rendering to code verification and encrypted storage.

## What You'll Learn

- How TOTP (RFC 6238) works and how authenticator apps generate codes
- Generating cryptographic secret keys and encoding them in Base32
- Building `otpauth://` URIs and rendering them as QR codes
- Verifying 6-digit TOTP codes with time-window tolerance
- Encrypting secrets at rest using ASP.NET Core Data Protection API
- Implementing a two-step login flow (password → TOTP code)
- Using ASP.NET Core Identity for user management with custom fields

## Tech Stack

| Technology | Purpose |
|---|---|
| **ASP.NET Core MVC** (.NET 10) | Web framework |
| **ASP.NET Core Identity** | User registration, login, password hashing |
| **PostgreSQL** | Database |
| **Entity Framework Core** | ORM with Npgsql provider |
| **[Otp.NET](https://github.com/kspearrin/Otp.NET)** | TOTP secret generation and code verification |
| **[QRCoder](https://github.com/codebude/QRCoder)** | QR code generation (no external service needed) |
| **Data Protection API** | Encrypting TOTP secrets at rest |

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- [PostgreSQL](https://www.postgresql.org/download/) (running locally or remote)
- An authenticator app (Google Authenticator, Microsoft Authenticator, Authy, etc.)

## Getting Started

### 1. Clone the repository

```bash
git clone https://github.com/DrCodeNinja/TOTP-Two-Factor-Authentication-With-ASP.NET-Core.git
cd TOTP-Two-Factor-Authentication-With-ASP.NET-Core
```

### 2. Configure the database connection

Edit `TotpAuth/appsettings.json` and update the PostgreSQL connection string:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=TotpAuthDb;Username=postgres;Password=your_password_here"
  }
}
```

### 3. Run the application

```bash
cd TotpAuth
dotnet run
```

The database and tables are created automatically on startup via EF Core migrations — no manual migration commands needed.

Open your browser and navigate to `http://localhost:5062` (check console output for the actual URL).

## How It Works

### Application Flow

```
Register → Dashboard → Enable 2FA → Scan QR Code → Verify Code → 2FA Active
                                                                       │
Login (email + password) ──► 2FA Enabled? ──Yes──► Enter TOTP Code ──► Dashboard
                                    │
                                    No
                                    │
                                    ▼
                                Dashboard
```

### Enable 2FA Flow

1. User clicks **"Enable 2FA"** on the Dashboard
2. Server generates a random 20-byte secret key using `Otp.NET`
3. Secret is encoded to Base32 and an `otpauth://` URI is built
4. `QRCoder` renders the URI as a QR code (PNG, entirely server-side)
5. User scans the QR code with their authenticator app
6. User enters the 6-digit code displayed by the app to verify setup
7. On successful verification, the secret is **encrypted** using the Data Protection API and stored in the database
8. 2FA is now active for the user

### Login with 2FA Flow

1. User enters email and password
2. Server validates credentials using `UserManager.CheckPasswordAsync` (does **not** sign in yet)
3. If 2FA is enabled, the user ID is stored in the server session and the user is redirected to the TOTP verification page
4. User enters the 6-digit code from their authenticator app
5. Server decrypts the stored secret, generates the expected TOTP, and compares
6. On match, the user is signed in via `SignInManager.SignInAsync`

### Why `CheckPasswordAsync` instead of `PasswordSignInAsync`?

Using `PasswordSignInAsync` would immediately authenticate the user after password validation, bypassing the 2FA step. By using `CheckPasswordAsync`, we validate the password without creating an authentication cookie, ensuring the user must complete TOTP verification before gaining access.

## Project Structure

```
TotpAuth/
├── Program.cs                          # App configuration and middleware pipeline
├── appsettings.json                    # Connection string and app settings
│
├── Models/
│   ├── ApplicationUser.cs              # Identity user + TOTP fields
│   └── ViewModels/
│       ├── RegisterViewModel.cs
│       ├── LoginViewModel.cs
│       ├── TotpSetupViewModel.cs       # QR code data + verification code input
│       └── TotpVerifyViewModel.cs      # TOTP code input during login
│
├── Data/
│   └── ApplicationDbContext.cs         # EF Core context for PostgreSQL
│
├── Services/
│   ├── ITotpService.cs                 # Interface for TOTP operations
│   └── TotpService.cs                  # Secret generation, QR codes, verification, encryption
│
├── Controllers/
│   ├── AccountController.cs            # Register, Login, Logout
│   ├── DashboardController.cs          # Authenticated landing page
│   └── TwoFactorController.cs         # Setup 2FA, Verify code, Disable 2FA
│
└── Views/
    ├── Shared/_Layout.cshtml           # Bootstrap 5 layout with auth-aware navbar
    ├── Account/Register.cshtml         # Registration form
    ├── Account/Login.cshtml            # Login form
    ├── TwoFactor/Setup.cshtml          # QR code display + verification form
    ├── TwoFactor/VerifyCode.cshtml     # TOTP code input during login
    └── Dashboard/Index.cshtml          # User dashboard with 2FA status
```

## Key Implementation Details

### Secret Key Encryption

TOTP secrets are encrypted before being stored in the database using ASP.NET Core's [Data Protection API](https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/introduction):

```csharp
// Encrypting the secret before saving to database
public string EncryptSecret(string plainSecret)
{
    return _protector.Protect(plainSecret);
}

// Decrypting when needed for TOTP verification
public string DecryptSecret(string encryptedSecret)
{
    return _protector.Unprotect(encryptedSecret);
}
```

The Data Protection API handles key management, rotation, and cryptographic operations. A dedicated purpose string (`"TotpAuth.TotpSecret"`) scopes the encryption keys.

### TOTP Generation and Verification

Using [Otp.NET](https://github.com/kspearrin/Otp.NET) for RFC 6238 compliant TOTP:

```csharp
// Generate a random secret
var secretKey = KeyGeneration.GenerateRandomKey(20);
var base32Secret = Base32Encoding.ToString(secretKey);

// Build the otpauth:// URI for authenticator apps
var otpUri = new OtpUri(OtpType.Totp, base32Secret, userEmail, issuer: "TotpAuthDemo");

// Verify a user-provided code
var totp = new Totp(Base32Encoding.ToBytes(base32Secret));
bool isValid = totp.VerifyTotp(code, out _, VerificationWindow.RfcSpecifiedNetworkDelay);
```

### QR Code Generation

Using [QRCoder](https://github.com/codebude/QRCoder) to generate QR codes entirely server-side (no external API calls):

```csharp
using var qrGenerator = new QRCodeGenerator();
using var qrCodeData = qrGenerator.CreateQrCode(otpUriString, QRCodeGenerator.ECCLevel.Q);
using var qrCode = new PngByteQRCode(qrCodeData);
var pngBytes = qrCode.GetGraphic(20);
var dataUri = $"data:image/png;base64,{Convert.ToBase64String(pngBytes)}";
```

### User Model

The `ApplicationUser` extends ASP.NET Core Identity's `IdentityUser` with just two additional fields:

```csharp
public class ApplicationUser : IdentityUser
{
    public string? EncryptedTotpSecret { get; set; }  // Encrypted Base32 secret
    public bool IsTotpEnabled { get; set; }            // True after successful setup verification
}
```

## Security Considerations

This is a **learning project** with intentionally simplified security for clarity. In a production application, you would also want to consider:

| Area | This Project | Production Recommendation |
|---|---|---|
| Password policy | Relaxed (6 chars, no complexity) | Enforce strong passwords |
| TOTP replay protection | Not implemented | Track `lastUsedTimeStep` to prevent code reuse within the 30-second window |
| Recovery codes | Not implemented | Generate one-time backup codes during 2FA setup |
| Rate limiting | Not implemented | Limit TOTP verification attempts to prevent brute-force |
| Account lockout | Not implemented | Lock account after repeated failed attempts |
| Data Protection keys | Default local storage | Persist keys to a shared/durable store |
| HTTPS | Development cert | Use a proper TLS certificate |

## License

This project is open source and available under the [MIT License](LICENSE).
