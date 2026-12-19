using System.Net.Http.Json;
using Microsoft.AspNetCore.Http;
using Minimal.App.BDDTests.Features.PurchaseOrders.Steps;
using Minimal.Domains.Features.AutomatedSample.Entities;

namespace Minimal.App.BDDTests.Features.Products.Steps;

/// <summary>
/// DRK-2729: drives the six guarded sample requests with one caller-text field set to a given value, seeds a
/// product stored before the guard existed, and drives the sample requests the guard leaves alone.
/// </summary>
[Binding]
public sealed class InputSafetySteps(
    HttpClient client,
    ScenarioState state,
    BddApiFactory factory,
    ProductSteps productSteps,
    PurchaseOrderSteps purchaseOrderSteps)
{
    #region Given

    // Seeded through the DbContext, not over HTTP: once the guard is on, the create route refuses this name.
    // DataOwnerHook stamps OwnedBy from the current HttpContext and refuses a save with none; an anonymous context
    // stamps the system account, the same owner the demonstration identity's products carry, so the row stays
    // visible to catalogue-ops.
    [Given(@"a product named ""(.*)"" was stored before this change")]
    public async Task GivenAProductNamedWasStoredBeforeThisChange(string name)
    {
        using (var scope = factory.CreateScope())
        {
            var accessor = scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>();
            accessor.HttpContext = new DefaultHttpContext();
            try
            {
                var db = scope.ServiceProvider.GetRequiredService<CoreDbContext>();
                db.Add(new Product(name, 9.99m));
                await db.SaveChangesAsync();
            }
            finally
            {
                accessor.HttpContext = null;
            }
        }

        var list = await client.GetFromJsonAsync<JsonElement>("/v1/products");
        list.GetProperty("items").EnumerateArray()
            .Count(e => e.GetProperty("name").GetString() == name)
            .ShouldBe(1);
    }

    #endregion

    #region When

    [When(@"catalogue-ops sends (.+?) with (the .+?) set to ""(.*)""")]
    public async Task WhenCatalogueOpsSendsWithSetTo(string request, string field, string value)
    {
        ErrorResponse.FieldFor(field);
        switch (request)
        {
            case "a purchase order create":
                await purchaseOrderSteps.CreateWithNewKeyAsync(value, 100.00m);
                return;
            case "a purchase order list":
                state.Response = await client.GetAsync(
                    $"/v1/purchase-orders?PageIndex=1&PageSize=50&CustomerName={Uri.EscapeDataString(value)}");
                break;
            case "a product create":
                state.Response = await client.PostAsJsonAsync("/v1/products", new { name = value, price = 9.99m });
                break;
            case "a \"Widget\" approval":
                state.Response = await client.PostAsJsonAsync(
                    $"/v1/products/{productSteps.GetIdByName("Widget")}/approval", new { byUser = value });
                break;
            case "a \"Widget\" supplier reference":
                state.Response = await client.PutAsJsonAsync(
                    $"/v1/products/{productSteps.GetIdByName("Widget")}/supplier-reference",
                    new { supplierReferenceCode = value });
                break;
            case "a \"Widget\" discontinue":
                state.Response = await client.PutAsJsonAsync(
                    $"/v1/products/{productSteps.GetIdByName("Widget")}/discontinue",
                    new { replacementName = value, replacementPrice = 10.00m });
                break;
            default:
                throw new ArgumentException($"Unknown request: {request}", nameof(request));
        }

        state.ResponseBody = await state.Response.Content.ReadAsStringAsync();
    }

    [When(@"catalogue-ops changes the price of ""(.*)"" to ([\d.]+) SGD")]
    public async Task WhenCatalogueOpsChangesThePriceOf(string name, decimal price)
    {
        await productSteps.CreateNamedAsync(name, 9.99m);
        await SendAsync(client.PutAsJsonAsync($"/v1/products/{productSteps.GetIdByName(name)}", new { price }));
    }

    [When("catalogue-ops lists products")]
    public Task WhenCatalogueOpsListsProducts() => SendAsync(client.GetAsync("/v1/products"));

    [When(@"catalogue-ops gets ""(.*)"" by its id")]
    public async Task WhenCatalogueOpsGetsByItsId(string name)
    {
        await productSteps.CreateNamedAsync(name, 9.99m);
        await SendAsync(client.GetAsync($"/v1/products/{productSteps.GetIdByName(name)}"));
    }

    [When(@"catalogue-ops deletes the discontinued product ""(.*)""")]
    public async Task WhenCatalogueOpsDeletesTheDiscontinuedProduct(string name)
    {
        await productSteps.GivenTheProductPricedIsDiscontinued(name, 5.00m);
        await SendAsync(client.DeleteAsync($"/v1/products/{productSteps.GetIdByName(name)}"));
    }

    [When("catalogue-ops asks for the product summary")]
    public Task WhenCatalogueOpsAsksForTheProductSummary() => SendAsync(client.GetAsync("/v1/products/summary"));

    #endregion

    private async Task SendAsync(Task<HttpResponseMessage> call)
    {
        state.Response = await call;
        state.ResponseBody = await state.Response.Content.ReadAsStringAsync();
    }
}
