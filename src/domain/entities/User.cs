using RideShare.Domain.Exceptions;

namespace RideShare.Domain.Entities;

public class User
{
    public Guid Id { get; private set; }
    public string FirstName { get; private set; } = string.Empty;
    public string LastName { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public DateTime CreatedAtUtc { get; private set; }

    private User()
    {
    }

    public static User Create(string firstName, string lastName, string email, string passwordHash, DateTime createdAtUtc)
    {
        if (string.IsNullOrWhiteSpace(firstName))
        {
            throw new ValidationException("First name is required.");
        }

        if (string.IsNullOrWhiteSpace(lastName))
        {
            throw new ValidationException("Last name is required.");
        }

        if (string.IsNullOrWhiteSpace(email))
        {
            throw new ValidationException("Email is required.");
        }

        if (string.IsNullOrWhiteSpace(passwordHash))
        {
            throw new ValidationException("Password hash is required.");
        }

        return new User
        {
            Id = Guid.NewGuid(),
            FirstName = firstName.Trim(),
            LastName = lastName.Trim(),
            Email = email.Trim().ToLowerInvariant(),
            PasswordHash = passwordHash,
            CreatedAtUtc = createdAtUtc
        };
    }

    public static User CreateWithId(
        Guid id,
        string firstName,
        string lastName,
        string email,
        string passwordHash,
        DateTime createdAtUtc)
    {
        var user = Create(firstName, lastName, email, passwordHash, createdAtUtc);
        user.Id = id;
        return user;
    }

    public void SetPasswordHash(string passwordHash)
    {
        if (string.IsNullOrWhiteSpace(passwordHash))
        {
            throw new ValidationException("Password hash is required.");
        }

        PasswordHash = passwordHash;
    }
}
