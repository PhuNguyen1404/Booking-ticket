using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

using CinemaBooking.Domain.Entities;
using CinemaBooking.Domain.Enums;
using CinemaBooking.Infrastructure.Persistence;
using CinemaBooking.Infrastructure.Persistence.Migrations;
using CinemaBooking.Tests.Support;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations.Operations;

namespace CinemaBooking.Tests.Admin;

public sealed class AdminComboTests
{
    private const string CombosUrl = "/api/admin/combos";
    private const int UnknownId = 999_999;

    [Theory]
    [InlineData(false, HttpStatusCode.Unauthorized, "UNAUTHORIZED")]
    [InlineData(true, HttpStatusCode.Forbidden, "FORBIDDEN")]
    public async Task Every_endpoint_rejects_callers_who_are_not_admins(
        bool signedIn, HttpStatusCode status, string code)
    {
        using var factory = new CinemaApiFactory();
        var client = signedIn
            ? await AuthHelper.CreateCustomerClientAsync(factory)
            : factory.CreateClient();
        var id = (await FirstComboAsync(factory)).Id;
        var before = await SnapshotAsync(factory);

        HttpResponseMessage[] responses =
        [
            await client.GetAsync(CombosUrl),
            await client.PostAsJsonAsync(CombosUrl, ValidCombo()),
            await client.PutAsJsonAsync($"{CombosUrl}/{id}", ValidCombo()),
            await client.PutAsJsonAsync($"{CombosUrl}/{id}/visibility", new { isActive = false }),
            await client.DeleteAsync($"{CombosUrl}/{id}"),
        ];

        foreach (var response in responses)
        {
            await AssertProblemAsync(response, status, code);
        }

        Assert.Equal(before, await SnapshotAsync(factory));
    }

    [Fact]
    public async Task Create_returns_the_trimmed_combo_on_sale()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var body = ValidCombo();
        body["name"] = "  Combo New  ";
        body["description"] = "  Popcorn  ";
        body["imageUrl"] = "  https://img.test/a.png  ";

        var response = await client.PostAsJsonAsync(CombosUrl, body);
        var created = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("Combo New", created.GetProperty("name").GetString());
        Assert.Equal("Popcorn", created.GetProperty("description").GetString());
        Assert.Equal("https://img.test/a.png", created.GetProperty("imageUrl").GetString());
        Assert.Equal(50_000, created.GetProperty("priceVnd").GetInt64());
        Assert.True(created.GetProperty("isActive").GetBoolean());
        Assert.Equal(0, created.GetProperty("soldQuantity").GetInt32());

        var id = created.GetProperty("id").GetInt32();
        var stored = await factory.ExecuteDbAsync(db => db.Combos.AsNoTracking().SingleAsync(c => c.Id == id));
        Assert.Equal("Combo New", stored.Name);
        Assert.Equal(factory.Clock.GetUtcNow().UtcDateTime, stored.CreatedAt);
        Assert.Equal(stored.CreatedAt, stored.UpdatedAt);
    }

    [Fact]
    public async Task Update_changes_the_price_and_stores_blank_optional_texts_as_null()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var combo = await FirstComboAsync(factory);
        factory.Clock.Advance(TimeSpan.FromMinutes(5));
        var body = ValidCombo();
        body["name"] = combo.Name;
        body["priceVnd"] = 95_000;
        body["description"] = "   ";
        body["imageUrl"] = "";

        var response = await client.PutAsJsonAsync($"{CombosUrl}/{combo.Id}", body);
        var updated = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(95_000, updated.GetProperty("priceVnd").GetInt64());
        var stored = await factory.ExecuteDbAsync(db => db.Combos.AsNoTracking().SingleAsync(c => c.Id == combo.Id));
        Assert.Equal(95_000, stored.PriceVnd);
        Assert.Null(stored.Description);
        Assert.Null(stored.ImageUrl);
        Assert.Equal(combo.CreatedAt, stored.CreatedAt);
        Assert.Equal(factory.Clock.GetUtcNow().UtcDateTime, stored.UpdatedAt);
    }

    [Theory]
    [InlineData("name", "\"   \"")]
    [InlineData("name", "null")]
    [InlineData("priceVnd", "500")]
    [InlineData("priceVnd", "999")]
    [InlineData("priceVnd", "5000001")]
    [InlineData("imageUrl", "\"http://x\"")]
    [InlineData("imageUrl", "\"javascript:alert(1)\"")]
    [InlineData("imageUrl", "\"abc\"")]
    public async Task Invalid_values_name_the_field_and_save_nothing(string field, string json)
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var id = (await FirstComboAsync(factory)).Id;
        var before = await SnapshotAsync(factory);
        var body = ValidCombo();
        body[field] = JsonNode.Parse(json);

        HttpResponseMessage[] responses =
        [
            await client.PostAsJsonAsync(CombosUrl, body),
            await client.PutAsJsonAsync($"{CombosUrl}/{id}", body),
        ];

        foreach (var response in responses)
        {
            var problem = await AssertProblemAsync(response, HttpStatusCode.BadRequest, "VALIDATION_FAILED");
            Assert.True(problem.GetProperty("errors").TryGetProperty(field, out _));
        }

        Assert.Equal(before, await SnapshotAsync(factory));
    }

    [Theory]
    [InlineData(1_000)]
    [InlineData(5_000_000)]
    public async Task Create_accepts_the_price_limits(long priceVnd)
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var body = ValidCombo();
        body["priceVnd"] = priceVnd;

        var response = await client.PostAsJsonAsync(CombosUrl, body);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task A_name_already_taken_is_refused_on_create_and_on_update()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var taken = await FirstComboAsync(factory);
        var otherId = await factory.ExecuteDbAsync(db =>
            db.Combos.Where(c => c.Id != taken.Id).Select(c => c.Id).FirstAsync());
        var before = await SnapshotAsync(factory);
        var body = ValidCombo();
        body["name"] = $"  {taken.Name}  ";

        HttpResponseMessage[] responses =
        [
            await client.PostAsJsonAsync(CombosUrl, body),
            await client.PutAsJsonAsync($"{CombosUrl}/{otherId}", body),
        ];

        foreach (var response in responses)
        {
            var problem = await AssertProblemAsync(response, HttpStatusCode.BadRequest, "VALIDATION_FAILED");
            Assert.Equal(
                "A combo with this name already exists.",
                problem.GetProperty("errors").GetProperty("name")[0].GetString());
        }

        Assert.Equal(before, await SnapshotAsync(factory));
    }

    [Fact]
    public async Task Unknown_combo_returns_not_found_on_every_endpoint_that_takes_an_id()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var url = $"{CombosUrl}/{UnknownId}";
        var before = await SnapshotAsync(factory);

        HttpResponseMessage[] responses =
        [
            await client.PutAsJsonAsync(url, ValidCombo()),
            await client.PutAsJsonAsync($"{url}/visibility", new { isActive = false }),
            await client.DeleteAsync(url),
        ];

        foreach (var response in responses)
        {
            await AssertProblemAsync(response, HttpStatusCode.NotFound, "NOT_FOUND");
        }

        Assert.Equal(before, await SnapshotAsync(factory));
    }

    [Fact]
    public async Task Delete_removes_an_unsold_combo_and_refuses_a_sold_one_which_can_still_be_hidden()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var unsold = await CreateComboAsync(client, "Unsold");
        var sold = await CreateComboAsync(client, "Sold");
        await SellAsync(factory, sold, quantity: 2);

        var deleteUnsold = await client.DeleteAsync($"{CombosUrl}/{unsold}");
        var deleteSold = await client.DeleteAsync($"{CombosUrl}/{sold}");
        factory.Clock.Advance(TimeSpan.FromMinutes(5));
        var hide = await client.PutAsJsonAsync($"{CombosUrl}/{sold}/visibility", new { isActive = false });
        var onSale = await factory.CreateClient().GetFromJsonAsync<JsonElement>("/api/combos");

        Assert.Equal(HttpStatusCode.NoContent, deleteUnsold.StatusCode);
        await AssertProblemAsync(deleteSold, HttpStatusCode.Conflict, "RESOURCE_IN_USE");
        Assert.Equal(HttpStatusCode.NoContent, hide.StatusCode);
        Assert.DoesNotContain(sold, onSale.EnumerateArray().Select(c => c.GetProperty("id").GetInt32()));
        Assert.False(await factory.ExecuteDbAsync(db => db.Combos.AnyAsync(c => c.Id == unsold)));
        var stored = await factory.ExecuteDbAsync(db => db.Combos.AsNoTracking().SingleAsync(c => c.Id == sold));
        Assert.False(stored.IsActive);
        Assert.Equal(factory.Clock.GetUtcNow().UtcDateTime, stored.UpdatedAt);
    }

    [Fact]
    public async Task Delete_blocked_by_a_foreign_key_is_refused_as_in_use()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var id = await CreateComboAsync(client, "Raced");
        // Stands in for a sale that slips in after the condition of the delete was evaluated.
        await factory.ExecuteDbAsync(db => db.Database.ExecuteSqlRawAsync(
            "CREATE TRIGGER BlockComboDelete BEFORE DELETE ON Combos "
            + "BEGIN SELECT RAISE(ABORT, 'FOREIGN KEY constraint failed'); END"));

        var response = await client.DeleteAsync($"{CombosUrl}/{id}");

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "RESOURCE_IN_USE");
        Assert.True(await factory.ExecuteDbAsync(db => db.Combos.AnyAsync(c => c.Id == id)));
    }

    [Fact]
    public async Task Visibility_without_the_flag_names_is_active_and_changes_nothing()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var id = (await FirstComboAsync(factory)).Id;

        var response = await client.PutAsJsonAsync($"{CombosUrl}/{id}/visibility", new { });

        var problem = await AssertProblemAsync(response, HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.True(problem.GetProperty("errors").TryGetProperty("isActive", out _));
        Assert.True((await FirstComboAsync(factory)).IsActive);
    }

    [Fact]
    public async Task List_is_paged_in_name_order_with_hidden_combos_and_sold_quantities()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        // Sorts before the seeded names.
        var id = await CreateComboAsync(client, "000 Hidden");
        await SellAsync(factory, id, quantity: 2);
        await SellAsync(factory, id, quantity: 3);
        (await client.PutAsJsonAsync($"{CombosUrl}/{id}/visibility", new { isActive = false }))
            .EnsureSuccessStatusCode();
        var expected = await factory.ExecuteDbAsync(db =>
            db.Combos.OrderBy(c => c.Name).ThenBy(c => c.Id).Select(c => c.Id).ToListAsync());

        var first = await client.GetFromJsonAsync<JsonElement>($"{CombosUrl}?pageSize=2");
        var second = await client.GetFromJsonAsync<JsonElement>($"{CombosUrl}?page=2&pageSize=2");

        Assert.Equal(expected.Count, first.GetProperty("totalCount").GetInt32());
        Assert.Equal(expected.Take(2), Ids(first));
        Assert.Equal(expected.Skip(2).Take(2), Ids(second));
        var hidden = first.GetProperty("items")[0];
        Assert.Equal(id, hidden.GetProperty("id").GetInt32());
        Assert.False(hidden.GetProperty("isActive").GetBoolean());
        Assert.Equal(5, hidden.GetProperty("soldQuantity").GetInt32());
        Assert.Equal(0, first.GetProperty("items")[1].GetProperty("soldQuantity").GetInt32());
    }

    [Theory]
    [InlineData("pageSize=51", "pageSize")]
    [InlineData("page=0", "page")]
    public async Task List_with_invalid_paging_names_the_parameter(string query, string field)
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);

        var response = await client.GetAsync($"{CombosUrl}?{query}");

        var problem = await AssertProblemAsync(response, HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.True(problem.GetProperty("errors").TryGetProperty(field, out _));
    }

    [Fact]
    public void Migration_only_creates_the_two_combo_tables()
    {
        var operations = new AddCombos().UpOperations;

        Assert.Equal(
            ["BookingCombos", "Combos"],
            operations.OfType<CreateTableOperation>().Select(t => t.Name).Order());
        Assert.All(operations, o => Assert.True(o is CreateTableOperation or CreateIndexOperation));
    }

    private static JsonObject ValidCombo() => new()
    {
        ["name"] = "Combo New",
        ["priceVnd"] = 50_000,
    };

    private static async Task<int> CreateComboAsync(HttpClient client, string name)
    {
        var body = ValidCombo();
        body["name"] = name;
        var response = await client.PostAsJsonAsync(CombosUrl, body);
        response.EnsureSuccessStatusCode();

        return (await ReadJsonAsync(response)).GetProperty("id").GetInt32();
    }

    // Holds a seat through the API, then records the combo line the way a payment would.
    private static async Task SellAsync(CinemaApiFactory factory, int comboId, int quantity)
    {
        var customer = await AuthHelper.CreateCustomerClientAsync(factory);
        var showtime = await TestData.CreateShowtimeAsync(
            factory, factory.Clock.GetUtcNow().UtcDateTime.AddDays(20 + quantity));
        var seatIds = await TestData.SeatIdsAsync(factory, showtime.Id, SeatType.Standard, 1);
        var response = await customer.PostAsJsonAsync("/api/bookings", new { showtimeId = showtime.Id, seatIds });
        response.EnsureSuccessStatusCode();
        var bookingId = (await ReadJsonAsync(response)).GetProperty("id").GetGuid();

        await factory.ExecuteDbAsync(async db =>
        {
            db.BookingCombos.Add(new BookingCombo
            {
                BookingId = bookingId,
                ComboId = comboId,
                Quantity = quantity,
                UnitPriceVnd = 50_000,
            });
            await db.SaveChangesAsync();
        });
    }

    private static Task<Combo> FirstComboAsync(CinemaApiFactory factory) =>
        factory.ExecuteDbAsync(db => db.Combos.AsNoTracking().OrderBy(c => c.Id).FirstAsync());

    private static Task<string> SnapshotAsync(CinemaApiFactory factory) =>
        factory.ExecuteDbAsync(async db =>
            JsonSerializer.Serialize(await db.Combos.AsNoTracking().OrderBy(c => c.Id).ToListAsync()));

    private static IEnumerable<int> Ids(JsonElement page) =>
        page.GetProperty("items").EnumerateArray().Select(c => c.GetProperty("id").GetInt32());

    private static Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        response.Content.ReadFromJsonAsync<JsonElement>();

    private static async Task<JsonElement> AssertProblemAsync(
        HttpResponseMessage response, HttpStatusCode status, string code)
    {
        var problem = await ReadJsonAsync(response);

        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, problem.GetProperty("code").GetString());

        return problem;
    }
}
