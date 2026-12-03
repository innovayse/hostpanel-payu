namespace Innovayse.Plugins.PayU.Configuration;

/// <summary>
/// The PayU region the merchant account belongs to. Each region is a separate PayU platform with its own endpoints,
/// credentials and signing scheme, so the region is an operator setting. Only India is implemented.
/// </summary>
public enum PayURegion
{
    /// <summary>PayU India (PayU Hub): merchant key and salt, SHA-512 hashes, INR.</summary>
    India = 1,
}
