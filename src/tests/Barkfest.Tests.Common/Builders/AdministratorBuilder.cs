using Barkfest.Domain.Entities;

namespace Barkfest.Tests.Common.Builders;

public class AdministratorBuilder
{
    private string _username = $"admin{Guid.NewGuid():N}";
    private string _name = "Test Administrator";
    private string _email = $"admin.{Guid.NewGuid():N}@example.com";
    private string _phoneNumber = "+15555550100";
    private string _passwordHash = "hashed-password";

    public AdministratorBuilder WithUsername(string username)
    {
        _username = username;
        return this;
    }

    public AdministratorBuilder WithName(string name)
    {
        _name = name;
        return this;
    }

    public AdministratorBuilder WithEmail(string email)
    {
        _email = email;
        return this;
    }

    public AdministratorBuilder WithPhoneNumber(string phoneNumber)
    {
        _phoneNumber = phoneNumber;
        return this;
    }

    public AdministratorBuilder WithPasswordHash(string passwordHash)
    {
        _passwordHash = passwordHash;
        return this;
    }

    public Administrator Build() =>
        Administrator.Create(_username, _name, _email, _phoneNumber, _passwordHash);
}
