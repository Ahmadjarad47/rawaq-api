using System.Text;

namespace Rawaq.Application.Features.Assistant.Tools.Common;

/// <summary>Small text helpers of the tools.</summary>
public static class ToolText
{
    /// <summary>An enum as the API writes it (<c>OnTheWay</c> → <c>on-the-way</c>).</summary>
    public static string Kebab<TEnum>(TEnum value)
        where TEnum : struct, Enum
    {
        var name = value.ToString();
        var builder = new StringBuilder(name.Length + 4);
        for (var i = 0; i < name.Length; i++)
        {
            if (char.IsUpper(name[i]) && i > 0)
            {
                builder.Append('-');
            }

            builder.Append(char.ToLowerInvariant(name[i]));
        }

        return builder.ToString();
    }
}
