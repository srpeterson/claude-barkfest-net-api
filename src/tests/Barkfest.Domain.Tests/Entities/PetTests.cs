using Barkfest.Domain.Entities;
using Barkfest.Domain.Enums;
using Barkfest.Domain.Exceptions;

namespace Barkfest.Domain.Tests.Entities;

public class PetTests
{
    // -----------------------------------------------------------------------
    // SetName
    // -----------------------------------------------------------------------

    [Fact]
    public void SetName_When_NameIsValid_Sets_TrimmedName()
    {
        var pet = new PetBuilder().Build();

        pet.SetName("  Max  ");

        pet.Name.ShouldBe("Max");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void SetName_When_EmptyOrWhitespace_Throws_DomainException(string name)
    {
        var pet = new PetBuilder().Build();

        Should.Throw<DomainException>(() => pet.SetName(name))
            .Message.ShouldBe("Name is required.");
    }

    [Fact]
    public void SetName_When_ExceedsMaxLength_Throws_DomainException()
    {
        var pet = new PetBuilder().Build();
        var longName = new string('X', Pet.NameMaxLength + 1);

        Should.Throw<DomainException>(() => pet.SetName(longName))
            .Message.ShouldContain(Pet.NameMaxLength.ToString());
    }

    // -----------------------------------------------------------------------
    // SetDescription
    // -----------------------------------------------------------------------

    [Fact]
    public void SetDescription_When_ValueIsValid_Sets_TrimmedDescription()
    {
        var pet = new PetBuilder().Build();

        pet.SetDescription("  Very good boy  ");

        pet.Description.ShouldBe("Very good boy");
    }

    [Fact]
    public void SetDescription_When_Null_Sets_Null()
    {
        var pet = new PetBuilder().WithDescription("Very good boy").Build();

        pet.SetDescription(null);

        pet.Description.ShouldBeNull();
    }

    // -----------------------------------------------------------------------
    // SetDateOfBirth
    // -----------------------------------------------------------------------

    [Fact]
    public void SetDateOfBirth_When_DateIsValid_Sets_Value()
    {
        var pet = new PetBuilder().Build();
        var dob = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-2));

        pet.SetDateOfBirth(dob);

        pet.DateOfBirth.ShouldBe(dob);
    }

    [Fact]
    public void SetDateOfBirth_When_DateIsInFuture_Throws_DomainException()
    {
        var pet = new PetBuilder().Build();
        var future = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));

        Should.Throw<DomainException>(() => pet.SetDateOfBirth(future))
            .Message.ShouldBe("Date of birth cannot be in the future.");
    }

    [Fact]
    public void SetDateOfBirth_When_Null_Clears_Value()
    {
        var pet = new PetBuilder().Build();
        pet.SetDateOfBirth(DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-1)));

        pet.SetDateOfBirth(null);

        pet.DateOfBirth.ShouldBeNull();
    }

    // -----------------------------------------------------------------------
    // Age
    // -----------------------------------------------------------------------

    [Fact]
    public void Age_When_DateOfBirthIsNull_Returns_Null()
    {
        var pet = new PetBuilder().Build();

        pet.Age.ShouldBeNull();
    }

    [Fact]
    public void Age_When_DateOfBirthIsSet_Returns_CorrectAge()
    {
        var pet = new PetBuilder().Build();
        var dob = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-3));
        pet.SetDateOfBirth(dob);

        pet.Age.ShouldBe(3);
    }

    [Fact]
    public void Age_When_BirthdayHasNotPassedThisYear_Returns_AgeAtLastBirthday()
    {
        var pet = new PetBuilder().Build();
        // Born exactly 3 years ago but bump forward 1 day so birthday hasn't passed yet
        var dob = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-3).AddDays(1));
        pet.SetDateOfBirth(dob);

        // Age should be 2, not 3
        pet.Age.ShouldBe(2);
    }

    // -----------------------------------------------------------------------
    // SetTypeAndBreed
    // -----------------------------------------------------------------------

    [Fact]
    public void SetTypeAndBreed_When_CatTypeAndCatBreed_Sets_Both()
    {
        var pet = new PetBuilder().Build();

        pet.SetTypeAndBreed(PetType.Cat, CatBreed.Siamese.Value);

        pet.PetType.ShouldBe(PetType.Cat);
        pet.BreedValue.ShouldBe(CatBreed.Siamese.Value);
    }

    [Fact]
    public void SetTypeAndBreed_When_DogTypeAndDogBreed_Sets_BreedValue()
    {
        var pet = new PetBuilder().Build();

        pet.SetTypeAndBreed(PetType.Dog, DogBreed.GoldenRetriever.Value);

        pet.BreedValue.ShouldBe(DogBreed.GoldenRetriever.Value);
    }

    [Fact]
    public void SetTypeAndBreed_When_TypeIsNull_Throws_DomainException()
    {
        var pet = new PetBuilder().Build();

        Should.Throw<DomainException>(() => pet.SetTypeAndBreed(null!, DogBreed.GoldenRetriever.Value))
            .Message.ShouldBe("Pet type is required.");
    }

    [Fact]
    public void SetTypeAndBreed_When_DogOnlyBreedValueAndTypeIsCat_Throws_DomainException()
    {
        // DogBreed.SaintBernard = 31, which is beyond CatBreed's range of 29 values.
        var pet = new PetBuilder().Build();

        Should.Throw<DomainException>(() => pet.SetTypeAndBreed(PetType.Cat, DogBreed.SaintBernard.Value))
            .Message.ShouldBe("Invalid cat breed value.");

        pet.PetType.ShouldBe(PetType.Dog);
        pet.BreedValue.ShouldBe(DogBreed.Beagle.Value);
    }

    [Fact]
    public void SetTypeAndBreed_When_InvalidBreedValue_Throws_DomainException()
    {
        var pet = new PetBuilder().Build();

        Should.Throw<DomainException>(() => pet.SetTypeAndBreed(PetType.Dog, 9999))
            .Message.ShouldBe("Invalid dog breed value.");
    }

    [Fact]
    public void BreedName_When_BreedSet_Returns_ResolvedName()
    {
        var pet = new PetBuilder().Build();

        pet.SetTypeAndBreed(PetType.Dog, DogBreed.GoldenRetriever.Value);

        pet.BreedName.ShouldBe(DogBreed.GoldenRetriever.Name);
    }

    // -----------------------------------------------------------------------
    // Update
    // -----------------------------------------------------------------------

    [Fact]
    public void Update_When_ValuesAreValid_Sets_AllFields()
    {
        var pet = new PetBuilder().Build();
        var dob = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-2));

        pet.Update("  Max  ", "  Very good boy  ", dob, PetType.Cat, CatBreed.Siamese.Value);

        pet.Name.ShouldBe("Max");
        pet.Description.ShouldBe("Very good boy");
        pet.DateOfBirth.ShouldBe(dob);
        pet.PetType.ShouldBe(PetType.Cat);
        pet.BreedValue.ShouldBe(CatBreed.Siamese.Value);
    }

    [Fact]
    public void Update_When_BreedIsInvalid_Throws_DomainException()
    {
        var pet = new PetBuilder().Build();
        var dob = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-2));

        Should.Throw<DomainException>(() =>
                pet.Update("Max", "Very good boy", dob, PetType.Cat, DogBreed.SaintBernard.Value))
            .Message.ShouldBe("Invalid cat breed value.");

        // Nothing is assigned when any value is rejected.
        pet.Name.ShouldBe("Buddy");
        pet.Description.ShouldBeNull();
        pet.DateOfBirth.ShouldBeNull();
        pet.PetType.ShouldBe(PetType.Dog);
        pet.BreedValue.ShouldBe(DogBreed.Beagle.Value);
    }

    [Fact]
    public void Update_When_DateOfBirthIsInFuture_Throws_DomainException()
    {
        var pet = new PetBuilder().Build();
        var future = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));

        Should.Throw<DomainException>(() =>
                pet.Update("Max", "Very good boy", future, PetType.Cat, CatBreed.Siamese.Value))
            .Message.ShouldBe("Date of birth cannot be in the future.");

        pet.Name.ShouldBe("Buddy");
        pet.Description.ShouldBeNull();
        pet.PetType.ShouldBe(PetType.Dog);
    }

    // -----------------------------------------------------------------------
    // SetFeaturedImage
    // -----------------------------------------------------------------------

    [Fact]
    public void SetFeaturedImage_When_ImageExists_Sets_IsFeaturedImageTrue()
    {
        var pet = new PetBuilder().Build();
        var image = new PetImageBuilder().Build();
        pet.AddImage(image);

        pet.SetFeaturedImage(image.Id);

        pet.FeaturedImage.ShouldNotBeNull();
        pet.FeaturedImage!.Id.ShouldBe(image.Id);
        image.IsFeaturedImage.ShouldBeTrue();
    }

    [Fact]
    public void SetFeaturedImage_When_AlreadyFeaturedImageExists_Replaces_Featured()
    {
        var pet = new PetBuilder().Build();
        var first = new PetImageBuilder().WithDisplayOrder(0).Build();
        var second = new PetImageBuilder().WithDisplayOrder(1).Build();
        pet.AddImage(first);
        pet.AddImage(second);
        pet.SetFeaturedImage(first.Id);

        pet.SetFeaturedImage(second.Id);

        first.IsFeaturedImage.ShouldBeFalse();
        second.IsFeaturedImage.ShouldBeTrue();
        pet.FeaturedImage!.Id.ShouldBe(second.Id);
    }

    [Fact]
    public void SetFeaturedImage_When_ImageNotFound_Throws_DomainException()
    {
        var pet = new PetBuilder().Build();

        Should.Throw<DomainException>(() => pet.SetFeaturedImage(Guid.NewGuid()))
            .Message.ShouldBe("Image not found.");
    }

    [Fact]
    public void FeaturedImage_When_NoImages_Returns_Null()
    {
        var pet = new PetBuilder().Build();

        pet.FeaturedImage.ShouldBeNull();
    }

    // -----------------------------------------------------------------------
    // AddImage
    // -----------------------------------------------------------------------

    [Fact]
    public void AddImage_When_BelowMaxLimit_Adds_Image()
    {
        var pet = new PetBuilder().Build();
        var image = new PetImageBuilder().Build();

        pet.AddImage(image);

        pet.Images.Count.ShouldBe(1);
    }

    [Fact]
    public void AddImage_When_ExceedsMaxLimit_Throws_DomainException()
    {
        var pet = new PetBuilder().Build();
        for (var i = 0; i < Pet.MaxImages; i++)
            pet.AddImage(new PetImageBuilder().WithDisplayOrder(i).Build());

        Should.Throw<DomainException>(() => pet.AddImage(new PetImageBuilder().Build()))
            .Message.ShouldContain(Pet.MaxImages.ToString());
    }

    [Fact]
    public void AddImage_When_Null_Throws_DomainException()
    {
        var pet = new PetBuilder().Build();

        Should.Throw<DomainException>(() => pet.AddImage(null!))
            .Message.ShouldBe("Image is required.");
    }

    [Fact]
    public void AddImage_When_FirstImage_AutoSets_IsFeaturedImage()
    {
        var pet = new PetBuilder().Build();
        var image = new PetImageBuilder().Build();

        pet.AddImage(image);

        image.IsFeaturedImage.ShouldBeTrue();
        pet.FeaturedImage!.Id.ShouldBe(image.Id);
    }

    [Fact]
    public void AddImage_When_SecondImage_DoesNotAutoFeature()
    {
        var pet = new PetBuilder().Build();
        var first = new PetImageBuilder().WithDisplayOrder(0).Build();
        var second = new PetImageBuilder().WithDisplayOrder(1).Build();
        pet.AddImage(first);

        pet.AddImage(second);

        second.IsFeaturedImage.ShouldBeFalse();
        pet.FeaturedImage!.Id.ShouldBe(first.Id);
    }

    // -----------------------------------------------------------------------
    // RemoveImage
    // -----------------------------------------------------------------------

    [Fact]
    public void RemoveImage_When_ImageExists_Removes_Image()
    {
        var pet = new PetBuilder().Build();
        var image = new PetImageBuilder().Build();
        pet.AddImage(image);

        pet.RemoveImage(image.Id);

        pet.Images.ShouldBeEmpty();
    }

    [Fact]
    public void RemoveImage_When_IdNotFound_Throws_DomainException()
    {
        var pet = new PetBuilder().Build();

        Should.Throw<DomainException>(() => pet.RemoveImage(Guid.NewGuid()))
            .Message.ShouldBe("Image not found.");
    }

    // -----------------------------------------------------------------------
    // RemoveImages (batch)
    // -----------------------------------------------------------------------

    [Fact]
    public void RemoveImages_When_AllExist_Removes_All()
    {
        var pet = new PetBuilder().Build();
        var first = new PetImageBuilder().WithDisplayOrder(0).Build();
        var second = new PetImageBuilder().WithDisplayOrder(1).Build();
        var third = new PetImageBuilder().WithDisplayOrder(2).Build();
        pet.AddImage(first);
        pet.AddImage(second);
        pet.AddImage(third);

        pet.RemoveImages([first.Id, second.Id]);

        pet.Images.Count.ShouldBe(1);
        pet.Images.ShouldContain(i => i.Id == third.Id);
    }

    [Fact]
    public void RemoveImages_When_AnyNotFound_Throws_DomainException()
    {
        var pet = new PetBuilder().Build();
        var image = new PetImageBuilder().Build();
        pet.AddImage(image);

        Should.Throw<DomainException>(() => pet.RemoveImages([image.Id, Guid.NewGuid()]))
            .Message.ShouldBe("One or more images were not found.");
    }

    [Fact]
    public void RemoveImages_When_FeaturedImageIncluded_FeaturedImage_Becomes_Null()
    {
        var pet = new PetBuilder().Build();
        var first = new PetImageBuilder().WithDisplayOrder(0).Build();
        var second = new PetImageBuilder().WithDisplayOrder(1).Build();
        pet.AddImage(first);
        pet.AddImage(second);

        pet.RemoveImages([first.Id]);

        pet.FeaturedImage.ShouldBeNull();
    }

    // -----------------------------------------------------------------------
    // Id / OwnerId
    // -----------------------------------------------------------------------

    [Fact]
    public void NewPet_When_Instantiated_Returns_NonEmptyId()
    {
        var pet = new PetBuilder().Build();

        pet.Id.ShouldNotBe(Guid.Empty);
    }

    [Fact]
    public void NewPet_When_Instantiated_Returns_SetOwnerId()
    {
        var ownerId = Guid.NewGuid();
        var pet = Pet.Create(ownerId, "Buddy", PetType.Dog, DogBreed.Beagle.Value);

        pet.OwnerId.ShouldBe(ownerId);
    }

    // -----------------------------------------------------------------------
    // IncrementLikes / DecrementLikes
    // -----------------------------------------------------------------------

    [Fact]
    public void IncrementLikes_When_Called_Returns_IncrementedCount()
    {
        var pet = new PetBuilder().Build();

        pet.IncrementLikes();

        pet.Likes.ShouldBe(1);
    }

    [Fact]
    public void DecrementLikes_When_LikesIsGreaterThanZero_Returns_DecrementedCount()
    {
        var pet = new PetBuilder().Build();
        pet.IncrementLikes();

        pet.DecrementLikes();

        pet.Likes.ShouldBe(0);
    }

    [Fact]
    public void DecrementLikes_When_LikesIsZero_Returns_Zero()
    {
        var pet = new PetBuilder().Build();

        pet.DecrementLikes();

        pet.Likes.ShouldBe(0);
    }

}
