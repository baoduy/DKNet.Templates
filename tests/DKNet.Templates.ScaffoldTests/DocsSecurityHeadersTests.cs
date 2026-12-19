using System.Net;

namespace DKNet.Templates.ScaffoldTests;

/// <summary>
/// DRK-2729 §3 row 3: the OwaspHeaders.Core 11 move rewrites how <c>SecurityHeadersConfig</c> builds the relaxed
/// Content-Security-Policy for the docs browser. The docs page keeps today's exact policy: <c>'unsafe-inline'</c>
/// in <c>script-src</c> for Scalar's inline bootstrap, <c>object-src 'self'</c>, and nothing looser.
/// </summary>
[Collection(SharedHostingCollection.Name)]
public class DocsSecurityHeadersTests
{
    /// <summary>The Content-Security-Policy the docs browser answers with on DKNet.Templates dev today.</summary>
    private const string TodaysDocsContentSecurityPolicy =
        "script-src 'self' 'unsafe-inline';object-src 'self';block-all-mixed-content;upgrade-insecure-requests;";

    [Fact]
    public async Task TheApiDocsBrowser_KeepsTodaysContentSecurityPolicy()
    {
        using var host = new SharedHostingHost(new() { ["FeatureManagement__EnableSwagger"] = "true" });
        using var client = host.CreateClient();

        using var response = await client.GetAsync("/docs", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.GetValues("Content-Security-Policy").ShouldBe([TodaysDocsContentSecurityPolicy]);
    }
}
