using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Sfc.Domain.Athletes;
using Sfc.Domain.Events;
using Sfc.Web.Services;
using Xunit;

namespace Sfc.Web.Tests.Pages;

public class CardPagesTests(SfcWebApplicationFactory factory)
    : IClassFixture<SfcWebApplicationFactory>
{
    private static AthleteInput NewAthlete(string first, string last)
        => new(first, last, null, new DateOnly(2000, 1, 1), "Portugal",
            Discipline.MuayThai, AthleteStatus.Professional, null, null, null, null, null,
            false, null, null);

    private static async Task<(Guid EventId, Guid FightId, EventService Events)> SeedAsync(
        IServiceProvider services, string name)
    {
        var events = services.GetRequiredService<EventService>();
        var athletes = services.GetRequiredService<AthleteService>();
        var red = await athletes.CreateAsync(NewAthlete(name, "Vermelho"), (0, 0, 0, 0), null);
        var blue = await athletes.CreateAsync(NewAthlete(name, "Azul"), (0, 0, 0, 0), null);
        var evt = await events.CreateAsync(new EventInput(name, null,
            new DateTime(2026, 12, 15, 20, 0, 0), null, null, null, null, null), null, null);
        await events.AddFightAsync(evt.Id,
            new FightInput(red.Id, blue.Id, Discipline.MuayThai, 3, 3, "-72kg", null, false, false));
        var fightId = (await events.GetWithCardAsync(evt.Id))!.Fights[0].Id;
        return (evt.Id, fightId, events);
    }

    [Fact]
    public async Task CardPage_ShowsFightsWithAthletesAndBilling()
    {
        using var scope = factory.Services.CreateScope();
        var (eventId, _, _) = await SeedAsync(scope.ServiceProvider, "Card Página");

        using var client = factory.CreateClient();
        await AuthTestHelper.LoginAsAdminAsync(client);
        var response = await client.GetAsync($"/Admin/Events/Card/{eventId}");
        var html = System.Net.WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        response.EnsureSuccessStatusCode();
        Assert.Contains("Card Página Vermelho", html);
        Assert.Contains("Combate principal", html);
    }

    [Fact]
    public async Task CardPage_UnknownEvent_Returns404()
    {
        using var client = factory.CreateClient();
        await AuthTestHelper.LoginAsAdminAsync(client);

        var response = await client.GetAsync($"/Admin/Events/Card/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task CardPage_CancelFightHandler_CancelsAndRedirectsToCard()
    {
        using var scope = factory.Services.CreateScope();
        var (eventId, fightId, _) = await SeedAsync(scope.ServiceProvider, "Card Cancelar");

        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
        });
        await AuthTestHelper.LoginAsAdminAsync(client);
        var url = $"/Admin/Events/Card/{eventId}";
        var token = await AuthTestHelper.GetAntiforgeryTokenAsync(client, url);

        var response = await client.PostAsync($"{url}?handler=CancelFight&fightId={fightId}",
            new FormUrlEncodedContent(
            [
                new KeyValuePair<string, string>("__RequestVerificationToken", token),
            ]));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        // The whole point of E1: card operations return to the card, not to the event form.
        Assert.Equal(url, response.Headers.Location?.ToString());
        // Fresh scope: the seeding scope's DbContext still tracks the pre-action fight.
        using var verifyScope = factory.Services.CreateScope();
        var verifyEvents = verifyScope.ServiceProvider.GetRequiredService<EventService>();
        var fight = (await verifyEvents.GetWithCardAsync(eventId))!.Fights.Single();
        Assert.Equal(FightStatus.Cancelled, fight.Status);
    }

    [Fact]
    public async Task CardPage_RemoveFightHandler_RemovesAndRedirectsToCard()
    {
        using var scope = factory.Services.CreateScope();
        var (eventId, fightId, _) = await SeedAsync(scope.ServiceProvider, "Card Remover");

        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
        });
        await AuthTestHelper.LoginAsAdminAsync(client);
        var url = $"/Admin/Events/Card/{eventId}";
        var token = await AuthTestHelper.GetAntiforgeryTokenAsync(client, url);

        var response = await client.PostAsync($"{url}?handler=RemoveFight&fightId={fightId}",
            new FormUrlEncodedContent(
            [
                new KeyValuePair<string, string>("__RequestVerificationToken", token),
            ]));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(url, response.Headers.Location?.ToString());
        // Fresh scope: the seeding scope's DbContext still tracks the removed fight.
        using var verifyScope = factory.Services.CreateScope();
        var verifyEvents = verifyScope.ServiceProvider.GetRequiredService<EventService>();
        Assert.Empty((await verifyEvents.GetWithCardAsync(eventId))!.Fights);
    }

    [Fact]
    public async Task CardPage_CancelledEvent_HidesCardMutationActions()
    {
        using var scope = factory.Services.CreateScope();
        var (eventId, _, events) = await SeedAsync(scope.ServiceProvider, "Card Bloqueado");
        await events.CancelAsync(eventId);

        using var client = factory.CreateClient();
        await AuthTestHelper.LoginAsAdminAsync(client);
        var html = System.Net.WebUtility.HtmlDecode(
            await client.GetStringAsync($"/Admin/Events/Card/{eventId}"));

        Assert.DoesNotContain("Adicionar combate", html);
        Assert.DoesNotContain("Remover", html);
        Assert.Contains("não pode ser alterado", html);
    }
}
