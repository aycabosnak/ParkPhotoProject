using Microsoft.AspNetCore.Mvc;
using RentalParking.Api.Contracts;
using RentalParking.Api.Services;

namespace RentalParking.Api.Controllers;

[ApiController]
[Route("api/rentals")]
public sealed class RentalsController(EndRentalService endRentalService, ICurrentUser currentUser) : ControllerBase
{
    [HttpGet("active")]
    public async Task<ActionResult<ActiveRentalResponse>> GetActive(CancellationToken cancellationToken)
    {
        var rental = await endRentalService.GetActiveAsync(currentUser.UserId, cancellationToken);
        return rental is null ? NotFound(new { message = "Aktif kiralama yok." }) : Ok(rental);
    }

    [HttpPost("{rentalId:guid}/end/session")]
    public async Task<ActionResult<EndSessionResponse>> StartSession(Guid rentalId, CancellationToken cancellationToken)
    {
        try
        {
            var session = await endRentalService.StartSessionAsync(rentalId, currentUser.UserId, cancellationToken);
            return Ok(session);
        }
        catch (EndRentalException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    [HttpPost("{rentalId:guid}/end/inspect")]
    [RequestSizeLimit(10_485_760)]
    [Consumes("multipart/form-data")]
    public async Task<ActionResult<InspectResponse>> Inspect(
        Guid rentalId,
        [FromForm] InspectForm form,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await endRentalService.InspectAsync(rentalId, currentUser.UserId, form, cancellationToken);
            return Ok(result);
        }
        catch (EndRentalException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    [HttpPost("{rentalId:guid}/end/review")]
    public async Task<ActionResult<ReviewSubmitResponse>> SubmitReview(Guid rentalId, CancellationToken cancellationToken)
    {
        try
        {
            var result = await endRentalService.SubmitForReviewAsync(rentalId, currentUser.UserId, cancellationToken);
            return Ok(result);
        }
        catch (EndRentalException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }
}
