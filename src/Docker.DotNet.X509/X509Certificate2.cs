#if NETSTANDARD
namespace Docker.DotNet.X509.Polyfills;

using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.OpenSsl;
using Org.BouncyCastle.Pkcs;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.X509;

internal static class X509Certificate2
{
    private static readonly X509CertificateParser CertificateParser = new X509CertificateParser();

    public static System.Security.Cryptography.X509Certificates.X509Certificate2 CreateFromPemFile(string certPemFilePath)
    {
        if (!File.Exists(certPemFilePath))
        {
            throw new FileNotFoundException(certPemFilePath);
        }

        var certificate = CertificateParser.ReadCertificate(File.ReadAllBytes(certPemFilePath));

        return new System.Security.Cryptography.X509Certificates.X509Certificate2(certificate.GetEncoded());
    }

    public static System.Security.Cryptography.X509Certificates.X509Certificate2 CreateFromPemFile(string certPemFilePath, string keyPemFilePath)
    {
        if (!File.Exists(certPemFilePath))
        {
            throw new FileNotFoundException(certPemFilePath);
        }

        if (!File.Exists(keyPemFilePath))
        {
            throw new FileNotFoundException(keyPemFilePath);
        }

        using var keyPairStream = new StreamReader(keyPemFilePath);

        using var certificateStream = new MemoryStream();

        var store = new Pkcs12StoreBuilder().Build();

        var certificate = CertificateParser.ReadCertificate(File.ReadAllBytes(certPemFilePath));

        var password = Guid.NewGuid().ToString("D");

        var certificateEntry = new X509CertificateEntry(certificate);

        var keyParameter = ResolveKeyParameter(new PemReader(keyPairStream));

        var keyEntry = new AsymmetricKeyEntry(keyParameter);

        store.SetKeyEntry(certificate.SubjectDN + "_key", keyEntry, new[] { certificateEntry });
        store.Save(certificateStream, password.ToCharArray(), new SecureRandom());

        return new System.Security.Cryptography.X509Certificates.X509Certificate2(Pkcs12Utilities.ConvertToDefiniteLength(certificateStream.ToArray()), password);
    }

    private static AsymmetricKeyParameter ResolveKeyParameter(PemReader pemReader)
    {
        // Skip entries that aren't private keys, such as the EC PARAMETERS
        // entry that `openssl ecparam -genkey` writes before the key.
        while (pemReader.ReadObject() is { } keyObject)
        {
            switch (keyObject)
            {
                case AsymmetricCipherKeyPair ackp:
                    return ackp.Private;
                case RsaPrivateCrtKeyParameters rpckp:
                    return rpckp;
                case ECPrivateKeyParameters ecpkp:
                    return ecpkp;
                case AsymmetricKeyParameter { IsPrivate: true }:
                    throw new ArgumentOutOfRangeException(nameof(keyObject), $"Unsupported asymmetric key entry encountered while trying to resolve key from input object '{keyObject.GetType()}'.");
            }
        }

        throw new ArgumentOutOfRangeException(nameof(pemReader), "The key file does not contain a private key.");
    }
}
#endif