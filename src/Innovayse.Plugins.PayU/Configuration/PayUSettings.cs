using System.Diagnostics.CodeAnalysis;
using Hostpanel.Sdk.Plugins.Diagnostics;

namespace Innovayse.Plugins.PayU.Configuration;

/// <summary>
/// The validated settings of the plugin. The key and the salt print as <c>***</c>, so the record never leaks them
/// through <c>ToString</c>.
/// </summary>
/// <param name="MerchantKey">The merchant key issued by PayU.</param>
/// <param name="Salt">The merchant salt issued by PayU, used to sign requests and verify answers.</param>
/// <param name="Region">The region of the merchant account.</param>
/// <param name="Environment">The PayU environment.</param>
internal sealed partial record PayUSettings(
    [property: SecretMember] string MerchantKey,
    [property: SecretMember] string Salt,
    PayURegion Region,
    PayUEnvironment Environment)
{
    /// <summary>The longest merchant key or salt accepted; a longer value is not a PayU credential.</summary>
    private const int MaxCredentialLength = 128;

    /// <summary>
    /// Reads and validates the settings. Answers <see langword="null"/> when a value is missing or not valid, so the caller
    /// fails safe instead of signing with a broken credential.
    /// </summary>
    /// <param name="read">Reads one setting by its key.</param>
    /// <returns>The settings, or <see langword="null"/> when the plugin is not configured correctly.</returns>
    public static PayUSettings? TryRead(Func<string, string?> read)
    {
        ArgumentNullException.ThrowIfNull(read);

        var key = read(PayUSettingKeys.MerchantKey)?.Trim();
        var salt = read(PayUSettingKeys.Salt)?.Trim();
        if (!IsCredential(key) || !IsCredential(salt))
        {
            return null;
        }

        PayURegion? region = (read(PayUSettingKeys.Region)?.Trim() ?? PayUSettingKeys.RegionIndia) switch
        {
            PayUSettingKeys.RegionIndia => PayURegion.India,
            _ => null,
        };

        // A missing environment is the test one: the plugin never moves real money unless the operator chose "live".
        PayUEnvironment? environment = (read(PayUSettingKeys.Environment)?.Trim() ?? PayUSettingKeys.EnvironmentTest) switch
        {
            PayUSettingKeys.EnvironmentTest => PayUEnvironment.Test,
            PayUSettingKeys.EnvironmentLive => PayUEnvironment.Live,
            _ => null,
        };

        if (region is not { } knownRegion || environment is not { } knownEnvironment)
        {
            return null;
        }

        return new PayUSettings(key, salt, knownRegion, knownEnvironment);
    }

    /// <summary>Whether a value can be a PayU credential: present, bounded, printable and free of the hash separator.</summary>
    /// <param name="value">The value.</param>
    /// <returns><see langword="true"/> when it can.</returns>
    private static bool IsCredential([NotNullWhen(true)] string? value)
    {
        return !string.IsNullOrEmpty(value)
            && value.Length <= MaxCredentialLength
            && !value.Contains('|')
            && !value.Any(char.IsControl)
            && !value.Any(char.IsWhiteSpace);
    }
}
