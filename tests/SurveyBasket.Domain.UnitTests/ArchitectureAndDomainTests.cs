using FluentAssertions;
using NetArchTest.Rules;
using SurveyBasket.Domain.Abstractions;
using SurveyBasket.Domain.Constants;
using SurveyBasket.Domain.Entities;

namespace SurveyBasket.Domain.UnitTests;

public sealed class CleanArchitectureTests
{
    private const string DomainNamespace = "SurveyBasket.Domain";
    private const string ApplicationNamespace = "SurveyBasket.Application";
    private const string InfrastructureNamespace = "SurveyBasket.Infrastructure";
    private const string ApiNamespace = "SurveyBasket.Api";

    [Fact]
    public void Domain_Should_Not_HaveDependencyOnOtherLayers()
    {
        var result = Types.InAssembly(typeof(Poll).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny(ApplicationNamespace, InfrastructureNamespace, ApiNamespace)
            .GetResult();

        result.IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void Application_Should_Not_HaveDependencyOnInfrastructureOrApi()
    {
        var result = Types.InAssembly(typeof(Application.DependencyInjection).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny(InfrastructureNamespace, ApiNamespace)
            .GetResult();

        result.IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void Infrastructure_Should_Not_HaveDependencyOnApi()
    {
        var result = Types.InAssembly(typeof(Infrastructure.DependencyInjection).Assembly)
            .ShouldNot()
            .HaveDependencyOn(ApiNamespace)
            .GetResult();

        result.IsSuccessful.Should().BeTrue();
    }
}

public sealed class ResultAndDomainEntityTests
{
    [Fact]
    public void Result_Success_ShouldSetIsSuccessTrue_AndErrorNone()
    {
        var result = Result.Success(42);

        result.IsSuccess.Should().BeTrue();
        result.IsFailure.Should().BeFalse();
        result.Value.Should().Be(42);
        result.Error.Should().Be(Error.None);
    }

    [Fact]
    public void Result_Failure_AccessingValue_ShouldThrowInvalidOperationException()
    {
        var error = Error.NotFound("Test.NotFound", "Missing item");
        var result = Result.Failure<string>(error);

        result.IsFailure.Should().BeTrue();
        result.Error.StatusCode.Should().Be(404);

        var act = () => _ = result.Value;
        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Result_InvalidState_ShouldThrowInvalidOperationException()
    {
        var act = () => new Result(true, Error.Failure("Code", "Desc"));
        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Poll_IsCurrentlyActive_ShouldReturnTrue_OnlyWhenPublishedAndWithinDateRange()
    {
        var today = new DateOnly(2026, 11, 30);
        var poll = new Poll
        {
            Title = "Developer Survey",
            Summary = "Annual developer survey",
            IsPublished = true,
            StartsAt = today.AddDays(-1),
            EndsAt = today.AddDays(5)
        };

        poll.IsCurrentlyActive(today).Should().BeTrue();

        poll.TogglePublish();
        poll.IsCurrentlyActive(today).Should().BeFalse();
    }

    [Fact]
    public void Permissions_GetAllPermissions_ShouldReturnAllDefinedPermissions()
    {
        var all = Permissions.GetAllPermissions();

        all.Should().NotBeEmpty();
        all.Should().Contain(Permissions.GetPolls);
        all.Should().Contain(Permissions.Results);
        all.Should().NotContain(Permissions.Type);
    }
}
