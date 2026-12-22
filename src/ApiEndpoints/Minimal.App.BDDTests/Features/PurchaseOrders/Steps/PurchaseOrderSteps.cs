using System.Net.Http.Json;
using Minimal.AppServices.ManualSample.V1;

namespace Minimal.App.BDDTests.Features.PurchaseOrders.Steps;

[Binding]
public sealed class PurchaseOrderSteps(HttpClient client, ScenarioState state, BddApiFactory factory)
{
    private Guid _lastId;

    // DRK-1410: purchase orders created for the cross-type "delete rule refuses nothing else" scenario,
    // keyed by the business-readable key the Gherkin names them by (e.g. "PO-1001").
    private readonly Dictionary<string, Guid> _ordersByKey = new();

    public Guid GetIdByKey(string key) => _ordersByKey[key];

    #region When

    [When(@"catalogue-ops lists purchase orders with page index (-?\d+)")]
    public async Task WhenCatalogueOpsListsPurchaseOrdersWithPageIndex(int pageIndex)
    {
        state.Response = await client.GetAsync($"/v1/purchase-orders?pageIndex={pageIndex}");
        state.ResponseBody = await state.Response.Content.ReadAsStringAsync();
    }

    [When(@"I create a purchase order for customer ""(.*)"" with amount (.*)")]
    public Task WhenICreateAPurchaseOrder(string customerName, decimal amount) =>
        CreateAsync(customerName, amount, Guid.NewGuid().ToString());

    [When(@"I create a purchase order for customer ""(.*)"" with amount (.*) using idempotency key ""(.*)""")]
    public Task WhenICreateAPurchaseOrderUsingIdempotencyKey(string customerName, decimal amount, string key) =>
        CreateAsync(customerName, amount, key);

    [When(@"I create a purchase order for customer ""(.*)"" with amount (.*) without an idempotency key")]
    public async Task WhenICreateAPurchaseOrderWithoutAnIdempotencyKey(string customerName, decimal amount)
    {
        state.Response = await client.PostAsJsonAsync("/v1/purchase-orders", new { customerName, amount });
        state.ResponseBody = await state.Response.Content.ReadAsStringAsync();
    }

    [When(@"I replay the same create request with idempotency key ""(.*)""")]
    public async Task WhenIReplayTheSameCreateRequest(string key)
    {
        var previousId = _lastId;
        await CreateAsync("Acme Pte Ltd", 250.00m, key);
        state.ResponseBody = JsonSerializer.Serialize(new { previousId, replayedId = _lastId });
    }

    [When(@"I get the purchase order with id ""(.*)""")]
    public async Task WhenIGetThePurchaseOrderWithId(Guid id)
    {
        state.Response = await client.GetAsync($"/v1/purchase-orders/{id}");
        state.ResponseBody = await state.Response.Content.ReadAsStringAsync();
    }

    [When("I get that purchase order")]
    public async Task WhenIGetThatPurchaseOrder()
    {
        state.Response = await client.GetAsync($"/v1/purchase-orders/{_lastId}");
        state.ResponseBody = await state.Response.Content.ReadAsStringAsync();
    }

    [When("I list purchase orders")]
    public async Task WhenIListPurchaseOrders()
    {
        state.Response = await client.GetAsync("/v1/purchase-orders?PageIndex=1&PageSize=50");
        state.ResponseBody = await state.Response.Content.ReadAsStringAsync();
    }

    [When(@"I update that purchase order's amount to (.*)")]
    public async Task WhenIUpdateThatPurchaseOrdersAmountTo(decimal amount)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, $"/v1/purchase-orders/{_lastId}")
        {
            Content = JsonContent.Create(new { amount })
        };
        await SendSignedInAsync(request);
    }

    [When("I cancel that purchase order")]
    [When("I cancel that purchase order again")]
    public async Task WhenICancelThatPurchaseOrder()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/v1/purchase-orders/{_lastId}/cancel");
        await SendSignedInAsync(request);
    }

    [When("I delete that purchase order")]
    public async Task WhenIDeleteThatPurchaseOrder()
    {
        using var request = new HttpRequestMessage(HttpMethod.Delete, $"/v1/purchase-orders/{_lastId}");
        await SendSignedInAsync(request);
    }

    // DRK-2729: the customer is a Gherkin caller-text value — a quoted literal, optionally with the unsafe
    // character it carries; the amount is "100.00 SGD" or a bare "0".
    [When(@"treasury-ops creates a purchase order for customer (.+) with amount (-?[\d.]+)(?: SGD)?")]
    public Task WhenTreasuryOpsCreatesAPurchaseOrder(string customer, decimal amount) =>
        CreateWithNewKeyAsync(ErrorResponse.CallerText(customer), amount);

    [When(@"treasury-ops changes the amount of an open purchase order to ([\d.]+) SGD")]
    public async Task WhenTreasuryOpsChangesTheAmountOfAnOpenPurchaseOrder(decimal amount)
    {
        await GivenAPurchaseOrderExists("Acme Pte Ltd", 100.00m);
        await WhenIUpdateThatPurchaseOrdersAmountTo(amount);
    }

    [When("treasury-ops cancels an open purchase order")]
    public async Task WhenTreasuryOpsCancelsAnOpenPurchaseOrder()
    {
        await GivenAPurchaseOrderExists("Acme Pte Ltd", 100.00m);
        await WhenICancelThatPurchaseOrder();
    }

    [When("treasury-ops deletes a purchase order")]
    public async Task WhenTreasuryOpsDeletesAPurchaseOrder()
    {
        await GivenAPurchaseOrderExists("Acme Pte Ltd", 100.00m);
        await WhenIDeleteThatPurchaseOrder();
    }

    [When("treasury-ops gets a purchase order by its id")]
    public async Task WhenTreasuryOpsGetsAPurchaseOrderByItsId()
    {
        await GivenAPurchaseOrderExists("Acme Pte Ltd", 100.00m);
        await WhenIGetThatPurchaseOrder();
    }

    // DRK-2765: the login-name and own-rules scenarios act on the open purchase order of the Given below, signed in
    // under the scenario's login name (if any), so ByUser carries that name on cancel, update and delete too.
    [When(@"treasury-ops creates a purchase order for ""(.*)"" of ([\d.]+) SGD")]
    public Task WhenTreasuryOpsCreatesAPurchaseOrderFor(string customerName, decimal amount) =>
        CreateWithNewKeyAsync(customerName, amount);

    [When("treasury-ops cancels the purchase order")]
    public Task WhenTreasuryOpsCancelsThePurchaseOrder() => WhenICancelThatPurchaseOrder();

    [When(@"treasury-ops changes the purchase order amount to ([\d.]+) SGD")]
    public Task WhenTreasuryOpsChangesThePurchaseOrderAmountTo(decimal amount) =>
        WhenIUpdateThatPurchaseOrdersAmountTo(amount);

    [When("treasury-ops deletes the purchase order")]
    public Task WhenTreasuryOpsDeletesThePurchaseOrder() => WhenIDeleteThatPurchaseOrder();

    #endregion

    #region Given

    [Given(@"a purchase order exists for customer ""(.*)"" with amount (.*)")]
    public async Task GivenAPurchaseOrderExists(string customerName, decimal amount)
    {
        await CreateAsync(customerName, amount, Guid.NewGuid().ToString());
        state.Response!.IsSuccessStatusCode.ShouldBeTrue();
    }

    [Given(@"the purchase order ""(.*)"" for ""(.*)"" exists")]
    public async Task GivenThePurchaseOrderForExists(string key, string customerName)
    {
        await CreateAsync(customerName, 100.00m, Guid.NewGuid().ToString());
        state.Response!.IsSuccessStatusCode.ShouldBeTrue();
        _ordersByKey[key] = _lastId;
    }

    [Given(@"treasury-ops has an open purchase order for ""(.*)"" of ([\d.]+) SGD")]
    public Task GivenTreasuryOpsHasAnOpenPurchaseOrderFor(string customerName, decimal amount) =>
        GivenAPurchaseOrderExists(customerName, amount);

    #endregion

    #region Then

    [Then(@"the purchase order response has customer name ""(.*)"" and amount (.*)")]
    public void ThenThePurchaseOrderResponseHasCustomerNameAndAmount(string customerName, decimal amount)
    {
        var dto = Deserialize();
        dto.CustomerName.ShouldBe(customerName);
        dto.Amount.ShouldBe(amount);
    }

    [Then(@"the purchase order response has amount (.*)")]
    public void ThenThePurchaseOrderResponseHasAmount(decimal amount) => Deserialize().Amount.ShouldBe(amount);

    [Then(@"the purchase order response status is ""(.*)""")]
    public void ThenThePurchaseOrderResponseStatusIs(string status)
    {
        state.ResponseBody.ShouldNotBeNullOrEmpty();
        state.ResponseBody!.ShouldContain($"\"status\":\"{status}\"");
    }

    [Then("both responses report the same purchase order id")]
    public void ThenBothResponsesReportTheSamePurchaseOrderId()
    {
        state.ResponseBody.ShouldNotBeNullOrEmpty();
        using var doc = JsonDocument.Parse(state.ResponseBody!);
        doc.RootElement.GetProperty("previousId").GetGuid()
            .ShouldBe(doc.RootElement.GetProperty("replayedId").GetGuid());
    }

    [Then(@"the response includes a purchase order for customer ""(.*)""")]
    public void ThenTheResponseIncludesAPurchaseOrderForCustomer(string customerName)
    {
        state.ResponseBody.ShouldNotBeNullOrEmpty();
        var list = JsonSerializer.Deserialize<List<PurchaseOrderDto>>(state.ResponseBody!, SharedConsts.JsonSerializerOptions);
        list.ShouldNotBeNull();
        list!.ShouldContain(o => o.CustomerName == customerName);
    }

    [Then("the purchase order is created")]
    public void ThenThePurchaseOrderIsCreated()
    {
        state.Response.ShouldNotBeNull();
        state.Response!.StatusCode.ShouldBe(HttpStatusCode.Created, state.ResponseBody);
    }

    // DRK-2729: an Examples cell is either "the purchase order is created" or a refusal
    // ("400 with code "input.unsafe-characters" for the customer name").
    [Then(@"the result is (.+)")]
    public void ThenTheResultIs(string result)
    {
        if (result == "the purchase order is created")
        {
            ThenThePurchaseOrderIsCreated();
            return;
        }

        var refusal = System.Text.RegularExpressions.Regex.Match(result, "^(\\d+) with code \"(.*)\" for (.+)$");
        refusal.Success.ShouldBeTrue($"Unknown result wording: {result}");
        ErrorResponse.ShouldRefuse(
            state, int.Parse(refusal.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture),
            refusal.Groups[2].Value, refusal.Groups[3].Value);
    }

    [Then("a log line reports the purchase order created event was received")]
    public void ThenALogLineReportsThePurchaseOrderCreatedEventWasReceived() =>
        factory.LogCapture.Messages.ShouldContain(m => m.Contains("PurchaseOrderCreatedEvent received", StringComparison.Ordinal));

    #endregion

    /// <summary>Creates a purchase order under a fresh idempotency key; the response lands in <see cref="ScenarioState" />.</summary>
    public Task CreateWithNewKeyAsync(string customerName, decimal amount) =>
        CreateAsync(customerName, amount, Guid.NewGuid().ToString());

    private async Task CreateAsync(string customerName, decimal amount, string idempotencyKey)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/v1/purchase-orders")
        {
            Content = JsonContent.Create(new { customerName, amount })
        };
        request.Headers.Add("X-Idempotency-Key", idempotencyKey);
        await SendSignedInAsync(request);

        if (state.Response!.IsSuccessStatusCode)
        {
            var dto = JsonSerializer.Deserialize<PurchaseOrderDto>(state.ResponseBody!, SharedConsts.JsonSerializerOptions);
            _lastId = dto!.Id;
        }
    }

    // Sends under the scenario's login name when a step set one; otherwise as the host's demonstration identity.
    private async Task SendSignedInAsync(HttpRequestMessage request)
    {
        if (state.LoginName is not null)
        {
            request.Headers.Add(TestAuthHandler.NameHeaderName, state.LoginName);
        }

        state.Response = await client.SendAsync(request);
        state.ResponseBody = await state.Response.Content.ReadAsStringAsync();
    }

    private PurchaseOrderDto Deserialize()
    {
        state.ResponseBody.ShouldNotBeNullOrEmpty();
        return JsonSerializer.Deserialize<PurchaseOrderDto>(state.ResponseBody!, SharedConsts.JsonSerializerOptions)!;
    }
}
