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
