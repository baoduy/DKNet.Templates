using System.Text.RegularExpressions;

namespace Minimal.App.BDDTests.Support;

/// <summary>
/// DRK-2729: reads the template's standard error body (<c>code</c>, <c>errors[]</c> of <c>field</c>/<c>code</c>/
/// <c>message</c>) and turns the Gherkin's business wording — "the customer name", a quoted value followed by an
/// unsafe character — into the request field and the exact text it stands for.
/// </summary>
public static partial class ErrorResponse
{
    private static readonly Dictionary<string, string> FieldsByPhrase = new(StringComparer.Ordinal)
    {
        ["the customer name"] = "CustomerName",
        ["the customer filter"] = "CustomerName",
        ["the product name"] = "Name",
        ["the approver name"] = "ByUser",
        ["the supplier reference"] = "SupplierReferenceCode",
        ["the replacement name"] = "ReplacementName",
        ["the amount"] = "Amount"
    };

    /// <summary>Request field a Gherkin field phrase names; an unknown phrase fails the step.</summary>
    public static string FieldFor(string phrase) =>
        FieldsByPhrase.TryGetValue(phrase.Trim(), out var field)
            ? field
            : throw new ArgumentException($"Unknown field phrase: {phrase}", nameof(phrase));

    /// <summary>
    /// The caller text a Gherkin value stands for: a quoted literal (<c>"O'Brien"</c>), optionally followed by the
    /// unsafe character it carries (<c>"admin" followed by a zero-width space</c>). An unknown wording fails the step.
    /// </summary>
    public static string CallerText(string text)
    {
        var match = QuotedValue().Match(text.Trim());
        if (!match.Success)
        {
            throw new ArgumentException($"Expected a quoted value: {text}", nameof(text));
        }

        var value = match.Groups["value"].Value;
        return match.Groups["rest"].Value.Trim() switch
        {
            "" => value,
            "followed by a zero-width space" => value + "​",
            "followed by a bell character" => value + "\a",
            "starting with a byte-order mark" => "﻿" + value,
            "with a right-to-left override" => value + "‮",
            "followed by the null character" => value + "\0",
            var rest => throw new ArgumentException($"Unknown character wording: {rest}", nameof(text))
        };
    }

    /// <summary>Asserts the response status and that one <c>errors[]</c> entry names <paramref name="code" /> on the field.</summary>
    public static void ShouldRefuse(ScenarioState state, int status, string code, string fieldPhrase)
    {
        state.Response.ShouldNotBeNull();
        ((int)state.Response!.StatusCode).ShouldBe(status, state.ResponseBody);
        ShouldList(state, code, fieldPhrase);
    }

    /// <summary>Asserts one <c>errors[]</c> entry carries <paramref name="code" /> on the field the phrase names.</summary>
    public static void ShouldList(ScenarioState state, string code, string fieldPhrase)
    {
        var field = FieldFor(fieldPhrase);
        Errors(state)
            .Any(e => string.Equals(e.Field, field, StringComparison.OrdinalIgnoreCase) &&
                      string.Equals(e.Code, code, StringComparison.Ordinal))
            .ShouldBeTrue($"expected code {code} on {field}; body: {state.ResponseBody}");
    }

    /// <summary>Every <c>errors[]</c> entry of the response body; fails when the body has none.</summary>
    public static IReadOnlyList<(string? Field, string? Code, string? Message)> Errors(ScenarioState state)
    {
        state.ResponseBody.ShouldNotBeNullOrEmpty();
        using var doc = JsonDocument.Parse(state.ResponseBody!);
        doc.RootElement.TryGetProperty("errors", out var errors).ShouldBeTrue($"no errors list; body: {state.ResponseBody}");
        var entries = errors.EnumerateArray()
            .Select(e => (Text(e, "field"), Text(e, "code"), Text(e, "message")))
            .ToList();
        entries.ShouldNotBeEmpty();
        return entries;
    }

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    [GeneratedRegex("^\"(?<value>.*)\"(?<rest>.*)$", RegexOptions.Singleline)]
    private static partial Regex QuotedValue();
}
