using RentalParking.Api.Domain;

namespace RentalParking.Api.Services;

public interface ICurrentUser
{
    Guid UserId { get; }
}

public sealed class HeaderCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public Guid UserId
    {
        get
        {
            var header = accessor.HttpContext?.Request.Headers["X-User-Id"].FirstOrDefault();
            return Guid.TryParse(header, out var id) ? id : DemoIds.UserId;
        }
    }
}
