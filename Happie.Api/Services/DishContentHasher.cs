using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Happie.Api.Domain;

namespace Happie.Api.Services;

/// <summary>Computes a content hash of a dish, used to group and compare public dish variants.</summary>
public static class DishContentHasher
{
    /// <summary>Returns the lowercase hex SHA-256 of the canonical form of the content. IDs and ingredient checks are not part of the content.</summary>
    public static string Compute(DishContent content)
    {
        var builder = new StringBuilder();

        AppendText(builder, content.Description);
        AppendText(builder, content.Summary?.Trim());
        AppendText(builder, content.CookingDurationMinutes?.ToString(CultureInfo.InvariantCulture));
        AppendText(builder, content.Servings?.ToString(CultureInfo.InvariantCulture));

        AppendText(builder, content.Ingredients.Count.ToString(CultureInfo.InvariantCulture));
        foreach (var ingredient in content.Ingredients)
        {
            AppendText(builder, ingredient.Amount.ToString("R", CultureInfo.InvariantCulture));
            AppendText(builder, ((int)ingredient.Unit).ToString(CultureInfo.InvariantCulture));
            AppendText(builder, ingredient.Name.Trim());
        }

        AppendText(builder, content.Instructions.Count.ToString(CultureInfo.InvariantCulture));
        foreach (var instruction in content.Instructions)
            AppendText(builder, instruction.Trim());

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString()));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    // Appends the value as one line, prefixed with its length so values cannot run into each other.
    private static void AppendText(StringBuilder builder, string? value)
    {
        var text = value ?? string.Empty;
        builder.Append(text.Length.ToString(CultureInfo.InvariantCulture)).Append(':').Append(text).Append('\n');
    }
}
