using Barkfest.Domain.Exceptions;
using Barkfest.Domain.ValueObjects;

namespace Barkfest.Domain.Entities;

public class Owner
{
    public const int DisplayNameMaxLength = 25;
    public const int FirstNameMaxLength = 50;
    public const int LastNameMaxLength = 100;

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public string Username { get; private set; } = string.Empty;
    public string? DisplayName { get; private set; }
    // Normalized form of DisplayName (spaces stripped, lowercased) used to enforce
    // case-insensitive, space-insensitive uniqueness via a filtered unique index.
    // Always kept in lockstep with DisplayName by SetDisplayName - never set directly.
    public string? DisplayNameNormalized { get; private set; }
    public string FirstName { get; private set; } = string.Empty;
    public string LastName { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public string? PhoneNumber { get; private set; }
    public string PasswordHash { get; private set; } = string.Empty;
    public bool IsEmailVerified { get; private set; } = false;
    public string? VerificationToken { get; private set; }
    public bool IsActive { get; private set; } = true;
    public bool IsVisible { get; private set; } = true;
    public ProfileImage? ProfileImage { get; private set; }
    public IReadOnlyCollection<Pet> Pets => _pets.AsReadOnly();
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;

    private readonly List<Pet> _pets = [];

    private Owner() { }

    public void SetUsername(string username)
    {
        if (string.IsNullOrWhiteSpace(username))
            throw new DomainException("Username is required.");

        var trimmed = username.Trim();

        if (trimmed.Length > AccountConstraints.UsernameMaxLength)
            throw new DomainException($"Username cannot exceed {AccountConstraints.UsernameMaxLength} characters.");

        Username = trimmed;
    }

    public void SetDisplayName(string? displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName))
        {
            DisplayName = null;
            DisplayNameNormalized = null;
            return;
        }

        if (displayName.Trim().Length > DisplayNameMaxLength)
            throw new DomainException($"Display name cannot exceed {DisplayNameMaxLength} characters.");

        DisplayName = displayName.Trim();
        DisplayNameNormalized = Normalize(DisplayName);
    }

    // The single source of truth for display-name normalization. Must match the value
    // callers compute before IsDisplayNameAvailableAsync (see CheckDisplayNameQuery).
    public static string Normalize(string displayName) =>
        displayName.Replace(" ", string.Empty).ToLowerInvariant();

    public void SetFirstName(string firstName)
    {
        if (string.IsNullOrWhiteSpace(firstName))
            throw new DomainException("First name is required.");

        if (firstName.Trim().Length > FirstNameMaxLength)
            throw new DomainException($"First name cannot exceed {FirstNameMaxLength} characters.");

        FirstName = firstName.Trim();
    }

    public void SetLastName(string lastName)
    {
        if (string.IsNullOrWhiteSpace(lastName))
            throw new DomainException("Last name is required.");

        if (lastName.Trim().Length > LastNameMaxLength)
            throw new DomainException($"Last name cannot exceed {LastNameMaxLength} characters.");

        LastName = lastName.Trim();
    }

    public void SetEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
            throw new DomainException("Email is required.");

        var trimmed = email.Trim().ToLowerInvariant();

        if (trimmed.Length > AccountConstraints.EmailMaxLength)
            throw new DomainException($"Email cannot exceed {AccountConstraints.EmailMaxLength} characters.");

        if (trimmed.Contains(' '))
            throw new DomainException("Email must be a valid email address.");

        var atIndex = trimmed.IndexOf('@');
        if (atIndex <= 0)
            throw new DomainException("Email must be a valid email address.");

        var domain = trimmed[(atIndex + 1)..];
        if (string.IsNullOrEmpty(domain))
            throw new DomainException("Email must be a valid email address.");

        var dotIndex = domain.LastIndexOf('.');
        if (dotIndex <= 0 || dotIndex == domain.Length - 1)
            throw new DomainException("Email must be a valid email address.");

        Email = trimmed;
    }

    public void SetPhoneNumber(string? phoneNumber)
    {
        if (string.IsNullOrWhiteSpace(phoneNumber))
        {
            PhoneNumber = null;
            return;
        }

        var trimmed = phoneNumber.Trim();

        if (trimmed.Length > E164PhoneNumber.MaxLength)
            throw new DomainException($"Phone number cannot exceed {E164PhoneNumber.MaxLength} characters.");

        if (!E164PhoneNumber.IsValid(trimmed))
            throw new DomainException("Phone number must be in E.164 format (e.g. +15555555555).");

        PhoneNumber = trimmed;
    }

    public void SetPasswordHash(string hash)
    {
        if (string.IsNullOrWhiteSpace(hash))
            throw new DomainException("Password hash is required.");

        PasswordHash = hash;
    }

    public void SetVerificationToken(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
            throw new DomainException("Verification token is required.");

        VerificationToken = token.Trim();
    }

    public void MarkEmailVerified()
    {
        IsEmailVerified = true;
        VerificationToken = null;
    }

    public static Owner Create(
        string username,
        string firstName,
        string lastName,
        string email,
        string passwordHash,
        string? phoneNumber = null)
    {
        var owner = new Owner();
        owner.SetUsername(username);
        owner.SetFirstName(firstName);
        owner.SetLastName(lastName);
        owner.SetEmail(email);
        owner.SetPasswordHash(passwordHash);
        owner.SetPhoneNumber(phoneNumber);
        return owner;
    }

    public void SetIsActive(bool isActive) => IsActive = isActive;

    public void SetIsVisible(bool isVisible) => IsVisible = isVisible;

    public void SetProfileImage(string blobName, string contentType) =>
        ProfileImage = ProfileImage.Create(blobName, contentType);

    public void RemoveProfileImage() =>
        ProfileImage = null;
}
