namespace RideShare.Application.Abstractions;

public interface IDateTimeProvider
{
    DateTime UtcNow { get; }
}
