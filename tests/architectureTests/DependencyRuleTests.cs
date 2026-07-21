using FluentAssertions;
using NetArchTest.Rules;

namespace RideShare.ArchitectureTests;

public sealed class DependencyRuleTests
{
    [Fact]
    public void Domain_should_not_depend_on_Application_Infrastructure_or_Api()
    {
        var result = Types.InAssembly(typeof(RideShare.Domain.Entities.Trip).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny("RideShare.Application", "RideShare.Infrastructure", "RideShare.Api")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Application_should_not_depend_on_Api()
    {
        var result = Types.InAssembly(typeof(RideShare.Application.DependencyInjection).Assembly)
            .ShouldNot()
            .HaveDependencyOn("RideShare.Api")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Application_should_not_depend_on_Infrastructure()
    {
        var result = Types.InAssembly(typeof(RideShare.Application.DependencyInjection).Assembly)
            .ShouldNot()
            .HaveDependencyOn("RideShare.Infrastructure")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(string.Join(", ", result.FailingTypeNames ?? []));
    }
}
