using System.Diagnostics;
using Lamma.Api.IntegrationTests.Infrastructure;
using Xunit.Abstractions;

namespace Lamma.Api.IntegrationTests;

/// <summary>
/// 12.A6 performance check, opt-in (set <c>LAMMA_PERF=1</c>; it seeds for several minutes, D-106). One business with a
/// realistic two-year history (300 products, 800 customers, 5,000 orders: delivered, paid, cancelled, returned), seeded
/// through the API with the clock moving forward, then the busiest screens are timed. Throwaway database only (D-083).
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class HardeningPerfTests(LammaApiFactory factory, ITestOutputHelper output)
{
    private const int Products = 300;
    private const int Customers = 800;
    private const int Orders = 5000;

    [Fact]
    public async Task Busiest_screens_answer_quickly_on_a_two_year_history()
    {
        if (Environment.GetEnvironmentVariable("LAMMA_PERF") != "1")
        {
            return;
        }

        var realNow = factory.Clock.UtcNow;
        var start = realNow.AddDays(-730);
        var file = Environment.GetEnvironmentVariable("LAMMA_PERF_OUT");
        void Note(string line)
        {
            output.WriteLine(line);
            if (!string.IsNullOrWhiteSpace(file))
            {
                File.AppendAllLines(file, [line]); // progress survives a failure or a quiet logger
            }
        }

        try
        {
            factory.Clock.UtcNow = start;
            var session = await factory.OnboardedAsync();
            var seed = Stopwatch.StartNew();

            // Two years of history outlive the 30-day trial: give the store a paid run that covers them (yearly + 366 days).
            var businessId = (await session.GetJsonAsync("/api/v1/account")).GetProperty("business").GetProperty("id").GetGuid();
            var admin = await factory.AdminAsync();
            (await admin.AdminPostAsync($"/api/v1/admin/subscribers/{businessId}/activate", new { plan = "yearly", startsOn = FinanceApi.Day(factory.Today()) })).EnsureSuccessStatusCode();
            (await admin.AdminPostAsync($"/api/v1/admin/subscribers/{businessId}/extend", new { days = 366 })).EnsureSuccessStatusCode();

            var variants = new List<Guid>();
            for (var p = 0; p < Products; p++)
            {
                var product = await session.CreateAsync(CatalogApi.Simple($"منتج {p + 1}", price: $"{5 + (p % 20)}", cost: $"{2 + (p % 8)}", opening: 100000));
                variants.Add(OrderApi.VariantAt(product, 0));
            }

            var customers = new List<Guid>();
            for (var c = 0; c < Customers; c++)
            {
                customers.Add(await session.CustomerAsync($"عميل {c + 1}"));
            }

            Note($"catalog and customers seeded in {seed.Elapsed.TotalSeconds:0} s");
            for (var i = 0; i < Orders; i++)
            {
                factory.Clock.UtcNow = start.AddMinutes(730.0 * 24 * 60 * i / Orders); // two years, in order
                var customer = customers[(i * 7) % Customers];
                var order = await session.OrderAsync(customer, "confirmed", (variants[(i * 13) % Products], 1 + (i % 3)), (variants[(i * 31 + 5) % Products], 1));
                switch (i % 10)
                {
                    case < 7: // delivered; most of them paid, some returned
                        order = await session.MovedAsync(order, "delivered");
                        if (i % 10 < 5)
                        {
                            await session.PayOrderAsync(order, order.GetProperty("total").GetString()!, factory.Today());
                        }

                        if (i % 33 == 0)
                        {
                            var item = order.GetProperty("items")[0].GetProperty("id").GetGuid();
                            await session.PostIdempotentAsync(
                                $"/api/v1/orders/{order.GetProperty("id").GetGuid()}/returns",
                                new { lines = new[] { new { orderItemId = item, quantity = 1, restock = true } }, returnedOn = FinanceApi.Day(factory.Today()), reason = "مقاس غلط" },
                                Guid.NewGuid());
                        }

                        break;
                    case 7:
                        await session.MovedAsync(order, "cancelled", reason: "no_answer");
                        break;
                    default:
                        break; // still open
                }

                if (i % 1000 == 999)
                {
                    Note($"{i + 1} orders after {seed.Elapsed.TotalSeconds:0} s");
                }
            }

            factory.Clock.UtcNow = realNow;
            Note($"seeded in {seed.Elapsed.TotalMinutes:0.0} min");

            var today = factory.Today();
            var owner = new[]
            {
                "/api/v1/dashboard",
                "/api/v1/dashboard/indicators",
                "/api/v1/orders?page=1&pageSize=20",
                "/api/v1/orders?status=confirmed&pageSize=50&sort=createdAt",
                "/api/v1/orders?search=عميل 7&page=1&pageSize=20",
                "/api/v1/orders/status-counts",
                "/api/v1/customers?page=1&pageSize=20",
                "/api/v1/customers/summary",
                "/api/v1/products?page=1&pageSize=20",
                "/api/v1/inventory/levels?page=1&pageSize=20",
                "/api/v1/finance/overview",
                "/api/v1/finance/receivables/aging",
                "/api/v1/payments?page=1&pageSize=20",
                "/api/v1/reports/summary",
                "/api/v1/reports/pnl",
                $"/api/v1/reports/sales?period=custom&from={FinanceApi.Day(today.AddDays(-365))}&to={FinanceApi.Day(today)}",
            };
            var results = new List<(string Url, long P50, long Max)>();
            foreach (var url in owner)
            {
                results.Add(await TimeAsync(session, url));
                Note($"| `{url}` | {results[^1].P50} | {results[^1].Max} |");
            }

            admin = await factory.AdminAsync(); // a fresh sign-in at the real time
            foreach (var url in new[] { "/api/v1/admin/dashboard", "/api/v1/admin/subscribers?page=1&pageSize=20" })
            {
                results.Add(await TimeAsync(admin, url));
                Note($"| `{url}` | {results[^1].P50} | {results[^1].Max} |");
            }

            Assert.All(results, r => Assert.True(r.P50 < 1500, $"{r.Url} median {r.P50} ms"));
        }
        catch (Exception e)
        {
            Note($"FAILED at clock {factory.Clock.UtcNow:O}: {e.GetType().Name}: {e.Message}");
            throw;
        }
        finally
        {
            factory.Clock.UtcNow = realNow;
        }
    }

    private static async Task<(string Url, long P50, long Max)> TimeAsync(ApiSession session, string url)
    {
        var warm = await session.GetAsync(url);
        Assert.True(warm.IsSuccessStatusCode, $"{url} answered {(int)warm.StatusCode}");
        var times = new List<long>();
        for (var i = 0; i < 7; i++)
        {
            var watch = Stopwatch.StartNew();
            (await session.GetAsync(url)).EnsureSuccessStatusCode();
            times.Add(watch.ElapsedMilliseconds);
        }

        return (url, times.Order().ElementAt(3), times.Max());
    }
}
