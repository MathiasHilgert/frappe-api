using System.Text.Json;
using Frappe.Platform.Application.Abstractions.Authorization;

namespace Frappe.Platform.Testing;

/// <summary>Accepts the session a test wrote into its own request. Registered only by the fixture.</summary>
internal sealed class TestAuthenticator : IAuthenticator
{
    public const string SchemeName = "Test";

    public string Scheme => SchemeName;

    public static string Encode(TestSession session) =>
        Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(session));

    public ValueTask<ICurrentPrincipal?> AuthenticateAsync(Credential credential, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(credential);
        var session = JsonSerializer.Deserialize<TestSession>(Convert.FromBase64String(credential.Value))!;
        return ValueTask.FromResult<ICurrentPrincipal?>(
            new TestPrincipal(
                PrincipalKind.User,
                session.Subject,
                session.Pinned,
                session.Permissions.ToHashSet(StringComparer.Ordinal)
            )
            {
                Memberships = session.Memberships.ToHashSet(),
                Name = session.Name,
                SessionId = session.SessionId,
                ProvenAt = session.ProvenAt,
            }
        );
    }
}
