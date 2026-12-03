using Barkfest.Application.Common.Interfaces;
using Barkfest.Application.Features.Auth.Commands.AdminLogin;
using Barkfest.Domain.Entities;
using Barkfest.Domain.Errors;
using Barkfest.Domain.Interfaces;
using NSubstitute;

namespace Barkfest.Application.Tests.Features.Auth.Commands;

public class AdminLoginCommandHandlerTests
{
    private readonly IAdministratorRepository _administratorRepository = Substitute.For<IAdministratorRepository>();
    private readonly IPasswordHasher _passwordHasher = Substitute.For<IPasswordHasher>();
    private readonly IJwtTokenService _jwtTokenService = Substitute.For<IJwtTokenService>();
    private readonly AdminLoginCommandHandler _adminLoginCommandHandler;

    public AdminLoginCommandHandlerTests()
    {
        _adminLoginCommandHandler = new AdminLoginCommandHandler(_administratorRepository, _passwordHasher, _jwtTokenService);
    }

    [Fact]
    public async Task Handle_When_CredentialsAreValid_Returns_AuthTokenDto()
    {
        var administrator = new AdministratorBuilder()
            .WithUsername("admin")
            .WithEmail("admin@barkfest.dev")
            .WithPasswordHash("$2a$11$hash")
            .Build();
        _administratorRepository.GetByUsernameAsync("admin", CancellationToken.None).Returns(administrator);
        _passwordHasher.Verify("secretpass", administrator.PasswordHash).Returns(true);
        _jwtTokenService.GenerateAdminToken(administrator).Returns("admin-jwt-token");
        _jwtTokenService.GetExpiry().Returns(DateTime.UtcNow.AddHours(1));

        var result = await _adminLoginCommandHandler.Handle(
            new AdminLoginCommand("admin", "secretpass"), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.AccessToken.ShouldBe("admin-jwt-token");
        result.Value.AccountId.ShouldBe(administrator.Id);
    }

    [Fact]
    public async Task Handle_When_UsernameNotFound_Returns_NotFoundError()
    {
        _administratorRepository.GetByUsernameAsync("ghost", CancellationToken.None).Returns((Administrator?)null);

        var result = await _adminLoginCommandHandler.Handle(
            new AdminLoginCommand("ghost", "pass"), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBeOfType<NotFoundError>();
    }

    [Fact]
    public async Task Handle_When_PasswordIsWrong_Returns_NotFoundError()
    {
        var administrator = new AdministratorBuilder()
            .WithUsername("admin")
            .WithEmail("admin@barkfest.dev")
            .WithPasswordHash("$2a$11$hash")
            .Build();
        _administratorRepository.GetByUsernameAsync("admin", CancellationToken.None).Returns(administrator);
        _passwordHasher.Verify("wrongpass", administrator.PasswordHash).Returns(false);

        var result = await _adminLoginCommandHandler.Handle(
            new AdminLoginCommand("admin", "wrongpass"), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBeOfType<NotFoundError>();
    }
}
