using Microsoft.AspNetCore.Mvc;
using RentalParking.Api.Contracts;
using RentalParking.Api.Services;

namespace RentalParking.Api.Controllers;

[ApiController]
[Route("api/reviews")]
public sealed class ReviewsController(EndRentalService endRentalService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ReviewListItem>>> List(CancellationToken cancellationToken) =>
        Ok(await endRentalService.ListReviewsAsync(cancellationToken));

    [HttpPost("{reviewId:guid}/resolve")]
    public async Task<ActionResult<ReviewResolveResponse>> Resolve(
        Guid reviewId,
        [FromBody] ResolveReviewRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await endRentalService.ResolveReviewAsync(reviewId, request, cancellationToken);
            return Ok(result);
        }
        catch (EndRentalException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }
}
