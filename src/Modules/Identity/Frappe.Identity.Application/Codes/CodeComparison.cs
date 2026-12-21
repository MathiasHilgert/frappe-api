using System.Security.Cryptography;
using System.Text;
using Frappe.Identity.Domain.Codes;

namespace Frappe.Identity.Application.Codes;

internal static class CodeComparison
{
    /// <summary>Takes the same time wherever the first difference is.</summary>
    public static bool IsSameAs(this OneTimeCode typed, OneTimeCode sent) =>
        CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(typed.Value),
            Encoding.ASCII.GetBytes(sent.Value)
        );
}
