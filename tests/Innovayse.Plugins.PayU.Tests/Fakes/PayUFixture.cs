using System.Security.Cryptography;
using System.Text;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Plugins.PayU.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Innovayse.Plugins.PayU.Tests.Fakes;

/// <summary>Builds the plugin against a stub server, and the vendor bodies and callbacks the tests use.</summary>
internal static class PayUFixture
{
    /// <summary>A test merchant key (not a real credential).</summary>
    public const string MerchantKey = "testKey1";

    /// <summary>A test salt (not a real credential).</summary>
    public const string Salt = "testSalt1";

    /// <summary>The transaction id of the tests.</summary>
    public const string TransactionId = "INV-1036";

    /// <summary>The host's return page of the tests.</summary>
    public const string ReturnUrl = "https://panel.example/billing/invoices/1036/return";

    /// <summary>The callback base address of the tests.</summary>
    public const string CallbackBaseUrl = "https://panel.example/api/plugins/payu/callback";

    /// <summary>Builds the configuration the host composes for the plugin.</summary>
    /// <param name="key">The merchant key, or <see langword="null"/> to leave it unset.</param>
    /// <param name="salt">The salt, or <see langword="null"/> to leave it unset.</param>
    /// <returns>The configuration.</returns>
    public static IConfiguration Configuration(string? key = MerchantKey, string? salt = Salt)
    {
        var values = new Dictionary<string, string?>
        {
            [$"integration:payu:{PayUSettingKeys.Region}"] = PayUSettingKeys.RegionIndia,
            [$"integration:payu:{PayUSettingKeys.Environment}"] = PayUSettingKeys.EnvironmentTest,
        };
        if (key is not null)
        {
            values[$"integration:payu:{PayUSettingKeys.MerchantKey}"] = key;
        }

        if (salt is not null)
        {
            values[$"integration:payu:{PayUSettingKeys.Salt}"] = salt;
        }

        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }

    /// <summary>Builds the plugin with its PayU addresses on the stub server.</summary>
    /// <param name="server">The stub server.</param>
    /// <param name="factory">The HTTP client factory.</param>
    /// <param name="store">The plugin wide store.</param>
    /// <param name="configuration">The configuration, or the default test one.</param>
    /// <returns>The plugin.</returns>
    public static PayUPaymentPlugin Plugin(
        StubHttpServer server, IHttpClientFactory factory, IPluginStore store, IConfiguration? configuration = null)
    {
        var endpoints = new PayUEndpoints(new Uri(server.BaseAddress, "_payment"), new Uri(server.BaseAddress, "merchant/postservice.php?form=2"));
        return new PayUPaymentPlugin(
            configuration ?? Configuration(),
            NullLogger<PayUPaymentPlugin>.Instance,
            factory,
            store,
            TimeProvider.System,
            (_, _) => endpoints);
    }

    /// <summary>A <c>verify_payment</c> answer, shaped as the PayU documentation's sample.</summary>
    /// <param name="status">The mapped status.</param>
    /// <param name="unmappedStatus">The detailed status.</param>
    /// <param name="amount">The amount text.</param>
    /// <param name="transactionId">The txnid.</param>
    /// <returns>The JSON body.</returns>
    public static string VerifyBody(string status, string unmappedStatus, string amount = "2.00", string transactionId = TransactionId)
    {
        return $$"""
            {
              "status": 1,
              "msg": "1 out of 1 Transactions Fetched Successfully",
              "transaction_details": {
                "{{transactionId}}": {
                  "mihpayid": "21564143078",
                  "request_id": "",
                  "bank_ref_num": "431998369241",
                  "amt": "{{amount}}",
                  "transaction_amount": "{{amount}}",
                  "txnid": "{{transactionId}}",
                  "additional_charges": "0.00",
                  "productinfo": "EXPRESS",
                  "firstname": "guest",
                  "error_code": "E000",
                  "error_Message": "NO ERROR",
                  "mode": "UPI",
                  "status": "{{status}}",
                  "unmappedstatus": "{{unmappedStatus}}"
                }
              }
            }
            """;
    }

    /// <summary>The <c>verify_payment</c> answer for a transaction PayU does not know, as documented.</summary>
    /// <returns>The JSON body.</returns>
    public static string NotFoundBody()
    {
        return $$"""
            {
              "status": 1,
              "msg": "0 out of 1 Transactions Fetched Successfully",
              "transaction_details": {
                "{{TransactionId}}": { "mihpayid": "Not Found", "status": "Not Found" }
              }
            }
            """;
    }

    /// <summary>A queued refund answer, as the refund API documentation describes it.</summary>
    /// <returns>The JSON body.</returns>
    public static string RefundQueuedBody()
    {
        return """
            { "status": 1, "msg": "Refund Request Queued", "request_id": "131101929", "bank_ref_num": "431998369241", "mihpayid": "21564143078", "error_code": 102 }
            """;
    }

    /// <summary>The refund answer for a token used before, as the refund API documentation describes it.</summary>
    /// <returns>The JSON body.</returns>
    public static string TokenUsedBody()
    {
        return """
            { "status": 0, "msg": "token already used or request pending", "mihpayid": "21564143078" }
            """;
    }

    /// <summary>Builds a PayU response post signed with the reverse hash.</summary>
    /// <param name="status">The payment status.</param>
    /// <param name="salt">The salt to sign with.</param>
    /// <param name="transactionId">The txnid.</param>
    /// <param name="key">The merchant key.</param>
    /// <returns>The form fields.</returns>
    public static List<KeyValuePair<string, string>> SignedResponse(
        string status, string salt = Salt, string transactionId = TransactionId, string key = MerchantKey)
    {
        const string amount = "2.00";
        const string productInfo = "Invoice INV-1036";
        const string firstName = "Guest";
        const string email = "payer@example.com";

        var hashText = string.Join('|', salt, status, "", "", "", "", "", "", "", "", "", "", email, firstName, productInfo, amount, transactionId, key);
        var hash = Convert.ToHexString(SHA512.HashData(Encoding.UTF8.GetBytes(hashText))).ToLowerInvariant();
        return
        [
            new("mihpayid", "21564143078"),
            new("key", key),
            new("txnid", transactionId),
            new("amount", amount),
            new("productinfo", productInfo),
            new("firstname", firstName),
            new("email", email),
            new("status", status),
            new("udf1", ""),
            new("udf2", ""),
            new("udf3", ""),
            new("udf4", ""),
            new("udf5", ""),
            new("hash", hash),
        ];
    }

    /// <summary>Builds a callback call carrying a form body.</summary>
    /// <param name="route">The route.</param>
    /// <param name="fields">The form fields.</param>
    /// <param name="host">The host API.</param>
    /// <param name="store">The call store.</param>
    /// <returns>The call.</returns>
    public static PluginCall Callback(
        string route, IEnumerable<KeyValuePair<string, string>> fields, RecordingPaymentHost host, IPluginStore store)
    {
        var body = string.Join('&', fields.Select(f => Uri.EscapeDataString(f.Key) + "=" + Uri.EscapeDataString(f.Value)));
        return new PluginCall
        {
            Area = PluginArea.Callback,
            Method = PluginRouteMethod.Post,
            Route = route,
            Language = "en",
            Caller = new PluginCaller { UserRef = "anonymous" },
            Host = host,
            Store = store,
            Body = Encoding.UTF8.GetBytes(body),
            ContentType = "application/x-www-form-urlencoded",
        };
    }
}
