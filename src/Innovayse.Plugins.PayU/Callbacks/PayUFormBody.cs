using System.Text;

namespace Innovayse.Plugins.PayU.Callbacks;

/// <summary>
/// Reads an <c>application/x-www-form-urlencoded</c> body, bounded in size and field count. A body that repeats a field
/// is refused, so a signed value can never be shadowed by a second copy.
/// </summary>
internal static class PayUFormBody
{
    /// <summary>The media type of a form body.</summary>
    public const string MediaType = "application/x-www-form-urlencoded";

    /// <summary>The largest body read; a PayU response is a few kilobytes.</summary>
    public const int MaxBodyBytes = 32 * 1024;

    /// <summary>The most fields read.</summary>
    private const int MaxFields = 128;

    /// <summary>Parses a form body.</summary>
    /// <param name="contentType">The request's media type.</param>
    /// <param name="body">The request body.</param>
    /// <returns>The fields by name, or <see langword="null"/> when the body is not an acceptable form.</returns>
    public static IReadOnlyDictionary<string, string>? TryParse(string? contentType, ReadOnlyMemory<byte> body)
    {
        var mediaType = contentType?.Split(';', 2)[0].Trim();
        if (!string.Equals(mediaType, MediaType, StringComparison.OrdinalIgnoreCase)
            || body.Length == 0
            || body.Length > MaxBodyBytes)
        {
            return null;
        }

        string text;
        try
        {
            text = new UTF8Encoding(false, true).GetString(body.Span);
        }
        catch (DecoderFallbackException)
        {
            return null;
        }

        var pairs = text.Split('&', StringSplitOptions.RemoveEmptyEntries);
        if (pairs.Length > MaxFields)
        {
            return null;
        }

        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in pairs)
        {
            var separator = pair.IndexOf('=');
            var name = Decode(separator < 0 ? pair : pair[..separator]);
            var value = separator < 0 ? string.Empty : Decode(pair[(separator + 1)..]);
            if (name is null || value is null || name.Length == 0 || !fields.TryAdd(name, value))
            {
                return null;
            }
        }

        return fields;
    }

    /// <summary>Decodes one form component: <c>+</c> is a space, then percent escapes.</summary>
    /// <param name="component">The encoded text.</param>
    /// <returns>The decoded text, or <see langword="null"/> when it is not valid.</returns>
    private static string? Decode(string component)
    {
        try
        {
            return Uri.UnescapeDataString(component.Replace('+', ' '));
        }
        catch (UriFormatException)
        {
            return null;
        }
    }
}
