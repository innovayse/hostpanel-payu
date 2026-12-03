namespace Innovayse.Plugins.PayU.Configuration;

/// <summary>The setting keys declared in <c>plugin.json</c> and the values the select settings take.</summary>
internal static class PayUSettingKeys
{
    /// <summary>The merchant key issued by PayU.</summary>
    public const string MerchantKey = "merchantKey";

    /// <summary>The merchant salt issued by PayU; the signing secret.</summary>
    public const string Salt = "salt";

    /// <summary>The region of the merchant account.</summary>
    public const string Region = "region";

    /// <summary>The environment: test or live.</summary>
    public const string Environment = "environment";

    /// <summary>The value of <see cref="Region"/> for PayU India.</summary>
    public const string RegionIndia = "india";

    /// <summary>The value of <see cref="Environment"/> for the test environment.</summary>
    public const string EnvironmentTest = "test";

    /// <summary>The value of <see cref="Environment"/> for production.</summary>
    public const string EnvironmentLive = "live";
}
