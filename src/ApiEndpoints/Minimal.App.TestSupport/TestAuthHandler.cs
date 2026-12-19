using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minimal.Api.ApiEndpoints.AutomatedSample;
using Minimal.Api.Configs.Auth;

namespace Minimal.App.TestSupport;

/// <summary>
/// Fake authentication scheme standing in for the real JWT bearer scheme (which needs a live MS Graph token
/// to validate), so the "authorization required" path can be exercised in-process. Every request is
/// unconditionally authenticated as <see cref="CallerName" />.
/// </summary>
public sealed class TestAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "TestScheme";
    public const string CallerName = "test-authenticated-caller";

    /// <summary>
    /// Request header carrying the caller's scope claim for one request — space- or comma-separated,
    /// either way normalized to the space-separated form <c>HasScopeHandler</c> parses. Overrides
    /// <see cref="DefaultScopes" /> when present (DRK-1386 row 19).
    /// </summary>
    public const string ScopesHeaderName = "X-Test-Scopes";

    /// <summary>
    /// Request header carrying the caller's login name for one request. Overrides <see cref="CallerName" />
    /// when present (DRK-2729 row 11: the acting user filled from the login).
    /// </summary>
    public const string NameHeaderName = "X-Test-Name";

    /// <summary>Policy scheme <see cref="RegisterNameOverride" /> makes the default.</summary>
    public const string NameOverrideSchemeName = "TestNameOverride";

    /// <summary>
    /// Every <see cref="ProductScopes"/> entry, space-joined — keeps every pre-existing auth-on test
    /// passing without this header, and never needs updating by hand when a scope is added or removed.
    /// </summary>
    public static readonly string DefaultScopes = string.Join(' ', ProductScopes.All);

    /// <summary>
    /// The claim <c>PrincipalProvider</c> reads as <c>ProfileId</c> — <c>DataOwnerHook</c> stamps
    /// <c>CreatedBy</c>/<c>UpdatedBy</c> from <c>GetOwnershipKey()</c> (i.e. this value's string form), not
    /// from <see cref="CallerName" />. A real token carries this as its <c>sub</c>/<c>oid</c> claim.
    /// </summary>
    public static readonly Guid CallerProfileId = Guid.Parse("11111111-2222-3333-4444-555555555555");

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var scopes = Request.Headers.TryGetValue(ScopesHeaderName, out var header) && !string.IsNullOrEmpty(header)
            ? header.ToString().Replace(',', ' ')
            : DefaultScopes;
        var name = Request.Headers.TryGetValue(NameHeaderName, out var nameHeader) && !string.IsNullOrEmpty(nameHeader)
            ? nameHeader.ToString()
            : CallerName;

        var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.Name, name),
                new Claim(ClaimTypes.NameIdentifier, CallerProfileId.ToString()),
                new Claim("scp", scopes)
            ],
            SchemeName);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }

    /// <summary>
    /// Registers this scheme as the default authenticate/challenge scheme, overriding whatever the host's own
    /// <c>AddAuthConfig</c> configured. Call from a test factory's <c>ConfigureTestServices</c> override.
    /// </summary>
    public static void Register(IServiceCollection services) =>
        services.AddAuthentication(SchemeName)
            .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(SchemeName, _ => { });

    /// <summary>
    /// Keeps the host's own default scheme for every request, except one that carries <see cref="NameHeaderName" />:
    /// that request is signed in through this scheme under the header's login name. Lets a suite that runs on the
    /// demonstration identity (the BDD host) sign one request in under a chosen login name without changing the
    /// identity every other request sees. Call from a test factory's <c>ConfigureTestServices</c> override.
    /// </summary>
    public static void RegisterNameOverride(IServiceCollection services)
    {
        services.AddAuthentication()
            .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(SchemeName, _ => { })
            .AddPolicyScheme(NameOverrideSchemeName, null, o => o.ForwardDefaultSelector = context =>
                context.Request.Headers.ContainsKey(NameHeaderName)
                    ? SchemeName
                    : DemoAuthenticationHandler.SchemeName);
        services.PostConfigure<AuthenticationOptions>(o =>
        {
            o.DefaultScheme = NameOverrideSchemeName;
            o.DefaultAuthenticateScheme = NameOverrideSchemeName;
            o.DefaultChallengeScheme = NameOverrideSchemeName;
        });
    }
}
