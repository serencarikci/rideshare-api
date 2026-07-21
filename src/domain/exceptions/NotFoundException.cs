namespace RideShare.Domain.Exceptions;

public sealed class NotFoundException : DomainException
{
    public NotFoundException(string message)
        : base(message)
    {
    }

    public static NotFoundException ForEntity(string entityName, object id) =>
        new($"{entityName} with id '{id}' was not found.");
}
