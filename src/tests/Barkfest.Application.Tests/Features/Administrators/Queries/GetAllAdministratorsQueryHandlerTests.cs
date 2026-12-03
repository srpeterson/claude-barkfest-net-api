using Barkfest.Application.Common.Interfaces;
using Barkfest.Application.Features.Administrators.Queries.GetAllAdministrators;
using Barkfest.Domain.Entities;
using Barkfest.Domain.Errors;
using Barkfest.Domain.Interfaces;
using NSubstitute;

namespace Barkfest.Application.Tests.Features.Administrators.Queries;

public class GetAllAdministratorsQueryHandlerTests
{
    private readonly IAdministratorRepository _administratorRepository = Substitute.For<IAdministratorRepository>();
    private readonly ICurrentUserService _currentUserService = Substitute.For<ICurrentUserService>();
    private readonly GetAllAdministratorsQueryHandler _getAllAdministratorsQueryHandler;

    public GetAllAdministratorsQueryHandlerTests()
    {
        _currentUserService.IsAdmin.Returns(true);
        _getAllAdministratorsQueryHandler = new GetAllAdministratorsQueryHandler(
            _administratorRepository, _currentUserService);
    }

    [Fact]
    public async Task Handle_When_AdministratorsExist_Returns_AllAdministratorsMappedToDtos()
    {
        var admin1 = new AdministratorBuilder()
            .WithUsername("alice")
            .WithName("Alice Adams")
            .WithEmail("alice@barkfest.dev")
            .WithPhoneNumber("+15555550101")
            .WithPasswordHash("hash1")
            .Build();

        var admin2 = new AdministratorBuilder()
            .WithUsername("bob")
            .WithName("Bob Baker")
            .WithEmail("bob@barkfest.dev")
            .WithPhoneNumber("+15555550102")
            .WithPasswordHash("hash2")
            .Build();

        _administratorRepository.GetAllAsync(CancellationToken.None).Returns([admin1, admin2]);

        var result = await _getAllAdministratorsQueryHandler.Handle(
            new GetAllAdministratorsQuery(), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        var list = result.Value.ToList();
        list.Count.ShouldBe(2);
        list[0].Username.ShouldBe("alice");
        list[1].Username.ShouldBe("bob");
    }

    [Fact]
    public async Task Handle_When_NoAdministrators_Returns_EmptyCollection()
    {
        _administratorRepository.GetAllAsync(CancellationToken.None).Returns([]);

        var result = await _getAllAdministratorsQueryHandler.Handle(
            new GetAllAdministratorsQuery(), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBeEmpty();
    }

    [Fact]
    public async Task Handle_When_NotAdmin_Returns_ForbiddenError()
    {
        _currentUserService.IsAdmin.Returns(false);

        var result = await _getAllAdministratorsQueryHandler.Handle(
            new GetAllAdministratorsQuery(), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBeOfType<ForbiddenError>();
    }
}
