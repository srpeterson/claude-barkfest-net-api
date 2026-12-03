using Barkfest.Application.Common.Interfaces;
using Barkfest.Application.Features.Administrators.Commands.DeleteAdministrator;
using Barkfest.Domain.Entities;
using Barkfest.Domain.Errors;
using Barkfest.Domain.Interfaces;
using NSubstitute;

namespace Barkfest.Application.Tests.Features.Administrators.Commands;

public class DeleteAdministratorCommandHandlerTests
{
    private readonly IAdministratorRepository _administratorRepository = Substitute.For<IAdministratorRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly ICurrentUserService _currentUserService = Substitute.For<ICurrentUserService>();
    private readonly DeleteAdministratorCommandHandler _deleteAdministratorCommandHandler;

    public DeleteAdministratorCommandHandlerTests()
    {
        _deleteAdministratorCommandHandler = new DeleteAdministratorCommandHandler(
            _administratorRepository, _unitOfWork, _currentUserService);
    }

    [Fact]
    public async Task Handle_When_AdminDeletesOther_Deletes_AndSaves()
    {
        var callerId = Guid.NewGuid();
        var target = new AdministratorBuilder()
            .WithEmail("target@barkfest.dev")
            .WithPasswordHash("$2a$11$hash")
            .Build();
        _currentUserService.IsAdmin.Returns(true);
        _currentUserService.AdminId.Returns((Guid?)callerId);
        _administratorRepository.GetByIdAsync(target.Id, CancellationToken.None).Returns(target);

        await _deleteAdministratorCommandHandler.Handle(
            new DeleteAdministratorCommand(target.Id), CancellationToken.None);

        await _administratorRepository.Received(1).DeleteAsync(target, CancellationToken.None);
        await _unitOfWork.Received(1).SaveChangesAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Handle_When_AdminDeletesSelf_Returns_ForbiddenError()
    {
        var adminId = Guid.NewGuid();
        _currentUserService.IsAdmin.Returns(true);
        _currentUserService.AdminId.Returns((Guid?)adminId);

        var result = await _deleteAdministratorCommandHandler.Handle(
            new DeleteAdministratorCommand(adminId), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBeOfType<ForbiddenError>();
    }

    [Fact]
    public async Task Handle_When_CallerIsNotAdmin_Returns_ForbiddenError()
    {
        var result = await _deleteAdministratorCommandHandler.Handle(
            new DeleteAdministratorCommand(Guid.NewGuid()), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBeOfType<ForbiddenError>();
    }

    [Fact]
    public async Task Handle_When_AdministratorNotFound_Returns_NotFoundError()
    {
        var callerId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        _currentUserService.IsAdmin.Returns(true);
        _currentUserService.AdminId.Returns((Guid?)callerId);
        _administratorRepository.GetByIdAsync(targetId, CancellationToken.None).Returns((Administrator?)null);

        var result = await _deleteAdministratorCommandHandler.Handle(
            new DeleteAdministratorCommand(targetId), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBeOfType<NotFoundError>();
    }
}
