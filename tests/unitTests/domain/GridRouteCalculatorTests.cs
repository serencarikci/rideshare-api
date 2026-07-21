using FluentAssertions;
using RideShare.Domain.Common;
using RideShare.Domain.Exceptions;
using RideShare.Domain.Services;

namespace RideShare.UnitTests.Domain;

public sealed class GridRouteCalculatorTests
{
    private readonly GridRouteCalculator _sut = new();

    [Fact]
    public void Horizontal_route_moves_along_x_axis()
    {
        var route = _sut.CalculateRoute(1, 5);
        route.Should().Equal(1, 2, 3, 4, 5);
    }

    [Fact]
    public void Vertical_route_moves_along_y_axis()
    {
        var route = _sut.CalculateRoute(1, 41);
        route.Should().Equal(1, 21, 41);
    }

    [Fact]
    public void Diagonal_style_moves_horizontal_then_vertical()
    {
        var route = _sut.CalculateRoute(1, 23);
        route.Should().Equal(1, 2, 3, 23);
    }

    [Fact]
    public void Reverse_direction_is_not_a_match()
    {
        var route = _sut.CalculateRoute(1, 45);
        GridRouteCalculator.RouteContainsOrderedPair(route, 45, 1).Should().BeFalse();
        GridRouteCalculator.RouteContainsOrderedPair(route, 1, 45).Should().BeTrue();
    }

    [Fact]
    public void Same_origin_and_destination_is_invalid()
    {
        var act = () => _sut.CalculateRoute(10, 10);
        act.Should().Throw<ValidationException>();
    }

    [Fact]
    public void Corner_to_corner_route()
    {
        var route = _sut.CalculateRoute(1, 200);
        route.First().Should().Be(1);
        route.Last().Should().Be(200);
        route.Should().Contain(20);
        route.Should().Contain(180);
    }

    [Fact]
    public void Intermediate_city_search_requires_order()
    {
        var route = _sut.CalculateRoute(1, 45);
        GridRouteCalculator.RouteContainsOrderedPair(route, 2, 25).Should().BeTrue();
        GridRouteCalculator.RouteContainsOrderedPair(route, 25, 2).Should().BeFalse();
    }

    [Fact]
    public void Cities_outside_route_do_not_match()
    {
        var route = _sut.CalculateRoute(1, 5);
        GridRouteCalculator.RouteContainsOrderedPair(route, 1, 50).Should().BeFalse();
    }

    [Fact]
    public void Invalid_city_ids_throw()
    {
        var act = () => _sut.CalculateRoute(0, 5);
        act.Should().Throw<ValidationException>();
    }

    [Fact]
    public void Island_boundary_cities_map_correctly()
    {
        IslandGrid.ToCoordinates(1).Should().Be((0, 0));
        IslandGrid.ToCoordinates(20).Should().Be((19, 0));
        IslandGrid.ToCoordinates(181).Should().Be((0, 9));
        IslandGrid.ToCoordinates(200).Should().Be((19, 9));
        IslandGrid.ToCityId(19, 9).Should().Be(200);
    }
}
