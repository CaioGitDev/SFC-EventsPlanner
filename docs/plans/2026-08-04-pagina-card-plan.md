# Página própria para o fight card (E1) — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Mover o fight card do fundo do formulário de edição do evento para uma página própria (`/Admin/Events/Card/{eventId}`), de modo a que todas as operações do card aterrem no card e não no topo do formulário.

**Architecture:** Página Razor nova em `Pages/Admin/Events/Card.cshtml(.cs)`, espelhando o padrão da `WeighIns` existente (mesma pasta, rota `{eventId:guid}`). Os 6 handlers de combate migram de `EditModel` para `CardModel`; o `Edit` fica com metadados e transições de estado. Os 10 redirects de operações do card passam a apontar à página nova.

**Tech Stack:** ASP.NET Core 10 Razor Pages, Bootstrap 5, xUnit + `WebApplicationFactory`, EF Core/PostgreSQL (sem alterações de domínio, persistência ou migrations nesta feature).

## Global Constraints

- Código, nomes e testes em **inglês**; todo o texto visível ao utilizador em **português de Portugal**.
- **TDD obrigatório:** teste escrito e visto a falhar antes de qualquer código de produção.
- Nenhuma alteração a entidades, `DbContext`, migrations ou API pública.
- Nenhuma funcionalidade nova: o card, os seus botões e as suas regras migram **sem alterações de comportamento**. Só muda onde vivem e para onde redirecionam.
- `cardLocked` (evento `Completed` ou `Cancelled` não altera o card) mantém-se exatamente com a mesma semântica.
- **Nunca commit direto na `master`.** O trabalho é na branch `fix/e1-pagina-fight-card`.
- Comando de testes: `dotnet test` na raiz. Filtro por classe: `dotnet test --filter "FullyQualifiedName~CardPagesTests"`.
- Antes do PR: `guardiao-ambito`, `revisor-dominio` e `/security-review`.

---

## File Structure

| Ficheiro | Responsabilidade |
|---|---|
| `src/Sfc.Web/Pages/Admin/Events/Card.cshtml` (criar) | Markup do fight card: cabeçalho, ações de topo, tabela de combates |
| `src/Sfc.Web/Pages/Admin/Events/Card.cshtml.cs` (criar) | `CardModel`: GET + 6 handlers de combate |
| `src/Sfc.Web/Pages/Admin/Events/Edit.cshtml` (modificar) | Perde a secção do card; ganha link «Fight card» |
| `src/Sfc.Web/Pages/Admin/Events/Edit.cshtml.cs` (modificar) | Perde os 6 handlers de combate e o helper `FightStatusActionAsync` |
| `src/Sfc.Web/Pages/Admin/Events/Index.cshtml` (modificar) | Botão «Card» por linha |
| `src/Sfc.Web/Pages/Admin/Events/WeighIns.cshtml` (modificar) | «Voltar ao evento» → «Voltar ao card» |
| `src/Sfc.Web/Pages/Admin/Events/Fights/Add.cshtml.cs:97` (modificar) | Redirect → `Card` |
| `src/Sfc.Web/Pages/Admin/Events/Fights/Replace.cshtml.cs:69` (modificar) | Redirect → `Card` |
| `src/Sfc.Web/Pages/Admin/Events/Fights/Result.cshtml.cs:89,105` (modificar) | Redirects → `Card` |
| `tests/Sfc.Web.Tests/Pages/CardPagesTests.cs` (criar) | Cobertura da página nova e dos seus handlers |
| `tests/Sfc.Web.Tests/Pages/EventPagesTests.cs` (modificar) | O teste do card sai do `Edit` |
| `tests/Sfc.Web.Tests/Pages/FightPagesTests.cs` (modificar) | Assertions de `Location` em `Add`/`Replace` + renomear o teste de `Add` |
| `tests/Sfc.Web.Tests/Pages/ResultPagesTests.cs` (modificar) | Assertions de `Location` em `Confirm`/`Delete` |

---

### Task 1: Página `Card` — GET e handlers de combate

Cria a página nova como cópia funcional da secção do card. O `Edit` fica intacto nesta task (as duas versões coexistem), para que a task termine com tudo a passar.

**Files:**
- Create: `src/Sfc.Web/Pages/Admin/Events/Card.cshtml`
- Create: `src/Sfc.Web/Pages/Admin/Events/Card.cshtml.cs`
- Test: `tests/Sfc.Web.Tests/Pages/CardPagesTests.cs`

**Interfaces:**
- Consumes: `EventService.GetWithCardAsync(Guid, CancellationToken)` → `Task<Event?>`; `MoveFightAsync(Guid eventId, Guid fightId, MoveDirection, CancellationToken)`; `RemoveFightAsync(Guid, Guid, CancellationToken)` → `Task<CardOperationResult>`; `CancelFightAsync` / `MarkFightNoContestAsync` / `ReinstateFightAsync(Guid, Guid, CancellationToken)` → `Task<ResultOperationResult>`
- Produces: rota `/Admin/Events/Card/{eventId:guid}` com handlers `MoveUp`, `MoveDown`, `RemoveFight`, `CancelFight`, `NoContestFight`, `ReinstateFight` — usada pelas Tasks 2, 3 e 4.

- [ ] **Step 1: Escrever os testes que falham**

Criar `tests/Sfc.Web.Tests/Pages/CardPagesTests.cs`:

```csharp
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
        var (eventId, fightId, events) = await SeedAsync(scope.ServiceProvider, "Card Cancelar");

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
        var fight = (await events.GetWithCardAsync(eventId))!.Fights.Single();
        Assert.Equal(FightStatus.Cancelled, fight.Status);
    }

    [Fact]
    public async Task CardPage_RemoveFightHandler_RemovesAndRedirectsToCard()
    {
        using var scope = factory.Services.CreateScope();
        var (eventId, fightId, events) = await SeedAsync(scope.ServiceProvider, "Card Remover");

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
        Assert.Empty((await events.GetWithCardAsync(eventId))!.Fights);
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
```

- [ ] **Step 2: Correr os testes e confirmar que falham**

Run: `dotnet test --filter "FullyQualifiedName~CardPagesTests"`
Expected: FAIL — os GETs devolvem 404 porque a rota `/Admin/Events/Card/{eventId}` ainda não existe.

- [ ] **Step 3: Criar o page model**

Criar `src/Sfc.Web/Pages/Admin/Events/Card.cshtml.cs`:

```csharp
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Sfc.Domain.Events;
using Sfc.Web.Services;

namespace Sfc.Web.Pages.Admin.Events;

// The fight card lives on its own page: it is fight-night work, while the event form
// (Edit) is preparation work done weeks earlier. Every card operation redirects back
// here so the operator never scrolls the event form on a phone (friction E1).
public class CardModel(EventService eventService) : PageModel
{
    public Event? Event { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid eventId, CancellationToken ct)
    {
        Event = await eventService.GetWithCardAsync(eventId, ct);
        return Event is null ? NotFound() : Page();
    }

    public async Task<IActionResult> OnPostMoveUpAsync(Guid eventId, Guid fightId, CancellationToken ct)
    {
        await eventService.MoveFightAsync(eventId, fightId, MoveDirection.Up, ct);
        return RedirectToPage(new { eventId });
    }

    public async Task<IActionResult> OnPostMoveDownAsync(Guid eventId, Guid fightId, CancellationToken ct)
    {
        await eventService.MoveFightAsync(eventId, fightId, MoveDirection.Down, ct);
        return RedirectToPage(new { eventId });
    }

    public async Task<IActionResult> OnPostRemoveFightAsync(Guid eventId, Guid fightId, CancellationToken ct)
    {
        var result = await eventService.RemoveFightAsync(eventId, fightId, ct);
        if (result == CardOperationResult.HasResult)
            TempData["Error"] = "Este combate tem resultado — apague primeiro o resultado para reverter os records.";
        else
            TempData["Success"] = result == CardOperationResult.Success ? "Combate removido." : null;
        return RedirectToPage(new { eventId });
    }

    public Task<IActionResult> OnPostCancelFightAsync(Guid eventId, Guid fightId, CancellationToken ct)
        => FightStatusActionAsync(eventId, () => eventService.CancelFightAsync(eventId, fightId, ct), "Combate cancelado.");

    public Task<IActionResult> OnPostNoContestFightAsync(Guid eventId, Guid fightId, CancellationToken ct)
        => FightStatusActionAsync(eventId, () => eventService.MarkFightNoContestAsync(eventId, fightId, ct), "Combate marcado como no contest.");

    public Task<IActionResult> OnPostReinstateFightAsync(Guid eventId, Guid fightId, CancellationToken ct)
        => FightStatusActionAsync(eventId, () => eventService.ReinstateFightAsync(eventId, fightId, ct), "Combate reativado.");

    private async Task<IActionResult> FightStatusActionAsync(Guid eventId,
        Func<Task<ResultOperationResult>> action, string successMessage)
    {
        var result = await action();
        switch (result)
        {
            case ResultOperationResult.EventNotFound:
            case ResultOperationResult.FightNotFound:
                return NotFound();
            case ResultOperationResult.Success:
                TempData["Success"] = successMessage;
                break;
            default:
                TempData["Error"] = "Não foi possível alterar o estado do combate.";
                break;
        }

        return RedirectToPage(new { eventId });
    }
}
```

- [ ] **Step 4: Criar o markup**

Criar `src/Sfc.Web/Pages/Admin/Events/Card.cshtml` (tabela migrada de `Edit.cshtml:122-248` sem alterações de conteúdo):

```razor
@* src/Sfc.Web/Pages/Admin/Events/Card.cshtml *@
@page "{eventId:guid}"
@using Sfc.Domain.Events
@using Sfc.Web.Services
@model Sfc.Web.Pages.Admin.Events.CardModel
@{
    ViewData["Title"] = "Fight card";
    var evt = Model.Event!;
    var cardLocked = evt.Status is EventStatus.Completed or EventStatus.Cancelled;
}
<div class="d-flex justify-content-between align-items-center mb-1">
    <h1 class="h3 mb-0">Fight card</h1>
    <a asp-page="Edit" asp-route-id="@evt.Id" class="btn btn-link">Editar evento</a>
</div>
<p class="text-muted mb-3">
    @evt.Name — @evt.Date.ToString("dd/MM/yyyy HH:mm")
    <span class="badge @(evt.Status switch
    {
        EventStatus.Published => "text-bg-success",
        EventStatus.Completed => "text-bg-secondary",
        EventStatus.Cancelled => "text-bg-danger",
        _ => "text-bg-warning",
    })">@evt.Status.ToDisplay()</span>
</p>

<div class="d-flex justify-content-end mb-3">
    <div>
        @if (evt.Fights.Count > 0)
        {
            <a asp-page="WeighIns" asp-route-eventId="@evt.Id" class="btn btn-outline-primary btn-sm">Pesagem</a>
        }
        @if (!cardLocked)
        {
            <a asp-page="Fights/Add" asp-route-eventId="@evt.Id" class="btn btn-primary btn-sm">Adicionar combate</a>
        }
    </div>
</div>
@if (cardLocked)
{
    <p class="text-muted">O card de um evento concluído ou cancelado não pode ser alterado.</p>
}
@if (evt.Fights.Count == 0)
{
    <p class="text-muted">Sem combates no card. O combate 1 abre a noite; o último é o combate principal.</p>
}
else
{
    <div class="table-responsive">
        <table class="table table-hover align-middle">
            <thead>
                <tr>
                    <th>#</th>
                    <th>Combate</th>
                    <th class="d-none d-md-table-cell">Disciplina</th>
                    <th class="d-none d-md-table-cell">Formato</th>
                    <th class="d-none d-md-table-cell">Peso</th>
                    <th>Billing</th>
                    <th></th>
                </tr>
            </thead>
            <tbody>
            @foreach (var fight in evt.Fights)
            {
                <tr>
                    <td>@fight.Order</td>
                    <td>
                        @fight.RedCornerAthlete?.FirstName @fight.RedCornerAthlete?.LastName
                        <span class="text-muted">vs</span>
                        @fight.BlueCornerAthlete?.FirstName @fight.BlueCornerAthlete?.LastName
                        @if (fight.IsTitleFight)
                        {
                            <span class="badge text-bg-warning">Título</span>
                        }
                        @if (fight.IsAmateur)
                        {
                            <span class="badge text-bg-info">Amador</span>
                        }
                        @if (fight.Status == FightStatus.Cancelled)
                        {
                            <span class="badge text-bg-danger">Cancelado</span>
                        }
                        else if (fight.Status == FightStatus.NoContest && fight.Result is null)
                        {
                            <span class="badge text-bg-secondary">No contest</span>
                        }
                        @if (fight.ResultSummary() is string summary)
                        {
                            <div class="small text-success-emphasis fw-semibold">@summary</div>
                        }
                    </td>
                    <td class="d-none d-md-table-cell">@fight.Discipline.ToDisplay()</td>
                    <td class="d-none d-md-table-cell">@fight.Rounds×@(fight.RoundDurationMinutes)min</td>
                    <td class="d-none d-md-table-cell">
                        @(fight.WeightClass ?? $"{fight.CatchweightKg}kg (combinado)")
                    </td>
                    <td>
                        <span class="badge @(fight.Billing switch
                        {
                            FightBilling.Main => "text-bg-danger",
                            FightBilling.CoMain => "text-bg-primary",
                            _ => "text-bg-secondary",
                        })">@fight.Billing.ToDisplay()</span>
                    </td>
                    <td class="text-end text-nowrap">
                        @if (fight.Status == FightStatus.Scheduled || fight.Result is not null)
                        {
                            <a asp-page="Fights/Result" asp-route-eventId="@evt.Id" asp-route-fightId="@fight.Id"
                               class="btn btn-sm btn-success">Resultado</a>
                        }
                        @if (fight.Status == FightStatus.Scheduled)
                        {
                            <form method="post" asp-page-handler="NoContestFight" asp-route-fightId="@fight.Id"
                                  class="d-inline" onsubmit="return confirm('Marcar este combate como no contest?')">
                                <button type="submit" class="btn btn-sm btn-outline-secondary">No contest</button>
                            </form>
                            <form method="post" asp-page-handler="CancelFight" asp-route-fightId="@fight.Id"
                                  class="d-inline" onsubmit="return confirm('Cancelar este combate?')">
                                <button type="submit" class="btn btn-sm btn-outline-danger">Cancelar</button>
                            </form>
                        }
                        @if (fight.Result is null && fight.Status is FightStatus.Cancelled or FightStatus.NoContest)
                        {
                            <form method="post" asp-page-handler="ReinstateFight" asp-route-fightId="@fight.Id" class="d-inline">
                                <button type="submit" class="btn btn-sm btn-outline-success">Reativar</button>
                            </form>
                        }
                        @if (!cardLocked)
                        {
                            <form method="post" asp-page-handler="MoveUp" asp-route-fightId="@fight.Id" class="d-inline">
                                <button type="submit" class="btn btn-sm btn-outline-secondary" title="Mover para cima">↑</button>
                            </form>
                            <form method="post" asp-page-handler="MoveDown" asp-route-fightId="@fight.Id" class="d-inline">
                                <button type="submit" class="btn btn-sm btn-outline-secondary" title="Mover para baixo">↓</button>
                            </form>
                            @if (fight.Status == FightStatus.Scheduled)
                            {
                                <a asp-page="Fights/Replace" asp-route-eventId="@evt.Id" asp-route-fightId="@fight.Id"
                                   class="btn btn-sm btn-outline-primary">Substituir</a>
                            }
                            <form method="post" asp-page-handler="RemoveFight" asp-route-fightId="@fight.Id"
                                  class="d-inline" onsubmit="return confirm('Remover este combate do card?')">
                                <button type="submit" class="btn btn-sm btn-outline-danger">Remover</button>
                            </form>
                        }
                    </td>
                </tr>
            }
            </tbody>
        </table>
    </div>
}
```

- [ ] **Step 5: Correr os testes e confirmar que passam**

Run: `dotnet test --filter "FullyQualifiedName~CardPagesTests"`
Expected: PASS — 5 testes.

- [ ] **Step 6: Correr a suite completa**

Run: `dotnet test`
Expected: PASS — nada regrediu (o `Edit` ainda está intacto).

- [ ] **Step 7: Commit**

```bash
git add src/Sfc.Web/Pages/Admin/Events/Card.cshtml src/Sfc.Web/Pages/Admin/Events/Card.cshtml.cs tests/Sfc.Web.Tests/Pages/CardPagesTests.cs
git commit -m "Add dedicated fight card page with its six fight handlers"
```

---

### Task 2: Redirecionar as operações de combate para o `Card`

Religa `Add`, `Replace` e os dois handlers de `Result` para a página nova, e acrescenta as assertions de `Location` que hoje não existem em lado nenhum.

**Files:**
- Modify: `src/Sfc.Web/Pages/Admin/Events/Fights/Add.cshtml.cs:97`
- Modify: `src/Sfc.Web/Pages/Admin/Events/Fights/Replace.cshtml.cs:69`
- Modify: `src/Sfc.Web/Pages/Admin/Events/Fights/Result.cshtml.cs:89` e `:105`
- Modify: `src/Sfc.Web/Pages/Admin/Events/WeighIns.cshtml:12`
- Test: `tests/Sfc.Web.Tests/Pages/FightPagesTests.cs`, `tests/Sfc.Web.Tests/Pages/ResultPagesTests.cs`

**Interfaces:**
- Consumes: rota `/Admin/Events/Card/{eventId}` da Task 1.
- Produces: nada de novo; altera destinos de redirect existentes.

- [ ] **Step 1: Reforçar os testes existentes com assertions de `Location`**

Quatro testes já fazem estes POSTs e já asseveram `HttpStatusCode.Redirect` — falta-lhes apenas dizer **para onde**. Reforçá-los é mais DRY do que criar testes quase-duplicados, e é o que fixa o E1 contra regressões.

Em `tests/Sfc.Web.Tests/Pages/FightPagesTests.cs`:

1. Renomear `AddFight_PostsFormCreatesFightAndRedirectsToEdit` (linha 19) para `AddFight_PostsFormCreatesFightAndRedirectsToCard` — o nome antigo passa a mentir depois desta task.
2. Nesse teste, imediatamente a seguir a `Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);`, acrescentar:

```csharp
        // Card operations must return to the card, never to the event form (E1).
        Assert.Equal($"/Admin/Events/Card/{evt.Id}", response.Headers.Location?.ToString());
```

3. Em `Replace_PostsFormAndSwapsAthlete` (linha 98), acrescentar a mesma assertion a seguir à verificação de `Redirect` (a variável do evento nesse teste chama-se `evt`; confirmar ao editar).

Em `tests/Sfc.Web.Tests/Pages/ResultPagesTests.cs`, acrescentar a seguir ao `Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);` de **ambos** `ResultPage_ConfirmRecordsResultAndUpdatesRecords` e `ResultPage_DeleteRevertsRecords`:

```csharp
        Assert.Equal($"/Admin/Events/Card/{eventId}", response.Headers.Location?.ToString());
```

Nota: nestes dois testes o identificador do evento é a variável `eventId` devolvida por `SeedAsync`; no teste de `Add` é `evt.Id`. Os campos do formulário de resultado são **planos** (`Outcome`, `Method`, `Round`), não `Form.*` — não é preciso mexer-lhes, apenas acrescentar a assertion.

- [ ] **Step 2: Correr os testes e confirmar que falham**

Run: `dotnet test --filter "FullyQualifiedName~FightPagesTests|FullyQualifiedName~ResultPagesTests"`
Expected: FAIL nos 4 testes — `Location` é `/Admin/Events/Edit/{id}`, esperado `/Admin/Events/Card/{id}`.

- [ ] **Step 3: Religar os redirects**

Em `src/Sfc.Web/Pages/Admin/Events/Fights/Add.cshtml.cs`, linha 97:

```csharp
                return RedirectToPage("/Admin/Events/Card", new { eventId });
```

Em `src/Sfc.Web/Pages/Admin/Events/Fights/Replace.cshtml.cs`, linha 69:

```csharp
                return RedirectToPage("/Admin/Events/Card", new { eventId });
```

Em `src/Sfc.Web/Pages/Admin/Events/Fights/Result.cshtml.cs`, linhas 89 e 105 (as duas ficam iguais):

```csharp
        return RedirectToPage("/Admin/Events/Card", new { eventId });
```

Em `src/Sfc.Web/Pages/Admin/Events/WeighIns.cshtml`, linha 12 — a pesagem volta ao card, fechando o ciclo operacional:

```razor
    <a asp-page="Card" asp-route-eventId="@evt.Id" class="btn btn-link">Voltar ao card</a>
```

- [ ] **Step 4: Correr os testes e confirmar que passam**

Run: `dotnet test --filter "FullyQualifiedName~FightPagesTests|FullyQualifiedName~ResultPagesTests"`
Expected: PASS.

- [ ] **Step 5: Correr a suite completa**

Run: `dotnet test`
Expected: PASS.

- [ ] **Step 6: Commit**

```bash
git add src/Sfc.Web/Pages/Admin/Events tests/Sfc.Web.Tests/Pages
git commit -m "Point fight operations at the card page instead of the event form"
```

---

### Task 3: Retirar o card do `Edit`

Com a página nova a funcionar e todos os redirects religados, o `Edit` perde a secção do card e os handlers duplicados.

**Files:**
- Modify: `src/Sfc.Web/Pages/Admin/Events/Edit.cshtml` (remover linhas 122-248, acrescentar link)
- Modify: `src/Sfc.Web/Pages/Admin/Events/Edit.cshtml.cs` (remover 6 handlers + `FightStatusActionAsync`)
- Test: `tests/Sfc.Web.Tests/Pages/EventPagesTests.cs`

**Interfaces:**
- Consumes: rota `Card` da Task 1.
- Produces: `EditModel` sem handlers de combate — mantém `OnGetAsync`, `OnPostAsync`, `OnPostPublishAsync`, `OnPostUnpublishAsync`, `OnPostCompleteAsync`, `OnPostCancelAsync`, `TransitionAsync`, `ReloadAsync`, `PopulateFormFrom`.

- [ ] **Step 1: Mover o teste do card para fora do `Edit`**

Em `tests/Sfc.Web.Tests/Pages/EventPagesTests.cs`, **apagar** o teste `Edit_ShowsFightCardWithBillingAndAthletes` (linhas 70-98) — a cobertura equivalente já vive em `CardPagesTests.CardPage_ShowsFightsWithAthletesAndBilling` (Task 1).

Acrescentar no lugar dele um teste que fixa a nova responsabilidade do `Edit`:

```csharp
    [Fact]
    public async Task Edit_LinksToCardPageAndOmitsFightTable()
    {
        using var scope = factory.Services.CreateScope();
        var events = scope.ServiceProvider.GetRequiredService<EventService>();
        var athletes = scope.ServiceProvider.GetRequiredService<AthleteService>();
        var red = await athletes.CreateAsync(new AthleteInput("Sem", "Card", null,
            new DateOnly(2000, 1, 1), "Portugal", Sfc.Domain.Athletes.Discipline.MuayThai,
            Sfc.Domain.Athletes.AthleteStatus.Professional, null, null, null, null, null,
            false, null, null), (0, 0, 0, 0), null);
        var blue = await athletes.CreateAsync(new AthleteInput("Sem", "Tabela", null,
            new DateOnly(2000, 1, 1), "Portugal", Sfc.Domain.Athletes.Discipline.MuayThai,
            Sfc.Domain.Athletes.AthleteStatus.Professional, null, null, null, null, null,
            false, null, null), (0, 0, 0, 0), null);
        var evt = await events.CreateAsync(new EventInput("Evento Sem Card No Edit", null,
            new DateTime(2026, 12, 21, 20, 0, 0), null, null, null, null, null), null, null);
        await events.AddFightAsync(evt.Id,
            new FightInput(red.Id, blue.Id, Sfc.Domain.Athletes.Discipline.MuayThai,
                3, 3, "-72kg", null, false, false));

        using var client = factory.CreateClient();
        await AuthTestHelper.LoginAsAdminAsync(client);
        var html = System.Net.WebUtility.HtmlDecode(
            await client.GetStringAsync($"/Admin/Events/Edit/{evt.Id}"));

        Assert.Contains($"/Admin/Events/Card/{evt.Id}", html);
        // The fight table moved out: the event form is preparation work only (E1).
        Assert.DoesNotContain("Sem Card", html);
    }
```

- [ ] **Step 2: Correr o teste e confirmar que falha**

Run: `dotnet test --filter "FullyQualifiedName~Edit_LinksToCardPageAndOmitsFightTable"`
Expected: FAIL — o `Edit` ainda mostra a tabela, por isso `Assert.DoesNotContain("Sem Card", html)` falha.

- [ ] **Step 3: Remover a secção do card do markup**

Em `src/Sfc.Web/Pages/Admin/Events/Edit.cshtml`, apagar tudo da linha 122 até ao fim do ficheiro (linha 248) — desde `<div class="d-flex justify-content-between align-items-center mb-3">` que contém `<h2 class="h4 mb-0">Fight card</h2>` até à `}` final que fecha o `else` da tabela.

No lugar, acrescentar o link para a página nova:

```razor
<div class="mb-4">
    <a asp-page="Card" asp-route-eventId="@evt.Id" class="btn btn-outline-primary">Fight card</a>
</div>
```

Nota: a variável `cardLocked` no bloco `@{ }` do topo (linha 10) deixa de ser usada — apagar essa linha também.

- [ ] **Step 4: Remover os handlers do page model**

Em `src/Sfc.Web/Pages/Admin/Events/Edit.cshtml.cs`, apagar:
- `OnPostMoveUpAsync` (linhas 72-76)
- `OnPostMoveDownAsync` (linhas 78-82)
- `OnPostRemoveFightAsync` (linhas 84-92)
- `OnPostCancelFightAsync` (linhas 94-95)
- `OnPostNoContestFightAsync` (linhas 97-98)
- `OnPostReinstateFightAsync` (linhas 100-101)
- `FightStatusActionAsync` (linhas 103-121)

Manter tudo o resto. Se o `using Sfc.Domain.Events;` ficar sem uso após as remoções, o compilador não se queixa (não é erro), mas remova-o se o `Event` deixar de ser referenciado — verifique antes: a propriedade `public Event? Event` continua a usá-lo, por isso o `using` **fica**.

- [ ] **Step 5: Correr os testes e confirmar que passam**

Run: `dotnet test --filter "FullyQualifiedName~EventPagesTests"`
Expected: PASS.

- [ ] **Step 6: Correr a suite completa**

Run: `dotnet test`
Expected: PASS.

- [ ] **Step 7: Commit**

```bash
git add src/Sfc.Web/Pages/Admin/Events/Edit.cshtml src/Sfc.Web/Pages/Admin/Events/Edit.cshtml.cs tests/Sfc.Web.Tests/Pages/EventPagesTests.cs
git commit -m "Remove fight card section and handlers from the event edit page"
```

---

### Task 4: Botão «Card» na lista de eventos

O atalho de 1 toque desde a lista — o caminho da noite do evento.

**Files:**
- Modify: `src/Sfc.Web/Pages/Admin/Events/Index.cshtml:65-68`
- Test: `tests/Sfc.Web.Tests/Pages/EventPagesTests.cs`

**Interfaces:**
- Consumes: rota `Card` da Task 1.
- Produces: nada.

- [ ] **Step 1: Escrever o teste que falha**

Em `tests/Sfc.Web.Tests/Pages/EventPagesTests.cs`, acrescentar no fim da classe:

```csharp
    [Fact]
    public async Task Index_LinksDirectlyToCardPage()
    {
        using var scope = factory.Services.CreateScope();
        var events = scope.ServiceProvider.GetRequiredService<EventService>();
        var evt = await events.CreateAsync(new EventInput("Evento Atalho Card", null,
            new DateTime(2026, 12, 22, 20, 0, 0), null, "Porto", null, null, null), null, null);

        using var client = factory.CreateClient();
        await AuthTestHelper.LoginAsAdminAsync(client);
        var html = System.Net.WebUtility.HtmlDecode(await client.GetStringAsync("/Admin/Events"));

        // One tap from the list to the card on fight night (E1).
        Assert.Contains($"/Admin/Events/Card/{evt.Id}", html);
    }
```

- [ ] **Step 2: Correr o teste e confirmar que falha**

Run: `dotnet test --filter "FullyQualifiedName~Index_LinksDirectlyToCardPage"`
Expected: FAIL — a lista só tem links de `Edit` e `Delete`.

- [ ] **Step 3: Acrescentar o botão**

Em `src/Sfc.Web/Pages/Admin/Events/Index.cshtml`, substituir a célula de ações (linhas 65-68):

```razor
                    <td class="text-end text-nowrap">
                        <a asp-page="Card" asp-route-eventId="@evt.Id" class="btn btn-sm btn-outline-primary">Card</a>
                        <a asp-page="Edit" asp-route-id="@evt.Id" class="btn btn-sm btn-outline-secondary">Editar</a>
                        <a asp-page="Delete" asp-route-id="@evt.Id" class="btn btn-sm btn-outline-danger">Apagar</a>
                    </td>
```

- [ ] **Step 4: Correr o teste e confirmar que passa**

Run: `dotnet test --filter "FullyQualifiedName~Index_LinksDirectlyToCardPage"`
Expected: PASS.

- [ ] **Step 5: Correr a suite completa**

Run: `dotnet test`
Expected: PASS — todos os testes de domínio e web.

- [ ] **Step 6: Commit**

```bash
git add src/Sfc.Web/Pages/Admin/Events/Index.cshtml tests/Sfc.Web.Tests/Pages/EventPagesTests.cs
git commit -m "Add direct card link to the events list"
```

---

### Task 5: Verificação e fecho

**Files:**
- Modify: `docs/plans/2026-07-21-friccoes-evento-piloto.md` (marcar E1)

- [ ] **Step 1: Smoke manual a 375×812**

Arrancar a app e percorrer o caminho da noite de evento: lista → «Card» → registar um resultado → confirmar que se regressa ao card sem rolar; usar ↑/↓ e confirmar o mesmo; entrar em «Pesagem» e confirmar que «Voltar ao card» volta ao card.

**Nota:** nesta máquina os screenshots do Browser pane falham por timeout — verificar por texto/JS (ver a memória `browser-pane-screenshot-timeout`), e parar o dev server antes de qualquer `dotnet build`.

- [ ] **Step 2: Marcar a fricção como corrigida**

Em `docs/plans/2026-07-21-friccoes-evento-piloto.md`, na linha do E1, substituir a classificação por:

```
✅ **CORRIGIDO.** O fight card passou para `Admin/Events/Card/{eventId}`, com botão «Card» na lista de eventos (1 toque) e todas as operações do card a redirecionar para lá. Coberto por `CardPagesTests` + assertions de `Location` em `FightPagesTests`/`ResultPagesTests`.
```

- [ ] **Step 3: Correr os gates**

Correr o agent `guardiao-ambito` e o agent `revisor-dominio` sobre o diff da branch, e a seguir `/security-review`. Os três têm de aprovar antes do PR (regra 6 do CLAUDE.md).

- [ ] **Step 4: Commit e PR**

```bash
git add docs/plans/2026-07-21-friccoes-evento-piloto.md
git commit -m "Mark friction E1 as fixed"
git push -u origin fix/e1-pagina-fight-card
```

Abrir o PR contra a `master` com o resumo das 4 tasks e os vereditos dos gates. Aguardar CI verde antes do merge; o merge é sempre squash e só com o ok do Caio.
