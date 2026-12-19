# Release notes

**Input-safety guard on the sample requests, and packages on their newest .NET 10 versions
(DRK-2718).** Six sample requests now run the DKNet input-safety guard (`DKNet.FluentValidation.Extensions`)
with the script check and the SQL check both on: purchase order create, purchase order list (the
customer-name filter), product create, product approve, product supplier reference and product
discontinue. Script markup in caller text is refused with `400 input.script-markup` and SQL
statement text with `400 input.sql-pattern`; the acting user on purchase order create is exempt. The
purchase-order customer name also refuses control, zero-width, byte-order-mark and bidi-override
characters with `400 input.unsafe-characters`. The SQL check refuses some ordinary prose, such as
`Please select one from the list`. How to mark your own requests:
[`api-pipeline.md`](api-pipeline.md#input-safety-guard).

Every package in `src/Directory.Packages.props` moved to its newest .NET 10 version; none was held
back. Notable moves: every DKNet package to 13.5.0 (plus the new `DKNet.FluentValidation.Extensions`
13.5.0), `OwaspHeaders.Core` 10.5.1 → 11.0.0, `Scalar.AspNetCore` 2.18.2 → 3.6.0, `Refit` and
`Refit.HttpClientFactory` 16.4.0 → 18.2.1, the Aspire hosting packages 13.6.5 → 17.0.2 and
OpenTelemetry 1.20 → 1.22.0. The `/docs` Content-Security-Policy is the same exact policy after the
OwaspHeaders move. The typed client in `Minimal.Client` now builds its Refit
clients with `RestService.ForGenerated` and a reflection-based JSON type resolver, so it serializes
as it did on Refit 16.

**Breaking change — status-counts default window (DRK-521).** Status-counts endpoints (the `GET`
route `MapGetStatusCounts<TEntity>` maps, at the `status` segment by default) no longer default to
the last 30 days when no `from`/`to` bounds are supplied. An unbounded call now reports counts over
the **entire history**. Explicit `from`/`to` bounds are unaffected — pass them to preserve a bounded
window.
