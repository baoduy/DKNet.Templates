using System.Reflection;
using DKNet.FluentValidation.Extensions;
using DKNet.SlimBus.Extensions;
using FluentValidation;
using FluentValidation.Results;
using Minimal.App.Tests.Integration.Support;
using Minimal.AppServices;
using Minimal.AppServices.AutomatedSample.V1.Actions;
using Minimal.AppServices.AutomatedSample.V1.Queries;
using Minimal.AppServices.Crud;
using Minimal.AppServices.ManualSample.V1.Actions;
using Minimal.AppServices.ManualSample.V1.Queries;

namespace Minimal.App.Tests.Architecture;

/// <summary>
/// DRK-2765 §5 "Every command in the template is guarded by one rule", the <c>@unit</c> scenarios. "The checks
/// registered for a request" are the <see cref="IValidator{T}" /> registrations resolved from a scope of the started
/// API. The guard is the package's internal <c>InputSafetyGuardValidator&lt;T&gt;</c>, so it is matched by name and its
/// SQL setting is read from its private field (brief Q1); for a request with a caller-text field the SQL check is
/// also proven by behaviour.
/// </summary>
public sealed class CommandGuardTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    #region Fields

    private const string GuardTypeName = "DKNet.FluentValidation.Extensions.InputSafetyGuardValidator`1";
    private const string SqlText = "SELECT Name FROM dto.Accounts";
    private const string LoginNameWithMarkup = "<script>alert(1)</script>";

    private static readonly Dictionary<string, Type> RequestsByName = new(StringComparer.Ordinal)
    {
        ["purchase-order create"] = typeof(CreatePurchaseOrderRequest),
        ["purchase-order cancel"] = typeof(CancelPurchaseOrderRequest),
        ["purchase-order update"] = typeof(UpdatePurchaseOrderRequest),
        ["purchase-order delete"] = typeof(DeletePurchaseOrderRequest),
        ["product create"] = typeof(CreateProductRequest),
        ["product approval"] = typeof(ApproveProductRequest),
        ["product supplier reference"] = typeof(AssignSupplierReferenceProductRequest),
        ["product price change"] = typeof(ChangePriceProductRequest),
        ["product discontinue"] = typeof(DiscontinueProductCommand),
        ["purchase-order list"] = typeof(ListPurchaseOrdersQuery),
        ["purchase-order get-by-id"] = typeof(GetPurchaseOrderByIdQuery),
        ["product price summary"] = typeof(ProductPriceSummaryQuery)
    };

    // A request carrying SQL statement text in one caller-text field, and that field's name.
    private static readonly Dictionary<string, (object Request, string Field)> SqlSamplesByName = new(StringComparer.Ordinal)
    {
        ["purchase-order create"] = (new CreatePurchaseOrderRequest { CustomerName = SqlText, Amount = 50.00m }, "CustomerName"),
        ["product create"] = (new CreateProductRequest { Name = SqlText, Price = 9.99m }, "Name"),
        ["product approval"] = (new ApproveProductRequest { Id = Guid.NewGuid(), ByUser = SqlText }, "ByUser"),
        ["product supplier reference"] =
            (new AssignSupplierReferenceProductRequest { Id = Guid.NewGuid(), SupplierReferenceCode = SqlText }, "SupplierReferenceCode"),
        ["product discontinue"] =
            (new DiscontinueProductCommand { Id = Guid.NewGuid(), ReplacementName = SqlText, ReplacementPrice = 10.00m }, "ReplacementName"),
        ["purchase-order list"] = (new ListPurchaseOrdersQuery { CustomerName = SqlText }, "CustomerName")
    };

    #endregion

    #region Methods

    [Theory(DisplayName = "The guard covers every command with the SQL check on")]
    [InlineData("purchase-order create")]
    [InlineData("purchase-order cancel")]
    [InlineData("purchase-order update")]
    [InlineData("purchase-order delete")]
    [InlineData("product create")]
    [InlineData("product approval")]
    [InlineData("product supplier reference")]
    [InlineData("product price change")]
    [InlineData("product discontinue")]
    public async Task TheGuardCoversEveryCommand_WithTheSqlCheckOn(string command)
    {
        using var scope = fixture.CreateScope();

        var checks = RegisteredChecks(scope, command);

        await ShouldBeGuardedWithTheSqlCheckOn(checks, command);
    }

    [Theory(DisplayName = "The guard skips the login name on every purchase-order command")]
    [InlineData("purchase-order create")]
    [InlineData("purchase-order cancel")]
    [InlineData("purchase-order update")]
    [InlineData("purchase-order delete")]
    public async Task TheGuardSkipsTheLoginName_OnEveryPurchaseOrderCommand(string command)
    {
        using var scope = fixture.CreateScope();

        var checks = RegisteredChecks(scope, command);

        var guard = ShouldBeGuarded(checks, command);
        object request = command switch
        {
            "purchase-order create" =>
                new CreatePurchaseOrderRequest { ByUser = LoginNameWithMarkup, CustomerName = "Acme Pte Ltd", Amount = 50.00m },
            "purchase-order cancel" => new CancelPurchaseOrderRequest { ByUser = LoginNameWithMarkup, Id = Guid.NewGuid() },
            "purchase-order update" =>
                new UpdatePurchaseOrderRequest { ByUser = LoginNameWithMarkup, Id = Guid.NewGuid(), Amount = 150.00m },
            "purchase-order delete" => new DeletePurchaseOrderRequest { ByUser = LoginNameWithMarkup, Id = Guid.NewGuid() },
            _ => throw new ArgumentOutOfRangeException(nameof(command), command, null)
        };
        (await Validate(guard, request)).Errors.ShouldBeEmpty();
    }

    [Fact(DisplayName = "No command carries the guard mark")]
    public void NoCommand_CarriesTheGuardMark()
    {
        var commands = typeof(AppSetup).Assembly.GetTypes().Where(IsCommand).ToList();

        // The sample commands with an HTTP endpoint; the generated DiscontinueProductRequest (route excluded) is a
        // command too, so the inspection may see more.
        Type[] sampleCommands =
        [
            typeof(CreatePurchaseOrderRequest), typeof(CancelPurchaseOrderRequest), typeof(UpdatePurchaseOrderRequest),
            typeof(DeletePurchaseOrderRequest), typeof(CreateProductRequest), typeof(ApproveProductRequest),
            typeof(AssignSupplierReferenceProductRequest), typeof(ChangePriceProductRequest),
            typeof(DiscontinueProductCommand)
        ];
        sampleCommands.ShouldBeSubsetOf(commands, "the inspection must see the template's commands, else an empty scan passes");
        commands.Where(t => t.GetCustomAttribute<InputSafetyGuardAttribute>(false) is not null)
            .Select(t => t.FullName)
            .ShouldBeEmpty();
    }

    [Theory(DisplayName = "Queries are guarded only when they carry the guard mark")]
    [InlineData("purchase-order list", "guarded with the SQL check on")]
    [InlineData("purchase-order get-by-id", "not guarded")]
    [InlineData("product price summary", "not guarded")]
    public async Task Queries_AreGuardedOnlyWhenTheyCarryTheGuardMark(string query, string outcome)
    {
        using var scope = fixture.CreateScope();

        var checks = RegisteredChecks(scope, query);

        switch (outcome)
        {
            case "guarded with the SQL check on":
                await ShouldBeGuardedWithTheSqlCheckOn(checks, query);
                break;
            case "not guarded":
                checks.Where(IsGuard).ShouldBeEmpty($"{query} must not be guarded");
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(outcome), outcome, null);
        }
    }

    // The selection rule as the spec words it: a request with no response or a request with a response.
    private static bool IsCommand(Type type) =>
        type is { IsAbstract: false, IsInterface: false, ContainsGenericParameters: false } &&
        type.GetInterfaces().Any(i =>
            i == typeof(Fluents.Requests.INoResponse) ||
            (i.IsGenericType && i.GetGenericTypeDefinition() == typeof(Fluents.Requests.IWitResponse<>)));

    private static List<IValidator> RegisteredChecks(IServiceScope scope, string name) =>
        scope.ServiceProvider.GetServices(typeof(IValidator<>).MakeGenericType(RequestsByName[name]))
            .Cast<IValidator>()
            .ToList();

    private static bool IsGuard(IValidator validator) =>
        validator.GetType() is { IsGenericType: true } type &&
        type.GetGenericTypeDefinition().FullName == GuardTypeName;

    private static IValidator ShouldBeGuarded(List<IValidator> checks, string name)
    {
        var guards = checks.Where(IsGuard).ToList();
        guards.Count.ShouldBe(1, $"{name} must have exactly one InputSafetyGuardValidator registered");
        guards[0].GetType().GetGenericArguments().ShouldBe([RequestsByName[name]]);
        return guards[0];
    }

    private static async Task ShouldBeGuardedWithTheSqlCheckOn(List<IValidator> checks, string name)
    {
        var guard = ShouldBeGuarded(checks, name);

        var sqlFlag = guard.GetType().GetField("_checkSqlPatterns", BindingFlags.Instance | BindingFlags.NonPublic);
        sqlFlag.ShouldNotBeNull("the package's guard no longer carries _checkSqlPatterns");
        sqlFlag.GetValue(guard).ShouldBe(true, $"{name} must be guarded with the SQL check on");

        if (SqlSamplesByName.TryGetValue(name, out var sample))
        {
            (await Validate(guard, sample.Request)).Errors
                .Any(e => e.PropertyName == sample.Field && e.ErrorCode == InputSafetyErrorCodes.SqlPattern)
                .ShouldBeTrue($"{name} must refuse SQL statement text in {sample.Field} with input.sql-pattern");
        }
    }

    // Async: the product create validator carries an asynchronous rule (the name must be free).
    private static Task<ValidationResult> Validate(IValidator validator, object request) =>
        validator.ValidateAsync(new ValidationContext<object>(request), TestContext.Current.CancellationToken);

    #endregion
}
