using System.Net;

namespace DKNet.Templates.ScaffoldTests;

/// <summary>
/// DRK-2729 §5 "The docs browser and the security headers still answer after the upgrade" — the Scalar
/// (<c>Scalar.AspNetCore</c>) and OwaspHeaders.Core major-version moves keep both served as today. Black-box over
/// HTTP through <see cref="SharedHostingHost" />, so the assertions hold on both sides of the upgrade.
/// </summary>
[Collection(SharedHostingCollection.Name)]
public class PackageUpgradeHostingTests
{
    #region Fields

    /// <summary>The security headers and values the purchase-order list answers with on DKNet.Templates dev today.</summary>
    private static readonly Dictionary<string, string?> TodaysSecurityHeaders = new()
    {
        ["X-Frame-Options"] = "deny",
        ["X-XSS-Protection"] = "0",
        ["X-Content-Type-Options"] = "nosniff",
        ["Content-Security-Policy"] = "script-src 'self';object-src 'self';block-all-mixed-content;upgrade-insecure-requests;",
        ["X-Permitted-Cross-Domain-Policies"] = "none",
        ["Referrer-Policy"] = "no-referrer",
        ["Cache-Control"] = "no-store, no-cache, max-age=0",
        ["Cross-Origin-Resource-Policy"] = "same-origin",
    };

    #endregion

    #region Methods

    /// <summary>Row "the API docs browser — the docs browser page is served".</summary>
    [Fact]
    public async Task TheApiDocsBrowser_IsServed()
    {
        using var host = new SharedHostingHost(new() { ["FeatureManagement__EnableSwagger"] = "true" });
        using var client = host.CreateClient();

        using var response = await client.GetAsync("/docs", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("text/html");
    }

    /// <summary>Row "the purchase-order list — the response carries today's security headers".</summary>
    [Fact]
    public async Task ThePurchaseOrderList_CarriesTodaysSecurityHeaders()
    {
        using var host = new SharedHostingHost([]);
        using var client = host.CreateClient();

        using var response = await client.GetAsync("/v1/purchase-orders", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var actual = TodaysSecurityHeaders.Keys.ToDictionary(
            name => name,
            name => response.Headers.TryGetValues(name, out var values) ||
                    response.Content.Headers.TryGetValues(name, out values)
                ? string.Join(", ", values)
                : null);
        actual.ShouldBe(TodaysSecurityHeaders);
    }

    #endregion
}
