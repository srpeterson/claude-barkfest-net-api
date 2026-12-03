using Barkfest.Domain.Enums;
using Barkfest.Domain.Exceptions;

namespace Barkfest.Domain.Entities;

public class Pet
{
    public const int NameMaxLength = 75;
    public const int MaxImages = 6;

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid OwnerId { get; private set; }
    // internal set (not private) so test builders can populate the navigation the way EF
    // would on an Include(p => p.Owner). EF still materialises it; Application/Persistence
    // cannot set it (separate assemblies). The meaningful invariant is OwnerId, set by Create().
    public Owner Owner { get; internal set; } = null!;
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public DateOnly? DateOfBirth { get; private set; }
    public PetType PetType { get; private set; } = null!;
    public int BreedValue { get; private set; }
    public string BreedName => Breed.NameFor(PetType, BreedValue);
    public int Likes { get; private set; }
    public IReadOnlyCollection<PetImage> Images => _images.AsReadOnly();
    public PetImage? FeaturedImage => _images.FirstOrDefault(i => i.IsFeaturedImage);
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;

    public int? Age => DateOfBirth.HasValue ? CalculateAge(DateOfBirth.Value) : null;

    private readonly List<PetImage> _images = [];

    private Pet() { }

    public static Pet Create(
        Guid ownerId,
        string name,
        PetType petType,
        int breedValue,
        string? description = null,
        DateOnly? dateOfBirth = null)
    {
        var pet = new Pet { OwnerId = ownerId };
        pet.Update(name, description, dateOfBirth, petType, breedValue);
        return pet;
    }

    // Replaces every editable field at once. All values are validated before any is
    // assigned, so a rejected update leaves the pet unchanged.
    public void Update(
        string name,
        string? description,
        DateOnly? dateOfBirth,
        PetType petType,
        int breedValue)
    {
        var validName = ValidName(name);
        var validDateOfBirth = ValidDateOfBirth(dateOfBirth);
        SetTypeAndBreed(petType, breedValue); // last check - validates both before assigning either

        Name = validName;
        SetDescription(description);
        DateOfBirth = validDateOfBirth;
    }

    internal void SetName(string name) => Name = ValidName(name);

    internal void SetDescription(string? description) =>
        Description = description?.Trim();

    internal void SetDateOfBirth(DateOnly? dateOfBirth) =>
        DateOfBirth = ValidDateOfBirth(dateOfBirth);

    // Type and breed are only meaningful as a pair, so they are always set together.
    internal void SetTypeAndBreed(PetType petType, int breedValue)
    {
        if (petType is null)
            throw new DomainException("Pet type is required.");

        if (!Breed.IsValid(petType, breedValue))
            throw new DomainException($"Invalid {petType.Name.ToLowerInvariant()} breed value.");

        PetType = petType;
        BreedValue = breedValue;
    }

    private static string ValidName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Name is required.");

        var trimmed = name.Trim();

        if (trimmed.Length > NameMaxLength)
            throw new DomainException($"Name cannot exceed {NameMaxLength} characters.");

        return trimmed;
    }

    private static DateOnly? ValidDateOfBirth(DateOnly? dateOfBirth)
    {
        if (dateOfBirth.HasValue && dateOfBirth.Value > DateOnly.FromDateTime(DateTime.UtcNow))
            throw new DomainException("Date of birth cannot be in the future.");

        return dateOfBirth;
    }

    public void SetFeaturedImage(Guid petImageId)
    {
        var image = _images.FirstOrDefault(i => i.Id == petImageId)
            ?? throw new DomainException("Image not found.");

        foreach (var img in _images.Where(i => i.IsFeaturedImage))
            img.UnsetAsFeatured();

        image.SetAsFeatured();
    }

    public void AddImage(PetImage image)
    {
        if (image is null)
            throw new DomainException("Image is required.");

        if (_images.Count >= MaxImages)
            throw new DomainException($"A pet cannot have more than {MaxImages} images.");

        if (_images.Count == 0)
            image.SetAsFeatured();

        _images.Add(image);
    }

    public void RemoveImage(Guid petImageId)
    {
        var image = _images.FirstOrDefault(i => i.Id == petImageId);

        if (image is null)
            throw new DomainException("Image not found.");

        _images.Remove(image);
    }

    public void IncrementLikes() => Likes++;

    public void DecrementLikes()
    {
        if (Likes > 0)
            Likes--;
    }

    public void RemoveImages(IReadOnlyList<Guid> petImageIds)
    {
        if (petImageIds is null || petImageIds.Count == 0)
            throw new DomainException("At least one image ID is required.");

        var notFound = petImageIds.Where(id => _images.All(i => i.Id != id)).ToList();
        if (notFound.Count > 0)
            throw new DomainException("One or more images were not found.");

        var toRemove = _images.Where(i => petImageIds.Contains(i.Id)).ToList();
        foreach (var image in toRemove)
            _images.Remove(image);
    }

    private static int CalculateAge(DateOnly dateOfBirth)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var age = today.Year - dateOfBirth.Year;
        if (dateOfBirth.AddYears(age) > today)
            age--;
        return age;
    }
}
