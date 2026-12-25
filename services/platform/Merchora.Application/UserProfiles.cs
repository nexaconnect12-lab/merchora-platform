namespace Merchora.Application;

public sealed record UserProfileView(Guid Id, DateTimeOffset CreatedAt);

public interface IUserProfiles
{
    Task<UserProfileView?> FindAsync(IdentityKey identity, CancellationToken ct);
    Task<UserProfileView> ProvisionAsync(IdentityKey identity, CancellationToken ct);
}
