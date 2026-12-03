namespace Innovayse.Plugins.PayU.Configuration;

/// <summary>Which PayU environment the plugin talks to.</summary>
public enum PayUEnvironment
{
    /// <summary>The PayU test environment (<c>test.payu.in</c>); no money moves.</summary>
    Test = 1,

    /// <summary>The PayU production environment.</summary>
    Live = 2,
}
