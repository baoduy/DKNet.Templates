namespace Minimal.App.BDDTests.Support;

public sealed class ScenarioState
{
    public HttpResponseMessage? Response { get; set; }

    public string? ResponseBody { get; set; }

    /// <summary>
    /// Login name a step signs its requests in under (sent as <c>TestAuthHandler.NameHeaderName</c>); null keeps
    /// the host's demonstration identity. Per scenario, never on the shared <see cref="HttpClient" />.
    /// </summary>
    public string? LoginName { get; set; }
}
